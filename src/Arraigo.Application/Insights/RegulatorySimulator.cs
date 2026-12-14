using Arraigo.Application.Orders;
using Arraigo.Application.Rules;
using Arraigo.Domain;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Insights;

/// <summary>
/// A what-if over the rules: start from a version of the regime (the one in force, or another), change thresholds
/// and switch rules off. Values not sent keep the base version's.
/// </summary>
public sealed record SimulationRequest(
    Regime Regime,
    string? BaseVersion,
    IReadOnlyDictionary<string, decimal>? Parameters,
    IReadOnlyList<string>? DisabledRules);

public sealed record SimulationParameterDto(string Name, string Label, string? Unit, decimal? InForce, decimal Scenario);

public sealed record SimulationRuleDto(string Rule, string Label, bool InForce, bool Applied, int? FailingInForce, int? FailingInScenario);

public sealed record SimulatedSupplierDto(Guid SupplierId, string Name, bool LocalInForce, bool LocalInScenario,
    IReadOnlyList<string> Reasons);

public sealed record SimulatedProjectDto(
    Guid ProjectId,
    string ProjectName,
    string MiningCompany,
    int Orders,
    decimal TotalArs,
    decimal LocalArsInForce,
    decimal LocalArsInScenario,
    decimal? PctInForce,
    decimal? PctInScenario,
    decimal? TargetInForce,
    decimal? TargetInScenario);

public sealed record SimulationResultDto(
    Regime Regime,
    string RegimeName,
    string InForceVersion,
    string ScenarioBaseVersion,
    DateOnly ReferenceDate,
    DateOnly OrdersFrom,
    DateOnly OrdersTo,
    int SuppliersEvaluated,
    int LocalInForce,
    int LocalInScenario,
    IReadOnlyList<SimulationParameterDto> Parameters,
    IReadOnlyList<SimulationRuleDto> Rules,
    IReadOnlyList<SimulatedSupplierDto> Changed,
    IReadOnlyList<SimulatedProjectDto> Projects);

