using Arraigo.Domain;
using Arraigo.Domain.Documents;

namespace Arraigo.Application;

public sealed record AddressDto(string Province, string Department, string Locality);

public sealed record SupplierProfileDto(
    Guid Id,
    string LegalName,
    string Cuit,
    AddressDto? FiscalAddress,
    AddressDto? OperationalAddress,
    SiteType OperationalSiteType,
    IibbJurisdiction? IibbJurisdiction,
    SupplierCategory? Category,
    decimal LocalCapitalPct,
    decimal NationalCapitalPct,
    ReprominStatus ReprominStatus);

public sealed record UpdateSupplierProfileRequest(
    string LegalName,
    AddressDto? FiscalAddress,
    AddressDto? OperationalAddress,
    SiteType OperationalSiteType,
    IibbJurisdiction? IibbJurisdiction,
    SupplierCategory? Category,
    decimal LocalCapitalPct,
    decimal NationalCapitalPct);

public sealed record DocumentSummaryDto(
    Guid Id,
    DocumentType Type,
    string TypeName,
    string OriginalFileName,
    DocumentStatus Status,
    DateTimeOffset UploadedAt,
    DateOnly? ExpiresOn,
    double? ExtractionConfidence,
    int ErrorCount,
    int WarningCount);

public sealed record ExtractedFieldDto(string Name, string? Value, double? Confidence, bool Critical);

public sealed record DocumentDetailDto(
    Guid Id,
    Guid SupplierId,
    string SupplierName,
    DocumentType Type,
    string TypeName,
    string OriginalFileName,
    string ContentType,
    DocumentStatus Status,
    DateTimeOffset UploadedAt,
    DateOnly? ExpiresOn,
    double? ExtractionConfidence,
    string? ProcessingError,
    IReadOnlyList<ExtractedFieldDto> Fields,
    string? ExtractedJson,
    IReadOnlyList<ValidationFinding> Findings);

public sealed record EvaluationDto(
    Guid Id,
    Regime Regime,
    string RegimeName,
    string RulesVersion,
    DateTimeOffset EvaluatedAt,
    DateOnly ReferenceDate,
    bool IsLocal,
    string Summary,
    IReadOnlyList<RuleOutcome> Outcomes,
    IReadOnlyDictionary<string, string> Attributes);

public sealed record SupplierListItemDto(
    Guid Id,
    string LegalName,
    string Cuit,
    SupplierCategory? Category,
    string? OperationalDepartment,
    string? OperationalProvince,
    bool? IsLocalSanJuan,
    bool? IsLocalRigi,
    int ErrorCount,
    int WarningCount,
    DateOnly? NextExpiry);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public sealed record SupplierDetailDto(
    SupplierProfileDto Profile,
    IReadOnlyList<DocumentSummaryDto> Documents,
    IReadOnlyList<ValidationFinding> Findings,
    PayrollSnapshotDto? LatestPayroll,
    IReadOnlyList<EvaluationDto> Evaluations);

public sealed record PayrollSnapshotDto(string Period, int TotalEmployees, int ResidentsInSanJuan, decimal ResidentPct,
    IReadOnlyDictionary<string, int> EmployeesByDepartment);

public sealed record ProjectDto(Guid Id, string Name, string Department, bool RigiAdhered);

public sealed record PurchaseOrderDto(Guid Id, Guid SupplierId, string SupplierName, DateOnly Date, decimal Amount,
    string Currency, OrderType Type, string Description);

public sealed record ImportResultDto(int Imported, IReadOnlyList<string> Errors);

public sealed record ExpiryAlertDto(Guid DocumentId, Guid SupplierId, string SupplierName, DocumentType Type, string TypeName,
    DateOnly ExpiresOn, int DaysLeft, bool Expired);

public sealed record RuleSetSummaryDto(Regime Regime, string Version, DateOnly ValidFrom, DateOnly? ValidTo, string Source,
    string? Notes, int RuleCount);

public sealed record ReviewRequest(string ExtractedJson, bool Approve, string? RejectReason);
