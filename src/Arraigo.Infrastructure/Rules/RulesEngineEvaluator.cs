using System.Collections.Concurrent;
using System.Dynamic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

using Arraigo.Application.Rules;
using Arraigo.Domain;
using Arraigo.Domain.Locality;

using RulesEngine.Models;

namespace Arraigo.Infrastructure.Rules;

/// <summary>
/// Evaluates <see cref="LocalityFacts"/> with Microsoft RulesEngine. Rule expressions see the facts as <c>f</c>
/// and the version's numeric parameters as <c>p</c>, so thresholds live in the JSON files, not in code.
/// </summary>
public sealed class RulesEngineEvaluator(IReadOnlyList<RuleSetDefinition> ruleSets) : IRuleEvaluator
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-AR");
    private readonly ConcurrentDictionary<string, RulesEngine.RulesEngine> _engines = new();

    public IReadOnlyList<RuleSetDefinition> RuleSets => ruleSets;

    public async Task<RuleEvaluationResult> EvaluateAsync(Regime regime, LocalityFacts facts, DateOnly referenceDate,
        CancellationToken ct = default)
    {
        var set = RuleSetSelector.Select(ruleSets, regime, referenceDate)
            ?? throw new InvalidOperationException(
                $"No hay reglas vigentes de {regime} al {referenceDate:dd/MM/yyyy}.");
        return await EvaluateAsync(set, facts, ct);
    }

    public async Task<RuleEvaluationResult> EvaluateAsync(RuleSetDefinition set, LocalityFacts facts, CancellationToken ct = default)
    {
        // Parameters travel at execution time, so the compiled workflow depends only on the expressions:
        // a scenario that only changes thresholds reuses the engine of its base version.
        var workflowName = $"{set.Regime}-{set.Version}-{string.Join('|', set.Rules.Select(r => r.Name + ":" + r.Expression))}";
        var engine = _engines.GetOrAdd(workflowName, _ => BuildEngine(workflowName, set));

        var results = await engine.ExecuteAllRulesAsync(workflowName,
            new RuleParameter("f", facts), new RuleParameter("p", ToExpando(set.Parameters)));

        var outcomes = set.Rules.Select(rule =>
        {
            var result = results.Single(r => r.Rule.RuleName == rule.Name);
            if (!string.IsNullOrEmpty(result.ExceptionMessage))
            {
                throw new InvalidOperationException($"Error evaluando la regla {rule.Name}: {result.ExceptionMessage}");
            }

            var observed = Format(typeof(LocalityFacts).GetProperty(rule.Fact)?.GetValue(facts));
            var required = rule.Parameter is null ? "Sí" : Format(set.Parameters[rule.Parameter]);
            var template = result.IsSuccess ? rule.PassMessage : rule.FailMessage;
            var message = template.Replace("{observed}", observed, StringComparison.Ordinal)
                .Replace("{required}", required, StringComparison.Ordinal);

            return new RuleOutcome(rule.Name, rule.Label, result.IsSuccess, observed, required, message, rule.Unit);
        }).ToList();

        return new RuleEvaluationResult(set, outcomes);
    }

    private static RulesEngine.RulesEngine BuildEngine(string workflowName, RuleSetDefinition set)
    {
        var workflow = new Workflow
        {
            WorkflowName = workflowName,
            Rules = [.. set.Rules.Select(r => new Rule
            {
                RuleName = r.Name,
                Expression = r.Expression,
                RuleExpressionType = RuleExpressionType.LambdaExpression,
            })],
        };

        return new RulesEngine.RulesEngine([workflow], new ReSettings { CustomTypes = [typeof(LocalityFacts)] });
    }

    private static ExpandoObject ToExpando(IReadOnlyDictionary<string, decimal> parameters)
    {
        var expando = new ExpandoObject();
        var dict = (IDictionary<string, object?>)expando;
        foreach (var (key, value) in parameters)
        {
            dict[key] = value;
        }

        if (dict.Count == 0)
        {
            dict["none"] = 0m; // RulesEngine cannot type an empty dynamic object
        }

        return expando;
    }

    private static string Format(object? value) => value switch
    {
        bool b => b ? "Sí" : "No",
        decimal d => d.ToString("0.##", Es),
        null => "Sin dato",
        _ => Convert.ToString(value, Es) ?? "",
    };
}

/// <summary>Loads every <c>rules/{regime}/v{date}.json</c> file.</summary>
public static class RuleSetLoader
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    public static IReadOnlyList<RuleSetDefinition> LoadDirectory(string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"No existe el directorio de reglas '{Path.GetFullPath(directory)}'.");
        }

        return [.. Directory.EnumerateFiles(directory, "v*.json", SearchOption.AllDirectories)
            .Select(file => JsonSerializer.Deserialize<RuleSetDefinition>(File.ReadAllText(file), Json)
                ?? throw new InvalidDataException($"Archivo de reglas vacío: {file}"))
            .OrderBy(s => s.Regime).ThenBy(s => s.ValidFrom)];
    }
}