/// <summary>
/// Re-evaluates every supplier with the rules in force and with a modified scenario, using the same facts and engine,
/// and measures the effect on each project's local-purchase share over the last 12 months.
/// Nothing is persisted: the stored evaluations stay untouched.
/// </summary>
public sealed class RegulatorySimulator(
    IAppDbContext db,
    SupplierFactsLoader loader,
    IRuleEvaluator rules,
    ExchangeRateService exchangeRates)
{
    public async Task<SimulationResultDto> RunAsync(SimulationRequest request, CancellationToken ct)
    {
        var today = loader.Today;
        var inForce = RuleSetSelector.Select(rules.RuleSets, request.Regime, today)
            ?? throw new InputException($"No hay reglas vigentes de {Mapping.RegimeLabel(request.Regime)} al {today:dd/MM/yyyy}.");
        var scenario = BuildScenario(request, inForce);

        var suppliers = await loader.LoadAsync(null, ct);
        var results = new List<(SupplierFacts Item, RuleEvaluationResult InForce, RuleEvaluationResult Scenario)>();
        foreach (var item in suppliers)
        {
            results.Add((item, await rules.EvaluateAsync(inForce, item.Facts, ct), await rules.EvaluateAsync(scenario, item.Facts, ct)));
        }

        var localInForce = results.Where(r => r.InForce.IsLocal).Select(r => r.Item.Supplier.Id).ToHashSet();
        var localInScenario = results.Where(r => r.Scenario.IsLocal).Select(r => r.Item.Supplier.Id).ToHashSet();

        var changed = results
            .Where(r => r.InForce.IsLocal != r.Scenario.IsLocal)
            .Select(r => new SimulatedSupplierDto(r.Item.Supplier.Id, r.Item.Supplier.LegalName, r.InForce.IsLocal, r.Scenario.IsLocal,
                Reasons(r.InForce, r.Scenario)))
            .OrderBy(s => s.LocalInScenario).ThenBy(s => s.Name)
            .ToList();

        var (from, to, projects) = await ProjectImpactAsync(request.Regime, inForce, scenario, localInForce, localInScenario, today, ct);

        return new SimulationResultDto(request.Regime, Mapping.RegimeLabel(request.Regime), inForce.Version,
            request.BaseVersion ?? inForce.Version, today, from, to, results.Count, localInForce.Count, localInScenario.Count,
            Parameters(inForce, scenario), RuleSummary(inForce, scenario, results), changed, projects);
    }

    private RuleSetDefinition BuildScenario(SimulationRequest request, RuleSetDefinition inForce)
    {
        var baseSet = request.BaseVersion is null or "" ? inForce
            : rules.RuleSets.FirstOrDefault(s => s.Regime == request.Regime && s.Version == request.BaseVersion)
              ?? throw new InputException($"No existe la versión {request.BaseVersion} de {Mapping.RegimeLabel(request.Regime)}.");

        var errors = new Dictionary<string, string[]>();
        var parameters = new Dictionary<string, decimal>(baseSet.Parameters);
        foreach (var (name, value) in request.Parameters ?? new Dictionary<string, decimal>())
        {
            if (!parameters.ContainsKey(name))
            {
                errors[name] = [$"La versión {baseSet.Version} no usa el parámetro '{name}'."];
            }
            else if (value is < 0 or > 100 && baseSet.Rules.Any(r => r.Parameter == name && r.Unit == "%"))
            {
                errors[name] = ["El porcentaje tiene que estar entre 0 y 100."];
            }
            else
            {
                parameters[name] = value;
            }
        }

        var disabled = (request.DisabledRules ?? []).ToHashSet(StringComparer.Ordinal);
        foreach (var unknown in disabled.Where(d => baseSet.Rules.All(r => r.Name != d)))
        {
            errors[unknown] = [$"La versión {baseSet.Version} no tiene la regla '{unknown}'."];
        }

        var applied = baseSet.Rules.Where(r => !disabled.Contains(r.Name)).ToList();
        if (applied.Count == 0)
        {
            errors["disabledRules"] = ["El escenario necesita al menos una regla activa."];
        }

        if (errors.Count > 0)
        {
            throw new InputException("El escenario tiene datos inválidos.", errors);
        }

        return baseSet with { Parameters = parameters, Rules = applied };
    }

    private static List<string> Reasons(RuleEvaluationResult inForce, RuleEvaluationResult scenario)
    {
        if (!scenario.IsLocal)
        {
            // Lost the condition: the rules that fail now and did not fail (or did not exist) before.
            return [.. scenario.Outcomes
                .Where(o => !o.Passed && inForce.Outcomes.FirstOrDefault(b => b.Rule == o.Rule) is not { Passed: false })
                .Select(o => o.Message)];
        }

        // Gained it: each rule that blocked it in force either passes now or is no longer applied.
        return [.. inForce.Outcomes.Where(o => !o.Passed).Select(o =>
            scenario.Outcomes.FirstOrDefault(s => s.Rule == o.Rule) is { } now
                ? now.Message
                : $"{o.Label}: no se exige en el escenario.")];
    }

    private static List<SimulationParameterDto> Parameters(RuleSetDefinition inForce, RuleSetDefinition scenario) =>
        [.. scenario.Parameters.Select(p =>
        {
            var rule = scenario.Rules.FirstOrDefault(r => r.Parameter == p.Key);
            return new SimulationParameterDto(p.Key, rule?.Label ?? p.Key, rule?.Unit,
                inForce.Parameters.TryGetValue(p.Key, out var current) ? current : null, p.Value);
        })];

    private static List<SimulationRuleDto> RuleSummary(RuleSetDefinition inForce, RuleSetDefinition scenario,
        List<(SupplierFacts Item, RuleEvaluationResult InForce, RuleEvaluationResult Scenario)> results)
    {
        int? Failing(Func<(SupplierFacts, RuleEvaluationResult InForce, RuleEvaluationResult Scenario), RuleEvaluationResult> pick,
            string rule, bool present) =>
            present ? results.Count(r => pick(r).Outcomes.Any(o => o.Rule == rule && !o.Passed)) : null;

        return [.. inForce.Rules.Select(r => (r.Name, r.Label))
            .Union(scenario.Rules.Select(r => (r.Name, r.Label)))
            .DistinctBy(r => r.Name)
            .Select(r =>
            {
                var inForcePresent = inForce.Rules.Any(x => x.Name == r.Name);
                var applied = scenario.Rules.Any(x => x.Name == r.Name);
                return new SimulationRuleDto(r.Name, r.Label, inForcePresent, applied,
                    Failing(x => x.InForce, r.Name, inForcePresent), Failing(x => x.Scenario, r.Name, applied));
            })];
    }

    private async Task<(DateOnly From, DateOnly To, List<SimulatedProjectDto> Projects)> ProjectImpactAsync(Regime regime,
        RuleSetDefinition inForce, RuleSetDefinition scenario, HashSet<Guid> localInForce, HashSet<Guid> localInScenario,
        DateOnly today, CancellationToken ct)
    {
        var from = today.AddMonths(-12).AddDays(1);
        var rigi = regime == Regime.Rigi;
        var targetKey = rigi ? TargetKeys.LocalGoodsAndWorksPct : TargetKeys.LocalPurchasesPct;

        var projects = await db.Projects.AsNoTracking().Where(p => !rigi || p.RigiAdhered).ToListAsync(ct);
        var miningNames = await db.MiningCompanies.AsNoTracking().ToDictionaryAsync(m => m.Id, m => m.LegalName, ct);
        var projectIds = projects.Select(p => p.Id).ToList();
        var orders = await db.PurchaseOrders.AsNoTracking()
            .Where(o => projectIds.Contains(o.ProjectId) && o.Date >= from && o.Date <= today)
            .Where(o => !rigi || o.Type == OrderType.Goods || o.Type == OrderType.Works)
            .Select(o => new { o.ProjectId, o.SupplierId, o.Date, o.Amount, o.Currency })
            .ToListAsync(ct);
        var rates = await exchangeRates.LoadPointsAsync(ct);

        var impact = projects.Select(p =>
        {
            var lines = orders.Where(o => o.ProjectId == p.Id)
                .Select(o => (o.SupplierId, Ars: ExchangeRateService.Convert(o.Amount, o.Currency, "ARS", o.Date, rates).Amount))
                .ToList();
            var total = lines.Sum(l => l.Ars);
            var before = lines.Where(l => localInForce.Contains(l.SupplierId)).Sum(l => l.Ars);
            var after = lines.Where(l => localInScenario.Contains(l.SupplierId)).Sum(l => l.Ars);
            return new SimulatedProjectDto(p.Id, p.Name, miningNames.GetValueOrDefault(p.MiningCompanyId, ""), lines.Count, total,
                before, after, Pct(before, total), Pct(after, total), inForce.Target(targetKey), scenario.Target(targetKey));
        }).OrderBy(p => p.MiningCompany).ThenBy(p => p.ProjectName).ToList();

        return (from, today, impact);
    }

    private static decimal? Pct(decimal part, decimal total) =>
        total == 0 ? null : Math.Round(100m * part / total, 2, MidpointRounding.AwayFromZero);
}
