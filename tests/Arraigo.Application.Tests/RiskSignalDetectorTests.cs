using Arraigo.Application.Insights;
using Arraigo.Domain.Documents;

using FluentAssertions;

namespace Arraigo.Application.Tests;

public class RiskSignalDetectorTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();
    private static readonly RiskSignalOptions Options = new();
    private static readonly Dictionary<Guid, string> Names = new() { [A] = "Alfa", [B] = "Beta", [C] = "Gamma" };

    private static PayrollEmployee Sj(string cuil) => new(cuil, "Albardón", "San Juan");

    private static PayrollEmployee Mza(string cuil) => new(cuil, "Las Heras", "Mendoza");

    private static List<PayrollEmployee> Fill(int count, int seed, bool sanJuan) =>
        [.. Enumerable.Range(0, count).Select(i => sanJuan ? Sj($"20{seed + i:D8}1") : Mza($"20{seed + i:D8}1"))];

    private static List<RiskSignalDto> Detect(IReadOnlyList<PayrollInput>? payrolls = null, IReadOnlyList<SiteInput>? sites = null,
        IReadOnlyList<HistoryPoint>? history = null) =>
        RiskSignalDetector.Detect(payrolls ?? [], sites ?? [], history ?? [], Names, 80m, Options);

    [Fact]
    public void Employees_declared_in_San_Juan_here_and_elsewhere_there_raise_a_high_signal_with_the_effect_on_the_percentage()
    {
        // Alfa: 25 residents of 31 (80.65 %). 4 of those residents are Beta employees declared in Mendoza.
        var borrowed = new[] { "20300000011", "20300000021", "20300000031", "20300000041" };
        var alfa = new PayrollInput(A, "Alfa", "2026-11", [.. borrowed.Select(Sj), .. Fill(21, 100, true), .. Fill(6, 200, false)]);
        var beta = new PayrollInput(B, "Beta", "2026-11", [.. borrowed.Select(Mza), .. Fill(40, 300, false)]);

        var signals = Detect([alfa, beta]);

        var alfaSignal = signals.Single(s => s.SupplierId == A);
        alfaSignal.Level.Should().Be(SignalLevel.High);
        alfaSignal.Detail.Should().Be(
            "4 personas de la nómina 2026-11 también figuran en la de Beta (2026-11). 4 están declaradas con domicilio en San Juan en " +
            "esta nómina y en otra provincia en la otra. Sin ellas, el porcentaje de residentes pasaría de 80,65% a 67,74% (mínimo 80%).");
        alfaSignal.Evidence.Should().HaveCount(4).And.Contain(e => e.StartsWith("CUIL 20-30000001-1: San Juan (Albardón)"));

        // Beta does not gain anything from it: the mismatch is still worth a look, at a lower level.
        signals.Single(s => s.SupplierId == B).Level.Should().Be(SignalLevel.Medium);
    }

    [Fact]
    public void Shared_employees_with_matching_domiciles_are_a_low_signal()
    {
        var shared = Fill(3, 500, true);
        var signals = Detect([new(A, "Alfa", "2026-11", [.. shared, .. Fill(10, 600, true)]), new(B, "Beta", "2026-11", [.. shared])]);

        signals.Should().OnlyContain(s => s.Level == SignalLevel.Low && s.Kind == SignalKind.SharedEmployees);
    }

    [Fact]
    public void A_single_shared_employee_is_below_the_default_minimum()
    {
        var one = Fill(1, 700, true);
        Detect([new(A, "Alfa", "2026-11", one), new(B, "Beta", "2026-11", one)]).Should().BeEmpty();
    }

    [Fact]
    public void The_same_licensed_address_written_differently_is_detected()
    {
        var signals = Detect(sites:
        [
            new(A, "Alfa", "Calle 12 N° 450", "Capital", "San Juan"),
            new(B, "Beta", "calle 12 nº 450", "capital", "SAN JUAN"),
            new(C, "Gamma", "Calle 12 N° 451", "Capital", "San Juan"),
        ]);

        signals.Select(s => s.SupplierId).Should().BeEquivalentTo([A, B]);
        signals.Single(s => s.SupplierId == A).Related.Single().Name.Should().Be("Beta");
    }

    [Fact]
    public void Residents_jumping_over_the_minimum_with_the_same_headcount_are_reported_as_domicile_changes()
    {
        var signals = Detect(history:
        [
            new(A, "2026-05", 41, 29), // 70.73 %
            new(A, "2026-06", 41, 36), // 87.80 %
            new(A, "2026-07", 41, 36),
        ]);

        var signal = signals.Single();
        signal.Level.Should().Be(SignalLevel.Medium);
        signal.Detail.Should().Be(
            "Entre 2026-05 y 2026-06 los residentes en San Juan pasaron de 29 a 36 con la misma dotación (41 personas): son cambios " +
            "de domicilio declarados, no altas nuevas. El porcentaje subió de 70,73% a 87,8% y superó el mínimo de 80%.");
    }

    [Fact]
    public void A_jump_that_stays_above_or_below_the_minimum_is_not_reported()
    {
        Detect(history: [new(A, "2026-05", 10, 8), new(A, "2026-06", 10, 10)]).Should().BeEmpty();
        Detect(history: [new(A, "2026-05", 10, 1), new(A, "2026-06", 10, 5)]).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Av. Libertador Gral. San Martín N° 1200", "av libertador gral san martin 1200")]
    [InlineData("Ruta 40 Nro. 3", "ruta 40 3")]
    public void Normalizes_addresses(string input, string expected) => RiskSignalDetector.Normalize(input).Should().Be(expected);
}
