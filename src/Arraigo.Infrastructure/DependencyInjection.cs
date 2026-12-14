using Arraigo.Application;
using Arraigo.Application.Rules;
using Arraigo.Domain.Documents;
using Arraigo.Infrastructure.Extraction;
using Arraigo.Infrastructure.Identity;
using Arraigo.Infrastructure.Jobs;
using Arraigo.Infrastructure.Persistence;
using Arraigo.Infrastructure.Repromin;
using Arraigo.Infrastructure.Rules;
using Arraigo.Infrastructure.Storage;

using Hangfire;
using Hangfire.PostgreSql;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Arraigo.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration,
        string contentRoot)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:Default.");

        services.AddDbContext<ArraigoDbContext>(o => o.UseNpgsql(connectionString));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<ArraigoDbContext>());

        services.AddIdentityCore<AppUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 8;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ArraigoDbContext>();
        services.Configure<JwtOptions>(configuration.GetSection("Jwt"));
        services.AddScoped<AuthService>();

        services.AddSingleton(configuration.GetSection("Validation").Get<ValidationOptions>() ?? new ValidationOptions());

        var rulesDir = ResolvePath(contentRoot, configuration["Rules:Directory"] ?? "rules");
        services.AddSingleton<IRuleEvaluator>(new RulesEngineEvaluator(RuleSetLoader.LoadDirectory(rulesDir)));

        var storage = new StorageOptions { Root = ResolvePath(contentRoot, configuration["Storage:Root"] ?? "App_Data/files") };
        services.AddSingleton<IFileStorage>(new LocalFileStorage(storage));

        services.AddScoped<IRepromin, FakeRepromin>();
        AddExtractor(services, configuration, contentRoot);

        if (string.Equals(configuration["Jobs:Mode"], "Inline", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IBackgroundJobs, InlineBackgroundJobs>();
        }
        else
        {
            services.AddHangfire(h => h
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connectionString)));
            services.AddHangfireServer(o => o.WorkerCount = 2);
            services.AddScoped<IBackgroundJobs, HangfireBackgroundJobs>();
        }

        return services;
    }

    private static void AddExtractor(IServiceCollection services, IConfiguration configuration, string contentRoot)
    {
        var provider = configuration["Extraction:Provider"] ?? "Fake";
        if (string.Equals(provider, "Llm", StringComparison.OrdinalIgnoreCase))
        {
            services.AddLlmExtractor(configuration);
            return;
        }

        var dir = ResolvePath(contentRoot, configuration["Extraction:FakeDataDirectory"] ?? "seed/demo-docs");
        services.AddSingleton<IDocumentExtractor>(sp =>
            new FakeDocumentExtractor(dir, sp.GetRequiredService<ILogger<FakeDocumentExtractor>>()));
    }

    public static string ResolvePath(string contentRoot, string path) =>
        Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(contentRoot, path));

    /// <summary>Applies migrations and makes sure the three roles exist.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ArraigoDbContext>();
        await db.Database.MigrateAsync();

        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[] { Roles.Supplier, Roles.Mining, Roles.Admin })
        {
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new IdentityRole<Guid>(role));
            }
        }

        if (scope.ServiceProvider.GetService<IHostEnvironment>() is { } env)
        {
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Arraigo")
                .LogInformation("Base de datos lista ({Environment})", env.EnvironmentName);
        }
    }
}
