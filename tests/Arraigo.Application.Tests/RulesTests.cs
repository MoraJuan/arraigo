using Arraigo.Application.Rules;
using Arraigo.Domain;
using Arraigo.Domain.Locality;
using Arraigo.Infrastructure.Rules;

using FluentAssertions;

namespace Arraigo.Application.Tests;

public class RulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);
    private static readonly IReadOnlyList<RuleSetDefinition> Sets = RuleSetLoader.LoadDirectory(TestPaths.RulesDirectory);
    private static readonly RulesEngineEvaluator Evaluator = new(Sets);

    private static readonly LocalityFacts FullyLocal = new()
    {
        ReprominRegistered = true,
        HasOperationalSiteInSanJuan = true,
        PaysIibbInSanJuan = true,
        ResidentEmployeesPct = 92m,
        LocalCapitalPct = 100m,
        NationalCapitalPct = 100m,
        DomiciledInArgentina = true,
    };

    private static Task<RuleEvaluationResult> SanJuan(LocalityFacts facts, DateOnly? date = null) =>
        Evaluator.EvaluateAsync(Regime.SanJuan2827M, facts, date ?? Today);

    // ---- version selection -----------------------------------------------------------------

    [Fact]
    public void Loads_all_versioned_rule_files()
    {
        Sets.Select(s => (s.Regime, s.Version)).Should().Contain(
        [
            (Regime.SanJuan2827M, "2026-12-02"), (Regime.SanJuan2827M, "2025-01-01"),
            (Regime.Rigi, "2026-11-16"), (Regime.Rigi, "2024-08-22"),
        ]);
    }

    [Theory]
    [InlineData("2026-12-01", "2025-01-01")]
    [InlineData("2026-12-02", "2026-12-02")]
    [InlineData("2027-06-30", "2026-12-02")]
    public void Selects_the_version_in_force_on_the_reference_date(string date, string expected) =>
        RuleSetSelector.Select(Sets, Regime.SanJuan2827M, DateOnly.Parse(date))!.Version.Should().Be(expected);

    [Fact]
    public void Returns_null_before_the_first_version() =>
        RuleSetSelector.Select(Sets, Regime.Rigi, new DateOnly(2020, 1, 1)).Should().BeNull();

    [Fact]
    public void A_future_version_does_not_change_evaluations_of_earlier_dates()
    {
        var current = RuleSetSelector.Select(Sets, Regime.SanJuan2827M, Today)!;
        var future = current with
        {
            Version = "2027-03-01",
            ValidFrom = new(2027, 3, 1),
            Parameters = new Dictionary<string, decimal>
            {
                ["minResidentEmployeesPct"] = 95,
                ["minLocalCapitalPct"] = 51,
            }
        };
        var withFuture = Sets.Append(future).ToList();

        RuleSetSelector.Select(withFuture, Regime.SanJuan2827M, Today)!.Version.Should().Be("2026-12-02");
        RuleSetSelector.Select(withFuture, Regime.SanJuan2827M, new(2027, 3, 1))!.Version.Should().Be("2027-03-01");
    }

    // ---- San Juan ----------------------------------------------------------------------------

    [Fact]
    public async Task Fully_local_supplier_is_local_for_San_Juan()
    {
        var result = await SanJuan(FullyLocal);

        result.IsLocal.Should().BeTrue();
        result.RuleSet.Version.Should().Be("2026-12-02");
        result.Outcomes.Should().HaveCount(5).And.OnlyContain(o => o.Passed);
    }

    [Theory]
    [InlineData(80.00, true)]
    [InlineData(79.99, false)]
    public async Task Resident_employees_threshold_is_inclusive_at_80(decimal pct, bool passes)
    {
        var outcome = (await SanJuan(FullyLocal with { ResidentEmployeesPct = pct })).Outcomes
            .Single(o => o.Rule == "EmpleadosResidentes");

        outcome.Passed.Should().Be(passes);
        outcome.Required.Should().Be("80");
    }

    [Theory]
    [InlineData(51.00, true)]
    [InlineData(50.99, false)]
    public async Task Local_capital_threshold_is_inclusive_at_51(decimal pct, bool passes) =>
        (await SanJuan(FullyLocal with { LocalCapitalPct = pct })).Outcomes
            .Single(o => o.Rule == "CapitalLocal").Passed.Should().Be(passes);

    [Fact]
    public async Task Failure_message_explains_observed_versus_required()
    {
        var result = await SanJuan(FullyLocal with { ResidentEmployeesPct = 64m });

        result.IsLocal.Should().BeFalse();
        var outcome = result.Outcomes.Single(o => !o.Passed);
        outcome.Observed.Should().Be("64");
        outcome.Message.Should().Be("64% de empleados residentes en San Juan (mínimo 80%).");
    }

    [Fact]
    public async Task Facade_supplier_fails_site_iibb_and_residents()
    {
        var facade = FullyLocal with { HasOperationalSiteInSanJuan = false, ResidentEmployeesPct = 10m };

        (await SanJuan(facade)).Outcomes.Where(o => !o.Passed).Select(o => o.Rule)
            .Should().BeEquivalentTo("EstablecimientoEnSanJuan", "EmpleadosResidentes");
    }

    [Fact]
    public async Task Boolean_rules_render_yes_no()
    {
        var outcome = (await SanJuan(FullyLocal with { ReprominRegistered = false })).Outcomes.Single(o => o.Rule == "ReprominVigente");

        outcome.Observed.Should().Be("No");
        outcome.Required.Should().Be("Sí");
        outcome.Unit.Should().BeNull();
    }

    [Fact]
    public async Task Percentage_rules_carry_their_unit_so_the_ui_can_draw_a_bar()
    {
        var outcome = (await SanJuan(FullyLocal)).Outcomes.Single(o => o.Rule == "EmpleadosResidentes");

        outcome.Unit.Should().Be("%");
    }

    // ---- RIGI ----------------------------------------------------------------------------------

    [Fact]
    public async Task Rigi_only_requires_argentine_domicile_since_decree_1366()
    {
        var foreignOwned = FullyLocal with { NationalCapitalPct = 0m, HasOperationalSiteInSanJuan = false };

        var result = await Evaluator.EvaluateAsync(Regime.Rigi, foreignOwned, Today);

        result.IsLocal.Should().BeTrue();
        result.RuleSet.Version.Should().Be("2026-11-16");
    }

    [Fact]
    public async Task Rigi_required_national_capital_before_decree_1366()
    {
        var foreignOwned = FullyLocal with { NationalCapitalPct = 0m };

        (await Evaluator.EvaluateAsync(Regime.Rigi, foreignOwned, new DateOnly(2026, 6, 1))).IsLocal.Should().BeFalse();
    }

    [Fact]
    public async Task Rigi_rejects_supplier_without_argentine_domicile() =>
        (await Evaluator.EvaluateAsync(Regime.Rigi, FullyLocal with { DomiciledInArgentina = false }, Today))
            .IsLocal.Should().BeFalse();

    [Fact]
    public async Task Evaluating_before_any_version_throws()
    {
        var act = () => Evaluator.EvaluateAsync(Regime.Rigi, FullyLocal, new DateOnly(2020, 1, 1));
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*vigente*");
    }
}
