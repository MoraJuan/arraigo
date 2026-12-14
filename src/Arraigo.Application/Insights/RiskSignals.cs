using System.Globalization;
using System.Text;

using Arraigo.Application.Rules;
using Arraigo.Domain;
using Arraigo.Domain.Common;
using Arraigo.Domain.Documents;
using Arraigo.Domain.Locality;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Insights;

public enum SignalKind
{
    /// <summary>The same CUIL appears in the payroll of more than one supplier.</summary>
    SharedEmployees,

    /// <summary>Several suppliers declare the same licensed establishment.</summary>
    SharedSite,

    /// <summary>The share of San Juan residents jumped across the legal minimum from one period to the next.</summary>
    ResidentJump,
}

public enum SignalLevel { High, Medium, Low }

public sealed record RelatedSupplierDto(Guid Id, string Name);

/// <summary>
/// A pattern worth a human look. Not a verdict: every signal has a legitimate explanation
/// (multiple jobs, an industrial park, a real hiring round), so it never changes an evaluation.
/// </summary>
public sealed record RiskSignalDto(
    Guid SupplierId,
    string SupplierName,
    SignalKind Kind,
    SignalLevel Level,
    string Title,
    string Detail,
    IReadOnlyList<RelatedSupplierDto> Related,
    IReadOnlyList<string> Evidence);

public sealed class RiskSignalOptions
{
    /// <summary>Minimum shared CUILs between two payrolls to raise a signal.</summary>
    public int MinSharedEmployees { get; init; } = 2;

    /// <summary>Minimum jump, in percentage points, between consecutive payroll periods.</summary>
    public decimal ResidentJumpPoints { get; init; } = 10;

    /// <summary>Maximum CUILs listed as evidence per signal.</summary>
    public int MaxEvidenceItems { get; init; } = 25;
}

public sealed record PayrollInput(Guid SupplierId, string SupplierName, string? Period, IReadOnlyList<PayrollEmployee> Employees);

public sealed record SiteInput(Guid SupplierId, string SupplierName, string? Address, string? Department, string? Province);

public sealed record HistoryPoint(Guid SupplierId, string Period, int Total, int Residents);

