using Arraigo.Domain;
using Arraigo.Domain.Common;
using Arraigo.Domain.Documents;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Suppliers;

public sealed record SupplierQuery(Regime? Regime, bool? IsLocal, string? Department, SupplierCategory? Category, string? Q,
    int Page = 1, int PageSize = 20);

public sealed class SupplierService(IAppDbContext db, SupplierAssessmentService assessment, TimeProvider clock)
{
    public async Task<SupplierProfileDto> GetProfileAsync(Guid supplierId, CancellationToken ct) =>
        (await Find(supplierId, ct)).ToDto();

    public async Task<SupplierProfileDto> UpdateProfileAsync(Guid supplierId, UpdateSupplierProfileRequest request, CancellationToken ct)
    {
        var supplier = await Find(supplierId, ct);
        supplier.UpdateProfile(request.LegalName, request.FiscalAddress.ToDomain(), request.OperationalAddress.ToDomain(),
            request.OperationalSiteType, request.IibbJurisdiction, request.Category, request.LocalCapitalPct, request.NationalCapitalPct);
        await db.SaveChangesAsync(ct);

        if (await db.Documents.AnyAsync(d => d.SupplierId == supplierId && d.ExtractedJson != null && d.Status != DocumentStatus.Rejected, ct))
        {
            await assessment.AssessAsync(supplierId, ct);
        }

        return supplier.ToDto();
    }

    /// <summary>Latest evaluation per regime.</summary>
    public async Task<IReadOnlyList<EvaluationDto>> LatestEvaluationsAsync(Guid supplierId, CancellationToken ct)
    {
        var evaluations = await db.Evaluations.AsNoTracking().Where(e => e.SupplierId == supplierId).ToListAsync(ct);
        return [.. evaluations.GroupBy(e => e.Regime)
            .Select(g => g.OrderByDescending(e => e.ReferenceDate).ThenByDescending(e => e.EvaluatedAt).First().ToDto())
            .OrderBy(e => e.Regime)];
    }

    public async Task<PagedResult<SupplierListItemDto>> ListAsync(SupplierQuery query, CancellationToken ct)
    {
        var suppliers = await db.Suppliers.AsNoTracking().ToListAsync(ct);
        var latest = await LatestByRegimeAsync(ct);
        var documents = await db.Documents.AsNoTracking()
            .Where(d => d.Status != DocumentStatus.Rejected && d.ExtractedJson != null)
            .Select(d => new { d.SupplierId, d.Type, d.UploadedAt, d.Findings, d.ExpiresOn })
            .ToListAsync(ct);
        var docsBySupplier = documents
            .GroupBy(d => (d.SupplierId, d.Type))
            .Select(g => g.OrderByDescending(d => d.UploadedAt).First())
            .ToLookup(d => d.SupplierId);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        var items = suppliers.Select(s =>
        {
            var docs = docsBySupplier[s.Id].ToList();
            var findings = docs.SelectMany(d => d.Findings).DistinctBy(f => (f.Code, f.Message)).ToList();
            return new SupplierListItemDto(s.Id, s.LegalName, s.Cuit.Formatted, s.Category, s.OperationalAddress?.Department,
                s.OperationalAddress?.Province,
                latest.GetValueOrDefault((s.Id, Regime.SanJuan2827M)), latest.GetValueOrDefault((s.Id, Regime.Rigi)),
                findings.Count(f => f.Severity == Severity.Error), findings.Count(f => f.Severity == Severity.Warning),
                docs.Where(d => d.ExpiresOn >= today).Select(d => d.ExpiresOn).Min());
        });

        if (query.Regime is { } regime && query.IsLocal is { } isLocal)
        {
            items = items.Where(i => (regime == Regime.SanJuan2827M ? i.IsLocalSanJuan : i.IsLocalRigi) == isLocal);
        }
        else if (query.IsLocal is { } localAny)
        {
            items = items.Where(i => i.IsLocalSanJuan == localAny);
        }

        if (!string.IsNullOrWhiteSpace(query.Department))
        {
            items = items.Where(i => string.Equals(i.OperationalDepartment, query.Department, StringComparison.OrdinalIgnoreCase));
        }

        if (query.Category is { } category)
        {
            items = items.Where(i => i.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var q = query.Q.Trim();
            var digits = new string([.. q.Where(char.IsAsciiDigit)]);
            items = items.Where(i => i.LegalName.Contains(q, StringComparison.OrdinalIgnoreCase)
                                     || (digits.Length >= 3 && i.Cuit.Replace("-", "", StringComparison.Ordinal).Contains(digits, StringComparison.Ordinal)));
        }

        var list = items.OrderBy(i => i.LegalName, StringComparer.CurrentCulture).ToList();
        var page = Math.Max(1, query.Page);
        var size = Math.Clamp(query.PageSize, 1, 100);
        return new PagedResult<SupplierListItemDto>([.. list.Skip((page - 1) * size).Take(size)], page, size, list.Count);
    }

    public async Task<SupplierDetailDto> GetDetailAsync(Guid supplierId, CancellationToken ct)
    {
        var supplier = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == supplierId, ct)
            ?? throw new NotFoundException("Proveedor inexistente.");
        var documents = await db.Documents.AsNoTracking().Where(d => d.SupplierId == supplierId)
            .OrderByDescending(d => d.UploadedAt).ToListAsync(ct);
        var payroll = await db.PayrollSnapshots.AsNoTracking().Where(p => p.SupplierId == supplierId)
            .OrderByDescending(p => p.Period).FirstOrDefaultAsync(ct);
        var evaluations = await db.Evaluations.AsNoTracking().Where(e => e.SupplierId == supplierId)
            .OrderByDescending(e => e.ReferenceDate).ThenByDescending(e => e.EvaluatedAt).ToListAsync(ct);

        var current = SupplierAssessmentService.CurrentDocuments(documents).Select(d => d.Id).ToHashSet();
        var findings = documents.Where(d => current.Contains(d.Id)).SelectMany(d => d.Findings)
            .DistinctBy(f => (f.Code, f.Message)).OrderBy(f => f.Severity).ToList();

        return new SupplierDetailDto(supplier.ToDto(), [.. documents.Select(d => d.ToSummary())], findings, payroll?.ToDto(),
            [.. evaluations.Select(e => e.ToDto())]);
    }

    private async Task<Dictionary<(Guid, Regime), bool?>> LatestByRegimeAsync(CancellationToken ct)
    {
        var rows = await db.Evaluations.AsNoTracking()
            .Select(e => new { e.SupplierId, e.Regime, e.ReferenceDate, e.EvaluatedAt, e.IsLocal })
            .ToListAsync(ct);
        return rows.GroupBy(r => (r.SupplierId, r.Regime))
            .ToDictionary(g => g.Key, g => (bool?)g.OrderByDescending(r => r.ReferenceDate).ThenByDescending(r => r.EvaluatedAt).First().IsLocal);
    }

    private async Task<Supplier> Find(Guid id, CancellationToken ct) =>
        await db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Proveedor inexistente.");
}
