using Arraigo.Domain;
using Arraigo.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Admin;

public sealed class AdminService(IAppDbContext db, IUserDirectory users, TimeProvider clock)
{
    public async Task<PagedResult<AuditEntryDto>> ListAuditAsync(string? entity, DateOnly? from, DateOnly? to, int page, int pageSize,
        CancellationToken ct)
    {
        var size = Math.Clamp(pageSize, 1, 100);
        var currentPage = Math.Max(1, page);
        var query = db.AuditLog.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(entity))
        {
            var e = entity.Trim();
            query = query.Where(a => a.Entity == e);
        }

        if (from is { } start)
        {
            var startUtc = new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(a => a.At >= startUtc);
        }

        if (to is { } end)
        {
            var endUtc = new DateTimeOffset(end.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(a => a.At < endUtc);
        }

        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(a => a.At)
            .Skip((currentPage - 1) * size).Take(size)
            .ToListAsync(ct);

        var userIds = rows.Where(r => r.UserId.HasValue).Select(r => r.UserId!.Value).Distinct().ToList();
        var userMap = await users.FindByIdsAsync(userIds, ct);

        var items = rows.Select(a =>
        {
            var u = a.UserId.HasValue ? userMap.GetValueOrDefault(a.UserId.Value) : null;
            return new AuditEntryDto(a.Id, a.UserId, u?.Email, u?.DisplayName, a.Action, a.Entity, a.EntityId, a.Before, a.After, a.At);
        }).ToList();

        return new PagedResult<AuditEntryDto>(items, currentPage, size, total);
    }

    public async Task<IReadOnlyList<MiningCompanyDto>> ListMiningCompaniesAsync(CancellationToken ct)
    {
        var companies = await db.MiningCompanies.AsNoTracking().OrderBy(m => m.LegalName).ToListAsync(ct);
        var projects = await db.Projects.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);
        var byCompany = projects.ToLookup(p => p.MiningCompanyId);

        return [.. companies.Select(c => new MiningCompanyDto(
            c.Id, c.LegalName, c.Cuit.Formatted,
            [.. byCompany[c.Id].Select(p => new ProjectDto(p.Id, p.Name, p.Department, p.RigiAdhered))]))];
    }

    public async Task<MiningCompanyDto> CreateMiningCompanyAsync(CreateMiningCompanyRequest request, Guid adminUserId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.LegalName))
        {
            throw new InputException("La razón social es obligatoria.");
        }

        if (!Cuit.TryParse(request.Cuit, out var cuit))
        {
            throw new InputException("El CUIT no es válido.", new Dictionary<string, string[]> { ["cuit"] = ["Dígito verificador inválido."] });
        }

        if (await db.Organizations.AnyAsync(o => o.Cuit == cuit, ct))
        {
            throw new ConflictException("Ya existe una organización registrada con ese CUIT.");
        }

        var now = clock.GetUtcNow();
        var company = new MiningCompany(request.LegalName.Trim(), cuit, now);
        db.MiningCompanies.Add(company);
        db.AuditLog.Add(new AuditEntry(adminUserId, "minera.crear", nameof(MiningCompany), company.Id, null,
            $"{company.LegalName} ({company.Cuit.Formatted})", now));
        await db.SaveChangesAsync(ct);

        if (!string.IsNullOrWhiteSpace(request.AdminEmail))
        {
            if (string.IsNullOrWhiteSpace(request.AdminPassword))
            {
                throw new InputException("Indicá una contraseña para el usuario de la minera.");
            }

            await users.CreateUserAsync(request.AdminEmail, request.AdminPassword, company.LegalName, Roles.Mining, company.Id, ct);
        }

        return new MiningCompanyDto(company.Id, company.LegalName, company.Cuit.Formatted, []);
    }

    public async Task<ProjectDto> CreateProjectAsync(Guid miningCompanyId, CreateProjectRequest request, Guid adminUserId, CancellationToken ct)
    {
        if (!await db.MiningCompanies.AnyAsync(m => m.Id == miningCompanyId, ct))
        {
            throw new NotFoundException("Minera inexistente.");
        }

        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Department))
        {
            throw new InputException("El nombre y el departamento del proyecto son obligatorios.");
        }

        var project = new MiningProject(miningCompanyId, request.Name.Trim(), request.Department.Trim(), request.RigiAdhered);
        db.Projects.Add(project);
        db.AuditLog.Add(new AuditEntry(adminUserId, "proyecto.crear", nameof(MiningProject), project.Id, null,
            $"{project.Name} ({project.Department}, RIGI={project.RigiAdhered})", clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);

        return new ProjectDto(project.Id, project.Name, project.Department, project.RigiAdhered);
    }
}
