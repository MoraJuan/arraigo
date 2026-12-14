using System.Security.Cryptography;

using Arraigo.Domain;
using Arraigo.Domain.Documents;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Arraigo.Application.Documents;

public sealed class DocumentService(
    IAppDbContext db,
    IFileStorage storage,
    IBackgroundJobs jobs,
    TimeProvider clock,
    ILogger<DocumentService> logger)
{
    public async Task<DocumentSummaryDto> UploadAsync(Guid supplierId, DocumentType type, Stream content, string? fileName,
        long length, CancellationToken ct)
    {
        if (length <= 0)
        {
            throw new InputException("El archivo está vacío.");
        }

        if (length > FileInspector.MaxBytes)
        {
            throw new InputException("El archivo supera el máximo de 10 MB.");
        }

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();

        var mime = FileInspector.DetectMime(bytes.AsSpan(0, Math.Min(bytes.Length, 16)))
            ?? throw new InputException("Formato no admitido. Subí un PDF, JPG o PNG.");

        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        if (await db.Documents.AnyAsync(d => d.SupplierId == supplierId && d.Sha256 == hash && d.Status != DocumentStatus.Rejected, ct))
        {
            throw new ConflictException("Ese archivo ya fue cargado.");
        }

        var extension = mime switch { "application/pdf" => ".pdf", "image/png" => ".png", _ => ".jpg" };
        var key = $"{supplierId:N}/{Guid.NewGuid():N}{extension}";
        await storage.SaveAsync(key, new MemoryStream(bytes), ct);

        var document = new Document(supplierId, type, key, FileInspector.SanitizeFileName(fileName), mime, bytes.Length, hash,
            clock.GetUtcNow());
        db.Documents.Add(document);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Documento {DocumentId} ({Type}) cargado por proveedor {SupplierId}", document.Id, type, supplierId);
        await jobs.EnqueueDocumentProcessingAsync(document.Id);
        return document.ToSummary();
    }

    public async Task<IReadOnlyList<DocumentSummaryDto>> ListAsync(Guid supplierId, CancellationToken ct) =>
        [.. (await db.Documents.AsNoTracking().Where(d => d.SupplierId == supplierId)
            .OrderByDescending(d => d.UploadedAt).ToListAsync(ct)).Select(d => d.ToSummary())];

    public async Task<DocumentDetailDto> GetAsync(Guid documentId, Guid? ownerSupplierId, CancellationToken ct)
    {
        var doc = await db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == documentId, ct)
            ?? throw new NotFoundException("Documento inexistente.");

        if (ownerSupplierId is { } owner && doc.SupplierId != owner)
        {
            throw new NotFoundException("Documento inexistente."); // do not reveal other suppliers' documents
        }

        var name = await db.Suppliers.Where(s => s.Id == doc.SupplierId).Select(s => s.LegalName).FirstAsync(ct);
        return doc.ToDetail(name);
    }

    public async Task<(Stream Content, string ContentType, string FileName)> OpenFileAsync(Guid documentId, Guid? ownerSupplierId,
        CancellationToken ct)
    {
        var doc = await db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == documentId, ct)
            ?? throw new NotFoundException("Documento inexistente.");
        if (ownerSupplierId is { } owner && doc.SupplierId != owner)
        {
            throw new NotFoundException("Documento inexistente.");
        }

        return (await storage.OpenReadAsync(doc.StorageKey, ct), doc.ContentType, doc.OriginalFileName);
    }
}
