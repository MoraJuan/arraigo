using System.Net;
using System.Net.Http.Json;

using Arraigo.Application;
using Arraigo.Application.Insights;
using Arraigo.Domain;
using Arraigo.Domain.Documents;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Api.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class InsightsApiTests(ApiFactory api)
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiFactory.Json;

    private static string UniqueCuil() => "20" + Random.Shared.NextInt64(10_000_000, 99_999_999) + "1";

    /// <summary>A local supplier whose payroll is replaced by <paramref name="payroll"/>.</summary>
    private async Task<(HttpClient Client, Guid Id)> LocalSupplierAsync(IReadOnlyList<PayrollEmployee> payroll)
    {
        var (client, id, cuit) = await api.NewSupplierAsync();
        (await client.PutAsJsonAsync("/api/v1/me/proveedor", new
        {
            legalName = $"Insights {id:N}",
            operationalSiteType = "Workshop",
            category = "Industrial",
            localCapitalPct = 100,
            nationalCapitalPct = 100,
        }, Json)).EnsureSuccessStatusCode();

        foreach (var (type, data) in api.LocalDocuments(cuit, employees: payroll.Count, residents: payroll.Count))
        {
            var content = type == DocumentType.PayrollDeclaration
                ? new PayrollDeclarationData(cuit, ((PayrollDeclarationData)data).Period, payroll)
                : data;
            (await ApiFactory.UploadAsync(client, type, api.DemoPdf(content))).StatusCode.Should().Be(HttpStatusCode.Created);
        }

        return (client, id);
    }

    private static List<PayrollEmployee> Payroll(int residents, int others) =>
    [
        .. Enumerable.Range(0, residents).Select(_ => new PayrollEmployee(UniqueCuil(), "Iglesia", "San Juan")),
        .. Enumerable.Range(0, others).Select(_ => new PayrollEmployee(UniqueCuil(), "Las Heras", "Mendoza")),
    ];

    [Fact]
    public async Task Supplier_sees_its_gap_with_the_margin_left_over_the_minimum()
    {
        var (client, _) = await LocalSupplierAsync(Payroll(8, 2));

        var gaps = await client.GetFromJsonAsync<List<RegimeGapDto>>("/api/v1/me/brecha", Json);

        var sanJuan = gaps!.Single(g => g.Regime == Regime.SanJuan2827M);
        sanJuan.IsLocal.Should().BeTrue();
        sanJuan.Rules.Single(r => r.Rule == "EmpleadosResidentes").Margin.Should().StartWith("Está en el límite");
        gaps!.Single(g => g.Regime == Regime.Rigi).IsLocal.Should().BeTrue();
    }

    [Fact]
    public async Task A_supplier_without_documents_gets_one_upload_action_per_missing_document()
    {
        var (client, _, _) = await api.NewSupplierAsync();

        var sanJuan = (await client.GetFromJsonAsync<List<RegimeGapDto>>("/api/v1/me/brecha", Json))!
            .Single(g => g.Regime == Regime.SanJuan2827M);

        sanJuan.Rules.Single(r => r.Rule == "EmpleadosResidentes").Actions.Should().Equal("Falta cargar: DDJJ de nómina.");
        sanJuan.Rules.Single(r => r.Rule == "IibbEnSanJuan").Evidence.Should().Be(EvidenceState.Missing);
    }

    [Fact]
    public async Task Mining_company_can_read_a_supplier_gap_but_not_risk_signals()
    {
        var (_, supplierId) = await LocalSupplierAsync(Payroll(5, 0));
        var mining = await api.UserClientAsync(Roles.Mining, await api.NewMiningCompanyAsync());

        (await mining.GetAsync($"/api/v1/proveedores/{supplierId}/brecha")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await mining.GetAsync($"/api/v1/proveedores/{supplierId}/senales")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await mining.PostAsJsonAsync("/api/v1/reglas/simulaciones", new { regime = "SanJuan2827M" }, Json))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Employees_borrowed_from_another_supplier_raise_a_high_signal_for_the_one_that_counts_them_as_residents()
    {
        var borrowed = Enumerable.Range(0, 3).Select(_ => UniqueCuil()).ToList();
        var (_, borrower) = await LocalSupplierAsync(
            [.. borrowed.Select(c => new PayrollEmployee(c, "Albardón", "San Juan")), .. Payroll(9, 0)]);
        var (_, lender) = await LocalSupplierAsync(
            [.. borrowed.Select(c => new PayrollEmployee(c, "Godoy Cruz", "Mendoza")), .. Payroll(0, 5)]);
        var admin = await api.UserClientAsync(Roles.Admin);

        var signals = await admin.GetFromJsonAsync<List<RiskSignalDto>>($"/api/v1/proveedores/{borrower}/senales", Json);

        var signal = signals!.Single(s => s.Kind == SignalKind.SharedEmployees && s.Related.Any(r => r.Id == lender));
        signal.Level.Should().Be(SignalLevel.High);
        signal.Detail.Should().Contain("pasaría de 100% a 75%");
        signal.Evidence.Should().HaveCount(3);
    }

    [Fact]
    public async Task Simulation_reports_who_loses_the_condition_and_does_not_touch_stored_evaluations()
    {
        var (_, supplierId) = await LocalSupplierAsync(Payroll(9, 1));
        var admin = await api.UserClientAsync(Roles.Admin);
        var storedBefore = 0;
        await api.WithDbAsync(async db => storedBefore = await db.Evaluations.CountAsync());

        var response = await admin.PostAsJsonAsync("/api/v1/reglas/simulaciones",
            new { regime = "SanJuan2827M", parameters = new Dictionary<string, decimal> { ["minResidentEmployeesPct"] = 95 } }, Json);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SimulationResultDto>(Json);
        var changed = result!.Changed.Single(c => c.SupplierId == supplierId);
        changed.LocalInForce.Should().BeTrue();
        changed.LocalInScenario.Should().BeFalse();
        changed.Reasons.Should().Equal("90% de empleados residentes en San Juan (mínimo 95%).");
        result.Parameters.Single(p => p.Name == "minResidentEmployeesPct").InForce.Should().Be(80m);
        result.LocalInScenario.Should().BeLessThan(result.LocalInForce);

        await api.WithDbAsync(async db => (await db.Evaluations.CountAsync()).Should().Be(storedBefore));
    }

    [Fact]
    public async Task Simulation_rejects_unknown_parameters_and_out_of_range_percentages()
    {
        var admin = await api.UserClientAsync(Roles.Admin);

        var response = await admin.PostAsJsonAsync("/api/v1/reglas/simulaciones", new
        {
            regime = "SanJuan2827M",
            parameters = new Dictionary<string, decimal> { ["inventado"] = 1, ["minLocalCapitalPct"] = 120 },
            disabledRules = new[] { "NoExiste" },
        }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("inventado").And.Contain("entre 0 y 100").And.Contain("NoExiste");
    }
}
