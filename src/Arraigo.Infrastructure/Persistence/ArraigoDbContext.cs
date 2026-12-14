using System.Text.Json;

using Arraigo.Application;
using Arraigo.Domain;
using Arraigo.Domain.Common;
using Arraigo.Domain.Documents;
using Arraigo.Infrastructure.Identity;
using Arraigo.Infrastructure.Repromin;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Arraigo.Infrastructure.Persistence;

public class ArraigoDbContext(DbContextOptions<ArraigoDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<MiningCompany> MiningCompanies => Set<MiningCompany>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<PayrollSnapshot> PayrollSnapshots => Set<PayrollSnapshot>();
    public DbSet<MiningProject> Projects => Set<MiningProject>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<LocalityEvaluation> Evaluations => Set<LocalityEvaluation>();
    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();

    /// <summary>Simulated external registry (RE.PRO.MIN.). Not part of the application model.</summary>
    public DbSet<ReprominRecord> ReprominRegistry => Set<ReprominRecord>();

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        // Evaluations are append-only: an evaluation is a historical record of a decision.
        if (ChangeTracker.Entries<LocalityEvaluation>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Las evaluaciones son inmutables: solo se pueden agregar.");
        }

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Organization>(e =>
        {
            e.ToTable("organizations");
            e.HasDiscriminator<string>("kind")
                .HasValue<MiningCompany>("mining_company")
                .HasValue<Supplier>("supplier");
            e.Property(o => o.Cuit).HasConversion(c => c.Value, v => Cuit.Create(v)).HasMaxLength(11);
            e.HasIndex(o => o.Cuit).IsUnique();
            e.Property(o => o.LegalName).HasMaxLength(200);
            e.Ignore(o => o.Type);
        });

        b.Entity<Supplier>(e =>
        {
            e.OwnsOne(s => s.FiscalAddress, a => ConfigureAddress(a, "fiscal"));
            e.OwnsOne(s => s.OperationalAddress, a => ConfigureAddress(a, "operational"));
            e.Property(s => s.OperationalSiteType).HasConversion<string>().HasMaxLength(20);
            e.Property(s => s.IibbJurisdiction).HasConversion<string>().HasMaxLength(30);
            e.Property(s => s.Category).HasConversion<string>().HasMaxLength(20);
            e.Property(s => s.ReprominStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(s => s.LocalCapitalPct).HasPrecision(5, 2);
            e.Property(s => s.NationalCapitalPct).HasPrecision(5, 2);
        });

        b.Entity<Document>(e =>
        {
            e.ToTable("documents");
            e.Property(d => d.Type).HasConversion<string>().HasMaxLength(30);
            e.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(d => d.ExtractedJson).HasColumnType("jsonb");
            e.Property(d => d.FieldConfidence).HasJson();
            e.Property(d => d.Findings).HasJson();
            e.HasIndex(d => new { d.SupplierId, d.Sha256 });
            e.HasIndex(d => d.Status);
            e.HasOne<Supplier>().WithMany().HasForeignKey(d => d.SupplierId);
        });

        b.Entity<PayrollSnapshot>(e =>
        {
            e.ToTable("payroll_snapshots");
            e.Property(p => p.Period).HasMaxLength(7);
            e.Property(p => p.EmployeesByDepartment).HasJson();
            e.Ignore(p => p.ResidentPct);
            e.HasIndex(p => new { p.SupplierId, p.Period }).IsUnique();
            e.HasOne<Supplier>().WithMany().HasForeignKey(p => p.SupplierId);
        });

        b.Entity<MiningProject>(e =>
        {
            e.ToTable("projects");
            e.HasOne<MiningCompany>().WithMany().HasForeignKey(p => p.MiningCompanyId);
        });

        b.Entity<PurchaseOrder>(e =>
        {
            e.ToTable("purchase_orders");
            e.Property(o => o.Amount).HasPrecision(18, 2);
            e.Property(o => o.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(o => o.Currency).HasMaxLength(3);
            e.HasIndex(o => new { o.ProjectId, o.Date });
            e.HasOne<MiningProject>().WithMany().HasForeignKey(o => o.ProjectId);
            e.HasOne<Supplier>().WithMany().HasForeignKey(o => o.SupplierId);
        });

        b.Entity<LocalityEvaluation>(e =>
        {
            e.ToTable("locality_evaluations");
            e.Property(x => x.Regime).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Outcomes).HasJson();
            e.Property(x => x.DocumentIds).HasJson();
            e.Property(x => x.Attributes).HasJson();
            e.Ignore(x => x.Summary);
            e.HasIndex(x => new { x.SupplierId, x.Regime, x.ReferenceDate });
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
        });

        b.Entity<AuditEntry>(e =>
        {
            e.ToTable("audit_log");
            e.Property(a => a.Before).HasColumnType("jsonb");
            e.Property(a => a.After).HasColumnType("text");
            e.HasIndex(a => new { a.Entity, a.At });
        });

        b.Entity<ExchangeRate>(e =>
        {
            e.ToTable("exchange_rates");
            e.Property(r => r.Currency).HasMaxLength(3);
            e.Property(r => r.RateToArs).HasPrecision(18, 4);
            e.HasIndex(r => new { r.Currency, r.EffectiveDate }).IsUnique();
        });

        b.Entity<NotificationLog>(e =>
        {
            e.ToTable("notification_logs");
            e.Property(n => n.DeduplicationKey).HasMaxLength(200);
            e.Property(n => n.RecipientEmail).HasMaxLength(200);
            e.Property(n => n.Subject).HasMaxLength(300);
            e.Property(n => n.Channel).HasMaxLength(30);
            e.HasIndex(n => n.DeduplicationKey).IsUnique();
        });

        b.Entity<ReprominRecord>(e =>
        {
            e.ToTable("repromin_registry_mock");
            e.HasKey(r => r.Cuit);
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        });

        b.Entity<AppUser>().HasIndex(u => u.OrganizationId);
    }

    private static void ConfigureAddress<T>(OwnedNavigationBuilder<T, Address> a, string prefix) where T : class
    {
        a.Property(x => x.Province).HasColumnName($"{prefix}_province").HasMaxLength(80);
        a.Property(x => x.Department).HasColumnName($"{prefix}_department").HasMaxLength(80);
        a.Property(x => x.Locality).HasColumnName($"{prefix}_locality").HasMaxLength(80);
        a.Ignore(x => x.IsInSanJuan);
    }
}

internal static class JsonPropertyExtensions
{
    private static readonly JsonSerializerOptions Json = DocumentData.Json;

    /// <summary>Stores a collection/value object as jsonb using System.Text.Json, with value comparison by content.</summary>
    public static PropertyBuilder<T> HasJson<T>(this PropertyBuilder<T> property) where T : class =>
        property
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, Json),
                v => JsonSerializer.Deserialize<T>(v, Json)!,
                new ValueComparer<T>(
                    (a, b) => JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json),
                    v => JsonSerializer.Serialize(v, Json).GetHashCode(StringComparison.Ordinal),
                    v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Json), Json)!));
}
