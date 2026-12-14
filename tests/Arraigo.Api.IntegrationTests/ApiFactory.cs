using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using Arraigo.Application;
using Arraigo.Domain;
using Arraigo.Domain.Common;
using Arraigo.Domain.Documents;
using Arraigo.Infrastructure.Identity;
using Arraigo.Infrastructure.Persistence;
using Arraigo.Infrastructure.Repromin;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Arraigo.Api.IntegrationTests;

/// <summary>
/// Boots the real API against a throwaway PostgreSQL database (ADR-003), with inline jobs and the Fake extractor.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Password123!";

    private readonly string _database = $"arraigo_test_{Guid.NewGuid():N}";
    // Maintenance connection: same server as the configured one, but always the "postgres" database,
    // because the configured database (e.g. "arraigo" in CI) may not exist.
    private readonly string _baseConnection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__Default")
        ?? "Host=localhost;Port=5432;Username=postgres;Password=postgres")
    { Database = "postgres" }.ConnectionString;

    public string DemoDocs { get; } = Directory.CreateTempSubdirectory("arraigo-docs-").FullName;
    private readonly string _storage = Directory.CreateTempSubdirectory("arraigo-files-").FullName;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private string ConnectionString => new NpgsqlConnectionStringBuilder(_baseConnection) { Database = _database }.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("Jobs:Mode", "Inline");
        builder.UseSetting("Extraction:Provider", "Fake");
        builder.UseSetting("Extraction:FakeDataDirectory", DemoDocs);
        builder.UseSetting("Storage:Root", _storage);
        builder.UseSetting("RateLimits:LoginPerMinute", "10000");
        builder.UseSetting("RateLimits:UploadsPerMinute", "10000");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
    }

    public Task InitializeAsync()
    {
        _ = Server; // starts the app, which migrates the database and creates the roles
        return Task.CompletedTask;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var conn = new NpgsqlConnection(_baseConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)", conn);
        await cmd.ExecuteNonQueryAsync();
        Directory.Delete(DemoDocs, true);
        Directory.Delete(_storage, true);
    }

    // ---- helpers -------------------------------------------------------------------------------

    private int _cuitSequence = 71_000_000;

    public string NewCuit()
    {
        while (true)
        {
            var body = $"30{Interlocked.Increment(ref _cuitSequence):D8}";
            if (Cuit.ComputeCheckDigit(body) is { } d)
            {
                return body + d;
            }
        }
    }

    public async Task<(HttpClient Client, Guid SupplierId, string Cuit)> NewSupplierAsync(bool registeredInRepromin = true)
    {
        var cuit = NewCuit();
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register-proveedor",
            new { email = $"{cuit}@test.com", password = Password, cuit, legalName = $"Proveedor {cuit}" });
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        if (registeredInRepromin)
        {
            await WithDbAsync(async db =>
            {
                db.ReprominRegistry.Add(new ReprominRecord { Cuit = cuit, Status = ReprominStatus.Registered, ValidUntil = Today.AddYears(1) });
                await db.SaveChangesAsync();
            });
        }

        return (client, auth.OrganizationId!.Value, cuit);
    }

    public async Task<HttpClient> UserClientAsync(string role, Guid? organizationId = null)
    {
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.com";
        await using (var scope = Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, DisplayName = role, OrganizationId = organizationId };
            (await users.CreateAsync(user, Password)).Succeeded.Should().BeTrue();
            await users.AddToRoleAsync(user, role);
        }

        var client = CreateClient();
        var auth = await LoginAsync(client, email, Password);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    public static async Task<AuthResponse> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
    }

    public async Task<Guid> NewMiningCompanyAsync()
    {
        var mining = new MiningCompany("Minera Test S.A.", Cuit.Create(NewCuit()), DateTimeOffset.UtcNow);
        await WithDbAsync(async db =>
        {
            db.MiningCompanies.Add(mining);
            await db.SaveChangesAsync();
        });
        return mining.Id;
    }

    public async Task WithDbAsync(Func<ArraigoDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<ArraigoDbContext>());
    }

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>Writes a unique fake PDF plus its extraction sidecar into the Fake extractor's directory.</summary>
    public byte[] DemoPdf(DocumentData data, Dictionary<string, double>? confidence = null)
    {
        var bytes = Encoding.ASCII.GetBytes($"%PDF-1.7\n% DOCUMENTO FICTICIO – DEMO {Guid.NewGuid()}\n%%EOF");
        var name = Path.Combine(DemoDocs, Guid.NewGuid().ToString("N"));
        File.WriteAllBytes(name + ".pdf", bytes);
        using var parsed = JsonDocument.Parse(data.ToJson());
        File.WriteAllText(name + ".extraction.json", JsonSerializer.Serialize(new
        {
            data = parsed.RootElement,
            confidence = confidence ?? parsed.RootElement.EnumerateObject().ToDictionary(p => p.Name, _ => 0.98),
        }));
        return bytes;
    }

    public static async Task<HttpResponseMessage> UploadAsync(HttpClient client, DocumentType type, byte[] content, string name = "doc.pdf")
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent(type.ToString()), "tipo" },
            { new ByteArrayContent(content) { Headers = { ContentType = new MediaTypeHeaderValue("application/pdf") } }, "archivo", name },
        };
        return await client.PostAsync("/api/v1/me/documentos", form);
    }

    /// <summary>The six documents of a supplier that is clearly local for San Juan.</summary>
    public IEnumerable<(DocumentType Type, DocumentData Data)> LocalDocuments(string cuit, int employees = 10, int residents = 9)
    {
        var period = new DateOnly(Today.Year, Today.Month, 1).AddMonths(-1).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        yield return (DocumentType.ArcaCertificate, new ArcaCertificateData(cuit, "Proveedor", "San Juan", "Iglesia", "Rodeo", ["Servicios"], Today.AddDays(-3)));
        yield return (DocumentType.F931, new F931Data(cuit, period, employees));
        yield return (DocumentType.PayrollDeclaration, new PayrollDeclarationData(cuit, period,
        [
            .. Enumerable.Range(0, residents).Select(i => new PayrollEmployee($"2000000{i:D3}0", "Iglesia", "San Juan")),
            .. Enumerable.Range(0, employees - residents).Select(i => new PayrollEmployee($"2100000{i:D3}0", "Las Heras", "Mendoza")),
        ]));
        yield return (DocumentType.ArtCertificate, new ArtCertificateData(cuit, "ART Test", Today.AddMonths(-6), Today.AddMonths(6), employees));
        yield return (DocumentType.IibbCertificate, new IibbCertificateData(cuit, IibbJurisdiction.SanJuanLocal, "San Juan", Today.AddDays(-30)));
        yield return (DocumentType.SiteLicense, new SiteLicenseData(cuit, "Ruta 150 km 1", "Rodeo", "Iglesia", "San Juan", SiteType.Workshop, "Iglesia", Today.AddYears(1)));
    }
}

[CollectionDefinition(nameof(ApiCollection))]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>;

public sealed record EvaluationView(Regime Regime, bool IsLocal, string Summary, List<RuleOutcome> Outcomes, string RulesVersion);

public sealed record DocumentView(Guid Id, DocumentType Type, DocumentStatus Status, List<ValidationFinding> Findings);
