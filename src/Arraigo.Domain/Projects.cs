using Arraigo.Domain.Common;

namespace Arraigo.Domain;

public sealed class MiningProject
{
    private MiningProject() { }

    public MiningProject(Guid miningCompanyId, string name, string department, bool rigiAdhered)
    {
        Id = Guid.NewGuid();
        MiningCompanyId = miningCompanyId;
        Name = name;
        Department = department;
        RigiAdhered = rigiAdhered;
    }

    public Guid Id { get; private set; }
    public Guid MiningCompanyId { get; private set; }
    public string Name { get; private set; } = "";

    /// <summary>San Juan department where the mine is (e.g. Iglesia). Suppliers based there are "community" suppliers.</summary>
    public string Department { get; private set; } = "";

    public bool RigiAdhered { get; private set; }
}

public sealed class PurchaseOrder
{
    private PurchaseOrder() { }

    public PurchaseOrder(Guid projectId, Guid supplierId, DateOnly date, decimal amount, string currency, OrderType type,
        string description)
    {
        if (amount <= 0)
        {
            throw new DomainException("El monto de la orden debe ser mayor a cero.");
        }

        Id = Guid.NewGuid();
        ProjectId = projectId;
        SupplierId = supplierId;
        Date = date;
        Amount = amount;
        Currency = currency;
        Type = type;
        Description = description;
    }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid SupplierId { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "ARS";
    public OrderType Type { get; private set; }
    public string Description { get; private set; } = "";
}

/// <summary>Exchange rate to ARS effective from a given date (e.g. USD → ARS).</summary>
public sealed class ExchangeRate
{
    private ExchangeRate() { }

    public ExchangeRate(string currency, DateOnly effectiveDate, decimal rateToArs)
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
        {
            throw new DomainException("La moneda debe ser un código ISO de 3 letras (ej. USD).");
        }

        if (rateToArs <= 0)
        {
            throw new DomainException("El tipo de cambio debe ser mayor a cero.");
        }

        Id = Guid.NewGuid();
        Currency = currency.Trim().ToUpperInvariant();
        EffectiveDate = effectiveDate;
        RateToArs = rateToArs;
    }

    public Guid Id { get; private set; }
    public string Currency { get; private set; } = "USD";
    public DateOnly EffectiveDate { get; private set; }
    public decimal RateToArs { get; private set; }

    public void UpdateRate(decimal rateToArs)
    {
        if (rateToArs <= 0)
        {
            throw new DomainException("El tipo de cambio debe ser mayor a cero.");
        }

        RateToArs = rateToArs;
    }
}
