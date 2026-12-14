using Arraigo.Domain.Common;

namespace Arraigo.Domain.Documents;

public sealed class Document
{
    private Document() { }

    public Document(Guid supplierId, DocumentType type, string storageKey, string originalFileName, string contentType,
        long sizeBytes, string sha256, DateTimeOffset uploadedAt)
    {
        Id = Guid.NewGuid();
        SupplierId = supplierId;
        Type = type;
        StorageKey = storageKey;
        OriginalFileName = originalFileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Sha256 = sha256;
        UploadedAt = uploadedAt;
        Status = DocumentStatus.Pending;
    }

    public Guid Id { get; private set; }
    public Guid SupplierId { get; private set; }
    public DocumentType Type { get; private set; }
    public string StorageKey { get; private set; } = "";
    public string OriginalFileName { get; private set; } = "";
    public string ContentType { get; private set; } = "";
    public long SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = "";
    public DateTimeOffset UploadedAt { get; private set; }
    public DocumentStatus Status { get; private set; }

    /// <summary>Typed extraction serialized as JSON (see <see cref="DocumentData"/>).</summary>
    public string? ExtractedJson { get; private set; }

    public Dictionary<string, double> FieldConfidence { get; private set; } = [];

    /// <summary>Minimum confidence across critical fields (0–1).</summary>
    public double? ExtractionConfidence { get; private set; }

    public DateOnly? ExpiresOn { get; private set; }
    public List<ValidationFinding> Findings { get; private set; } = [];
    public int ExtractionAttempts { get; private set; }
    public string? ProcessingError { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public Guid? ReviewedBy { get; private set; }

    public bool HasData => ExtractedJson is not null;

    public DocumentData? GetData() => ExtractedJson is null ? null : DocumentData.Parse(Type, ExtractedJson);

    public void StartProcessing()
    {
        if (Status is not (DocumentStatus.Pending or DocumentStatus.NeedsReview or DocumentStatus.Processing))
        {
            throw new DomainException($"No se puede procesar un documento en estado {Status}.");
        }

        Status = DocumentStatus.Processing;
        ExtractionAttempts++;
    }

    public void SetExtraction(DocumentData data, IReadOnlyDictionary<string, double> confidence, ValidationOptions options)
    {
        if (DocumentData.ClrTypeFor(Type) != data.GetType())
        {
            throw new DomainException("Los datos extraídos no corresponden al tipo de documento.");
        }

        ExtractedJson = data.ToJson();
        FieldConfidence = new(confidence);
        ExtractionConfidence = data.CriticalFields
            .Select(f => confidence.TryGetValue(f, out var c) ? c : 1.0)
            .DefaultIfEmpty(1.0)
            .Min();
        ExpiresOn = data.ExpiresOn(options);
        ProcessingError = null;
        Status = DocumentStatus.Extracted;
    }

    public void MarkNeedsReview(string reason)
    {
        ProcessingError = reason;
        Status = DocumentStatus.NeedsReview;
    }

    /// <summary>Applies the findings of a validation run and derives the resulting status.</summary>
    public void ApplyValidation(IEnumerable<ValidationFinding> findings)
    {
        Findings = [.. findings.Where(f => f.DocumentIds.Contains(Id))];

        if (Status is DocumentStatus.Rejected || !HasData)
        {
            return;
        }

        var lowConfidence = Findings.Any(f => f.Code == FindingCodes.LowConfidence) && ReviewedAt is null;
        Status = lowConfidence ? DocumentStatus.NeedsReview
            : Findings.Any(f => f.Severity == Severity.Error) ? DocumentStatus.Observed
            : DocumentStatus.Validated;
    }

    /// <summary>Manual correction by an admin: corrected data is trusted (confidence 1).</summary>
    public void Correct(DocumentData data, Guid reviewerId, DateTimeOffset at, ValidationOptions options)
    {
        SetExtraction(data, data.CriticalFields.ToDictionary(f => f, _ => 1.0), options);
        ReviewedAt = at;
        ReviewedBy = reviewerId;
    }

    public void Reject(Guid reviewerId, DateTimeOffset at, string reason)
    {
        Status = DocumentStatus.Rejected;
        ProcessingError = reason;
        ReviewedAt = at;
        ReviewedBy = reviewerId;
    }
}
