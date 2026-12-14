using System.Text;

using Arraigo.Domain;
using Arraigo.Domain.Documents;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Arraigo.Application.Notifications;

public sealed class NotificationService(
    IAppDbContext db,
    IUserDirectory users,
    INotificationSender sender,
    TimeProvider clock,
    ILogger<NotificationService> logger)
{
    public async Task NotifyDocumentStatusAsync(Document doc, string supplierName, CancellationToken ct)
    {
        if (doc.Status is not (DocumentStatus.Observed or DocumentStatus.NeedsReview or DocumentStatus.Rejected))
        {
            return;
        }

        var recipients = await users.FindByOrganizationAsync(doc.SupplierId, ct);
        if (recipients.Count == 0)
        {
            return;
        }

        var docName = DocumentNames.Of(doc.Type);
        var (subject, body) = doc.Status switch
        {
            DocumentStatus.Observed => (
                $"Documento observado: {docName}",
                $"Hola {supplierName},\n\nTu documento «{docName}» quedó observado tras la validación automática:\n" +
                string.Join("\n", doc.Findings.Select(f => $"- {f.Message}")) +
                "\n\nRevisalo y subí una nueva versión para mantener tu condición de proveedor local."),
            DocumentStatus.NeedsReview => (
                $"Documento en revisión manual: {docName}",
                $"Hola {supplierName},\n\nTu documento «{docName}» pasó a revisión manual" +
                (string.IsNullOrWhiteSpace(doc.ProcessingError) ? "." : $" ({doc.ProcessingError}).") +
                "\nTe avisaremos cuando sea verificado."),
            _ => (
                $"Documento rechazado: {docName}",
                $"Hola {supplierName},\n\nTu documento «{docName}» fue rechazado en revisión" +
                (string.IsNullOrWhiteSpace(doc.ProcessingError) ? "." : $": {doc.ProcessingError}.") +
                "\nSubí un documento corregido desde tu expediente."),
        };

        var stamp = doc.ReviewedAt?.ToUnixTimeSeconds() ?? doc.ExtractionAttempts;
        foreach (var recipient in recipients)
        {
            var key = $"doc-status:{doc.Id}:{doc.Status}:{stamp}:{recipient.Email.ToLowerInvariant()}";
            await SendOnceAsync(key, recipient.Email, subject, body, ct);
        }
    }

    public async Task NotifyExpiringDocumentAsync(Document doc, string supplierName, DateOnly today, CancellationToken ct)
    {
        if (doc.ExpiresOn is not { } expiresOn)
        {
            return;
        }

        var recipients = await users.FindByOrganizationAsync(doc.SupplierId, ct);
        if (recipients.Count == 0)
        {
            return;
        }

        var expired = expiresOn < today;
        var bucket = expired ? "expired" : "soon";
        var docName = DocumentNames.Of(doc.Type);
        var subject = expired
            ? $"Documento vencido: {docName}"
            : $"Documento próximo a vencer: {docName}";
        var body = expired
            ? $"Hola {supplierName},\n\nTu documento «{docName}» venció el {expiresOn:dd/MM/yyyy}. Renovalo para recuperar la condición de proveedor local."
            : $"Hola {supplierName},\n\nTu documento «{docName}» vence el {expiresOn:dd/MM/yyyy} (faltan {expiresOn.DayNumber - today.DayNumber} días). Renovalo a tiempo para no perder tu condición de local.";

        foreach (var recipient in recipients)
        {
            var key = $"doc-expiry:{doc.Id}:{bucket}:{expiresOn:yyyy-MM-dd}:{recipient.Email.ToLowerInvariant()}";
            await SendOnceAsync(key, recipient.Email, subject, body, ct);
        }
    }

    public async Task SendMiningExpirySummariesAsync(IReadOnlyList<ExpiryAlertDto> alerts, DateOnly today, CancellationToken ct)
    {
        if (alerts.Count == 0)
        {
            return;
        }

        var companies = await db.MiningCompanies.AsNoTracking().ToListAsync(ct);
        if (companies.Count == 0)
        {
            return;
        }

        var expiredCount = alerts.Count(a => a.Expired);
        var soonCount = alerts.Count - expiredCount;
        var subject = $"Resumen de vencimientos ({today:dd/MM/yyyy}): {expiredCount} vencidos, {soonCount} por vencer";

        var sb = new StringBuilder();
        sb.AppendLine($"Resumen diario de documentación de proveedores ({today:dd/MM/yyyy}):");
        sb.AppendLine($"- Vencidos: {expiredCount}");
        sb.AppendLine($"- Por vencer: {soonCount}");
        sb.AppendLine();
        foreach (var a in alerts.Take(20))
        {
            var status = a.Expired ? $"vencido hace {Math.Abs(a.DaysLeft)} días" : $"vence en {a.DaysLeft} días";
            sb.AppendLine($"• {a.SupplierName} — {a.TypeName} ({a.ExpiresOn:dd/MM/yyyy}, {status})");
        }

        if (alerts.Count > 20)
        {
            sb.AppendLine($"... y {alerts.Count - 20} más en el tablero de alertas.");
        }

        var body = sb.ToString();
        foreach (var company in companies)
        {
            var recipients = await users.FindByOrganizationAsync(company.Id, ct);
            foreach (var recipient in recipients)
            {
                var key = $"mining-expiry:{company.Id}:{today:yyyy-MM-dd}:{recipient.Email.ToLowerInvariant()}";
                await SendOnceAsync(key, recipient.Email, subject, body, ct);
            }
        }
    }

    private async Task SendOnceAsync(string deduplicationKey, string email, string subject, string body, CancellationToken ct)
    {
        if (await db.NotificationLogs.AnyAsync(n => n.DeduplicationKey == deduplicationKey, ct))
        {
            return;
        }

        await sender.SendAsync(new NotificationMessage(email, subject, body), ct);
        db.NotificationLogs.Add(new NotificationLog(deduplicationKey, email, subject, sender.Channel, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Notificación enviada ({Channel}) clave {Key}", sender.Channel, deduplicationKey);
    }
}
