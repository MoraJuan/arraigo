using Arraigo.Domain.Documents;

using FluentAssertions;

namespace Arraigo.Domain.Tests;

public class DocumentDataJsonTests
{
    [Fact]
    public void Serialized_data_contains_only_extracted_fields_not_computed_ones()
    {
        var f931 = new F931Data("30712345671", "2026-11", 12).ToJson();
        f931.Should().Contain("\"employerCuit\"").And.NotContain("subjectCuit").And.NotContain("criticalFields");

        var iibb = new IibbCertificateData("30712345671", IibbJurisdiction.SanJuanLocal, "San Juan", new DateOnly(2026, 12, 1)).ToJson();
        iibb.Should().Contain("\"regime\"").And.NotContain("paysInSanJuan").And.NotContain("subjectCuit");
    }
}
