using Arraigo.Domain.Documents;

using FluentAssertions;

namespace Arraigo.Domain.Tests;

public class PayrollSnapshotTests
{
    [Fact]
    public void Counts_residents_in_San_Juan_and_groups_by_department()
    {
        var data = new PayrollDeclarationData("30712345671", "2026-11",
        [
            new("20-1-0", "Iglesia", "San Juan"),
            new("20-2-0", "Iglesia", "san juan"),
            new("20-3-0", "Rivadavia", "San Juan"),
            new("20-4-0", "Godoy Cruz", "Mendoza"),
        ]);

        var snapshot = PayrollSnapshot.From(Guid.NewGuid(), data, DateTimeOffset.UnixEpoch);

        snapshot.Period.Should().Be("2026-11");
        snapshot.TotalEmployees.Should().Be(4);
        snapshot.ResidentsInSanJuan.Should().Be(3);
        snapshot.ResidentPct.Should().Be(75m);
        snapshot.EmployeesByDepartment.Should().BeEquivalentTo(new Dictionary<string, int>
        {
            ["Iglesia"] = 2,
            ["Rivadavia"] = 1,
        });
    }

    [Fact]
    public void Empty_payroll_has_zero_resident_pct()
    {
        PayrollSnapshot.From(Guid.NewGuid(), new PayrollDeclarationData("30712345671", "2026-11", []), DateTimeOffset.UnixEpoch)
            .ResidentPct.Should().Be(0m);
    }
}
