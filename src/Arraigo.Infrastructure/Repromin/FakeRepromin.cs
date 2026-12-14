using Arraigo.Application;
using Arraigo.Domain;
using Arraigo.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Infrastructure.Repromin;

/// <summary>A row of the simulated RE.PRO.MIN. registry.</summary>
public sealed class ReprominRecord
{
    public string Cuit { get; set; } = "";
    public ReprominStatus Status { get; set; }
    public DateOnly? ValidUntil { get; set; }
}

/// <summary>
/// Stand-in for the provincial registry of mining suppliers. Reads a local table seeded with fictitious data;
/// a real integration would call the provincial system behind the same <see cref="IRepromin"/> interface.
/// </summary>
public sealed class FakeRepromin(ArraigoDbContext db, TimeProvider clock) : IRepromin
{
    public async Task<ReprominStatus> GetStatusAsync(string cuit, CancellationToken ct)
    {
        var record = await db.ReprominRegistry.AsNoTracking().FirstOrDefaultAsync(r => r.Cuit == cuit, ct);
        if (record is null)
        {
            return ReprominStatus.NotRegistered;
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return record.Status == ReprominStatus.Registered && record.ValidUntil < today ? ReprominStatus.Expired : record.Status;
    }

    public async Task UpsertAsync(ReprominEntry entry, CancellationToken ct)
    {
        var existing = await db.ReprominRegistry.FirstOrDefaultAsync(r => r.Cuit == entry.Cuit, ct);
        if (existing is null)
        {
            db.ReprominRegistry.Add(new ReprominRecord { Cuit = entry.Cuit, Status = entry.Status, ValidUntil = entry.ValidUntil });
        }
        else
        {
            existing.Status = entry.Status;
            existing.ValidUntil = entry.ValidUntil;
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ReprominEntry>> ListAsync(CancellationToken ct) =>
        await db.ReprominRegistry.AsNoTracking()
            .OrderBy(r => r.Cuit)
            .Select(r => new ReprominEntry(r.Cuit, r.Status, r.ValidUntil))
            .ToListAsync(ct);
}
