// Generates the fictitious demo data set (spec §10): 1 mining company with 2 projects, 40 suppliers with their documents
// (PDF + extraction sidecar), 12 months of evaluation history, 600 purchase orders and the three demo users.
//
//   dotnet run --project seed            → recreates the database and the demo files
//   ConnectionStrings__Default=...       → target another database

using System.Globalization;

using Arraigo.Application;
using Arraigo.Application.Documents;
using Arraigo.Application.Suppliers;
using Arraigo.Domain;
using Arraigo.Domain.Common;
using Arraigo.Domain.Documents;
using Arraigo.Domain.Locality;
using Arraigo.Infrastructure;
using Arraigo.Infrastructure.Identity;
using Arraigo.Infrastructure.Persistence;
using Arraigo.Infrastructure.Repromin;
using Arraigo.Seed;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

const string DemoPassword = "Demo1234!";
var root = FindRepoRoot();
var defaultDemoDocs = Path.Combine(root, "seed", "demo-docs");

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.Sources.Clear();
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["ConnectionStrings:Default"] = "Host=localhost;Port=5432;Database=arraigo;Username=postgres;Password=postgres",
    ["Jobs:Mode"] = "Inline",
    ["Extraction:Provider"] = "Fake",
    ["Extraction:FakeDataDirectory"] = defaultDemoDocs,
    ["Rules:Directory"] = Path.Combine(root, "rules"),
    ["Storage:Root"] = Path.Combine(root, "src", "Arraigo.Api", "App_Data", "files"),
    ["Logging:LogLevel:Default"] = "Warning",
    ["Logging:LogLevel:Arraigo.Seed"] = "Information",
});
builder.Configuration.AddEnvironmentVariables();
var demoDocs = Path.GetFullPath(builder.Configuration["Extraction:FakeDataDirectory"]!);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, root);
builder.Services.AddScoped<IBackgroundJobs, CollectingJobs>(); // the seed processes documents itself, once per supplier

using var host = builder.Build();
var log = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Arraigo.Seed");
var clock = host.Services.GetRequiredService<TimeProvider>();
var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
var random = new Random(2827);

// ---- 1. Fresh database and files -----------------------------------------------------------
await using (var scope = host.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ArraigoDbContext>();

    // --if-empty: used on deploy, so a restart never wipes an existing demo.
    if (args.Contains("--if-empty") && await db.Database.CanConnectAsync()
        && (await db.Database.GetAppliedMigrationsAsync()).Any() && await db.MiningCompanies.AnyAsync())
    {
        log.LogInformation("La base ya tiene datos: no se regenera la demo.");
        return;
    }

    log.LogInformation("Recreando la base de datos…");
    await db.Database.EnsureDeletedAsync();
}

await host.Services.InitializeDatabaseAsync();
if (Directory.Exists(demoDocs))
{
    Directory.Delete(demoDocs, recursive: true);
}

var storageRoot = builder.Configuration["Storage:Root"]!;
if (Directory.Exists(storageRoot))
{
    Directory.Delete(storageRoot, recursive: true);
}

// ---- 2. Mining company, projects and users ------------------------------------------------
var cuits = new CuitSequence();
Guid miningId;
List<MiningProject> projects;
await using (var scope = host.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ArraigoDbContext>();
    var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

    var mining = new MiningCompany("Minera Demo Cordillera S.A.", cuits.Next("30"), clock.GetUtcNow());
    db.MiningCompanies.Add(mining);
    projects =
    [
        new MiningProject(mining.Id, "Proyecto Altos de Iglesia", "Iglesia", rigiAdhered: true),
        new MiningProject(mining.Id, "Proyecto Valle Jáchal", "Jáchal", rigiAdhered: false),
    ];
    db.Projects.AddRange(projects);
    await db.SaveChangesAsync();
    miningId = mining.Id;

    await CreateUser(users, "minera@demo.com", "Minera Demo Cordillera", Roles.Mining, mining.Id);
    await CreateUser(users, "admin@demo.com", "Administración Arraigo", Roles.Admin, null);
}

// ---- 3. Suppliers, documents and evaluations -------------------------------------------------
var specs = Suppliers.All(today);
var factory = new DemoDocuments(demoDocs, today, random, specs);
var supplierIds = new Dictionary<string, Guid>();

