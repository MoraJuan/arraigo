using Arraigo.Domain;
using Arraigo.Domain.Locality;

namespace Arraigo.Application.Rules;

/// <summary>One rule of a regime, as written in /rules/{regime}/v{date}.json.</summary>
public sealed record RuleDefinition(
    string Name,
    string Label,
    string Expression,
    string Fact,
    string? Parameter,
    string? Unit,
    string PassMessage,
    string FailMessage,
    string? Evidence = null,
    string? Remedy = null);

/// <summary>A versioned set of rules for a regime, valid from a date (and optionally until a date).</summary>
public sealed record RuleSetDefinition(
    Regime Regime,
    string Version,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    string Source,
    string? Notes,
    IReadOnlyDictionary<string, decimal> Parameters,
    IReadOnlyList<RuleDefinition> Rules,
    IReadOnlyDictionary<string, decimal>? Targets = null)
{
    public decimal? Target(string key) => Targets is not null && Targets.TryGetValue(key, out var v) ? v : null;
}

public static class TargetKeys
{
    public const string LocalPurchasesPct = "localPurchasesPct";
    public const string LocalEmploymentPct = "localEmploymentPct";
    public const string LocalGoodsAndWorksPct = "localGoodsAndWorksPct";
}

public sealed record RuleEvaluationResult(RuleSetDefinition RuleSet, IReadOnlyList<RuleOutcome> Outcomes)
{
    public bool IsLocal => Outcomes.Count > 0 && Outcomes.All(o => o.Passed);
}

public interface IRuleEvaluator
{
    IReadOnlyList<RuleSetDefinition> RuleSets { get; }

    /// <summary>Evaluates the facts with the rule-set version in force on <paramref name="referenceDate"/>.</summary>
    Task<RuleEvaluationResult> EvaluateAsync(Regime regime, LocalityFacts facts, DateOnly referenceDate, CancellationToken ct = default);

    /// <summary>
    /// Evaluates the facts with an explicit rule set, which may not be one of the loaded versions
    /// (a simulated scenario with other thresholds or fewer rules).
    /// </summary>
    Task<RuleEvaluationResult> EvaluateAsync(RuleSetDefinition ruleSet, LocalityFacts facts, CancellationToken ct = default);
}

public static class RuleSetSelector
{
    /// <summary>
    /// Picks the version whose validity includes <paramref name="date"/>: the latest ValidFrom on or before the date,
    /// discarding versions whose explicit ValidTo already passed. Returns null when no version applies.
    /// </summary>
    public static RuleSetDefinition? Select(IEnumerable<RuleSetDefinition> ruleSets, Regime regime, DateOnly date) =>
        ruleSets
            .Where(s => s.Regime == regime && s.ValidFrom <= date && (s.ValidTo is null || date <= s.ValidTo))
            .MaxBy(s => s.ValidFrom);
}
