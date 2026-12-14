using Arraigo.Application.Dashboard;
using Arraigo.Application.Orders;
using Arraigo.Domain;

using FluentAssertions;

namespace Arraigo.Application.Tests;

/// <summary>
/// Hand-computed scenario (project in Iglesia, adhered to RIGI):
///
///   Supplier A  Iglesia / San Juan   local SJ + RIGI all year           Industrial  payroll 10 total, 9 residents
///   Supplier B  Capital / San Juan   local RIGI; local SJ only from Mar  Commercial  payroll 20 total, 10 residents
///   Supplier C  Mendoza              local RIGI only                     Services    payroll 10 total, 1 resident
///
///   Orders: A Jan Goods 100 · B Jan Works 200 · B Mar Goods 300 · C Feb Services 400 · C Mar Goods 100
///   Total 1100.
///   SJ local:   A 100 + B(Mar) 300 = 400 → 400 / 1100 = 36.36 %
///   RIGI (Goods+Works only): denominator 100+200+300+100 = 700, all RIGI-local → 100 %
///   Employment: (9+10+1) / (10+20+10) = 20 / 40 = 50 %
/// </summary>
public class DashboardCalculatorTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();

    private static DashboardInput Scenario() => new(
        ProjectDepartment: "Iglesia",
        RigiAdhered: true,
        Orders:
        [
            new(A, new(2026, 1, 10), 100, OrderType.Goods),
            new(B, new(2026, 1, 20), 200, OrderType.Works),
            new(B, new(2026, 3, 5), 300, OrderType.Goods),
            new(C, new(2026, 2, 15), 400, OrderType.Services),
            new(C, new(2026, 3, 25), 100, OrderType.Goods),
        ],
        Suppliers:
        [
            new(A, "Talleres Iglesia", SupplierCategory.Industrial, "Iglesia", "San Juan"),
            new(B, "Comercial Capital", SupplierCategory.Commercial, "Capital", "San Juan"),
            new(C, "Servicios Cuyo", SupplierCategory.Services, "Godoy Cruz", "Mendoza"),
        ],
        Evaluations:
        [
            Eval(A, Regime.SanJuan2827M, new(2026, 1, 1), true), Eval(A, Regime.Rigi, new(2026, 1, 1), true),
            Eval(B, Regime.SanJuan2827M, new(2026, 1, 1), false), Eval(B, Regime.SanJuan2827M, new(2026, 3, 1), true),
            Eval(B, Regime.Rigi, new(2026, 1, 1), true),
            Eval(C, Regime.SanJuan2827M, new(2026, 1, 1), false), Eval(C, Regime.Rigi, new(2026, 1, 1), true),
        ],
        Payrolls:
        [
            new(A, "2026-02", 8, 8), new(A, "2026-03", 10, 9),
            new(B, "2026-03", 20, 10),
            new(C, "2026-03", 10, 1),
        ],
        Targets: new(60, 20, 80));

    private static EvaluationPoint Eval(Guid id, Regime regime, DateOnly date, bool local) =>
        new(id, regime, date, new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue)), local);

    [Fact]
    public void San_Juan_share_matches_manual_calculation()
    {
        var result = DashboardCalculator.Calculate(Scenario());

        result.SanJuan.Numerator.Should().Be(400);
        result.SanJuan.Denominator.Should().Be(1100);
        result.SanJuan.Value.Should().Be(36.36m);
        result.SanJuan.Target.Should().Be(60);
        result.SanJuan.MeetsTarget.Should().BeFalse();
    }

    [Fact]
    public void Rigi_share_excludes_services_from_the_denominator()
    {
        var rigi = DashboardCalculator.Calculate(Scenario()).Rigi!;

        rigi.Denominator.Should().Be(700);
        rigi.Numerator.Should().Be(700);
        rigi.Value.Should().Be(100m);
        rigi.MeetsTarget.Should().BeTrue();
    }

    [Fact]
    public void Rigi_indicator_is_absent_for_projects_not_adhered() =>
        DashboardCalculator.Calculate(Scenario() with { RigiAdhered = false }).Rigi.Should().BeNull();

    [Fact]
    public void Employment_uses_latest_payroll_of_suppliers_with_orders()
    {
        var employment = DashboardCalculator.Calculate(Scenario()).Employment;

        employment.Numerator.Should().Be(20);
        employment.Denominator.Should().Be(40);
        employment.Value.Should().Be(50m);
        employment.Note.Should().Contain("estimado");
    }

    [Fact]
    public void Each_order_uses_the_evaluation_in_force_on_its_date()
    {
        var evals = Scenario().Evaluations;

        DashboardCalculator.IsLocalAt(evals, B, Regime.SanJuan2827M, new(2026, 2, 28)).Should().BeFalse();
        DashboardCalculator.IsLocalAt(evals, B, Regime.SanJuan2827M, new(2026, 3, 1)).Should().BeTrue();
        DashboardCalculator.IsLocalAt(evals, B, Regime.SanJuan2827M, new(2025, 12, 31)).Should().BeFalse("no evaluation yet");
    }

    [Fact]
    public void Monthly_evolution_has_one_point_per_month()
    {
        var monthly = DashboardCalculator.Calculate(Scenario()).Monthly;

        monthly.Select(m => m.Month).Should().Equal("2026-01", "2026-02", "2026-03");
        monthly[0].SanJuanPct.Should().Be(33.33m); // 100 / 300
        monthly[1].SanJuanPct.Should().Be(0m);     // 0 / 400
        monthly[1].RigiPct.Should().BeNull();      // only services in February
        monthly[2].SanJuanPct.Should().Be(75m);    // 300 / 400
    }

    [Fact]
    public void Top_non_local_lists_suppliers_that_pull_the_share_down()
    {
        var top = DashboardCalculator.Calculate(Scenario()).TopNonLocal;

        top.Select(t => t.Name).Should().Equal("Servicios Cuyo", "Comercial Capital");
        top[0].Amount.Should().Be(500);
        top[0].SharePct.Should().Be(45.45m); // 500 / 1100
        top[1].Amount.Should().Be(200);      // only B's January order was non-local
    }

    [Fact]
    public void Department_breakdown_separates_community_rest_of_province_and_outside()
    {
        var byDept = DashboardCalculator.Calculate(Scenario()).ByDepartment.ToDictionary(b => b.Key);

        byDept["comunidad"].Amount.Should().Be(100);
        byDept["comunidad"].Label.Should().Contain("Iglesia");
        byDept["resto-san-juan"].Amount.Should().Be(500);
        byDept["resto-san-juan"].LocalAmount.Should().Be(300);
        byDept["fuera"].Amount.Should().Be(500);
    }

    [Fact]
    public void Category_breakdown_sums_amounts()
    {
        var byCategory = DashboardCalculator.Calculate(Scenario()).ByCategory.ToDictionary(b => b.Key);

        byCategory["Industrial"].LocalPct.Should().Be(100m);
        byCategory["Commercial"].Amount.Should().Be(500);
        byCategory["Commercial"].LocalPct.Should().Be(60m);
        byCategory["Services"].LocalPct.Should().Be(0m);
    }

    [Fact]
    public void Empty_period_has_null_values()
    {
        var result = DashboardCalculator.Calculate(Scenario() with { Orders = [] });

        result.SanJuan.Value.Should().BeNull();
        result.Employment.Value.Should().BeNull();
        result.Monthly.Should().BeEmpty();
    }

    [Fact]
    public void Mixed_ars_and_usd_orders_convert_with_rate_effective_on_order_date()
    {
        var rates = new List<ExchangeRatePoint>
        {
            new("USD", new(2026, 1, 1), 1000m),
            new("USD", new(2026, 3, 1), 1200m),
        };
        var input = Scenario() with
        {
            Orders =
            [
                new(A, new(2026, 1, 10), 100_000m, OrderType.Goods, "ARS"),   // local SJ: 100,000 ARS
                new(B, new(2026, 3, 5), 250m, OrderType.Goods, "USD"),        // local SJ: 250 * 1200 = 300,000 ARS
                new(C, new(2026, 2, 15), 100m, OrderType.Goods, "USD"),       // non-local SJ: 100 * 1000 = 100,000 ARS
            ],
            BaseCurrency = "ARS",
            ExchangeRates = rates,
        };

        var inArs = DashboardCalculator.Calculate(input);
        inArs.SanJuan.Numerator.Should().Be(400_000m);
        inArs.SanJuan.Denominator.Should().Be(500_000m);
        inArs.SanJuan.Value.Should().Be(80m);

        var inUsd = DashboardCalculator.Calculate(input with { BaseCurrency = "USD" });
        // A: 100,000 / 1000 = 100 USD; B: 250 USD; C: 100 USD → 350 / 450 = 77.78%
        inUsd.SanJuan.Numerator.Should().Be(350m);
        inUsd.SanJuan.Denominator.Should().Be(450m);
        inUsd.SanJuan.Value.Should().Be(77.78m);
    }
}
