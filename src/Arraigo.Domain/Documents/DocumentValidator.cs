using System.Globalization;

using Arraigo.Domain.Common;

namespace Arraigo.Domain.Documents;

/// <summary>Cross-document coherence checks (spec §6.1). Pure: no I/O, no clock.</summary>
public static class DocumentValidator
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-AR");

    public static IReadOnlyList<ValidationFinding> Validate(
        Cuit supplierCuit,
        IReadOnlyList<DocumentInput> documents,
        DateOnly referenceDate,
        ValidationOptions options)
    {
        var findings = new List<ValidationFinding>();
        CheckCuits(supplierCuit, documents, findings);
        CheckExpiry(documents, referenceDate, options, findings);
        CheckPayroll(documents, referenceDate, options, findings);
        CheckConfidence(documents, options, findings);
        return findings;
    }

    private static void CheckCuits(Cuit supplierCuit, IReadOnlyList<DocumentInput> documents, List<ValidationFinding> findings)
    {
        foreach (var doc in documents)
        {
            var raw = doc.Data.SubjectCuit;
            if (raw is null)
            {
                continue;
            }

            if (!Cuit.TryParse(raw, out var cuit))
            {
                findings.Add(new(FindingCodes.CuitInvalid, Severity.Error,
                    $"{DocumentNames.Of(doc.Type)}: el CUIT '{raw}' tiene un dígito verificador inválido.", [doc.Id]));
            }
            else if (cuit != supplierCuit)
            {
                findings.Add(new(FindingCodes.CuitMismatch, Severity.Error,
                    $"{DocumentNames.Of(doc.Type)} corresponde al CUIT {cuit.Formatted}, distinto del proveedor ({supplierCuit.Formatted}).",
                    [doc.Id]));
            }
        }
    }

    private static void CheckExpiry(
        IReadOnlyList<DocumentInput> documents, DateOnly referenceDate, ValidationOptions options, List<ValidationFinding> findings)
    {
        foreach (var doc in documents)
        {
            if (doc.Data.ExpiresOn(options) is not { } expires)
            {
                continue;
            }

            var daysLeft = expires.DayNumber - referenceDate.DayNumber;
            if (daysLeft < 0)
            {
                findings.Add(new(FindingCodes.Expired, Severity.Error,
                    $"{DocumentNames.Of(doc.Type)} vencido el {expires.ToString("dd/MM/yyyy", Es)}.", [doc.Id]));
            }
            else if (daysLeft <= options.ExpiringSoonDays)
            {
                findings.Add(new(FindingCodes.ExpiringSoon, Severity.Warning,
                    $"{DocumentNames.Of(doc.Type)} vence el {expires.ToString("dd/MM/yyyy", Es)} ({daysLeft} días).", [doc.Id]));
            }
        }
    }

    private static void CheckPayroll(
        IReadOnlyList<DocumentInput> documents, DateOnly referenceDate, ValidationOptions options, List<ValidationFinding> findings)
    {
        var f931 = Latest<F931Data>(documents, DocumentType.F931, d => d.Period);
        var payroll = Latest<PayrollDeclarationData>(documents, DocumentType.PayrollDeclaration, d => d.Period);

        if (f931 is { Data: F931Data f } && payroll is { Data: PayrollDeclarationData p }
            && f.Period == p.Period && f.Employees is { } declared && p.Employees is { } list
            && Math.Abs(declared - list.Count) > options.PayrollTolerance)
        {
            findings.Add(new(FindingCodes.PayrollMismatch, Severity.Error,
                $"La DDJJ de nómina de {p.Period} lista {list.Count} empleados y el F.931 declara {declared}.",
                [f931.Id, payroll.Id]));
        }

        var art = documents.FirstOrDefault(d => d.Type == DocumentType.ArtCertificate);
        if (art?.Data is ArtCertificateData { CoveredWorkers: { } covered } && f931?.Data is F931Data { Employees: { } employees }
            && covered < employees)
        {
            findings.Add(new(FindingCodes.ArtInsufficient, Severity.Error,
                $"La ART cubre {covered} trabajadores y el F.931 declara {employees}.", [art.Id, f931.Id]));
        }

        CheckPeriods(f931, payroll, referenceDate, options, findings);
    }

    private static void CheckPeriods(
        DocumentInput? f931, DocumentInput? payroll, DateOnly referenceDate, ValidationOptions options, List<ValidationFinding> findings)
    {
        var lastClosed = new DateOnly(referenceDate.Year, referenceDate.Month, 1).AddMonths(-1);
        var monthly = new[] { f931, payroll }.OfType<DocumentInput>().ToList();

        foreach (var doc in monthly)
        {
            var period = DocumentData.ParsePeriod(PeriodOf(doc));
            var expired = doc.Data.ExpiresOn(options) is { } exp && exp < referenceDate;
            if (period is { } start && start < lastClosed && !expired)
            {
                findings.Add(new(FindingCodes.OutdatedPeriod, Severity.Warning,
                    $"{DocumentNames.Of(doc.Type)} es del período {PeriodOf(doc)}; el último período cerrado es {lastClosed:yyyy-MM}.",
                    [doc.Id]));
            }
        }

        if (monthly.Count == 2 && PeriodOf(f931!) is { } a && PeriodOf(payroll!) is { } b && a != b)
        {
            findings.Add(new(FindingCodes.OutdatedPeriod, Severity.Warning,
                $"El F.931 ({a}) y la DDJJ de nómina ({b}) son de períodos distintos y no se pueden cruzar.",
                [f931!.Id, payroll!.Id]));
        }
    }

    private static void CheckConfidence(IReadOnlyList<DocumentInput> documents, ValidationOptions options, List<ValidationFinding> findings)
    {
        foreach (var doc in documents)
        {
            var low = doc.Data.CriticalFields
                .Where(field => doc.FieldConfidence.TryGetValue(field, out var c) && c < options.MinConfidence)
                .ToList();

            if (low.Count > 0)
            {
                findings.Add(new(FindingCodes.LowConfidence, Severity.Warning,
                    $"{DocumentNames.Of(doc.Type)}: la IA leyó con baja confianza {string.Join(", ", low)}. Requiere revisión manual.",
                    [doc.Id]));
            }
        }
    }

    private static DocumentInput? Latest<T>(IReadOnlyList<DocumentInput> docs, DocumentType type, Func<T, string?> period)
        where T : DocumentData =>
        docs.Where(d => d.Type == type && d.Data is T)
            .OrderByDescending(d => period((T)d.Data), StringComparer.Ordinal)
            .FirstOrDefault();

    private static string? PeriodOf(DocumentInput doc) => doc.Data switch
    {
        F931Data f => f.Period,
        PayrollDeclarationData p => p.Period,
        _ => null,
    };
}

public static class DocumentNames
{
    public static string Of(DocumentType type) => type switch
    {
        DocumentType.ArcaCertificate => "Constancia de ARCA",
        DocumentType.F931 => "F.931",
        DocumentType.PayrollDeclaration => "DDJJ de nómina",
        DocumentType.ArtCertificate => "Certificado de ART",
        DocumentType.IibbCertificate => "Constancia de IIBB",
        DocumentType.SiteLicense => "Habilitación de establecimiento",
        _ => type.ToString(),
    };
}
