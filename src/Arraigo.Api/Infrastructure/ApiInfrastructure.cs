using System.Security.Claims;

using Arraigo.Application;
using Arraigo.Domain.Common;
using Arraigo.Infrastructure.Identity;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Arraigo.Api.Infrastructure;

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal User => accessor.HttpContext?.User ?? new ClaimsPrincipal();

    public Guid UserId => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : Guid.Empty;
    public string Role => User.FindFirstValue(ClaimTypes.Role) ?? "";
    public Guid? OrganizationId => Guid.TryParse(User.FindFirstValue(ArraigoClaims.OrganizationId), out var id) ? id : null;

    /// <summary>The organization the caller belongs to; required for supplier and mining endpoints.</summary>
    public Guid RequireOrganization() =>
        OrganizationId ?? throw new ForbiddenException("Tu usuario no está asociado a una organización.");

    public string Email => User.FindFirstValue("email") ?? "";
    public string DisplayName => User.FindFirstValue("name") ?? "";
    public DateTimeOffset? ExpiresAt =>
        long.TryParse(User.FindFirstValue("exp"), out var exp) ? DateTimeOffset.FromUnixTimeSeconds(exp) : null;
}

public static class AuthCookies
{
    public const string TokenName = "arraigo_token";

    public static CookieOptions Build(HttpContext http, IConfiguration configuration, IHostEnvironment env, DateTimeOffset? expires = null)
    {
        var sameSite = Enum.TryParse<SameSiteMode>(configuration["Auth:CookieSameSite"], true, out var parsed)
            ? parsed
            : SameSiteMode.Lax;
        var secure = sameSite == SameSiteMode.None || http.Request.IsHttps || !env.IsDevelopment();

        return new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            Path = "/",
            SameSite = sameSite,
            Secure = secure,
            Expires = expires,
        };
    }
}

/// <summary>Maps application exceptions to RFC 7807 ProblemDetails with Spanish, user-facing messages.</summary>
public sealed class AppExceptionHandler(IProblemDetailsService problemDetails, ILogger<AppExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "No encontrado"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Sin permiso"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflicto"),
            InputException or DomainException => (StatusCodes.Status400BadRequest, "Datos inválidos"),
            _ => (StatusCodes.Status500InternalServerError, "Error inesperado"),
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Error no controlado en {Path}", http.Request.Path);
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = status == StatusCodes.Status500InternalServerError ? "Ocurrió un error inesperado. Probá de nuevo." : exception.Message,
        };
        if (exception is InputException { Errors.Count: > 0 } input)
        {
            problem.Extensions["errors"] = input.Errors;
        }

        http.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problem, Exception = exception });
    }
}

/// <summary>Adds the Bearer scheme to the OpenAPI document so Swagger UI can send the JWT.</summary>
internal sealed class BearerSecurityTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken ct)
    {
        document.Info.Title = "Arraigo API";
        document.Info.Description = "Precalificación de proveedores mineros (San Juan / RIGI). Datos ficticios.";
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
        };
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] });
        return Task.CompletedTask;
    }
}