public static class RiskSignalDetector
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-AR");

    public static List<RiskSignalDto> Detect(
        IReadOnlyList<PayrollInput> payrolls,
        IReadOnlyList<SiteInput> sites,
        IReadOnlyList<HistoryPoint> history,
        IReadOnlyDictionary<Guid, string> names,
        decimal? residentMinimumPct,
        RiskSignalOptions options)
    {
        var signals = new List<RiskSignalDto>();
        signals.AddRange(SharedEmployees(payrolls, residentMinimumPct, options));
        signals.AddRange(SharedSites(sites));
        signals.AddRange(ResidentJumps(history, names, residentMinimumPct, options));
        return [.. signals.OrderBy(s => s.Level).ThenBy(s => s.SupplierName, StringComparer.Ordinal).ThenBy(s => s.Kind)];
    }

    private static IEnumerable<RiskSignalDto> SharedEmployees(IReadOnlyList<PayrollInput> payrolls, decimal? minimum,
        RiskSignalOptions options)
    {
        var byCuil = payrolls
            .SelectMany(p => p.Employees.Select(e => (Cuil: Digits(e.Cuil), Payroll: p, Employee: e)))
            .Where(x => x.Cuil.Length == 11)
            .GroupBy(x => x.Cuil)
            .Where(g => g.Select(x => x.Payroll.SupplierId).Distinct().Count() > 1)
            .ToList();

        foreach (var payroll in payrolls)
        {
            var mine = byCuil.Where(g => g.Any(x => x.Payroll.SupplierId == payroll.SupplierId)).ToList();
            foreach (var other in payrolls.Where(o => o.SupplierId != payroll.SupplierId))
            {
                var shared = mine
                    .Where(g => g.Any(x => x.Payroll.SupplierId == other.SupplierId))
                    .Select(g => (Cuil: g.Key,
                        Here: g.First(x => x.Payroll.SupplierId == payroll.SupplierId).Employee,
                        There: g.First(x => x.Payroll.SupplierId == other.SupplierId).Employee))
                    .OrderBy(x => x.Cuil, StringComparer.Ordinal)
                    .ToList();
                if (shared.Count < options.MinSharedEmployees)
                {
                    continue;
                }

                // Counted as San Juan residents here, declared in another province by the other employer.
                var claimed = shared.Count(x => Provinces.IsSanJuan(x.Here.Province) && !Provinces.IsSanJuan(x.There.Province));
                var detail = new StringBuilder(
                    $"{shared.Count} {Plural(shared.Count, "persona", "personas")} de la nómina {payroll.Period} también " +
                    $"{Plural(shared.Count, "figura", "figuran")} en la de {other.SupplierName} ({other.Period}).");

                SignalLevel level;
                if (claimed > 0)
                {
                    level = SignalLevel.High;
                    detail.Append(CultureInfo.InvariantCulture,
                        $" {claimed} {Plural(claimed, "está declarada", "están declaradas")} con domicilio en San Juan en esta nómina y en otra provincia en la otra.");
                    var total = payroll.Employees.Count;
                    var residents = payroll.Employees.Count(e => Provinces.IsSanJuan(e.Province));
                    var now = PayrollSnapshot.Percentage(residents, total);
                    var without = PayrollSnapshot.Percentage(residents - claimed, total);
                    detail.Append(CultureInfo.InvariantCulture,
                        $" Sin {Plural(claimed, "ella", "ellas")}, el porcentaje de residentes pasaría de {Format(now)}% a {Format(without)}%");
                    detail.Append(minimum is { } min ? $" (mínimo {Format(min)}%)." : ".");
                }
                else if (shared.Any(x => Provinces.IsSanJuan(x.Here.Province) != Provinces.IsSanJuan(x.There.Province)))
                {
                    level = SignalLevel.Medium;
                    detail.Append(" Los domicilios declarados no coinciden entre las dos nóminas.");
                }
                else
                {
                    level = SignalLevel.Low;
                    detail.Append(" Los domicilios coinciden: puede tratarse de pluriempleo.");
                }

                yield return new RiskSignalDto(payroll.SupplierId, payroll.SupplierName, SignalKind.SharedEmployees, level,
                    "Personal compartido con otra empresa", detail.ToString(), [new(other.SupplierId, other.SupplierName)],
                    [.. shared.Take(options.MaxEvidenceItems).Select(x =>
                        $"CUIL {x.Cuil[..2]}-{x.Cuil[2..10]}-{x.Cuil[10]}: {Place(x.Here)} en esta nómina, {Place(x.There)} en la de {other.SupplierName}")]);
            }
        }
    }

    private static IEnumerable<RiskSignalDto> SharedSites(IReadOnlyList<SiteInput> sites) =>
        sites
            .Where(s => !string.IsNullOrWhiteSpace(s.Address))
            .GroupBy(s => $"{Normalize(s.Address)}|{Normalize(s.Department)}|{Normalize(s.Province)}")
            .Where(g => g.Select(s => s.SupplierId).Distinct().Count() > 1)
            .SelectMany(g => g.Select(site =>
            {
                var others = g.Where(o => o.SupplierId != site.SupplierId).DistinctBy(o => o.SupplierId).ToList();
                var where = string.Join(", ", new[] { site.Address, site.Department, site.Province }.Where(p => !string.IsNullOrWhiteSpace(p)));
                return new RiskSignalDto(site.SupplierId, site.SupplierName, SignalKind.SharedSite, SignalLevel.Medium,
                    "Mismo establecimiento que otras empresas",
                    $"{Join(others.Select(o => o.SupplierName))} {(others.Count == 1 ? "declara" : "declaran")} en su habilitación el mismo domicilio: {where}. " +
                    "Puede ser un parque industrial o un espacio compartido; conviene confirmar que la empresa opera ahí.",
                    [.. others.Select(o => new RelatedSupplierDto(o.SupplierId, o.SupplierName))], [where]);
            }));

    private static IEnumerable<RiskSignalDto> ResidentJumps(IReadOnlyList<HistoryPoint> history, IReadOnlyDictionary<Guid, string> names,
        decimal? minimum, RiskSignalOptions options)
    {
        foreach (var supplier in history.GroupBy(h => h.SupplierId))
        {
            var periods = supplier.OrderBy(h => h.Period, StringComparer.Ordinal).ToList();
            foreach (var (prev, cur) in periods.Zip(periods.Skip(1)))
            {
                var before = PayrollSnapshot.Percentage(prev.Residents, prev.Total);
                var after = PayrollSnapshot.Percentage(cur.Residents, cur.Total);
                var crossed = minimum is not { } min || (before < min && after >= min);
                if (after - before < options.ResidentJumpPoints || !crossed)
                {
                    continue;
                }

                var sameHeadcount = prev.Total == cur.Total;
                var detail = sameHeadcount
                    ? $"Entre {prev.Period} y {cur.Period} los residentes en San Juan pasaron de {prev.Residents} a {cur.Residents} " +
                      $"con la misma dotación ({cur.Total} personas): son cambios de domicilio declarados, no altas nuevas."
                    : $"Entre {prev.Period} y {cur.Period} los residentes en San Juan pasaron de {prev.Residents} de {prev.Total} " +
                      $"a {cur.Residents} de {cur.Total} personas.";
                detail += $" El porcentaje subió de {Format(before)}% a {Format(after)}%" +
                          (minimum is { } m ? $" y superó el mínimo de {Format(m)}%." : ".");

                yield return new RiskSignalDto(supplier.Key, names.GetValueOrDefault(supplier.Key, ""), SignalKind.ResidentJump,
                    sameHeadcount ? SignalLevel.Medium : SignalLevel.Low,
                    sameHeadcount ? "Cambio de domicilios justo sobre el mínimo" : "Salto de residentes justo sobre el mínimo",
                    detail, [], [$"{prev.Period}: {prev.Residents}/{prev.Total}", $"{cur.Period}: {cur.Residents}/{cur.Total}"]);
            }
        }
    }

    private static string Place(PayrollEmployee e) =>
        string.Join(" (", new[] { e.Province ?? "sin provincia", e.Department }.Where(p => !string.IsNullOrWhiteSpace(p)))
        + (string.IsNullOrWhiteSpace(e.Department) ? "" : ")");

    private static string Digits(string? value) => new([.. (value ?? "").Where(char.IsAsciiDigit)]);

    /// <summary>Case, accent and punctuation-insensitive key ("Calle 12 N° 450" == "calle 12 nº 450").</summary>
    public static string Normalize(string? value)
    {
        var decomposed = (value ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormKD);
        var sb = new StringBuilder();
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
        }

        var words = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w is not ("n" or "no" or "nro" or "numero")); // "N°", "Nº", "Nro."
        return string.Join(' ', words);
    }

    private static string Join(IEnumerable<string> items)
    {
        var list = items.ToList();
        return list.Count <= 1 ? string.Concat(list) : $"{string.Join(", ", list[..^1])} y {list[^1]}";
    }

    private static string Plural(int n, string one, string many) => n == 1 ? one : many;

    private static string Format(decimal value) => value.ToString("0.##", Es);
}

