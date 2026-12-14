using Arraigo.Domain;
using Arraigo.Domain.Documents;
using Arraigo.Domain.Locality;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Insights;

/// <summary>A supplier, every document it uploaded, and the facts the rules see on <see cref="ReferenceDate"/>.</summary>
public sealed record SupplierFacts(Supplier Supplier, IReadOnlyList<Document> Documents, LocalityFacts Facts, DateOnly ReferenceDate);

/// <summary>
/// Rebuilds locality facts from stored documents the same way <see cref="Suppliers.SupplierAssessmentService"/> does,
/// without writing anything. The RE.PRO.MIN. status is the one stored on the last assessment.
/// </summary>
public sealed class SupplierFactsLoader(IAppDbContext db, TimeProvider clock)
{
    public DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public async Task<IReadOnlyList<SupplierFacts>> LoadAsync(IReadOnlyCollection<Guid>? supplierIds, CancellationToken ct)
    {
        var suppliers = db.Suppliers.AsNoTracking();
        var documents = db.Documents.AsNoTracking();
        if (supplierIds is not null)
        {
            suppliers = suppliers.Where(s => supplierIds.Contains(s.Id));
            documents = documents.Where(d => supplierIds.Contains(d.SupplierId));
        }

        var bySupplier = (await documents.ToListAsync(ct)).ToLookup(d => d.SupplierId);
        var today = Today;

        return [.. (await suppliers.OrderBy(s => s.LegalName).ToListAsync(ct)).Select(s =>
        {
            var docs = bySupplier[s.Id].ToList();
            var facts = LocalityFactsBuilder.Build(s, [.. docs.Where(d => d.HasData).Select(d => d.ToStored())], s.ReprominStatus, today);
            return new SupplierFacts(s, docs, facts, today);
        })];
    }

    public async Task<SupplierFacts> LoadOneAsync(Guid supplierId, CancellationToken ct) =>
        (await LoadAsync([supplierId], ct)).SingleOrDefault() ?? throw new NotFoundException("Proveedor inexistente.");
}

/// <summary>State of the evidence a rule depends on.</summary>
public enum EvidenceState
{
    /// <summary>A current, unexpired document without validation errors.</summary>
    Valid,
    Missing,
    Expired,
    /// <summary>Being read, or waiting for manual review.</summary>
    InProcess,
    /// <summary>Read, but with validation errors (CUIT mismatch, payroll mismatch...).</summary>
    Invalid,
    /// <summary>Self-declared by the supplier in its company profile.</summary>
    Declared,
    /// <summary>Checked against an external registry (RE.PRO.MIN.).</summary>
    Registry,
}

public sealed record Evidence(EvidenceState State, DocumentType? Document, DateOnly? ExpiredOn = null);

public static class EvidenceResolver
{
    public const string Profile = "Profile";
    public const string Repromin = "Repromin";

    /// <summary>Resolves the evidence named in a rule's <c>evidence</c> field against the supplier's documents.</summary>
    public static Evidence Resolve(string? evidence, IReadOnlyList<Document> documents, DateOnly today)
    {
        if (evidence == Profile)
        {
            return new Evidence(EvidenceState.Declared, null);
        }

        if (evidence == Repromin || evidence is null || !Enum.TryParse<DocumentType>(evidence, out var type))
        {
            return new Evidence(EvidenceState.Registry, null);
        }

        var current = documents.Where(d => d.Type == type && d.Status != DocumentStatus.Rejected)
            .MaxBy(d => d.UploadedAt);
        if (current is null)
        {
            return new Evidence(EvidenceState.Missing, type);
        }

        if (current.Status is DocumentStatus.Pending or DocumentStatus.Processing or DocumentStatus.Extracted or DocumentStatus.NeedsReview
            || !current.HasData)
        {
            return new Evidence(EvidenceState.InProcess, type);
        }

        if (current.ExpiresOn is { } expires && expires < today)
        {
            return new Evidence(EvidenceState.Expired, type, expires);
        }

        return current.Findings.Any(f => f.Severity == Severity.Error)
            ? new Evidence(EvidenceState.Invalid, type)
            : new Evidence(EvidenceState.Valid, type);
    }
}
