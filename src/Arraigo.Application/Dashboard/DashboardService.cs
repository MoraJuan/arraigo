using System.Globalization;
using System.Text;

using Arraigo.Application.Orders;
using Arraigo.Application.Rules;
using Arraigo.Domain;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Dashboard;

public sealed record DashboardDto(
    Guid ProjectId,
    string ProjectName,
    string Department,
    bool RigiAdhered,
    DateOnly From,
    DateOnly To,
    string Currency,
    decimal? UsdToArsRate,
    DateOnly? UsdRateDate,
    DashboardResult Data,
    IReadOnlyList<string> RuleVersions);

public sealed class DashboardService(
    IAppDbContext db,
    IRuleEvaluator rules,
    ExchangeRateService exchangeRates,
    IDashboardPdfExporter pdfExporter,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<ProjectDto>> ListProjectsAsync(Guid miningCompanyId, CancellationToken ct) =>
        await db.Projects.AsNoTracking().Where(p => p.MiningCompanyId == miningCompanyId).OrderBy(p => p.Name)
            .Select(p => new ProjectDto(p.Id, p.Name, p.Department, p.RigiAdhered)).ToListAsync(ct);

    public async Task<DashboardDto> GetAsync(Guid projectId, Guid miningCompanyId, DateOnly? from, DateOnly? to,
        string? currency, CancellationToken ct)
    {
        var project = await ProjectAsync(db, projectId, miningCompanyId, ct);
        var baseCurrency = ExchangeRateService.NormalizeCurrency(currency);
        var end = to ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var start = from ?? end.AddMonths(-12).AddDays(1);

        var orders = await db.PurchaseOrders.AsNoTracking()
            .Where(o => o.ProjectId == projectId && o.Date >= start && o.Date <= end)
            .Select(o => new DashboardOrder(o.SupplierId, o.Date, o.Amount, o.Type, o.Currency)).ToListAsync(ct);
        var supplierIds = orders.Select(o => o.SupplierId).Distinct().ToList();

        var suppliers = (await db.Suppliers.AsNoTracking().Where(s => supplierIds.Contains(s.Id)).ToListAsync(ct))
            .Select(s => new DashboardSupplier(s.Id, s.LegalName, s.Category, s.OperationalAddress?.Department, s.OperationalAddress?.Province))
            .ToList();
        var evaluations = await db.Evaluations.AsNoTracking().Where(e => supplierIds.Contains(e.SupplierId))
            .Select(e => new EvaluationPoint(e.SupplierId, e.Regime, e.ReferenceDate, e.EvaluatedAt, e.IsLocal)).ToListAsync(ct);
        var payrolls = await db.PayrollSnapshots.AsNoTracking().Where(p => supplierIds.Contains(p.SupplierId))
            .Select(p => new PayrollPoint(p.SupplierId, p.Period, p.TotalEmployees, p.ResidentsInSanJuan)).ToListAsync(ct);
        var rates = await exchangeRates.LoadPointsAsync(ct);

        var sanJuan = RuleSetSelector.Select(rules.RuleSets, Regime.SanJuan2827M, end);
        var rigi = RuleSetSelector.Select(rules.RuleSets, Regime.Rigi, end);
        var targets = new DashboardTargets(
            sanJuan?.Target(TargetKeys.LocalPurchasesPct) ?? 0,
            rigi?.Target(TargetKeys.LocalGoodsAndWorksPct) ?? 0,
            sanJuan?.Target(TargetKeys.LocalEmploymentPct) ?? 0);

        var result = DashboardCalculator.Calculate(new DashboardInput(project.Department, project.RigiAdhered, orders, suppliers,
            evaluations, payrolls, targets, baseCurrency, rates));

        var latestUsd = ExchangeRateService.RateAt(rates, "USD", end);
        return new DashboardDto(project.Id, project.Name, project.Department, project.RigiAdhered, start, end, baseCurrency,
            latestUsd?.RateToArs, latestUsd?.EffectiveDate, result,
            [.. new[] { sanJuan, rigi }.OfType<RuleSetDefinition>().Select(s => $"{s.Regime} v{s.Version}")]);
    }

    public async Task<(byte[] Content, string ContentType, string FileName)> ExportAsync(Guid projectId, Guid miningCompanyId,
        string format, DateOnly? from, DateOnly? to, string? currency, CancellationToken ct)
    {
        var normalizedFormat = string.IsNullOrWhiteSpace(format) ? "pdf" : format.Trim().ToLowerInvariant();
        if (normalizedFormat == "pdf")
        {
            var dashboard = await GetAsync(projectId, miningCompanyId, from, to, currency, ct);
            var bytes = pdfExporter.Render(dashboard);
            var slug = Slug(dashboard.ProjectName);
            return (bytes, "application/pdf", $"tablero-{slug}-{dashboard.From:yyyyMMdd}-{dashboard.To:yyyyMMdd}.pdf");
        }

        if (normalizedFormat == "csv")
        {
            return await ExportCsvAsync(projectId, miningCompanyId, from, to, currency, ct);
        }

        throw new InputException("Formato de exportación inválido. Usá 'pdf' o 'csv'.");
    }

    private async Task<(byte[] Content, string ContentType, string FileName)> ExportCsvAsync(Guid projectId, Guid miningCompanyId,
        DateOnly? from, DateOnly? to, string? currency, CancellationToken ct)
    {
        var project = await ProjectAsync(db, projectId, miningCompanyId, ct);
        var baseCurrency = ExchangeRateService.NormalizeCurrency(currency);
        var end = to ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var start = from ?? end.AddMonths(-12).AddDays(1);

        var orders = await db.PurchaseOrders.AsNoTracking()
            .Where(o => o.ProjectId == projectId && o.Date >= start && o.Date <= end)
            .OrderByDescending(o => o.Date)
            .ToListAsync(ct);
        var supplierIds = orders.Select(o => o.SupplierId).Distinct().ToList();
        var suppliers = await db.Suppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, ct);
        var evaluations = (await db.Evaluations.AsNoTracking()
            .Where(e => supplierIds.Contains(e.SupplierId))
            .Select(e => new EvaluationPoint(e.SupplierId, e.Regime, e.ReferenceDate, e.EvaluatedAt, e.IsLocal))
            .ToListAsync(ct)).ToLookup(e => e.SupplierId);
        var rates = await exchangeRates.LoadPointsAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine($"fecha,proveedor,cuit,tipo,monto,moneda,monto_{baseCurrency.ToLowerInvariant()},tipo_cambio,local_san_juan,local_rigi,descripcion");
        foreach (var o in orders)
        {
            var supplier = suppliers.GetValueOrDefault(o.SupplierId);
            var (converted, rateUsed, _) = ExchangeRateService.Convert(o.Amount, o.Currency, baseCurrency, o.Date, rates);
            var localSj = DashboardCalculator.IsLocalAt(evaluations[o.SupplierId], o.SupplierId, Regime.SanJuan2827M, o.Date);
            var localRigi = DashboardCalculator.IsLocalAt(evaluations[o.SupplierId], o.SupplierId, Regime.Rigi, o.Date);

            sb.Append(o.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
              .Append(CsvEscape(supplier?.LegalName ?? "")).Append(',')
              .Append(CsvEscape(supplier?.Cuit.Formatted ?? "")).Append(',')
              .Append(o.Type).Append(',')
              .Append(o.Amount.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
              .Append(o.Currency).Append(',')
              .Append(converted.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
              .Append(rateUsed?.ToString("0.####", CultureInfo.InvariantCulture) ?? "1").Append(',')
              .Append(localSj ? "Si" : "No").Append(',')
              .Append(localRigi ? "Si" : "No").Append(',')
              .AppendLine(CsvEscape(o.Description));
        }

        // UTF-8 BOM so Excel opens Spanish accents cleanly.
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return (bytes, "text/csv; charset=utf-8", $"ordenes-{Slug(project.Name)}-{start:yyyyMMdd}-{end:yyyyMMdd}.csv");
    }

    private static string CsvEscape(string value) =>
        value.Contains(',') || value.Contains('"') || value.Contains('\n')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;

    private static string Slug(string value) =>
        new string(value.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');

    internal static async Task<MiningProject> ProjectAsync(IAppDbContext db, Guid projectId, Guid miningCompanyId, CancellationToken ct) =>
        await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId && p.MiningCompanyId == miningCompanyId, ct)
            ?? throw new NotFoundException("Proyecto inexistente.");
}
