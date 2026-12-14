using Arraigo.Domain;

namespace Arraigo.Seed;

public enum Profile { Local, RigiOnly, Facade, Expiry, Inconsistent, LowConfidence }

/// <summary>Document-level defect a supplier's demo documents carry.</summary>
public enum Defect
{
    None,
    NoLicense,          // no habilitación at all
    LicenseOutside,     // habilitación in another province
    ArcaExpired,
    LicenseExpired,
    ArtExpired,
    ArcaExpiring,
    ArtExpiring,
    LicenseExpiring,
    CuitMismatch,       // IIBB certificate issued to a different CUIT
    PayrollMismatch,    // DDJJ lists fewer employees than the F.931
    LowConfidence,      // the reader is unsure about a critical field → manual review
}

/// <summary>
/// Employees whose CUIL also appears in another supplier's payroll. With <paramref name="FromResidents"/> false, they are
/// people the lender declares outside San Juan and the borrower declares as San Juan residents.
/// </summary>
public sealed record SharedStaff(string From, int Count, bool FromResidents);

public sealed record SupplierSpec(
    string Name,
    Profile Profile,
    SupplierCategory Category,
    string FiscalProvince,
    string FiscalDepartment,
    string OperationalProvince,
    string OperationalDepartment,
    SiteType Site,
    IibbJurisdiction Iibb,
    string IibbSeat,
    int Employees,
    int ResidentPct,
    decimal LocalCapitalPct,
    decimal NationalCapitalPct,
    ReprominStatus Repromin,
    Defect Defect = Defect.None,
    DateOnly? LocalSince = null,
    string? DemoUserEmail = null,
    SharedStaff? Staff = null,
    string? SiteAddress = null)
{
    /// <summary>Share of San Juan residents before <see cref="LocalSince"/> (domiciles updated afterwards).</summary>
    public const int ResidentPctBeforeLocal = 70;

    public int ResidentPctAt(DateOnly month) => LocalSince is { } since && month < since ? ResidentPctBeforeLocal : ResidentPct;

    public string Slug => string.Concat(Name.ToLowerInvariant()
            .Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => char.IsAsciiLetterOrDigit(c) || c == ' '))
        .Trim().Replace(' ', '-');
}

/// <summary>40 fictitious suppliers covering every case the spec asks for (§10).</summary>
public static class Suppliers
{
    private const string SJ = "San Juan";
    private const SupplierCategory Ind = SupplierCategory.Industrial, Com = SupplierCategory.Commercial, Srv = SupplierCategory.Services;
    private const IibbJurisdiction Loc = IibbJurisdiction.SanJuanLocal, CM = IibbJurisdiction.MultilateralAgreement, Out = IibbJurisdiction.OtherProvince;
    private const ReprominStatus Reg = ReprominStatus.Registered, NoReg = ReprominStatus.NotRegistered;

