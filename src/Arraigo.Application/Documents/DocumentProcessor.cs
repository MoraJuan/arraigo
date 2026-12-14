using System.Text.Json;

using Arraigo.Application.Notifications;
using Arraigo.Application.Suppliers;
using Arraigo.Domain;
using Arraigo.Domain.Documents;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Arraigo.Application.Documents;

/// <summary>
/// Background step: reads the file with the extractor, checks the JSON against the type's schema
/// (one retry, then manual review) and re-assesses the supplier.
/// Never logs document content or extracted values, only ids and states.
/// </summary>
public sealed class DocumentProcessor(
    IAppDbContext db,
    IFileStorage storage,
    IDocumentExtractor extractor,
    SupplierAssessmentService assessment,
    NotificationService notifications,
    ValidationOptions options,
    ILogger<DocumentProcessor> logger)
{
    public const int MaxAttempts = 2;

    public async Task ProcessAsync(Guid documentId, CancellationToken ct, bool assess = true)
    {
        var doc = await db.Documents.FirstOrDefaultAsync(d => d.Id == documentId, ct);
        if (doc is null || doc.Status is not (DocumentStatus.Pending or DocumentStatus.Processing))
        {
            return;
        }

        string? lastError = null;
        while (doc.ExtractionAttempts < MaxAttempts)
        {
            doc.StartProcessing();
            await db.SaveChangesAsync(ct);

            await using var file = await storage.OpenReadAsync(doc.StorageKey, ct);
            var result = await extractor.ExtractAsync(doc.Type, file, doc.ContentType, ct);

            if (TryParse(doc.Type, result, out var data, out lastError))
            {
                doc.SetExtraction(data, result.FieldConfidence, options);
                await db.SaveChangesAsync(ct);
                logger.LogInformation("Documento {DocumentId} extraído (intento {Attempt})", doc.Id, doc.ExtractionAttempts);
                if (assess)
                {
                    await assessment.AssessAsync(doc.SupplierId, ct);
                }

                return;
            }

            logger.LogWarning("Extracción inválida del documento {DocumentId} (intento {Attempt})", doc.Id, doc.ExtractionAttempts);
        }

        doc.MarkNeedsReview($"La IA no pudo leer el documento: {lastError}");
        await db.SaveChangesAsync(ct);

        var supplierName = await db.Suppliers.AsNoTracking()
            .Where(s => s.Id == doc.SupplierId).Select(s => s.LegalName).FirstOrDefaultAsync(ct) ?? "";
        await notifications.NotifyDocumentStatusAsync(doc, supplierName, ct);
    }

    /// <summary>Schema check: the JSON must deserialize into the type's record and carry at least one critical field.</summary>
    public static bool TryParse(DocumentType type, ExtractionResult result, out DocumentData data, out string? error)
    {
        data = null!;
        if (result.Json is null)
        {
            error = result.Error ?? "sin respuesta del extractor";
            return false;
        }

        try
        {
            data = DocumentData.Parse(type, result.Json);
        }
        catch (JsonException)
        {
            error = "la respuesta no cumple el esquema del tipo de documento";
            return false;
        }

        using var json = JsonDocument.Parse(result.Json);
        var hasCritical = data.CriticalFields.Any(f =>
            json.RootElement.TryGetProperty(f, out var v) && v.ValueKind != JsonValueKind.Null);
        error = hasCritical ? null : "no se encontró ningún campo obligatorio";
        return hasCritical;
    }
}
