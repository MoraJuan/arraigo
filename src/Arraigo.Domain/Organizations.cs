using Arraigo.Domain.Common;

namespace Arraigo.Domain;

/// <summary>Base for every legal entity in the system (stored with table-per-hierarchy).</summary>
public abstract class Organization
{
    protected Organization() { }

    protected Organization(string legalName, Cuit cuit, DateTimeOffset createdAt)
    {
        if (string.IsNullOrWhiteSpace(legalName))
        {
            throw new DomainException("La razón social es obligatoria.");
        }

        Id = Guid.NewGuid();
        LegalName = legalName.Trim();
        Cuit = cuit;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public abstract OrganizationType Type { get; }
    public string LegalName { get; protected set; } = "";
    public Cuit Cuit { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
}

public sealed class MiningCompany : Organization
{
    private MiningCompany() { }

    public MiningCompany(string legalName, Cuit cuit, DateTimeOffset createdAt) : base(legalName, cuit, createdAt) { }

    public override OrganizationType Type => OrganizationType.MiningCompany;
}

public sealed class Supplier : Organization
{
    private Supplier() { }

    public Supplier(string legalName, Cuit cuit, DateTimeOffset createdAt) : base(legalName, cuit, createdAt) { }

    public override OrganizationType Type => OrganizationType.Supplier;

    public Address? FiscalAddress { get; private set; }
    public Address? OperationalAddress { get; private set; }
    public SiteType OperationalSiteType { get; private set; }
    public IibbJurisdiction? IibbJurisdiction { get; private set; }
    public SupplierCategory? Category { get; private set; }

    /// <summary>Declared % of share capital owned by people domiciled in San Juan.</summary>
    public decimal LocalCapitalPct { get; private set; }

    /// <summary>Declared % of share capital owned by people domiciled in Argentina.</summary>
    public decimal NationalCapitalPct { get; private set; }

    public ReprominStatus ReprominStatus { get; private set; }

    public void UpdateProfile(
        string legalName,
        Address? fiscalAddress,
        Address? operationalAddress,
        SiteType siteType,
        IibbJurisdiction? iibb,
        SupplierCategory? category,
        decimal localCapitalPct,
        decimal nationalCapitalPct)
    {
        if (string.IsNullOrWhiteSpace(legalName))
        {
            throw new DomainException("La razón social es obligatoria.");
        }

        if (localCapitalPct is < 0 or > 100 || nationalCapitalPct is < 0 or > 100)
        {
            throw new DomainException("Los porcentajes de capital deben estar entre 0 y 100.");
        }

        if (localCapitalPct > nationalCapitalPct)
        {
            throw new DomainException("El capital sanjuanino no puede superar al capital nacional.");
        }

        LegalName = legalName.Trim();
        FiscalAddress = fiscalAddress;
        OperationalAddress = operationalAddress;
        OperationalSiteType = operationalAddress is null ? SiteType.None : siteType;
        IibbJurisdiction = iibb;
        Category = category;
        LocalCapitalPct = localCapitalPct;
        NationalCapitalPct = nationalCapitalPct;
    }

    public void SetReprominStatus(ReprominStatus status) => ReprominStatus = status;
}
