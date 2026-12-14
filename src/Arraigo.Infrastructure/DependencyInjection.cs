using Amazon;
using Amazon.Runtime;
using Amazon.S3;

using Arraigo.Application;
using Arraigo.Application.Insights;
using Arraigo.Application.Rules;
using Arraigo.Domain.Documents;
using Arraigo.Infrastructure.Extraction;
using Arraigo.Infrastructure.Identity;
using Arraigo.Infrastructure.Jobs;
using Arraigo.Infrastructure.Notifications;
using Arraigo.Infrastructure.Persistence;
using Arraigo.Infrastructure.Reports;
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
        services.AddScoped<IUserDirectory, UserDirectory>();

        services.AddSingleton(configuration.GetSection("Validation").Get<ValidationOptions>() ?? new ValidationOptions());
        services.AddSingleton(configuration.GetSection("RiskSignals").Get<RiskSignalOptions>() ?? new RiskSignalOptions());

        var rulesDir = ResolvePath(contentRoot, configuration["Rules:Directory"] ?? "rules");
        services.AddSingleton<IRuleEvaluator>(new RulesEngineEvaluator(RuleSetLoader.LoadDirectory(rulesDir)));

        AddStorage(services, configuration, contentRoot);
        AddNotifications(services, configuration);
        services.AddSingleton<IDashboardPdfExporter, DashboardPdfExporter>();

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

    private static void AddStorage(IServiceCollection services, IConfiguration configuration, string contentRoot)
    {
        var options = configuration.GetSection("Storage").Get<StorageOptions>() ?? new StorageOptions();
        if (string.Equals(options.Provider, "S3", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IAmazonS3>(_ =>
            {
                var config = new AmazonS3Config
                {
                    ForcePathStyle = options.S3.ForcePathStyle,
                };
                if (!string.IsNullOrWhiteSpace(options.S3.ServiceUrl))
                {
                    config.ServiceURL = options.S3.ServiceUrl;
                    config.AuthenticationRegion = options.S3.Region;
                }
                else
                {
                    config.RegionEndpoint = RegionEndpoint.GetBySystemName(options.S3.Region);
                }

                return !string.IsNullOrWhiteSpace(options.S3.AccessKey) && !string.IsNullOrWhiteSpace(options.S3.SecretKey)
                    ? new AmazonS3Client(new BasicAWSCredentials(options.S3.AccessKey, options.S3.SecretKey), config)
                    : new AmazonS3Client(config);
            });
            services.AddSingleton<IFileStorage>(sp => new S3FileStorage(sp.GetRequiredService<IAmazonS3>(), options.S3));
            return;
        }

        options.Root = ResolvePath(contentRoot, options.Root);
        services.AddSingleton<IFileStorage>(new LocalFileStorage(options));
    }

    private static void AddNotifications(IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection("Notifications").Get<NotificationOptions>() ?? new NotificationOptions();
        if (string.Equals(options.Provider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<INotificationSender>(new SmtpNotificationSender(options));
        }
        else if (string.Equals(options.Provider, "Resend", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<ResendNotificationSender>();
            services.AddScoped<INotificationSender>(sp =>
                new ResendNotificationSender(sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(ResendNotificationSender)), options));
        }
        else
        {
            services.AddSingleton<INotificationSender, LogNotificationSender>();
        }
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
