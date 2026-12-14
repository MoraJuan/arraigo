using Arraigo.Application.Orders;
using Arraigo.Domain;

namespace Arraigo.Application.Dashboard;

public sealed record DashboardOrder(Guid SupplierId, DateOnly Date, decimal Amount, OrderType Type, string Currency = "ARS");

public sealed record DashboardSupplier(Guid Id, string Name, SupplierCategory? Category, string? Department, string? Province);

public sealed record EvaluationPoint(Guid SupplierId, Regime Regime, DateOnly ReferenceDate, DateTimeOffset EvaluatedAt, bool IsLocal);

public sealed record PayrollPoint(Guid SupplierId, string Period, int Total, int Residents);

public sealed record DashboardTargets(decimal SanJuanPct, decimal RigiPct, decimal EmploymentPct);

public sealed record DashboardInput(
    string ProjectDepartment,
    bool RigiAdhered,
    IReadOnlyList<DashboardOrder> Orders,
    IReadOnlyList<DashboardSupplier> Suppliers,
    IReadOnlyList<EvaluationPoint> Evaluations,
    IReadOnlyList<PayrollPoint> Payrolls,
    DashboardTargets Targets,
    string BaseCurrency = "ARS",
    IReadOnlyList<ExchangeRatePoint>? ExchangeRates = null);

public sealed record IndicatorDto(string Label, decimal? Value, decimal Target, decimal Numerator, decimal Denominator,
    bool MeetsTarget, string? Note);

public sealed record MonthlyPointDto(string Month, decimal? SanJuanPct, decimal? RigiPct, decimal Total);

public sealed record SupplierImpactDto(Guid SupplierId, string Name, decimal Amount, decimal SharePct, bool IsLocalSanJuan,
    bool IsLocalRigi);

public sealed record BreakdownDto(string Key, string Label, decimal Amount, decimal LocalAmount, decimal? LocalPct);

public sealed record DashboardResult(
    IndicatorDto SanJuan,
    IndicatorDto? Rigi,
    IndicatorDto Employment,
    IReadOnlyList<MonthlyPointDto> Monthly,
    IReadOnlyList<SupplierImpactDto> TopNonLocal,
    IReadOnlyList<BreakdownDto> ByCategory,
    IReadOnlyList<BreakdownDto> ByDepartment,
    IReadOnlyList<SupplierImpactDto> BySupplier);

/// <summary>Pure computation of the project dashboard (spec §8). Each order uses the evaluation in force on its date.</summary>
public static class DashboardCalculator
{
    private sealed record ScoredOrder(DashboardOrder Order, decimal BaseAmount, bool LocalSanJuan, bool LocalRigi)
    {
        public bool CountsForRigi => Order.Type is OrderType.Goods or OrderType.Works;
    }

