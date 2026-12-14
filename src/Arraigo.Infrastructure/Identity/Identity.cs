using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using Arraigo.Application;
using Arraigo.Domain;
using Arraigo.Domain.Common;
using Arraigo.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Arraigo.Infrastructure.Identity;

public sealed class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = "";
    public Guid? OrganizationId { get; set; }
}

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "arraigo";
    public string Audience { get; set; } = "arraigo-web";
    public string Key { get; set; } = "";
    public int ExpiresMinutes { get; set; } = 480;
}

public static class ArraigoClaims
{
    public const string OrganizationId = "org_id";
}

public sealed record LoginRequest(string Email, string Password);

public sealed record RegisterSupplierRequest(string Email, string Password, string Cuit, string LegalName);

public sealed record AuthResponse(string Token, DateTimeOffset ExpiresAt, string Email, string DisplayName, string Role,
    Guid? OrganizationId);

public sealed class AuthService(
    UserManager<AppUser> users,
    ArraigoDbContext db,
    IOptions<JwtOptions> jwt,
    TimeProvider clock)
{
    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || await users.IsLockedOutAsync(user) || !await users.CheckPasswordAsync(user, request.Password))
        {
            if (user is not null)
            {
                await users.AccessFailedAsync(user);
            }

            throw new InputException("Email o contraseña incorrectos.");
        }

        await users.ResetAccessFailedCountAsync(user);
        return await IssueAsync(user);
    }

    public async Task<AuthResponse> RegisterSupplierAsync(RegisterSupplierRequest request)
    {
        if (!Cuit.TryParse(request.Cuit, out var cuit))
        {
            throw new InputException("El CUIT no es válido.", new Dictionary<string, string[]> { ["cuit"] = ["Dígito verificador inválido."] });
        }

        if (await db.Organizations.AnyAsync(o => o.Cuit == cuit))
        {
            throw new ConflictException("Ya existe una organización registrada con ese CUIT.");
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        var supplier = new Supplier(request.LegalName, cuit, clock.GetUtcNow());
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync();

        var user = new AppUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            DisplayName = supplier.LegalName,
            OrganizationId = supplier.Id,
        };
        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            throw new InputException("No se pudo crear el usuario.",
                created.Errors.GroupBy(e => e.Code).ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
        }

        await users.AddToRoleAsync(user, Roles.Supplier);
        await tx.CommitAsync();
        return await IssueAsync(user);
    }

    private async Task<AuthResponse> IssueAsync(AppUser user)
    {
        var options = jwt.Value;
        var role = (await users.GetRolesAsync(user)).FirstOrDefault() ?? "";
        var expires = clock.GetUtcNow().AddMinutes(options.ExpiresMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new(JwtRegisteredClaimNames.Name, user.DisplayName),
            new(ClaimTypes.Role, role),
        };
        if (user.OrganizationId is { } org)
        {
            claims.Add(new(ArraigoClaims.OrganizationId, org.ToString()));
        }

        var token = new JwtSecurityToken(options.Issuer, options.Audience, claims, expires: expires.UtcDateTime,
            signingCredentials: new SigningCredentials(SigningKey(options), SecurityAlgorithms.HmacSha256));

        return new AuthResponse(new JwtSecurityTokenHandler().WriteToken(token), expires, user.Email ?? "", user.DisplayName, role,
            user.OrganizationId);
    }

    public static SymmetricSecurityKey SigningKey(JwtOptions options)
    {
        if (Encoding.UTF8.GetByteCount(options.Key) < 32)
        {
            throw new InvalidOperationException("Jwt:Key debe tener al menos 32 caracteres. Configurala con la variable Jwt__Key.");
        }

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key));
    }
}

public sealed class UserDirectory(UserManager<AppUser> users, ArraigoDbContext db) : IUserDirectory
{
    public async Task<IReadOnlyList<UserSummary>> FindByOrganizationAsync(Guid organizationId, CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(u => u.OrganizationId == organizationId && u.Email != null)
            .Select(u => new UserSummary(u.Id, u.Email!, u.DisplayName, u.OrganizationId))
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, UserSummary>> FindByIdsAsync(IEnumerable<Guid> userIds, CancellationToken ct)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, UserSummary>();
        }

        return await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new UserSummary(u.Id, u.Email ?? "", u.DisplayName, u.OrganizationId), ct);
    }

    public async Task CreateUserAsync(string email, string password, string displayName, string role, Guid? organizationId, CancellationToken ct)
    {
        var trimmed = email.Trim();
        var user = new AppUser
        {
            UserName = trimmed,
            Email = trimmed,
            DisplayName = displayName.Trim(),
            OrganizationId = organizationId,
        };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new InputException("No se pudo crear el usuario.",
                result.Errors.GroupBy(e => e.Code).ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
        }

        await users.AddToRoleAsync(user, role);
    }
}
