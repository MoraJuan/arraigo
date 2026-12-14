using Arraigo.Domain.Documents;

namespace Arraigo.Domain.Locality;

/// <summary>
/// Everything the regime rules look at, derived from trusted documents only.
/// Property names are referenced from the JSON rule files: rename with care.
/// </summary>
public sealed record LocalityFacts
{
    public bool ReprominRegistered { get; init; }
    public bool HasOperationalSiteInSanJuan { get; init; }
    public bool PaysIibbInSanJuan { get; init; }
    public decimal ResidentEmployeesPct { get; init; }
    public decimal LocalCapitalPct { get; init; }
    public decimal NationalCapitalPct { get; init; }
    public bool DomiciledInArgentina { get; init; }
    public int TotalEmployees { get; init; }
    public int ResidentEmployees { get; init; }
    public string? OperationalDepartment { get; init; }
    public SupplierCategory? Category { get; init; }

    /// <summary>Documents the facts were derived from (for traceability).</summary>
    public IReadOnlyList<Guid> DocumentIds { get; init; } = [];
}

/// <summary>A document with its parsed data, as stored.</summary>
public sealed record StoredDocument(Guid Id, DocumentType Type, DocumentStatus Status, DateTimeOffset UploadedAt,
    DocumentData Data, DateOnly? ExpiresOn, IReadOnlyList<ValidationFinding> Findings);

public static class LocalityFactsBuilder
{
    /// <summary>
    /// A document is trusted when it was validated (or observed only with warnings), is not expired
    /// and has no error finding on it. Only trusted documents become facts.
    /// </summary>
    public static bool IsTrusted(StoredDocument doc, DateOnly referenceDate) =>
        doc.Status is DocumentStatus.Validated or DocumentStatus.Observed
        && !(doc.ExpiresOn is { } expires && expires < referenceDate)
        && !doc.Findings.Any(f => f.Severity == Severity.Error);

    public static LocalityFacts Build(Supplier supplier, IReadOnlyList<StoredDocument> documents,
        ReprominStatus repromin, DateOnly referenceDate)
    {
        var current = documents
            .Where(d => IsTrusted(d, referenceDate))
            .GroupBy(d => d.Type)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.UploadedAt).First());

        T? Data<T>(DocumentType type) where T : DocumentData =>
            current.TryGetValue(type, out var d) ? d.Data as T : null;

        var arca = Data<ArcaCertificateData>(DocumentType.ArcaCertificate);
        var iibb = Data<IibbCertificateData>(DocumentType.IibbCertificate);
        var license = Data<SiteLicenseData>(DocumentType.SiteLicense);
        var payroll = Data<PayrollDeclarationData>(DocumentType.PayrollDeclaration);
        var snapshot = payroll is null ? null : PayrollSnapshot.From(supplier.Id, payroll, DateTimeOffset.MinValue);

        return new LocalityFacts
        {
            ReprominRegistered = repromin == ReprominStatus.Registered,
            HasOperationalSiteInSanJuan = license is { SiteType: not (null or SiteType.None) }
                                          && Common.Provinces.IsSanJuan(license.Province),
            PaysIibbInSanJuan = iibb?.PaysInSanJuan ?? false,
            ResidentEmployeesPct = snapshot?.ResidentPct ?? 0m,
            TotalEmployees = snapshot?.TotalEmployees ?? 0,
            ResidentEmployees = snapshot?.ResidentsInSanJuan ?? 0,
            DomiciledInArgentina = Common.Provinces.IsArgentine(arca?.FiscalProvince),
            LocalCapitalPct = supplier.LocalCapitalPct,
            NationalCapitalPct = supplier.NationalCapitalPct,
            OperationalDepartment = license?.Department ?? supplier.OperationalAddress?.Department,
            Category = supplier.Category,
            DocumentIds = [.. current.Values.Select(d => d.Id)],
        };
    }
}
