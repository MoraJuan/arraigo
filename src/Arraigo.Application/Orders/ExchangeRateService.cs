using Arraigo.Domain;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Orders;

public sealed record ExchangeRatePoint(string Currency, DateOnly EffectiveDate, decimal RateToArs);

public sealed class ExchangeRateService(IAppDbContext db, TimeProvider clock)
{
    public const string DefaultBaseCurrency = "ARS";

    public async Task<IReadOnlyList<ExchangeRateDto>> ListAsync(CancellationToken ct) =>
        await db.ExchangeRates.AsNoTracking()
            .OrderByDescending(r => r.EffectiveDate).ThenBy(r => r.Currency)
            .Select(r => new ExchangeRateDto(r.Id, r.Currency, r.EffectiveDate, r.RateToArs))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ExchangeRatePoint>> LoadPointsAsync(CancellationToken ct) =>
        await db.ExchangeRates.AsNoTracking()
            .OrderBy(r => r.EffectiveDate)
            .Select(r => new ExchangeRatePoint(r.Currency, r.EffectiveDate, r.RateToArs))
            .ToListAsync(ct);

    public async Task<ExchangeRateDto> UpsertAsync(UpsertExchangeRateRequest request, Guid userId, CancellationToken ct)
    {
        var currency = request.Currency.Trim().ToUpperInvariant();
        if (currency == DefaultBaseCurrency)
        {
            throw new InputException("ARS es la moneda de referencia (tipo de cambio 1). Cargá monedas extranjeras como USD.");
        }

        var existing = await db.ExchangeRates
            .FirstOrDefaultAsync(r => r.Currency == currency && r.EffectiveDate == request.EffectiveDate, ct);

        var before = existing is null
            ? null
            : System.Text.Json.JsonSerializer.Serialize(new { existing.Currency, effectiveDate = existing.EffectiveDate.ToString("yyyy-MM-dd"), existing.RateToArs });
        ExchangeRate entity;
        if (existing is null)
        {
            entity = new ExchangeRate(currency, request.EffectiveDate, request.RateToArs);
            db.ExchangeRates.Add(entity);
        }
        else
        {
            existing.UpdateRate(request.RateToArs);
            entity = existing;
        }

        db.AuditLog.Add(new AuditEntry(userId, "tipo_cambio.guardar", nameof(ExchangeRate), entity.Id, before,
            $"{entity.Currency} {entity.EffectiveDate:yyyy-MM-dd} = {entity.RateToArs}", clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);

        return new ExchangeRateDto(entity.Id, entity.Currency, entity.EffectiveDate, entity.RateToArs);
    }

    public static string NormalizeCurrency(string? currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            return DefaultBaseCurrency;
        }

        var normalized = currency.Trim().ToUpperInvariant();
        if (normalized is not ("ARS" or "USD"))
        {
            throw new InputException($"Moneda '{currency}' no soportada. Usá ARS o USD.");
        }

        return normalized;
    }

    /// <summary>
    /// Converts <paramref name="amount"/> from <paramref name="fromCurrency"/> to <paramref name="toCurrency"/>
    /// using the latest exchange rate effective on or before <paramref name="date"/>.
    /// </summary>
    public static (decimal Amount, decimal? RateToArs, DateOnly? RateDate) Convert(
        decimal amount,
        string fromCurrency,
        string toCurrency,
        DateOnly date,
        IReadOnlyList<ExchangeRatePoint> rates)
    {
        var from = string.IsNullOrWhiteSpace(fromCurrency) ? DefaultBaseCurrency : fromCurrency.Trim().ToUpperInvariant();
        var to = string.IsNullOrWhiteSpace(toCurrency) ? DefaultBaseCurrency : toCurrency.Trim().ToUpperInvariant();

        if (from == to)
        {
            return (Math.Round(amount, 2, MidpointRounding.AwayFromZero), 1m, null);
        }

        decimal inArs;
        decimal? rateUsed = null;
        DateOnly? rateDate = null;

        if (from == DefaultBaseCurrency)
        {
            inArs = amount;
        }
        else
        {
            var fromRate = RateAt(rates, from, date)
                ?? throw new InputException($"No hay tipo de cambio cargado para {from} a la fecha {date:yyyy-MM-dd}.");
            inArs = amount * fromRate.RateToArs;
            rateUsed = fromRate.RateToArs;
            rateDate = fromRate.EffectiveDate;
        }

        if (to == DefaultBaseCurrency)
        {
            return (Math.Round(inArs, 2, MidpointRounding.AwayFromZero), rateUsed, rateDate);
        }

        var toRate = RateAt(rates, to, date)
            ?? throw new InputException($"No hay tipo de cambio cargado para {to} a la fecha {date:yyyy-MM-dd}.");
        return (Math.Round(inArs / toRate.RateToArs, 2, MidpointRounding.AwayFromZero), toRate.RateToArs, toRate.EffectiveDate);
    }

    public static ExchangeRatePoint? RateAt(IReadOnlyList<ExchangeRatePoint> rates, string currency, DateOnly date) =>
        rates.Where(r => r.Currency.Equals(currency, StringComparison.OrdinalIgnoreCase) && r.EffectiveDate <= date)
            .OrderByDescending(r => r.EffectiveDate)
            .FirstOrDefault()
        ?? rates.Where(r => r.Currency.Equals(currency, StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => r.EffectiveDate)
            .FirstOrDefault();
}
