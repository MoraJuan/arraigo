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
}
