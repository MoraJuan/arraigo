using System.Globalization;

using Arraigo.Application.Suppliers;
using Arraigo.Domain;
using Arraigo.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Admin;

public sealed class ReprominService(
    IAppDbContext db,
    IRepromin repromin,
    SupplierAssessmentService assessment,
    TimeProvider clock)
{
    public const string CsvHeader = "cuit,estado,vencimiento";

    /// <summary>
    /// Imports RE.PRO.MIN. registry rows (<c>cuit,estado,vencimiento</c>) and re-assesses every registered supplier
    /// whose effective RE.PRO.MIN. status changed.
    /// </summary>
    public async Task<ReprominImportResultDto> ImportCsvAsync(Stream csv, Guid userId, CancellationToken ct)
    {
        var suppliers = await db.Suppliers.AsNoTracking()
            .Select(s => new { s.Id, Cuit = s.Cuit.Value, s.ReprominStatus })
            .ToListAsync(ct);
        var suppliersByCuit = suppliers.ToDictionary(s => s.Cuit);

        using var reader = new StreamReader(csv);
        var errors = new List<string>();
        var updated = 0;
        var toReassess = new HashSet<Guid>();
        var lineNumber = 0;

        while (await reader.ReadLineAsync(ct) is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line) || (lineNumber == 1 && line.StartsWith("cuit", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var cells = line.Split(',', 3);
            if (cells.Length < 2)
            {
                errors.Add($"Línea {lineNumber}: faltan columnas (se esperan: {CsvHeader}).");
                continue;
            }

            if (!Cuit.TryParse(cells[0], out var cuit))
            {
                errors.Add($"Línea {lineNumber}: CUIT inválido '{cells[0]}'.");
                continue;
            }

            if (!TryParseStatus(cells[1], out var status))
            {
                errors.Add($"Línea {lineNumber}: estado inválido '{cells[1]}' (Inscripto, NoInscripto o Vencido).");
                continue;
            }

            DateOnly? validUntil = null;
            if (cells.Length > 2 && !string.IsNullOrWhiteSpace(cells[2]))
            {
                if (!DateOnly.TryParseExact(cells[2].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
                {
                    errors.Add($"Línea {lineNumber}: vencimiento inválido '{cells[2]}' (usar AAAA-MM-DD).");
                    continue;
                }

                validUntil = parsedDate;
            }

            await repromin.UpsertAsync(new ReprominEntry(cuit.Value, status, validUntil), ct);
            updated++;

            if (suppliersByCuit.TryGetValue(cuit.Value, out var supplier))
            {
                var effective = await repromin.GetStatusAsync(cuit.Value, ct);
                if (effective != supplier.ReprominStatus)
                {
                    toReassess.Add(supplier.Id);
                }
            }
        }

        foreach (var supplierId in toReassess)
        {
            await assessment.AssessAsync(supplierId, ct);
        }

        if (updated > 0)
        {
            db.AuditLog.Add(new AuditEntry(userId, "repromin.importar", "Repromin", Guid.Empty, null,
                $"Actualizados: {updated}, re-evaluados: {toReassess.Count}", clock.GetUtcNow()));
            await db.SaveChangesAsync(ct);
        }

        return new ReprominImportResultDto(updated, toReassess.Count, errors);
    }

    public async Task<IReadOnlyList<EvaluationDto>> UpdateSupplierAsync(Guid supplierId, UpdateReprominRequest request, Guid userId,
        CancellationToken ct)
    {
        var supplier = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == supplierId, ct)
            ?? throw new NotFoundException("Proveedor inexistente.");

        var before = System.Text.Json.JsonSerializer.Serialize(new { status = supplier.ReprominStatus.ToString() });
        await repromin.UpsertAsync(new ReprominEntry(supplier.Cuit.Value, request.Status, request.ValidUntil), ct);

        var evaluations = await assessment.AssessAsync(supplierId, ct);
        var after = request.ValidUntil is { } until
            ? $"{request.Status} (vence {until:yyyy-MM-dd})"
            : request.Status.ToString();

        db.AuditLog.Add(new AuditEntry(userId, "repromin.actualizar", nameof(Supplier), supplierId, before, after, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);

        return [.. evaluations.Select(e => e.ToDto())];
    }

    private static bool TryParseStatus(string raw, out ReprominStatus status)
    {
        switch (raw.Trim().ToUpperInvariant().Replace(" ", "").Replace("_", "").Replace("-", ""))
        {
            case "REGISTERED" or "INSCRIPTO" or "VIGENTE":
                status = ReprominStatus.Registered;
                return true;
            case "NOTREGISTERED" or "NOINSCRIPTO":
                status = ReprominStatus.NotRegistered;
                return true;
            case "EXPIRED" or "VENCIDO":
                status = ReprominStatus.Expired;
                return true;
            case "UNKNOWN" or "SINDATOS":
                status = ReprominStatus.Unknown;
                return true;
            default:
                status = default;
                return false;
        }
    }
}
