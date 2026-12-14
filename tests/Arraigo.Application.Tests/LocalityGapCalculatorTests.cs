using Arraigo.Application.Insights;
using Arraigo.Application.Rules;
using Arraigo.Domain;
using Arraigo.Domain.Locality;
using Arraigo.Infrastructure.Rules;

using FluentAssertions;

namespace Arraigo.Application.Tests;

public class LocalityGapCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);
    private static readonly RulesEngineEvaluator Evaluator = new(RuleSetLoader.LoadDirectory(TestPaths.RulesDirectory));
    private static readonly RuleSetDefinition SanJuan = RuleSetSelector.Select(Evaluator.RuleSets, Regime.SanJuan2827M, Today)!;

    private static LocalityFacts Facts(int residents, int total, decimal localCapital = 100m) => new()
    {
        ReprominRegistered = true,
        HasOperationalSiteInSanJuan = true,
        PaysIibbInSanJuan = true,
        ResidentEmployees = residents,
        TotalEmployees = total,
        ResidentEmployeesPct = PayrollSnapshot.Percentage(residents, total),
        LocalCapitalPct = localCapital,
        NationalCapitalPct = 100m,
        DomiciledInArgentina = true,
    };

    private static Evidence AllValid(string? evidence) =>
        Enum.TryParse<DocumentType>(evidence, out var type)
            ? new Evidence(EvidenceState.Valid, type)
            : new Evidence(evidence == EvidenceResolver.Profile ? EvidenceState.Declared : EvidenceState.Registry, null);

    private static async Task<RuleGapDto> Gap(LocalityFacts facts, string rule, Func<string?, Evidence>? evidence = null) =>
        (await LocalityGapCalculator.ComputeAsync(Evaluator, SanJuan, facts, Today, evidence ?? AllValid, CancellationToken.None))
        .Rules.Single(r => r.Rule == rule);

    [Fact]
    public async Task Counts_the_resident_hires_or_relocations_needed_to_reach_the_minimum()
    {
        // 21 of 31 = 67.74 %. Hiring: 40/50 = 80 % (39/49 = 79.59 %). Relocating: 25/31 = 80.65 % (24/31 = 77.42 %).
        var gap = await Gap(Facts(21, 31), "EmpleadosResidentes");

        gap.Passed.Should().BeFalse();
        gap.Actions[0].Should().Be(
            "Hoy la nómina tiene 21 de 31 personas con domicilio en San Juan. Para llegar al mínimo hacen falta 19 altas con domicilio " +
            "en San Juan, o que 4 personas de la nómina actual acrediten domicilio en San Juan.");
        gap.Actions.Should().HaveCount(2, "the rule's remedy from the JSON file follows the computed gap");
    }

    [Fact]
    public async Task Reports_the_margin_of_a_supplier_that_barely_passes()
    {
        // 25 of 31 = 80.65 %. One resident leaving: 24/30 = 80 % (passes); two: 23/29 = 79.31 %. One outsider hired: 25/32 = 78.13 %.
        var gap = await Gap(Facts(25, 31), "EmpleadosResidentes");

        gap.Passed.Should().BeTrue();
        gap.Actions.Should().BeEmpty();
        gap.Margin.Should().Be("Un alta con domicilio fuera de San Juan lo deja por debajo del mínimo. Admite hasta 1 baja de personal residente.");
        gap.AtLimit.Should().BeTrue();
    }

    [Fact]
    public async Task Exactly_at_the_minimum_has_no_room_either_way()
    {
        var gap = await Gap(Facts(8, 10), "EmpleadosResidentes");

        gap.Margin.Should().StartWith("Está en el límite");
        gap.AtLimit.Should().BeTrue();
    }

    [Fact]
    public async Task A_comfortable_margin_is_not_at_the_limit()
    {
        // 30 of 30: up to 7 outsiders (30/37 = 81.08 %) and 29 residents leaving (1/1 = 100 %).
        var gap = await Gap(Facts(30, 30), "EmpleadosResidentes");

        gap.Margin.Should().Be("Admite hasta 7 altas con domicilio fuera de San Juan. Admite hasta 29 bajas de personal residente.");
        gap.AtLimit.Should().BeFalse();
    }

    [Fact]
    public async Task A_missing_document_is_the_only_action_for_its_rule()
    {
        var gap = await Gap(Facts(0, 0), "EmpleadosResidentes",
            e => e == nameof(DocumentType.PayrollDeclaration) ? new Evidence(EvidenceState.Missing, DocumentType.PayrollDeclaration) : AllValid(e));

        gap.Evidence.Should().Be(EvidenceState.Missing);
        gap.Actions.Should().Equal("Falta cargar: DDJJ de nómina.");
    }

    [Fact]
    public async Task An_expired_document_says_when_it_expired()
    {
        var gap = await Gap(Facts(25, 31) with { HasOperationalSiteInSanJuan = false }, "EstablecimientoEnSanJuan",
            e => e == nameof(DocumentType.SiteLicense)
                ? new Evidence(EvidenceState.Expired, DocumentType.SiteLicense, new DateOnly(2026, 12, 2))
                : AllValid(e));

        gap.Actions.Should().Equal("Habilitación de establecimiento venció el 02/12/2026. Hay que subir una versión vigente.");
    }

    [Fact]
    public async Task Declared_capital_below_the_minimum_reports_the_missing_points_and_the_rule_remedy()
    {
        var gap = await Gap(Facts(30, 30, localCapital: 30m), "CapitalLocal");

        gap.Evidence.Should().Be(EvidenceState.Declared);
        gap.Actions[0].Should().Be("Faltan 21 puntos: hoy 30%, el mínimo es 51%.");
        gap.Actions[1].Should().StartWith("El porcentaje sale de lo declarado en Empresa.");
    }

    [Fact]
    public async Task A_failing_boolean_rule_with_valid_evidence_shows_the_remedy_from_the_rule_file()
    {
        var gap = await Gap(Facts(30, 30) with { PaysIibbInSanJuan = false }, "IibbEnSanJuan");

        gap.Actions.Should().Equal(SanJuan.Rules.Single(r => r.Name == "IibbEnSanJuan").Remedy);
    }

    [Fact]
    public async Task Gap_numbers_follow_a_different_threshold_without_code_changes()
    {
        var stricter = SanJuan with
        {
            Parameters = new Dictionary<string, decimal>(SanJuan.Parameters) { ["minResidentEmployeesPct"] = 90m },
        };

        var gap = (await LocalityGapCalculator.ComputeAsync(Evaluator, stricter, Facts(25, 31), Today, AllValid, CancellationToken.None))
            .Rules.Single(r => r.Rule == "EmpleadosResidentes");

        // 90 %: hiring 29 → 54/60 = 90 %; relocating 3 → 28/31 = 90.32 %.
        gap.Actions[0].Should().Contain("29 altas").And.Contain("3 personas");
    }
}