    public static IReadOnlyList<SupplierSpec> All(DateOnly today)
    {
        var improvedSince = new DateOnly(today.Year, today.Month, 1).AddMonths(-6);
        return
        [
            // 15 clearly local for San Juan (4 community suppliers of Iglesia, 2 of Jáchal)
            new("Talleres Rodeo Demo S.R.L.", Profile.Local, Ind, SJ, "Iglesia", SJ, "Iglesia", SiteType.Workshop, Loc, SJ, 34, 97, 100, 100, Reg),
            new("Transportes Tudcum Demo S.A.", Profile.Local, Srv, SJ, "Iglesia", SJ, "Iglesia", SiteType.Warehouse, Loc, SJ, 52, 92, 80, 100, Reg),
            new("Viandas Las Flores Demo S.R.L.", Profile.Local, Srv, SJ, "Iglesia", SJ, "Iglesia", SiteType.Office, Loc, SJ, 18, 100, 100, 100, Reg,
                Staff: new SharedStaff("Transportes Tudcum Demo S.A.", 2, FromResidents: true)),
            new("Metalúrgica Angualasto Demo S.A.", Profile.Local, Ind, SJ, "Iglesia", SJ, "Iglesia", SiteType.Workshop, CM, SJ, 41, 88, 70, 100, Reg, LocalSince: improvedSince),
            new("Áridos Pachimoco Demo S.R.L.", Profile.Local, Ind, SJ, "Jáchal", SJ, "Jáchal", SiteType.Warehouse, Loc, SJ, 27, 93, 100, 100, Reg),
            new("Ferretería Industrial Huaco Demo S.A.", Profile.Local, Com, SJ, "Jáchal", SJ, "Jáchal", SiteType.Warehouse, Loc, SJ, 12, 100, 100, 100, Reg),
            new("Montajes Zonda Demo S.A.", Profile.Local, Ind, SJ, "Rivadavia", SJ, "Rivadavia", SiteType.Workshop, Loc, SJ, 63, 86, 65, 100, Reg),
            new("Neumáticos del Tulum Demo S.R.L.", Profile.Local, Com, SJ, "Capital", SJ, "Rawson", SiteType.Warehouse, Loc, SJ, 22, 91, 100, 100, Reg),
            new("Ingeniería Pie de Palo Demo S.A.", Profile.Local, Srv, SJ, "Capital", SJ, "Capital", SiteType.Office, CM, SJ, 29, 90, 55, 100, Reg,
                SiteAddress: "Av. Ignacio de la Roza 1250 Oeste"),
            new("Hidráulica Ullum Demo S.R.L.", Profile.Local, Ind, SJ, "Ullum", SJ, "Chimbas", SiteType.Workshop, Loc, SJ, 37, 84, 100, 100, Reg, LocalSince: improvedSince),
            new("Lubricantes Sierra Chica Demo S.A.", Profile.Local, Com, SJ, "Pocito", SJ, "Pocito", SiteType.Warehouse, Loc, SJ, 15, 94, 100, 100, Reg),
            new("Seguridad Minera Calingasta Demo S.R.L.", Profile.Local, Srv, SJ, "Calingasta", SJ, "Calingasta", SiteType.Office, Loc, SJ, 48, 96, 100, 100, Reg),
            // Barely local: 4 of its "residents" are Grúas y Equipos employees that company declares in Mendoza.
            new("Electromecánica Albardón Demo S.A.", Profile.Local, Ind, SJ, "Albardón", SJ, "Albardón", SiteType.Workshop, CM, SJ, 31, 81, 51, 100, Reg,
                Staff: new SharedStaff("Grúas y Equipos Demo S.A.", 4, FromResidents: false)),
            new("Laboratorio Andino Demo S.R.L.", Profile.Local, Srv, SJ, "Santa Lucía", SJ, "Santa Lucía", SiteType.Office, Loc, SJ, 14, 86, 100, 100, Reg, LocalSince: improvedSince),
            new("Indumentaria de Trabajo Chimbas Demo S.R.L.", Profile.Local, Com, SJ, "Chimbas", SJ, "Chimbas", SiteType.Warehouse, Loc, SJ, 21, 95, 100, 100, Reg),

            // 8 local for the RIGI but not for San Juan
            new("Logística Cuyana Demo S.A.", Profile.RigiOnly, Srv, SJ, "Capital", SJ, "Capital", SiteType.None, CM, SJ, 44, 82, 60, 100, Reg, Defect.NoLicense),
            new("Perforaciones del Oeste Demo S.A.", Profile.RigiOnly, Ind, SJ, "Rawson", SJ, "Rawson", SiteType.Workshop, Loc, SJ, 58, 64, 70, 100, Reg),
            new("Catering Andes Demo S.R.L.", Profile.RigiOnly, Srv, SJ, "Capital", SJ, "Capital", SiteType.Office, Loc, SJ, 36, 72, 100, 100, Reg,
                SiteAddress: "Av. Ignacio de la Roza N° 1250, Oeste"),
            new("Grúas y Equipos Demo S.A.", Profile.RigiOnly, Ind, "Mendoza", "Godoy Cruz", "Mendoza", "Godoy Cruz", SiteType.Workshop, Out, "Mendoza", 70, 9, 0, 100, NoReg, Defect.LicenseOutside),
            new("Explosivos Técnicos Demo S.A.", Profile.RigiOnly, Ind, "Córdoba", "Capital", "Córdoba", "Capital", SiteType.Warehouse, CM, "Córdoba", 95, 6, 0, 30, NoReg, Defect.LicenseOutside),
            new("Geofísica Austral Demo S.A.", Profile.RigiOnly, Srv, "Buenos Aires", "La Plata", "Buenos Aires", "La Plata", SiteType.Office, CM, "Buenos Aires", 25, 12, 0, 20, NoReg, Defect.LicenseOutside),
            new("Combustibles del Valle Demo S.R.L.", Profile.RigiOnly, Com, SJ, "Caucete", SJ, "Caucete", SiteType.Warehouse, CM, "Mendoza", 19, 89, 100, 100, Reg),
            new("Topografía Precordillera Demo S.R.L.", Profile.RigiOnly, Srv, SJ, "Capital", SJ, "Capital", SiteType.Office, Loc, SJ, 11, 91, 30, 100, Reg,
                SiteAddress: "Av. Ignacio de la Roza 1250 Oeste"),

            // 5 "facade": fiscal address in San Juan, few or no resident employees, no habilitación
            new("Servicios Integrales Zonda Demo S.R.L.", Profile.Facade, Srv, SJ, "Capital", SJ, "Capital", SiteType.Office, CM, "Mendoza", 30, 7, 0, 100, Reg, Defect.NoLicense),
            new("Provisiones Mineras Cuyo Demo S.A.", Profile.Facade, Com, SJ, "Capital", SJ, "Capital", SiteType.Office, CM, "Mendoza", 16, 0, 0, 100, NoReg, Defect.NoLicense),
            new("Mantenimiento Integral Andes Demo S.A.", Profile.Facade, Ind, SJ, "Rawson", SJ, "Rawson", SiteType.Workshop, CM, "San Luis", 47, 13, 10, 100, NoReg, Defect.NoLicense),
            new("Alquiler de Equipos Norte Demo S.R.L.", Profile.Facade, Com, SJ, "Capital", SJ, "Capital", SiteType.Office, CM, "Córdoba", 9, 11, 0, 100, Reg, Defect.NoLicense),
            new("Servicios Andinos del Sol Demo S.R.L.", Profile.Facade, Srv, SJ, "Capital", SJ, "Capital", SiteType.Office, CM, "Mendoza", 25, 8, 0, 100, NoReg, Defect.NoLicense,
                DemoUserEmail: "proveedor@demo.com"),

            // 6 with expired or soon-to-expire documents
            new("Bombas y Válvulas Sarmiento Demo S.A.", Profile.Expiry, Ind, SJ, "Sarmiento", SJ, "Sarmiento", SiteType.Workshop, Loc, SJ, 26, 92, 100, 100, Reg, Defect.LicenseExpired),
            new("Comedores Mineros Demo S.R.L.", Profile.Expiry, Srv, SJ, "Rivadavia", SJ, "Rivadavia", SiteType.Office, Loc, SJ, 39, 97, 100, 100, Reg, Defect.ArtExpired),
            new("Repuestos Viales San Martín Demo S.A.", Profile.Expiry, Com, SJ, "San Martín", SJ, "San Martín", SiteType.Warehouse, Loc, SJ, 13, 92, 100, 100, Reg, Defect.ArcaExpired),
            new("Aislaciones Térmicas Angaco Demo S.R.L.", Profile.Expiry, Ind, SJ, "Angaco", SJ, "Angaco", SiteType.Workshop, Loc, SJ, 17, 94, 100, 100, Reg, Defect.ArtExpiring),
            new("Higiene Industrial 9 de Julio Demo S.A.", Profile.Expiry, Srv, SJ, "9 de Julio", SJ, "9 de Julio", SiteType.Office, Loc, SJ, 22, 91, 100, 100, Reg, Defect.LicenseExpiring),
            new("Rodamientos Valle Fértil Demo S.R.L.", Profile.Expiry, Com, SJ, "Valle Fértil", SJ, "Valle Fértil", SiteType.Warehouse, Loc, SJ, 10, 100, 100, 100, Reg, Defect.ArcaExpiring),

            // 4 with inconsistencies between documents
            new("Obras Civiles 25 de Mayo Demo S.A.", Profile.Inconsistent, Ind, SJ, "25 de Mayo", SJ, "25 de Mayo", SiteType.Workshop, Loc, SJ, 55, 87, 100, 100, Reg, Defect.CuitMismatch),
            new("Fletes Precordilleranos Demo S.R.L.", Profile.Inconsistent, Srv, SJ, "Pocito", SJ, "Pocito", SiteType.Warehouse, Loc, SJ, 33, 85, 100, 100, Reg, Defect.CuitMismatch),
            new("Soldaduras Especiales Rawson Demo S.A.", Profile.Inconsistent, Ind, SJ, "Rawson", SJ, "Rawson", SiteType.Workshop, Loc, SJ, 20, 90, 100, 100, Reg, Defect.PayrollMismatch),
            new("Limpieza Industrial Caucete Demo S.R.L.", Profile.Inconsistent, Srv, SJ, "Caucete", SJ, "Caucete", SiteType.Office, Loc, SJ, 42, 93, 100, 100, Reg, Defect.PayrollMismatch),

            // 2 whose documents the reader could not read with confidence (go to manual review)
            new("Señalización Vial Ullum Demo S.R.L.", Profile.LowConfidence, Com, SJ, "Ullum", SJ, "Ullum", SiteType.Warehouse, Loc, SJ, 8, 100, 100, 100, Reg, Defect.LowConfidence),
            new("Climatización Minera Demo S.A.", Profile.LowConfidence, Srv, SJ, "Capital", SJ, "Rivadavia", SiteType.Workshop, Loc, SJ, 24, 88, 100, 100, Reg, Defect.LowConfidence),
        ];
    }
}