    public static DashboardResult Calculate(DashboardInput input)
    {
        var baseCurrency = ExchangeRateService.NormalizeCurrency(input.BaseCurrency);
        var rates = input.ExchangeRates ?? [];
        var bySupplierEvals = input.Evaluations.ToLookup(e => e.SupplierId);
        var scored = input.Orders
            .Select(o =>
            {
                var (converted, _, _) = ExchangeRateService.Convert(o.Amount, o.Currency, baseCurrency, o.Date, rates);
                return new ScoredOrder(o, converted,
                    IsLocalAt(bySupplierEvals[o.SupplierId], o.SupplierId, Regime.SanJuan2827M, o.Date),
                    IsLocalAt(bySupplierEvals[o.SupplierId], o.SupplierId, Regime.Rigi, o.Date));
            })
            .ToList();
        var suppliers = input.Suppliers.ToDictionary(s => s.Id);
        var total = scored.Sum(s => s.BaseAmount);

        return new DashboardResult(
            SanJuan: SanJuanIndicator(scored, input.Targets.SanJuanPct),
            Rigi: input.RigiAdhered ? RigiIndicator(scored, input.Targets.RigiPct) : null,
            Employment: EmploymentIndicator(input, scored),
            Monthly: [.. scored.GroupBy(s => s.Order.Date.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture))
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new MonthlyPointDto(g.Key, SanJuanIndicator([.. g], 0).Value, RigiIndicator([.. g], 0).Value,
                    g.Sum(s => s.BaseAmount)))],
            TopNonLocal: [.. scored.Where(s => !s.LocalSanJuan)
                .GroupBy(s => s.Order.SupplierId)
                .Select(g => Impact(g.Key, g.Sum(s => s.BaseAmount), total, suppliers, scored))
                .OrderByDescending(i => i.Amount)
                .Take(5)],
            ByCategory: [.. scored.GroupBy(s => suppliers.GetValueOrDefault(s.Order.SupplierId)?.Category?.ToString() ?? "SinCategoria")
                .Select(g => Breakdown(g.Key, CategoryLabel(g.Key), [.. g]))
                .OrderByDescending(b => b.Amount)],
            ByDepartment: [.. scored.GroupBy(s => DepartmentKey(suppliers.GetValueOrDefault(s.Order.SupplierId), input.ProjectDepartment))
                .Select(g => Breakdown(g.Key, DepartmentLabel(g.Key, input.ProjectDepartment), [.. g]))
                .OrderBy(b => DepartmentOrder(b.Key))],
            BySupplier: [.. scored.GroupBy(s => s.Order.SupplierId)
                .Select(g => Impact(g.Key, g.Sum(s => s.BaseAmount), total, suppliers, scored))
                .OrderByDescending(i => i.Amount)]);
    }

    /// <summary>Latest evaluation of the supplier for the regime whose reference date is on or before <paramref name="date"/>.</summary>
    public static bool IsLocalAt(IEnumerable<EvaluationPoint> evaluations, Guid supplierId, Regime regime, DateOnly date) =>
        evaluations
            .Where(e => e.SupplierId == supplierId && e.Regime == regime && e.ReferenceDate <= date)
            .OrderByDescending(e => e.ReferenceDate).ThenByDescending(e => e.EvaluatedAt)
            .FirstOrDefault()?.IsLocal ?? false;

    private static IndicatorDto SanJuanIndicator(List<ScoredOrder> orders, decimal target)
    {
        var numerator = orders.Where(s => s.LocalSanJuan).Sum(s => s.BaseAmount);
        var denominator = orders.Sum(s => s.BaseAmount);
        return Indicator("Compras a proveedores locales de San Juan", numerator, denominator, target, null);
    }

    private static IndicatorDto RigiIndicator(List<ScoredOrder> orders, decimal target)
    {
        var rigi = orders.Where(s => s.CountsForRigi).ToList();
        return Indicator("Bienes y obras a proveedores locales (RIGI)", rigi.Where(s => s.LocalRigi).Sum(s => s.BaseAmount),
            rigi.Sum(s => s.BaseAmount), target, "Las órdenes de servicios no entran en el cálculo del RIGI.");
    }

    private static IndicatorDto EmploymentIndicator(DashboardInput input, List<ScoredOrder> orders)
    {
        var withOrders = orders.Select(s => s.Order.SupplierId).ToHashSet();
        var latest = input.Payrolls
            .Where(p => withOrders.Contains(p.SupplierId))
            .GroupBy(p => p.SupplierId)
            .Select(g => g.MaxBy(p => p.Period)!)
            .ToList();

        return Indicator("Empleo local", latest.Sum(p => p.Residents), latest.Sum(p => p.Total), input.Targets.EmploymentPct,
            "Indicador estimado según nóminas de proveedores (último período declarado).");
    }

    private static IndicatorDto Indicator(string label, decimal numerator, decimal denominator, decimal target, string? note)
    {
        var value = Pct(numerator, denominator);
        return new IndicatorDto(label, value, target, numerator, denominator, value >= target, note);
    }

    private static decimal? Pct(decimal numerator, decimal denominator) =>
        denominator == 0 ? null : Math.Round(100m * numerator / denominator, 2, MidpointRounding.AwayFromZero);

    private static SupplierImpactDto Impact(Guid id, decimal amount, decimal total, Dictionary<Guid, DashboardSupplier> suppliers,
        List<ScoredOrder> scored)
    {
        var last = scored.Where(s => s.Order.SupplierId == id).MaxBy(s => s.Order.Date)!;
        return new SupplierImpactDto(id, suppliers.GetValueOrDefault(id)?.Name ?? "Proveedor desconocido", amount,
            Pct(amount, total) ?? 0, last.LocalSanJuan, last.LocalRigi);
    }

    private static BreakdownDto Breakdown(string key, string label, List<ScoredOrder> orders)
    {
        var amount = orders.Sum(s => s.BaseAmount);
        var local = orders.Where(s => s.LocalSanJuan).Sum(s => s.BaseAmount);
        return new BreakdownDto(key, label, amount, local, Pct(local, amount));
    }

    private static string DepartmentKey(DashboardSupplier? supplier, string projectDepartment) =>
        supplier is null || !Domain.Common.Provinces.IsSanJuan(supplier.Province) ? "fuera"
        : string.Equals(supplier.Department, projectDepartment, StringComparison.OrdinalIgnoreCase) ? "comunidad"
        : "resto-san-juan";

    private static string DepartmentLabel(string key, string projectDepartment) => key switch
    {
        "comunidad" => $"Comunidad ({projectDepartment})",
        "resto-san-juan" => "Resto de San Juan",
        _ => "Fuera de San Juan",
    };

    private static int DepartmentOrder(string key) => key switch { "comunidad" => 0, "resto-san-juan" => 1, _ => 2 };

    private static string CategoryLabel(string key) => key switch
    {
        nameof(SupplierCategory.Industrial) => "Industrial",
        nameof(SupplierCategory.Commercial) => "Comercial",
        nameof(SupplierCategory.Services) => "Servicios",
        _ => "Sin categoría",
    };
}
