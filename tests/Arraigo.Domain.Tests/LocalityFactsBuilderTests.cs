using Arraigo.Domain.Common;
using Arraigo.Domain.Documents;
using Arraigo.Domain.Locality;

using FluentAssertions;

namespace Arraigo.Domain.Tests;

public class LocalityFactsBuilderTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    private static Supplier NewSupplier(decimal local = 60, decimal national = 100)
    {
        var s = new Supplier("Talleres Demo SRL", Cuit.Create("30712345671"), DateTimeOffset.UnixEpoch);
        s.UpdateProfile("Talleres Demo SRL", new("San Juan", "Capital", "San Juan"), new("San Juan", "Iglesia", "Rodeo"),
            SiteType.Workshop, IibbJurisdiction.SanJuanLocal, SupplierCategory.Industrial, local, national);
        return s;
    }

    private static StoredDocument Stored(DocumentType type, DocumentData data, DocumentStatus status = DocumentStatus.Validated,
        IReadOnlyList<ValidationFinding>? findings = null, DateOnly? expires = null, int ageDays = 1) =>
        new(Guid.NewGuid(), type, status, new DateTimeOffset(Today.AddDays(-ageDays).ToDateTime(TimeOnly.MinValue)), data,
            expires ?? data.ExpiresOn(new ValidationOptions()), findings ?? []);

    private static StoredDocument Arca(string province = "San Juan") => Stored(DocumentType.ArcaCertificate,
        new ArcaCertificateData("30712345671", "Talleres Demo SRL", province, "Capital", "San Juan", [], Today.AddDays(-5)));

    private static StoredDocument Payroll(int residents, int others) => Stored(DocumentType.PayrollDeclaration,
        new PayrollDeclarationData("30712345671", "2026-11",
        [
            .. Enumerable.Range(0, residents).Select(i => new PayrollEmployee($"r{i}", "Iglesia", "San Juan")),
            .. Enumerable.Range(0, others).Select(i => new PayrollEmployee($"o{i}", "Las Heras", "Mendoza")),
        ]));

    private static StoredDocument Iibb(IibbJurisdiction regime, string seat) => Stored(DocumentType.IibbCertificate,
        new IibbCertificateData("30712345671", regime, seat, Today.AddDays(-30)));

    private static StoredDocument License(string province = "San Juan", SiteType type = SiteType.Workshop, DateOnly? expires = null) =>
        Stored(DocumentType.SiteLicense, new SiteLicenseData("30712345671", "Ruta 150 km 3", "Rodeo", "Iglesia", province, type,
            "Iglesia", expires ?? Today.AddYears(1)));

    [Fact]
    public void Full_local_supplier_produces_all_positive_facts()
    {
        var docs = new[] { Arca(), Payroll(9, 1), Iibb(IibbJurisdiction.SanJuanLocal, "San Juan"), License() };

        var facts = LocalityFactsBuilder.Build(NewSupplier(), docs, ReprominStatus.Registered, Today);

        facts.ReprominRegistered.Should().BeTrue();
        facts.HasOperationalSiteInSanJuan.Should().BeTrue();
        facts.PaysIibbInSanJuan.Should().BeTrue();
        facts.ResidentEmployeesPct.Should().Be(90m);
        facts.TotalEmployees.Should().Be(10);
        facts.DomiciledInArgentina.Should().BeTrue();
        facts.LocalCapitalPct.Should().Be(60m);
        facts.NationalCapitalPct.Should().Be(100m);
        facts.OperationalDepartment.Should().Be("Iglesia");
        facts.DocumentIds.Should().HaveCount(4);
    }

    [Fact]
    public void Multilateral_agreement_counts_only_with_San_Juan_seat()
    {
        LocalityFactsBuilder.Build(NewSupplier(), [Iibb(IibbJurisdiction.MultilateralAgreement, "San Juan")], ReprominStatus.Registered, Today)
            .PaysIibbInSanJuan.Should().BeTrue();
        LocalityFactsBuilder.Build(NewSupplier(), [Iibb(IibbJurisdiction.MultilateralAgreement, "Mendoza")], ReprominStatus.Registered, Today)
            .PaysIibbInSanJuan.Should().BeFalse();
    }

    [Fact]
    public void Site_license_outside_San_Juan_or_without_site_does_not_count()
    {
        LocalityFactsBuilder.Build(NewSupplier(), [License(province: "Mendoza")], ReprominStatus.Registered, Today)
            .HasOperationalSiteInSanJuan.Should().BeFalse();
        LocalityFactsBuilder.Build(NewSupplier(), [License(type: SiteType.None)], ReprominStatus.Registered, Today)
            .HasOperationalSiteInSanJuan.Should().BeFalse();
    }

    [Fact]
    public void Expired_document_is_not_trusted()
    {
        LocalityFactsBuilder.Build(NewSupplier(), [License(expires: Today.AddDays(-1))], ReprominStatus.Registered, Today)
            .HasOperationalSiteInSanJuan.Should().BeFalse();
    }

    [Fact]
    public void Document_with_error_finding_is_not_trusted()
    {
        var license = License();
        var withError = license with
        {
            Status = DocumentStatus.Observed,
            Findings = [new(FindingCodes.CuitMismatch, Severity.Error, "x", [license.Id])],
        };

        LocalityFactsBuilder.IsTrusted(withError, Today).Should().BeFalse();
    }

    [Fact]
    public void Document_observed_only_with_warnings_is_trusted()
    {
        var license = License();
        var withWarning = license with
        {
            Findings = [new(FindingCodes.ExpiringSoon, Severity.Warning, "x", [license.Id])],
        };

        LocalityFactsBuilder.IsTrusted(withWarning, Today).Should().BeTrue();
    }

    [Theory]
    [InlineData(DocumentStatus.NeedsReview)]
    [InlineData(DocumentStatus.Rejected)]
    [InlineData(DocumentStatus.Pending)]
    public void Unvalidated_documents_are_not_trusted(DocumentStatus status) =>
        LocalityFactsBuilder.IsTrusted(License() with { Status = status }, Today).Should().BeFalse();

    [Fact]
    public void Latest_trusted_document_of_each_type_wins()
    {
        var old = Stored(DocumentType.PayrollDeclaration, new PayrollDeclarationData("30712345671", "2026-10",
            [new("a", "Iglesia", "San Juan")]), ageDays: 40);

        LocalityFactsBuilder.Build(NewSupplier(), [old, Payroll(1, 1)], ReprominStatus.Registered, Today)
            .ResidentEmployeesPct.Should().Be(50m);
    }

    [Fact]
    public void Missing_documents_produce_negative_facts()
    {
        var facts = LocalityFactsBuilder.Build(NewSupplier(), [], ReprominStatus.NotRegistered, Today);

        facts.ReprominRegistered.Should().BeFalse();
        facts.HasOperationalSiteInSanJuan.Should().BeFalse();
        facts.PaysIibbInSanJuan.Should().BeFalse();
        facts.ResidentEmployeesPct.Should().Be(0m);
        facts.DomiciledInArgentina.Should().BeFalse();
        facts.DocumentIds.Should().BeEmpty();
    }

    [Fact]
    public void Foreign_fiscal_domicile_is_not_argentine() =>
        LocalityFactsBuilder.Build(NewSupplier(), [Arca(province: "Región Metropolitana")], ReprominStatus.Registered, Today)
            .DomiciledInArgentina.Should().BeFalse();
}
