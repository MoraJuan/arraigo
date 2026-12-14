using Arraigo.Application.Notifications;
using Arraigo.Application.Suppliers;
using Arraigo.Domain;
using Arraigo.Domain.Documents;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Arraigo.Application.Alerts;

public sealed class AlertService(
    IAppDbContext db,
    SupplierAssessmentService assessment,
    NotificationService notifications,
    ValidationOptions options,
    TimeProvider clock,
    ILogger<AlertService> logger)
{
    /// <summary>Current documents already expired or expiring within the configured window.</summary>
    public async Task<IReadOnlyList<ExpiryAlertDto>> ExpiringAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var limit = today.AddDays(options.ExpiringSoonDays);

        var documents = await db.Documents.AsNoTracking()
            .Where(d => d.ExpiresOn != null && d.Status != DocumentStatus.Rejected)
            .ToListAsync(ct);
        var current = documents.GroupBy(d => d.SupplierId).SelectMany(g => SupplierAssessmentService.CurrentDocuments(g))
            .Where(d => d.ExpiresOn <= limit).ToList();

        var names = await db.Suppliers.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.LegalName, ct);
        return [.. current
            .Select(d => new ExpiryAlertDto(d.Id, d.SupplierId, names.GetValueOrDefault(d.SupplierId, "?"), d.Type,
                DocumentNames.Of(d.Type), d.ExpiresOn!.Value, d.ExpiresOn.Value.DayNumber - today.DayNumber, d.ExpiresOn < today))
            .OrderBy(a => a.DaysLeft)];
    }

    /// <summary>Nightly job: re-assess every supplier with documents, then send idempotent expiry notifications.</summary>
    public async Task RunNightlyCheckAsync(CancellationToken ct)
    {
        var supplierIds = await db.Documents.Select(d => d.SupplierId).Distinct().ToListAsync(ct);
        foreach (var id in supplierIds)
        {
            await assessment.AssessAsync(id, ct);
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var limit = today.AddDays(options.ExpiringSoonDays);
        var documents = await db.Documents.AsNoTracking()
            .Where(d => d.ExpiresOn != null && d.Status != DocumentStatus.Rejected)
            .ToListAsync(ct);
        var names = await db.Suppliers.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.LegalName, ct);
        var expiring = documents.GroupBy(d => d.SupplierId)
            .SelectMany(SupplierAssessmentService.CurrentDocuments)
            .Where(d => d.ExpiresOn <= limit)
            .ToList();

        foreach (var doc in expiring)
        {
            await notifications.NotifyExpiringDocumentAsync(doc, names.GetValueOrDefault(doc.SupplierId, "?"), today, ct);
        }

        var alerts = expiring
            .Select(d => new ExpiryAlertDto(d.Id, d.SupplierId, names.GetValueOrDefault(d.SupplierId, "?"), d.Type,
                DocumentNames.Of(d.Type), d.ExpiresOn!.Value, d.ExpiresOn.Value.DayNumber - today.DayNumber, d.ExpiresOn < today))
            .OrderBy(a => a.DaysLeft)
            .ToList();
        await notifications.SendMiningExpirySummariesAsync(alerts, today, ct);

        logger.LogInformation("Revisión nocturna de vencimientos: {Count} proveedores re-evaluados, {Alerts} alertas",
            supplierIds.Count, alerts.Count);
    }
}
