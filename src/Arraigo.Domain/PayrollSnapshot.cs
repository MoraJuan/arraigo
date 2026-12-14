using Arraigo.Domain.Documents;

namespace Arraigo.Domain;

/// <summary>Monthly headcount of a supplier derived from the payroll declaration (DDJJ de nómina).</summary>
public sealed class PayrollSnapshot
{
    private PayrollSnapshot() { }

    public Guid Id { get; private set; }
    public Guid SupplierId { get; private set; }
    public string Period { get; private set; } = "";
    public int TotalEmployees { get; private set; }
    public int ResidentsInSanJuan { get; private set; }

    /// <summary>San Juan residents per department.</summary>
    public Dictionary<string, int> EmployeesByDepartment { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public decimal ResidentPct => Percentage(ResidentsInSanJuan, TotalEmployees);

    /// <summary>Share of San Juan residents, rounded to two decimals: the value the rules compare.</summary>
    public static decimal Percentage(int residents, int total) => total == 0 ? 0 : Math.Round(100m * residents / total, 2);

    public static PayrollSnapshot From(Guid supplierId, PayrollDeclarationData data, DateTimeOffset at)
    {
        var employees = data.Employees ?? [];
        var residents = employees.Where(e => Common.Provinces.IsSanJuan(e.Province)).ToList();

        return new PayrollSnapshot
        {
            Id = Guid.NewGuid(),
            SupplierId = supplierId,
            Period = data.Period ?? "",
            TotalEmployees = employees.Count,
            ResidentsInSanJuan = residents.Count,
            EmployeesByDepartment = residents
                .GroupBy(e => string.IsNullOrWhiteSpace(e.Department) ? "Sin dato" : e.Department.Trim())
                .ToDictionary(g => g.Key, g => g.Count()),
            CreatedAt = at,
        };
    }
}
