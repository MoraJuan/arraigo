namespace Arraigo.Domain;

public enum OrganizationType { MiningCompany, Supplier }

/// <summary>Kind of physical establishment at the operational address.</summary>
public enum SiteType { None, Workshop, Warehouse, Office }

/// <summary>Where the supplier pays Ingresos Brutos (provincial gross-income tax).</summary>
public enum IibbJurisdiction { SanJuanLocal, MultilateralAgreement, OtherProvince }

public enum SupplierCategory { Industrial, Commercial, Services }

/// <summary>Status in RE.PRO.MIN. (Registro Provincial de Proveedores Mineros de San Juan).</summary>
public enum ReprominStatus { Unknown, Registered, NotRegistered, Expired }

public enum DocumentType
{
    ArcaCertificate,     // Constancia de inscripción ARCA
    F931,                // Declaración jurada de cargas sociales (formulario 931)
    PayrollDeclaration,  // DDJJ de nómina con residencia de empleados
    ArtCertificate,      // Certificado de cobertura de ART
    IibbCertificate,     // Constancia de Ingresos Brutos
    SiteLicense,         // Habilitación de establecimiento
}

public enum DocumentStatus { Pending, Processing, Extracted, Validated, Observed, NeedsReview, Rejected }

public enum Severity { Error, Warning }

public enum Regime { SanJuan2827M, Rigi }

public enum OrderType { Goods, Works, Services }
