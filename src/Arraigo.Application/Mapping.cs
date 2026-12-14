using System.Text.Json;

using Arraigo.Domain;
using Arraigo.Domain.Common;
using Arraigo.Domain.Documents;
using Arraigo.Domain.Locality;

namespace Arraigo.Application;

internal static class Mapping
{
    public static AddressDto? ToDto(this Address? a) => a is null ? null : new(a.Province, a.Department, a.Locality);

    public static Address? ToDomain(this AddressDto? a) =>
        a is null || string.IsNullOrWhiteSpace(a.Province) ? null : new(a.Province.Trim(), a.Department.Trim(), a.Locality.Trim());

    public static SupplierProfileDto ToDto(this Supplier s) => new(s.Id, s.LegalName, s.Cuit.Formatted, s.FiscalAddress.ToDto(),
        s.OperationalAddress.ToDto(), s.OperationalSiteType, s.IibbJurisdiction, s.Category, s.LocalCapitalPct,
        s.NationalCapitalPct, s.ReprominStatus);

    public static DocumentSummaryDto ToSummary(this Document d) => new(d.Id, d.Type, DocumentNames.Of(d.Type),
        d.OriginalFileName, d.Status, d.UploadedAt, d.ExpiresOn, d.ExtractionConfidence,
        d.Findings.Count(f => f.Severity == Severity.Error), d.Findings.Count(f => f.Severity == Severity.Warning));

    public static DocumentDetailDto ToDetail(this Document d, string supplierName) => new(d.Id, d.SupplierId, supplierName, d.Type,
        DocumentNames.Of(d.Type), d.OriginalFileName, d.ContentType, d.Status, d.UploadedAt, d.ExpiresOn, d.ExtractionConfidence,
        d.ProcessingError, Fields(d), d.ExtractedJson, d.Findings);

    public static string RegimeLabel(Regime regime) => RegimeNames.Of(regime) switch
    {
        "el RIGI" => "RIGI",
        var other => other,
    };

    public static EvaluationDto ToDto(this LocalityEvaluation e) => new(e.Id, e.Regime, RegimeLabel(e.Regime), e.RulesVersion, e.EvaluatedAt, e.ReferenceDate, e.IsLocal, e.Summary, e.Outcomes, e.Attributes);

    public static PayrollSnapshotDto ToDto(this PayrollSnapshot p) =>
        new(p.Period, p.TotalEmployees, p.ResidentsInSanJuan, p.ResidentPct, p.EmployeesByDepartment);

    public static StoredDocument ToStored(this Document d) =>
        new(d.Id, d.Type, d.Status, d.UploadedAt, d.GetData()!, d.ExpiresOn, d.Findings);

    private static List<ExtractedFieldDto> Fields(Document d)
    {
        if (d.ExtractedJson is null)
        {
            return [];
        }

        var critical = d.GetData()?.CriticalFields ?? [];
        using var json = JsonDocument.Parse(d.ExtractedJson);
        return [.. json.RootElement.EnumerateObject().Select(p => new ExtractedFieldDto(
            p.Name,
            Render(p.Value),
            d.FieldConfidence.TryGetValue(p.Name, out var c) ? c : null,
            critical.Contains(p.Name)))];
    }

    private static string? Render(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Array when value.EnumerateArray().All(v => v.ValueKind == JsonValueKind.String) =>
            string.Join(", ", value.EnumerateArray().Select(v => v.GetString())),
        JsonValueKind.Array => $"{value.GetArrayLength()} registros",
        _ => value.GetRawText(),
    };
}
