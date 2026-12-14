using Arraigo.Application.Notifications;
using Arraigo.Application.Rules;
using Arraigo.Domain;
using Arraigo.Domain.Documents;
using Arraigo.Domain.Locality;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Arraigo.Application.Suppliers;

/// <summary>
/// Re-runs the coherence checks over a supplier's current documents, refreshes the payroll snapshot,
/// and appends a new locality evaluation for each regime.
/// </summary>
public sealed class SupplierAssessmentService(
    IAppDbContext db,
    IRuleEvaluator rules,
    IRepromin repromin,
    NotificationService notifications,
    ValidationOptions options,
    TimeProvider clock,
    ILogger<SupplierAssessmentService> logger)
{
    public async Task<IReadOnlyList<LocalityEvaluation>> AssessAsync(Guid supplierId, CancellationToken ct, DateOnly? referenceDate = null)
    {
        var supplier = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == supplierId, ct)
            ?? throw new NotFoundException("Proveedor inexistente.");
        var today = referenceDate ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        var documents = await db.Documents.Where(d => d.SupplierId == supplierId).ToListAsync(ct);
        var current = CurrentDocuments(documents);

        var findings = DocumentValidator.Validate(supplier.Cuit,
            [.. current.Select(d => new DocumentInput(d.Id, d.Type, d.GetData()!, d.FieldConfidence))], today, options);
        foreach (var doc in documents.Where(d => d.HasData))
        {
            doc.ApplyValidation(current.Contains(doc) ? findings : []);
        }

        await RefreshPayrollAsync(supplier, current, ct);
        supplier.SetReprominStatus(await repromin.GetStatusAsync(supplier.Cuit.Value, ct));

        var facts = LocalityFactsBuilder.Build(supplier, [.. documents.Where(d => d.HasData).Select(d => d.ToStored())],
            supplier.ReprominStatus, today);

        var evaluations = new List<LocalityEvaluation>();
        foreach (var regime in Enum.GetValues<Regime>())
        {
            evaluations.Add(await EvaluateAsync(supplier, facts, regime, today, ct));
        }

        db.Evaluations.AddRange(evaluations);
        await db.SaveChangesAsync(ct);

        foreach (var doc in current.Where(d => d.Status is DocumentStatus.Observed or DocumentStatus.NeedsReview))
        {
            await notifications.NotifyDocumentStatusAsync(doc, supplier.LegalName, ct);
        }

        logger.LogInformation("Proveedor {SupplierId} evaluado: {Results}", supplierId,
            string.Join(", ", evaluations.Select(e => $"{e.Regime}={e.IsLocal}")));
        return evaluations;
    }

    /// <summary>Evaluates already-built facts (used by the seed to create historical evaluations).</summary>
    public async Task<LocalityEvaluation> EvaluateAsync(Supplier supplier, LocalityFacts facts, Regime regime, DateOnly referenceDate,
        CancellationToken ct)
    {
        var result = await rules.EvaluateAsync(regime, facts, referenceDate, ct);
        var attributes = new Dictionary<string, string>();
        if (facts.OperationalDepartment is { } dept)
        {
            attributes["departamentoOperativo"] = dept;
        }

        if (facts.Category is { } category)
        {
            attributes["categoria"] = category.ToString();
        }

        attributes["empleados"] = facts.TotalEmployees.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return new LocalityEvaluation(supplier.Id, regime, result.RuleSet.Version, clock.GetUtcNow(), referenceDate,
            result.Outcomes, facts.DocumentIds, attributes);
    }

    /// <summary>The newest non-rejected document of each type with extracted data.</summary>
    public static List<Document> CurrentDocuments(IEnumerable<Document> documents) =>
        [.. documents
            .Where(d => d.HasData && d.Status != DocumentStatus.Rejected)
            .GroupBy(d => d.Type)
            .Select(g => g.OrderByDescending(d => d.UploadedAt).First())];

    private async Task RefreshPayrollAsync(Supplier supplier, List<Document> current, CancellationToken ct)
    {
        if (current.FirstOrDefault(d => d.Type == DocumentType.PayrollDeclaration)?.GetData() is not PayrollDeclarationData payroll
            || payroll.Period is null)
        {
            return;
        }

        var existing = await db.PayrollSnapshots.FirstOrDefaultAsync(p => p.SupplierId == supplier.Id && p.Period == payroll.Period, ct);
        if (existing is not null)
        {
            db.PayrollSnapshots.Remove(existing);
        }

        db.PayrollSnapshots.Add(PayrollSnapshot.From(supplier.Id, payroll, clock.GetUtcNow()));
    }
}