foreach (var spec in specs)
{
    await using var scope = host.Services.CreateAsyncScope();
    var sp = scope.ServiceProvider;
    var db = sp.GetRequiredService<ArraigoDbContext>();

    var supplier = new Supplier(spec.Name, cuits.Next("30"), clock.GetUtcNow().AddMonths(-14));
    supplier.UpdateProfile(spec.Name,
        new Address(spec.FiscalProvince, spec.FiscalDepartment, spec.FiscalDepartment),
        new Address(spec.OperationalProvince, spec.OperationalDepartment, spec.OperationalDepartment),
        spec.Site, spec.Iibb, spec.Category, spec.LocalCapitalPct, spec.NationalCapitalPct);
    db.Suppliers.Add(supplier);
    db.ReprominRegistry.Add(new ReprominRecord { Cuit = supplier.Cuit.Value, Status = spec.Repromin, ValidUntil = today.AddYears(1) });
    await db.SaveChangesAsync();
    supplierIds[spec.Name] = supplier.Id;

    var documents = factory.Build(spec, supplier.Cuit, cuits.Next("30"));

    // Monthly history: what the supplier looked like on the first day of each of the last 12 months.
    // The demo supplier has none: it starts the demo with no documents and no verdict.
    var assessment = sp.GetRequiredService<SupplierAssessmentService>();
    var start = new DateOnly(today.Year, today.Month, 1).AddMonths(-12);
    for (var month = start; month < today && spec.DemoUserEmail is null; month = month.AddMonths(1))
    {
        foreach (var regime in Enum.GetValues<Regime>())
        {
            db.Evaluations.Add(await assessment.EvaluateAsync(supplier, HistoricalFacts(spec, month), regime, month, CancellationToken.None));
        }
    }

    await db.SaveChangesAsync();

    if (spec.DemoUserEmail is { } email)
    {
        // The demo supplier user uploads its own documents during the demo (they wait in seed/demo-docs/<slug>/).
        await CreateUser(sp.GetRequiredService<UserManager<AppUser>>(), email, spec.Name, Roles.Supplier, supplier.Id);
        log.LogInformation("Proveedor demo {Name}: documentos listos para subir en {Dir}", spec.Name, Path.Combine(demoDocs, spec.Slug));
        continue;
    }

    // Today: upload the documents through the real pipeline (storage → Fake extractor → validations → evaluation).
    var uploads = sp.GetRequiredService<DocumentService>();
    var processor = sp.GetRequiredService<DocumentProcessor>();
    foreach (var doc in documents)
    {
        await using var file = File.OpenRead(doc.PdfPath);
        var uploaded = await uploads.UploadAsync(supplier.Id, doc.Type, file, Path.GetFileName(doc.PdfPath), file.Length, CancellationToken.None);
        await processor.ProcessAsync(uploaded.Id, CancellationToken.None, assess: false);
    }

    var evaluations = await assessment.AssessAsync(supplier.Id, CancellationToken.None);

    // Six months of payroll history before the current period (the current one comes from the uploaded DDJJ).
    var payroll = (PayrollDeclarationData)documents.Single(d => d.Type == DocumentType.PayrollDeclaration).Data;
    db.PayrollSnapshots.AddRange(factory.History(spec, supplier.Id, payroll, months: 6, clock.GetUtcNow()));
    await db.SaveChangesAsync();
    log.LogInformation("{Profile,-14} {Name,-45} SJ={SJ,-5} RIGI={Rigi}", spec.Profile, spec.Name,
        evaluations.Single(e => e.Regime == Regime.SanJuan2827M).IsLocal, evaluations.Single(e => e.Regime == Regime.Rigi).IsLocal);
}

// ---- 4. Purchase orders ---------------------------------------------------------------------
await using (var scope = host.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ArraigoDbContext>();
    var firstDay = new DateOnly(today.Year, today.Month, 1).AddMonths(-12);
    var days = new DateOnly(today.Year, today.Month, 1).DayNumber - firstDay.DayNumber;
    var orders = new List<PurchaseOrder>();

    // Bigger suppliers get more orders; the facade/RIGI-only ones are big on purpose so the San Juan share stays below target.
    var weighted = specs.SelectMany(s => Enumerable.Repeat(s, s.Profile switch
    {
        Profile.RigiOnly => 4,
        Profile.Facade => 3,
        _ => s.Employees > 40 ? 3 : 2,
    })).ToList();

    // Monthly USD -> ARS exchange rates covering the seeded order window.
    var rates = Enumerable.Range(0, 14)
        .Select(m => new ExchangeRate("USD", new DateOnly(firstDay.Year, firstDay.Month, 1).AddMonths(m), 980m + m * 12m))
        .ToList();
    db.ExchangeRates.AddRange(rates);

    for (var i = 0; i < 600; i++)
    {
        var spec = weighted[random.Next(weighted.Count)];
        var project = i % 5 < 3 ? projects[0] : projects[1];
        var type = OrderTypeFor(spec.Category, random);
        var orderDate = firstDay.AddDays(random.Next(0, days));
        var isUsd = type != OrderType.Services && i % 5 == 0;
        var amount = isUsd
            ? (type == OrderType.Works ? random.Next(8, 85) * 1_000m : random.Next(2, 30) * 1_000m)
            : type switch
            {
                OrderType.Works => random.Next(8_000, 90_000) * 1_000m,
                OrderType.Goods => random.Next(500, 28_000) * 1_000m,
                _ => random.Next(1_200, 16_000) * 1_000m,
            };
        orders.Add(new PurchaseOrder(project.Id, supplierIds[spec.Name], orderDate, amount, isUsd ? "USD" : "ARS", type,
            Description(type, random)));
    }

    db.PurchaseOrders.AddRange(orders);
    await db.SaveChangesAsync();
    log.LogInformation("{Count} órdenes de compra entre {From:dd/MM/yyyy} y {To:dd/MM/yyyy}", orders.Count, firstDay, firstDay.AddDays(days - 1));

    // Example CSV for the import endpoint.
    var sample = string.Join('\n', new[] { "fecha,cuit_proveedor,monto,moneda,tipo,descripcion" }.Concat(
        specs.Take(5).Select((s, n) => string.Create(CultureInfo.InvariantCulture,
            $"{today.AddDays(-n - 1):yyyy-MM-dd},{db.Suppliers.Single(x => x.Id == supplierIds[s.Name]).Cuit.Formatted},{(n + 1) * 1_250_000m:0.00},ARS,{(n % 2 == 0 ? "Bien" : "Servicio")},Orden de ejemplo {n + 1}"))));
    await File.WriteAllTextAsync(Path.Combine(demoDocs, "ordenes-ejemplo.csv"), sample + "\n");
}

