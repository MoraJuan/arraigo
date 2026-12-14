using Arraigo.Domain;
using Arraigo.Domain.Documents;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application;

/// <summary>Unit of work over the application data. Implemented by EF Core in Infrastructure.</summary>
public interface IAppDbContext
{
    DbSet<Organization> Organizations { get; }
    DbSet<Supplier> Suppliers { get; }
    DbSet<MiningCompany> MiningCompanies { get; }
    DbSet<Document> Documents { get; }
    DbSet<PayrollSnapshot> PayrollSnapshots { get; }
    DbSet<MiningProject> Projects { get; }
    DbSet<PurchaseOrder> PurchaseOrders { get; }
    DbSet<ExchangeRate> ExchangeRates { get; }
    DbSet<LocalityEvaluation> Evaluations { get; }
    DbSet<AuditEntry> AuditLog { get; }
    DbSet<NotificationLog> NotificationLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface IFileStorage
{
    Task SaveAsync(string key, Stream content, CancellationToken ct);
    Task<Stream> OpenReadAsync(string key, CancellationToken ct);
    Task DeleteAsync(string key, CancellationToken ct);
}

/// <summary>Raw output of a document reader: JSON matching the type's schema plus a confidence per field.</summary>
public sealed record ExtractionResult(string? Json, IReadOnlyDictionary<string, double> FieldConfidence, string? Error = null)
{
    public static ExtractionResult Failed(string error) => new(null, new Dictionary<string, double>(), error);
}

public interface IDocumentExtractor
{
    Task<ExtractionResult> ExtractAsync(DocumentType type, Stream file, string contentType, CancellationToken ct);
}

public sealed record ReprominEntry(string Cuit, ReprominStatus Status, DateOnly? ValidUntil);

/// <summary>RE.PRO.MIN. (provincial registry of mining suppliers). Simulated in this project.</summary>
public interface IRepromin
{
    Task<ReprominStatus> GetStatusAsync(string cuit, CancellationToken ct);
    Task UpsertAsync(ReprominEntry entry, CancellationToken ct);
    Task<IReadOnlyList<ReprominEntry>> ListAsync(CancellationToken ct);
}

public sealed record NotificationMessage(string ToEmail, string Subject, string Body);

public interface INotificationSender
{
    string Channel { get; }
    Task SendAsync(NotificationMessage message, CancellationToken ct);
}

public sealed record UserSummary(Guid Id, string Email, string DisplayName, Guid? OrganizationId);

public interface IUserDirectory
{
    Task<IReadOnlyList<UserSummary>> FindByOrganizationAsync(Guid organizationId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, UserSummary>> FindByIdsAsync(IEnumerable<Guid> userIds, CancellationToken ct);
    Task CreateUserAsync(string email, string password, string displayName, string role, Guid? organizationId, CancellationToken ct);
}

public interface IDashboardPdfExporter
{
    byte[] Render(Dashboard.DashboardDto dashboard);
}

public interface IBackgroundJobs
{
    Task EnqueueDocumentProcessingAsync(Guid documentId);
}

public interface ICurrentUser
{
    Guid UserId { get; }
    string Role { get; }
    Guid? OrganizationId { get; }
}

public static class Roles
{
    public const string Supplier = "Proveedor";
    public const string Mining = "Minera";
    public const string Admin = "Admin";
}

public sealed class NotFoundException(string message) : Exception(message);

public sealed class ForbiddenException(string message) : Exception(message);

/// <summary>The request conflicts with current state (duplicate file, invalid transition...).</summary>
public sealed class ConflictException(string message) : Exception(message);

/// <summary>Input is invalid. Messages are user-facing (Spanish).</summary>
public sealed class InputException(string message, IDictionary<string, string[]>? errors = null) : Exception(message)
{
    public IDictionary<string, string[]> Errors { get; } = errors ?? new Dictionary<string, string[]>();
}
