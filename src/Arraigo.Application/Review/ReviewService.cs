using System.Text.Json;

using Arraigo.Application.Notifications;
using Arraigo.Application.Suppliers;
using Arraigo.Domain;
using Arraigo.Domain.Documents;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Review;

public sealed class ReviewService(
    IAppDbContext db,
    SupplierAssessmentService assessment,
    NotificationService notifications,
    ValidationOptions options,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<DocumentSummaryWithSupplierDto>> QueueAsync(CancellationToken ct) =>
        await db.Documents.AsNoTracking()
            .Where(d => d.Status == DocumentStatus.NeedsReview)
            .OrderBy(d => d.UploadedAt)
            .Join(db.Suppliers, d => d.SupplierId, s => s.Id, (d, s) => new DocumentSummaryWithSupplierDto(
                d.Id, d.SupplierId, s.LegalName, d.Type, d.OriginalFileName, d.UploadedAt, d.ExtractionConfidence, d.ProcessingError))
            .ToListAsync(ct);

    /// <summary>Admin corrects the extracted fields and approves (or rejects) the document. Audited.</summary>
    public async Task<DocumentDetailDto> ReviewAsync(Guid documentId, ReviewRequest request, Guid reviewerId, CancellationToken ct)
    {
        var doc = await db.Documents.FirstOrDefaultAsync(d => d.Id == documentId, ct)
            ?? throw new NotFoundException("Documento inexistente.");
        var before = doc.ExtractedJson;
        var now = clock.GetUtcNow();

        if (!request.Approve)
        {
            doc.Reject(reviewerId, now, string.IsNullOrWhiteSpace(request.RejectReason) ? "Rechazado en revisión." : request.RejectReason);
            db.AuditLog.Add(new AuditEntry(reviewerId, "documento.rechazar", nameof(Document), doc.Id, before, request.RejectReason, now));
        }
        else
        {
            DocumentData data;
            try
            {
                data = DocumentData.Parse(doc.Type, request.ExtractedJson);
            }
            catch (JsonException)
            {
                throw new InputException("Los datos corregidos no tienen el formato del tipo de documento.");
            }

            doc.Correct(data, reviewerId, now, options);
            db.AuditLog.Add(new AuditEntry(reviewerId, "documento.corregir", nameof(Document), doc.Id, before, doc.ExtractedJson, now));
        }

        await db.SaveChangesAsync(ct);
        await assessment.AssessAsync(doc.SupplierId, ct);

        var name = await db.Suppliers.Where(s => s.Id == doc.SupplierId).Select(s => s.LegalName).FirstAsync(ct);
        if (doc.Status == DocumentStatus.Rejected)
        {
            await notifications.NotifyDocumentStatusAsync(doc, name, ct);
        }

        return doc.ToDetail(name);
    }

    public async Task<IReadOnlyList<EvaluationDto>> ReassessAsync(Guid supplierId, Guid userId, CancellationToken ct)
    {
        var evaluations = await assessment.AssessAsync(supplierId, ct);
        db.AuditLog.Add(new AuditEntry(userId, "proveedor.reevaluar", nameof(Supplier), supplierId, null,
            string.Join(", ", evaluations.Select(e => $"{e.Regime}={e.IsLocal}")), clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
        return [.. evaluations.Select(e => e.ToDto())];
    }
}

public sealed record DocumentSummaryWithSupplierDto(Guid Id, Guid SupplierId, string SupplierName, DocumentType Type,
    string OriginalFileName, DateTimeOffset UploadedAt, double? ExtractionConfidence, string? ProcessingError)
{
    public string TypeName => DocumentNames.Of(Type);
}