log.LogInformation("Listo. Usuarios: proveedor@demo.com, minera@demo.com, admin@demo.com (contraseña {Password})", DemoPassword);
return;

// ---- helpers ----------------------------------------------------------------------------------

static LocalityFacts HistoricalFacts(SupplierSpec spec, DateOnly month)
{
    var residentPct = (decimal)spec.ResidentPctAt(month);
    return new LocalityFacts
    {
        ReprominRegistered = spec.Repromin == ReprominStatus.Registered,
        HasOperationalSiteInSanJuan = Provinces.IsSanJuan(spec.OperationalProvince) && spec.Site != SiteType.None
                                      && spec.Defect is not (Defect.NoLicense or Defect.LicenseOutside),
        PaysIibbInSanJuan = spec.Iibb == IibbJurisdiction.SanJuanLocal
                            || (spec.Iibb == IibbJurisdiction.MultilateralAgreement && Provinces.IsSanJuan(spec.IibbSeat)),
        ResidentEmployeesPct = residentPct,
        LocalCapitalPct = spec.LocalCapitalPct,
        NationalCapitalPct = spec.NationalCapitalPct,
        DomiciledInArgentina = Provinces.IsArgentine(spec.FiscalProvince),
        TotalEmployees = spec.Employees,
        OperationalDepartment = spec.OperationalDepartment,
        Category = spec.Category,
    };
}

static OrderType OrderTypeFor(SupplierCategory category, Random random) => category switch
{
    SupplierCategory.Industrial => random.NextDouble() < 0.55 ? OrderType.Goods : OrderType.Works,
    SupplierCategory.Commercial => random.NextDouble() < 0.9 ? OrderType.Goods : OrderType.Services,
    _ => random.NextDouble() < 0.85 ? OrderType.Services : OrderType.Works,
};

static string Description(OrderType type, Random random)
{
    string[] options = type switch
    {
        OrderType.Goods => ["Repuestos de equipos de acarreo", "Insumos de perforación", "Elementos de protección personal", "Cañerías y válvulas", "Neumáticos fuera de ruta"],
        OrderType.Works => ["Ampliación de campamento", "Obra civil en planta de procesos", "Montaje de estructura metálica", "Mejora de camino de acceso"],
        _ => ["Servicio de transporte de personal", "Servicio de comedor", "Mantenimiento preventivo", "Monitoreo ambiental", "Servicio de limpieza industrial"],
    };
    return options[random.Next(options.Length)];
}

static async Task CreateUser(UserManager<AppUser> users, string email, string name, string role, Guid? organizationId)
{
    var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = name, OrganizationId = organizationId };
    var result = await users.CreateAsync(user, DemoPassword);
    if (!result.Succeeded)
    {
        throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }

    await users.AddToRoleAsync(user, role);
}

static string FindRepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Arraigo.slnx")))
    {
        dir = dir.Parent;
    }

    return dir?.FullName ?? Directory.GetCurrentDirectory();
}

namespace Arraigo.Seed
{
    /// <summary>Generates valid, clearly fictitious CUITs (30-79xxxxxx-d).</summary>
    internal sealed class CuitSequence
    {
        private int _next = 79_000_100;

        public Cuit Next(string prefix)
        {
            while (true)
            {
                var body = $"{prefix}{_next++:D8}";
                if (Cuit.ComputeCheckDigit(body) is { } digit)
                {
                    return Cuit.Create(body + digit);
                }
            }
        }
    }

    internal sealed class CollectingJobs : IBackgroundJobs
    {
        public Task EnqueueDocumentProcessingAsync(Guid documentId) => Task.CompletedTask;
    }
}
