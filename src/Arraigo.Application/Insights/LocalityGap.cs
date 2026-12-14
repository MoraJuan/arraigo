using System.Globalization;

using Arraigo.Application.Rules;
using Arraigo.Domain;
using Arraigo.Domain.Documents;
using Arraigo.Domain.Locality;

namespace Arraigo.Application.Insights;

public sealed record RuleGapDto(
    string Rule,
    string Label,
    bool Passed,
    string? Observed,
    string? Required,
    string? Unit,
    string Message,
    EvidenceState Evidence,
    DocumentType? EvidenceDocument,
    IReadOnlyList<string> Actions,
    string? Margin,
    bool AtLimit);

public sealed record RegimeGapDto(Regime Regime, string RegimeName, string RulesVersion, DateOnly ReferenceDate, bool IsLocal,
    IReadOnlyList<RuleGapDto> Rules);

/// <summary>
/// For each rule of a regime: what is missing to pass it, or how much room is left before failing it.
/// Numeric answers come from probing the same rules engine with modified facts, so they always agree with the verdict.
/// </summary>
public static class LocalityGapCalculator
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-AR");

    /// <summary>Upper bound for "how many people" searches.</summary>
    public const int MaxPeople = 100_000;

    public static async Task<RegimeGapDto> ComputeAsync(IRuleEvaluator evaluator, RuleSetDefinition set, LocalityFacts facts,
        DateOnly referenceDate, Func<string?, Evidence> evidenceFor, CancellationToken ct)
    {
        var result = await evaluator.EvaluateAsync(set, facts, ct);
        var gaps = new List<RuleGapDto>();

        foreach (var rule in set.Rules)
        {
            var outcome = result.Outcomes.Single(o => o.Rule == rule.Name);
            var evidence = evidenceFor(rule.Evidence);
            var evidenceProblem = EvidenceAction(evidence);
            var actions = new List<string>();
            (string? Text, bool AtLimit) margin = (null, false);

            if (!outcome.Passed)
            {
                if (evidenceProblem is not null)
                {
                    actions.Add(evidenceProblem);
                }
                else
                {
                    if (await NumericGapAsync(evaluator, set, rule, facts, ct) is { } numeric)
                    {
                        actions.Add(numeric);
                    }

                    if (rule.Remedy is { } remedy)
                    {
                        actions.Add(remedy);
                    }
                }
            }
            else if (rule.Parameter is not null)
            {
                margin = await MarginAsync(evaluator, set, rule, facts, ct);
            }

            gaps.Add(new RuleGapDto(rule.Name, rule.Label, outcome.Passed, outcome.Observed, outcome.Required, rule.Unit,
                outcome.Message, evidence.State, evidence.Document, actions, margin.Text, margin.AtLimit));
        }

        return new RegimeGapDto(set.Regime, Mapping.RegimeLabel(set.Regime), set.Version, referenceDate, result.IsLocal, gaps);
    }

    private static string? EvidenceAction(Evidence evidence)
    {
        if (evidence.Document is not { } type)
        {
            return null;
        }

        var name = DocumentNames.Of(type);
        return evidence.State switch
        {
            EvidenceState.Missing => $"Falta cargar: {name}.",
            EvidenceState.Expired => $"{name} venció el {evidence.ExpiredOn:dd/MM/yyyy}. Hay que subir una versión vigente.",
            EvidenceState.InProcess => $"{name} está en lectura o en revisión manual. El veredicto se recalcula cuando termine.",
            EvidenceState.Invalid => $"{name} tiene errores de validación. Revisá las observaciones en el expediente y subí una versión corregida.",
            _ => null,
        };
    }

    private static async Task<string?> NumericGapAsync(IRuleEvaluator evaluator, RuleSetDefinition set, RuleDefinition rule,
        LocalityFacts facts, CancellationToken ct)
    {
        if (rule.Parameter is null)
        {
            return null;
        }

        if (rule.Fact == nameof(LocalityFacts.ResidentEmployeesPct))
        {
            int total = facts.TotalEmployees, residents = facts.ResidentEmployees;
            if (total == 0)
            {
                return "La DDJJ de nómina no declara empleados.";
            }

            var hires = await FirstPassingAsync(MaxPeople,
                h => PassesAsync(evaluator, set, rule, WithPayroll(facts, residents + h, total + h), ct));
            var relocations = await FirstPassingAsync(total - residents,
                r => PassesAsync(evaluator, set, rule, WithPayroll(facts, residents + r, total), ct));

            var today = $"Hoy la nómina tiene {residents} de {total} {Plural(total, "persona", "personas")} con domicilio en San Juan.";
            return (hires, relocations) switch
            {
                ({ } h, { } r) => $"{today} Para llegar al mínimo hacen falta {h} {Plural(h, "alta", "altas")} con domicilio en San Juan, " +
                                  $"o que {r} {Plural(r, "persona", "personas")} de la nómina actual acrediten domicilio en San Juan.",
                (null, { } r) => $"{today} Para llegar al mínimo, {r} {Plural(r, "persona", "personas")} de la nómina actual tienen que acreditar domicilio en San Juan.",
                ({ } h, null) => $"{today} Para llegar al mínimo hacen falta {h} {Plural(h, "alta", "altas")} con domicilio en San Juan.",
                _ => today,
            };
        }

        if (Observed(facts, rule.Fact) is { } observed && set.Parameters.TryGetValue(rule.Parameter, out var required)
            && await PassesAsync(evaluator, set, rule, With(facts, rule.Fact, required), ct))
        {
            var unit = rule.Unit == "%" ? "puntos" : rule.Unit ?? "";
            return $"Faltan {Format(required - observed)} {unit}: hoy {Format(observed)}{rule.Unit}, el mínimo es {Format(required)}{rule.Unit}.";
        }

        return null;
    }

    /// <summary>Room left before failing; AtLimit when a single change in the wrong direction makes it fail.</summary>
    private static async Task<(string? Text, bool AtLimit)> MarginAsync(IRuleEvaluator evaluator, RuleSetDefinition set, RuleDefinition rule,
        LocalityFacts facts, CancellationToken ct)
    {
        if (rule.Fact == nameof(LocalityFacts.ResidentEmployeesPct))
        {
            int total = facts.TotalEmployees, residents = facts.ResidentEmployees;
            var leaving = await LastPassingAsync(residents,
                k => PassesAsync(evaluator, set, rule, WithPayroll(facts, residents - k, total - k), ct));
            var outsiders = await LastPassingAsync(MaxPeople,
                m => PassesAsync(evaluator, set, rule, WithPayroll(facts, residents, total + m), ct));

            if (leaving == 0 && outsiders == 0)
            {
                return ("Está en el límite: una baja de personal residente o un alta con domicilio fuera de San Juan lo deja por debajo del mínimo.",
                    true);
            }

            var hiring = outsiders == 0
                ? "Un alta con domicilio fuera de San Juan lo deja por debajo del mínimo."
                : $"Admite hasta {outsiders} {Plural(outsiders, "alta", "altas")} con domicilio fuera de San Juan.";
            var losing = leaving == 0
                ? "Una baja de personal residente lo deja por debajo del mínimo."
                : $"Admite hasta {leaving} {Plural(leaving, "baja", "bajas")} de personal residente.";
            return ($"{hiring} {losing}", leaving == 0 || outsiders == 0);
        }

        if (Observed(facts, rule.Fact) is { } observed && rule.Parameter is { } parameter
            && set.Parameters.TryGetValue(parameter, out var required))
        {
            var room = observed - required;
            return room == 0
                ? ("Está exactamente en el mínimo.", true)
                : ($"{Format(room)} {(rule.Unit == "%" ? "puntos" : rule.Unit)} por encima del mínimo.", false);
        }

        return (null, false);
    }

    private static async Task<bool> PassesAsync(IRuleEvaluator evaluator, RuleSetDefinition set, RuleDefinition rule,
        LocalityFacts facts, CancellationToken ct) =>
        (await evaluator.EvaluateAsync(set, facts, ct)).Outcomes.Single(o => o.Rule == rule.Name).Passed;

    private static LocalityFacts WithPayroll(LocalityFacts facts, int residents, int total) => facts with
    {
        ResidentEmployees = residents,
        TotalEmployees = total,
        ResidentEmployeesPct = PayrollSnapshot.Percentage(residents, total),
    };

    private static decimal? Observed(LocalityFacts facts, string fact) =>
        typeof(LocalityFacts).GetProperty(fact)?.GetValue(facts) as decimal?;

    private static LocalityFacts With(LocalityFacts facts, string fact, decimal value)
    {
        var copy = facts with { };
        typeof(LocalityFacts).GetProperty(fact)!.SetValue(copy, value);
        return copy;
    }

    /// <summary>Smallest n in [0, max] that passes, assuming the outcome is monotonic in n.</summary>
    private static async Task<int?> FirstPassingAsync(int max, Func<int, Task<bool>> passes)
    {
        if (max < 0 || !await passes(max))
        {
            return null;
        }

        int lo = 0, hi = max;
        while (lo < hi)
        {
            var mid = lo + ((hi - lo) / 2);
            if (await passes(mid))
            {
                hi = mid;
            }
            else
            {
                lo = mid + 1;
            }
        }

        return lo;
    }

    /// <summary>Largest n in [0, max] that still passes, assuming n = 0 passes and the outcome is monotonic.</summary>
    private static async Task<int> LastPassingAsync(int max, Func<int, Task<bool>> passes)
    {
        int lo = 0, hi = Math.Max(0, max);
        while (lo < hi)
        {
            var mid = lo + ((hi - lo + 1) / 2);
            if (await passes(mid))
            {
                lo = mid;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return lo;
    }

    private static string Plural(int n, string one, string many) => n == 1 ? one : many;

    private static string Format(decimal value) => value.ToString("0.##", Es);
}

public sealed class LocalityGapService(SupplierFactsLoader loader, IRuleEvaluator rules)
{
    public async Task<IReadOnlyList<RegimeGapDto>> GetAsync(Guid supplierId, CancellationToken ct)
    {
        var item = await loader.LoadOneAsync(supplierId, ct);
        var gaps = new List<RegimeGapDto>();
        foreach (var regime in Enum.GetValues<Regime>())
        {
            if (RuleSetSelector.Select(rules.RuleSets, regime, item.ReferenceDate) is { } set)
            {
                gaps.Add(await LocalityGapCalculator.ComputeAsync(rules, set, item.Facts, item.ReferenceDate,
                    evidence => EvidenceResolver.Resolve(evidence, item.Documents, item.ReferenceDate), ct));
            }
        }

        return gaps;
    }
}
