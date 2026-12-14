using Arraigo.Domain.Documents;

using FluentAssertions;

namespace Arraigo.Domain.Tests;

public class DocumentDataJsonTests
{
    [Fact]
    public void Serialized_data_contains_only_extracted_fields_not_computed_ones()
    {
        var data = new F931Data("30712345671", "2026-11", 12);

        var json = data.ToJson();

        json.Should().Contain("\"employerCuit\"").And.NotContain("subjectCuit").And.NotContain("criticalFields");
    }
}
