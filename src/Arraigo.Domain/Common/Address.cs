namespace Arraigo.Domain.Common;

public sealed record Address(string Province, string Department, string Locality)
{
    public const string SanJuan = "San Juan";

    public bool IsInSanJuan => Provinces.IsSanJuan(Province);
}

public static class Provinces
{
    /// <summary>The 23 Argentine provinces plus CABA.</summary>
    public static readonly IReadOnlySet<string> Argentina = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Buenos Aires", "Ciudad Autónoma de Buenos Aires", "CABA", "Catamarca", "Chaco", "Chubut", "Córdoba",
        "Corrientes", "Entre Ríos", "Formosa", "Jujuy", "La Pampa", "La Rioja", "Mendoza", "Misiones",
        "Neuquén", "Río Negro", "Salta", "San Juan", "San Luis", "Santa Cruz", "Santa Fe",
        "Santiago del Estero", "Tierra del Fuego", "Tucumán",
    };

    public static bool IsSanJuan(string? province) =>
        string.Equals(province?.Trim(), Address.SanJuan, StringComparison.OrdinalIgnoreCase);

    public static bool IsArgentine(string? province) => province is not null && Argentina.Contains(province.Trim());
}
