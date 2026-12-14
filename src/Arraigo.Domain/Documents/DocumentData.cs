using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Arraigo.Domain.Documents;

/// <summary>
/// Typed data extracted from a document. One subtype per <see cref="DocumentType"/>.
/// Every field is nullable because extraction can miss it.
/// </summary>
public abstract record DocumentData
{
    /// <summary>The CUIT the document is about (employer, insured, holder...).</summary>
    [JsonIgnore]
    public abstract string? SubjectCuit { get; }

    /// <summary>Fields whose low confidence sends the document to manual review.</summary>
    [JsonIgnore]
    public abstract IReadOnlyList<string> CriticalFields { get; }

    /// <summary>Last day the document is valid, or null when it cannot be determined.</summary>
    public abstract DateOnly? ExpiresOn(ValidationOptions options);

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static Type ClrTypeFor(DocumentType type) => type switch
    {
        DocumentType.ArcaCertificate => typeof(ArcaCertificateData),
        DocumentType.F931 => typeof(F931Data),
        DocumentType.PayrollDeclaration => typeof(PayrollDeclarationData),
        DocumentType.ArtCertificate => typeof(ArtCertificateData),
        DocumentType.IibbCertificate => typeof(IibbCertificateData),
        DocumentType.SiteLicense => typeof(SiteLicenseData),
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    public static DocumentData Parse(DocumentType type, string json) =>
        (DocumentData)(JsonSerializer.Deserialize(json, ClrTypeFor(type), Json)
            ?? throw new JsonException("Documento vacío."));

    public string ToJson() => JsonSerializer.Serialize(this, GetType(), Json);

    /// <summary>Parses "YYYY-MM" into the first day of that month.</summary>
    public static DateOnly? ParsePeriod(string? period) =>
        DateOnly.TryParseExact(period + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : null;

    /// <summary>Monthly documents stay valid through the end of the second month after the period.</summary>
    protected static DateOnly? MonthlyExpiry(string? period) =>
        ParsePeriod(period) is { } start ? start.AddMonths(3).AddDays(-1) : null;
}

public sealed record ArcaCertificateData(
    string? Cuit,
    string? LegalName,
    string? FiscalProvince,
    string? FiscalDepartment,
    string? FiscalLocality,
    IReadOnlyList<string>? Activities,
    DateOnly? IssuedOn) : DocumentData
{
    [JsonIgnore]
    public override string? SubjectCuit => Cuit;
    [JsonIgnore]
    public override IReadOnlyList<string> CriticalFields => ["cuit", "fiscalProvince", "issuedOn"];
    public override DateOnly? ExpiresOn(ValidationOptions options) => IssuedOn?.AddDays(options.ArcaValidityDays);
}

public sealed record F931Data(string? EmployerCuit, string? Period, int? Employees) : DocumentData
{
    [JsonIgnore]
    public override string? SubjectCuit => EmployerCuit;
    [JsonIgnore]
    public override IReadOnlyList<string> CriticalFields => ["employerCuit", "period", "employees"];
    public override DateOnly? ExpiresOn(ValidationOptions options) => MonthlyExpiry(Period);
}

public sealed record PayrollEmployee(string Cuil, string? Department, string? Province);

public sealed record PayrollDeclarationData(string? Cuit, string? Period, IReadOnlyList<PayrollEmployee>? Employees)
    : DocumentData
{
    [JsonIgnore]
    public override string? SubjectCuit => Cuit;
    [JsonIgnore]
    public override IReadOnlyList<string> CriticalFields => ["cuit", "period", "employees"];
    public override DateOnly? ExpiresOn(ValidationOptions options) => MonthlyExpiry(Period);
}

public sealed record ArtCertificateData(
    string? InsuredCuit,
    string? Insurer,
    DateOnly? ValidFrom,
    DateOnly? ValidTo,
    int? CoveredWorkers) : DocumentData
{
    [JsonIgnore]
    public override string? SubjectCuit => InsuredCuit;
    [JsonIgnore]
    public override IReadOnlyList<string> CriticalFields => ["insuredCuit", "validTo", "coveredWorkers"];
    public override DateOnly? ExpiresOn(ValidationOptions options) => ValidTo;
}

public sealed record IibbCertificateData(
    string? Cuit,
    IibbJurisdiction? Regime,
    string? SeatJurisdiction,
    DateOnly? IssuedOn) : DocumentData
{
    [JsonIgnore]
    public override string? SubjectCuit => Cuit;
    [JsonIgnore]
    public override IReadOnlyList<string> CriticalFields => ["cuit", "regime", "seatJurisdiction"];
    public override DateOnly? ExpiresOn(ValidationOptions options) => IssuedOn?.AddDays(options.IibbValidityDays);

    /// <summary>Pays IIBB in San Juan: local regime, or Convenio Multilateral with San Juan as seat.</summary>
    [JsonIgnore]
    public bool PaysInSanJuan =>
        Regime == IibbJurisdiction.SanJuanLocal
        || (Regime == IibbJurisdiction.MultilateralAgreement && Common.Provinces.IsSanJuan(SeatJurisdiction));
}

public sealed record SiteLicenseData(
    string? Cuit,
    string? Address,
    string? Locality,
    string? Department,
    string? Province,
    SiteType? SiteType,
    string? Municipality,
    DateOnly? ExpiresOnDate) : DocumentData
{
    [JsonIgnore]
    public override string? SubjectCuit => Cuit;
    [JsonIgnore]
    public override IReadOnlyList<string> CriticalFields => ["cuit", "province", "siteType", "expiresOnDate"];
    public override DateOnly? ExpiresOn(ValidationOptions options) => ExpiresOnDate;
}