public sealed class RiskSignalService(IAppDbContext db, IRuleEvaluator rules, RiskSignalOptions options, TimeProvider clock)
{
    /// <summary>Signals for every supplier (cross-supplier patterns need the whole population), optionally filtered to one.</summary>
    public async Task<IReadOnlyList<RiskSignalDto>> ListAsync(Guid? supplierId, CancellationToken ct)
    {
        if (supplierId is { } id && !await db.Suppliers.AnyAsync(s => s.Id == id, ct))
        {
            throw new NotFoundException("Proveedor inexistente.");
        }

        var names = await db.Suppliers.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.LegalName, ct);
        var documents = await db.Documents.AsNoTracking()
            .Where(d => (d.Type == DocumentType.PayrollDeclaration || d.Type == DocumentType.SiteLicense)
                        && d.Status != DocumentStatus.Rejected && d.ExtractedJson != null)
            .ToListAsync(ct);
        var current = documents.GroupBy(d => (d.SupplierId, d.Type)).Select(g => g.MaxBy(d => d.UploadedAt)!).ToList();

        var payrolls = current.Where(d => d.Type == DocumentType.PayrollDeclaration)
            .Select(d => (Doc: d, Data: (PayrollDeclarationData)d.GetData()!))
            .Select(x => new PayrollInput(x.Doc.SupplierId, names.GetValueOrDefault(x.Doc.SupplierId, ""), x.Data.Period,
                x.Data.Employees ?? []))
            .ToList();
        var sites = current.Where(d => d.Type == DocumentType.SiteLicense)
            .Select(d => (Doc: d, Data: (SiteLicenseData)d.GetData()!))
            .Select(x => new SiteInput(x.Doc.SupplierId, names.GetValueOrDefault(x.Doc.SupplierId, ""), x.Data.Address,
                x.Data.Department, x.Data.Province))
            .ToList();
        var history = await db.PayrollSnapshots.AsNoTracking()
            .Select(p => new HistoryPoint(p.SupplierId, p.Period, p.TotalEmployees, p.ResidentsInSanJuan))
            .ToListAsync(ct);

        var signals = RiskSignalDetector.Detect(payrolls, sites, history, names, ResidentMinimum(), options);
        return supplierId is { } only ? [.. signals.Where(s => s.SupplierId == only)] : signals;
    }

    /// <summary>The resident-employee minimum of the San Juan rules in force, read from the rule that uses that fact.</summary>
    private decimal? ResidentMinimum()
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var set = RuleSetSelector.Select(rules.RuleSets, Regime.SanJuan2827M, today);
        var parameter = set?.Rules.FirstOrDefault(r => r.Fact == nameof(LocalityFacts.ResidentEmployeesPct))?.Parameter;
        return parameter is not null && set!.Parameters.TryGetValue(parameter, out var value) ? value : null;
    }
}
