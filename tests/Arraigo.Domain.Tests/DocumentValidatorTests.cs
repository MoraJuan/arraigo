using Arraigo.Domain.Common;
using Arraigo.Domain.Documents;

using FluentAssertions;

namespace Arraigo.Domain.Tests;

public class DocumentValidatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 14); // last closed period: 2026-11
    private const string SupplierCuit = "30712345671";
    private static readonly ValidationOptions Options = new();

    // ---- builders -------------------------------------------------------------------------

    private static DocumentInput Doc(DocumentType type, DocumentData data, Dictionary<string, double>? confidence = null) =>
        new(Guid.NewGuid(), type, data, confidence ?? []);

    private static DocumentInput Arca(string cuit = SupplierCuit, DateOnly? issued = null) =>
        Doc(DocumentType.ArcaCertificate,
            new ArcaCertificateData(cuit, "Demo SRL", "San Juan", "Capital", "San Juan", ["Mantenimiento"], issued ?? new(2026, 12, 1)));

    private static DocumentInput F931(string period = "2026-11", int employees = 10, string cuit = SupplierCuit) =>
        Doc(DocumentType.F931, new F931Data(cuit, period, employees));

    private static DocumentInput Payroll(string period = "2026-11", int employees = 10, string cuit = SupplierCuit) =>
        Doc(DocumentType.PayrollDeclaration, new PayrollDeclarationData(cuit, period,
            [.. Enumerable.Range(0, employees).Select(i => new PayrollEmployee($"20-{i:D8}-0", "Capital", "San Juan"))]));

    private static DocumentInput Art(int covered = 12, DateOnly? validTo = null, string cuit = SupplierCuit) =>
        Doc(DocumentType.ArtCertificate, new ArtCertificateData(cuit, "ART Demo", new(2026, 1, 1), validTo ?? new(2027, 6, 30), covered));

    private static DocumentInput Iibb(string cuit = SupplierCuit) =>
        Doc(DocumentType.IibbCertificate, new IibbCertificateData(cuit, IibbJurisdiction.SanJuanLocal, "San Juan", new(2026, 3, 1)));

    private static DocumentInput License(DateOnly? expires = null) =>
        Doc(DocumentType.SiteLicense, new SiteLicenseData(SupplierCuit, "Calle 5 123", "Rivadavia", "Rivadavia", "San Juan",
            SiteType.Workshop, "Rivadavia", expires ?? new(2027, 12, 31)));

    private static List<DocumentInput> CoherentSet() => [Arca(), F931(), Payroll(), Art(), Iibb(), License()];

    private static IReadOnlyList<ValidationFinding> Run(IReadOnlyList<DocumentInput> docs, ValidationOptions? options = null) =>
        DocumentValidator.Validate(Cuit.Create(SupplierCuit), docs, Today, options ?? Options);

    // ---- tests ----------------------------------------------------------------------------

    [Fact]
    public void Coherent_set_has_no_findings() => Run(CoherentSet()).Should().BeEmpty();

    [Fact]
    public void Invalid_check_digit_is_reported_as_CUIT_INVALIDO()
    {
        var bad = Iibb(cuit: "30712345670");
        var findings = Run([.. CoherentSet().Where(d => d.Type != DocumentType.IibbCertificate), bad]);

        findings.Should().ContainSingle(f => f.Code == FindingCodes.CuitInvalid)
            .Which.Should().Match<ValidationFinding>(f => f.Severity == Severity.Error && f.DocumentIds.Single() == bad.Id);
    }

    [Fact]
    public void Different_valid_cuit_is_reported_as_CUIT_NO_COINCIDE()
    {
        var other = F931(cuit: "20123456786");
        var findings = Run([.. CoherentSet().Where(d => d.Type != DocumentType.F931), other]);

        var finding = findings.Should().ContainSingle(f => f.Code == FindingCodes.CuitMismatch).Subject;
        finding.Severity.Should().Be(Severity.Error);
        finding.DocumentIds.Should().Contain(other.Id);
        finding.Message.Should().Contain("20-12345678-6");
    }

    [Fact]
    public void Expired_ART_is_reported_as_DOC_VENCIDO()
    {
        var art = Art(validTo: new(2026, 12, 13));
        var findings = Run([.. CoherentSet().Where(d => d.Type != DocumentType.ArtCertificate), art]);

        findings.Should().ContainSingle(f => f.Code == FindingCodes.Expired && f.DocumentIds.Contains(art.Id))
            .Which.Severity.Should().Be(Severity.Error);
    }

    [Fact]
    public void Document_valid_through_today_is_not_expired()
    {
        var art = Art(validTo: Today.AddDays(20));
        Run([.. CoherentSet().Where(d => d.Type != DocumentType.ArtCertificate), art]).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(15, true)]
    [InlineData(16, false)]
    public void Document_expiring_within_15_days_is_DOC_POR_VENCER(int daysLeft, bool expected)
    {
        var license = License(expires: Today.AddDays(daysLeft));
        var findings = Run([.. CoherentSet().Where(d => d.Type != DocumentType.SiteLicense), license]);

        findings.Any(f => f.Code == FindingCodes.ExpiringSoon && f.Severity == Severity.Warning).Should().Be(expected);
        findings.Should().NotContain(f => f.Code == FindingCodes.Expired);
    }

    [Fact]
    public void ARCA_certificate_expires_30_days_after_issue()
    {
        var arca = Arca(issued: Today.AddDays(-31));
        Run([.. CoherentSet().Where(d => d.Type != DocumentType.ArcaCertificate), arca])
            .Should().Contain(f => f.Code == FindingCodes.Expired && f.DocumentIds.Contains(arca.Id));
    }

    [Fact]
    public void F931_older_than_previous_closed_period_is_expired()
    {
        var f931 = F931(period: "2026-09");
        var payroll = Payroll(period: "2026-09");
        var findings = Run([Arca(), f931, payroll, Art(), Iibb(), License()]);

        findings.Should().Contain(f => f.Code == FindingCodes.Expired && f.DocumentIds.Contains(f931.Id));
    }

    [Fact]
    public void Payroll_count_differing_from_F931_is_NOMINA_NO_COINCIDE()
    {
        var findings = Run([Arca(), F931(employees: 10), Payroll(employees: 8), Art(), Iibb(), License()]);

        findings.Should().ContainSingle(f => f.Code == FindingCodes.PayrollMismatch)
            .Which.Message.Should().Contain("8").And.Contain("10");
    }

    [Fact]
    public void Payroll_difference_within_tolerance_is_accepted()
    {
        Run([Arca(), F931(employees: 10), Payroll(employees: 9), Art(), Iibb(), License()], Options with { PayrollTolerance = 1 })
            .Should().NotContain(f => f.Code == FindingCodes.PayrollMismatch);
    }

    [Fact]
    public void ART_covering_fewer_workers_than_F931_is_ART_INSUFICIENTE()
    {
        Run([Arca(), F931(employees: 10), Payroll(employees: 10), Art(covered: 9), Iibb(), License()])
            .Should().ContainSingle(f => f.Code == FindingCodes.ArtInsufficient && f.Severity == Severity.Error);
    }

    [Fact]
    public void ART_covering_exactly_F931_employees_is_enough()
    {
        Run([Arca(), F931(employees: 10), Payroll(employees: 10), Art(covered: 10), Iibb(), License()])
            .Should().NotContain(f => f.Code == FindingCodes.ArtInsufficient);
    }

    [Fact]
    public void Previous_to_last_closed_period_is_PERIODO_DESACTUALIZADO_warning()
    {
        var findings = Run([Arca(), F931(period: "2026-10"), Payroll(period: "2026-10"), Art(), Iibb(), License()]);

        findings.Should().Contain(f => f.Code == FindingCodes.OutdatedPeriod && f.Severity == Severity.Warning);
        findings.Should().NotContain(f => f.Code == FindingCodes.Expired);
    }

    [Fact]
    public void F931_and_payroll_from_different_periods_are_PERIODO_DESACTUALIZADO()
    {
        Run([Arca(), F931(period: "2026-11"), Payroll(period: "2026-10"), Art(), Iibb(), License()])
            .Should().Contain(f => f.Code == FindingCodes.OutdatedPeriod);
    }

    [Fact]
    public void Low_confidence_on_critical_field_is_BAJA_CONFIANZA_IA()
    {
        var arca = Doc(DocumentType.ArcaCertificate,
            new ArcaCertificateData(SupplierCuit, "Demo", "San Juan", "Capital", "San Juan", [], new(2026, 12, 1)),
            new() { ["cuit"] = 0.99, ["fiscalProvince"] = 0.79 });

        Run([arca, F931(), Payroll(), Art(), Iibb(), License()])
            .Should().ContainSingle(f => f.Code == FindingCodes.LowConfidence && f.DocumentIds.Single() == arca.Id)
            .Which.Severity.Should().Be(Severity.Warning);
    }

    [Fact]
    public void Low_confidence_on_non_critical_field_is_ignored()
    {
        var arca = Doc(DocumentType.ArcaCertificate,
            new ArcaCertificateData(SupplierCuit, "Demo", "San Juan", "Capital", "San Juan", [], new(2026, 12, 1)),
            new() { ["legalName"] = 0.3, ["fiscalProvince"] = 0.8 });

        Run([arca, F931(), Payroll(), Art(), Iibb(), License()]).Should().BeEmpty();
    }
}
