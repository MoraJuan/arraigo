using System.Globalization;

using Arraigo.Application.Dashboard;
using Arraigo.Domain;
using Arraigo.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Orders;

public sealed class PurchaseOrderService(IAppDbContext db, ExchangeRateService exchangeRates)
{
    public const string CsvHeader = "fecha,cuit_proveedor,monto,moneda,tipo,descripcion";

    public async Task<PagedResult<PurchaseOrderDto>> ListAsync(Guid projectId, Guid miningCompanyId, int page, int pageSize,
        CancellationToken ct)
    {
        await DashboardService.ProjectAsync(db, projectId, miningCompanyId, ct);
        var size = Math.Clamp(pageSize, 1, 200);
        var query = db.PurchaseOrders.AsNoTracking().Where(o => o.ProjectId == projectId);
        var total = await query.CountAsync(ct);
        var raw = await query.OrderByDescending(o => o.Date)
            .Skip((Math.Max(1, page) - 1) * size).Take(size)
            .Join(db.Suppliers, o => o.SupplierId, s => s.Id, (o, s) => new
            {
                o.Id,
                o.SupplierId,
                s.LegalName,
                o.Date,
                o.Amount,
                o.Currency,
                o.Type,
                o.Description,
            })
            .ToListAsync(ct);
        var rates = await exchangeRates.LoadPointsAsync(ct);
        var rows = raw.Select(o =>
        {
            decimal converted = o.Amount;
            decimal? rateUsed = 1m;
            if (!string.Equals(o.Currency, ExchangeRateService.DefaultBaseCurrency, StringComparison.OrdinalIgnoreCase))
            {
                var rate = ExchangeRateService.RateAt(rates, o.Currency, o.Date);
                if (rate is not null)
                {
                    converted = Math.Round(o.Amount * rate.RateToArs, 2, MidpointRounding.AwayFromZero);
                    rateUsed = rate.RateToArs;
                }
                else
                {
                    rateUsed = null;
                }
            }

            return new PurchaseOrderDto(o.Id, o.SupplierId, o.LegalName, o.Date, o.Amount, o.Currency,
                converted, ExchangeRateService.DefaultBaseCurrency, rateUsed, o.Type, o.Description);
        }).ToList();
        return new PagedResult<PurchaseOrderDto>(rows, Math.Max(1, page), size, total);
    }

    /// <summary>
    /// Imports orders from CSV (<c>fecha,cuit_proveedor,monto,moneda,tipo,descripcion</c>; fecha AAAA-MM-DD, monto with
    /// "." as decimal separator, tipo Bien|Obra|Servicio). Valid rows are imported; invalid rows are reported by line.
    /// </summary>
    public async Task<ImportResultDto> ImportCsvAsync(Guid projectId, Guid miningCompanyId, Stream csv, CancellationToken ct)
    {
        await DashboardService.ProjectAsync(db, projectId, miningCompanyId, ct);
        var suppliers = (await db.Suppliers.AsNoTracking().Select(s => new { s.Id, s.Cuit }).ToListAsync(ct))
            .ToDictionary(s => s.Cuit.Value, s => s.Id);

        using var reader = new StreamReader(csv);
        var errors = new List<string>();
        var orders = new List<PurchaseOrder>();
        var lineNumber = 0;

        while (await reader.ReadLineAsync(ct) is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line) || (lineNumber == 1 && line.StartsWith("fecha", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var cells = line.Split(',', 6);
            if (cells.Length < 5)
            {
                errors.Add($"Línea {lineNumber}: faltan columnas (se esperan: {CsvHeader}).");
                continue;
            }

            if (!DateOnly.TryParseExact(cells[0].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                errors.Add($"Línea {lineNumber}: fecha inválida '{cells[0]}'.");
                continue;
            }

            if (!Cuit.TryParse(cells[1], out var cuit) || !suppliers.TryGetValue(cuit.Value, out var supplierId))
            {
                errors.Add($"Línea {lineNumber}: el CUIT '{cells[1]}' no corresponde a un proveedor registrado.");
                continue;
            }

            if (!decimal.TryParse(cells[2].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
            {
                errors.Add($"Línea {lineNumber}: monto inválido '{cells[2]}'.");
                continue;
            }

            OrderType? type = cells[4].Trim().ToUpperInvariant() switch
            {
                "BIEN" or "GOODS" => OrderType.Goods,
                "OBRA" or "WORKS" => OrderType.Works,
                "SERVICIO" or "SERVICES" => OrderType.Services,
                _ => null,
            };
            if (type is null)
            {
                errors.Add($"Línea {lineNumber}: tipo '{cells[4]}' inválido (Bien, Obra o Servicio).");
                continue;
            }

            var currency = string.IsNullOrWhiteSpace(cells[3]) ? "ARS" : cells[3].Trim().ToUpperInvariant();
            orders.Add(new PurchaseOrder(projectId, supplierId, date, amount, currency, type.Value,
                cells.Length > 5 ? cells[5].Trim().Trim('"') : ""));
        }

        db.PurchaseOrders.AddRange(orders);
        await db.SaveChangesAsync(ct);
        return new ImportResultDto(orders.Count, errors);
    }
}
