using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;

using Arraigo.Application;

using Microsoft.Extensions.Logging;

namespace Arraigo.Infrastructure.Notifications;

public sealed class NotificationOptions
{
    public string Provider { get; set; } = "Log";
    public string FromEmail { get; set; } = "notificaciones@arraigo.local";
    public SmtpOptions Smtp { get; set; } = new();
    public ResendOptions Resend { get; set; } = new();
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool EnableSsl { get; set; } = true;
}

public sealed class ResendOptions
{
    public string ApiKey { get; set; } = "";
}

/// <summary>Default development/test sender: logs subject and channel without external I/O.</summary>
public sealed class LogNotificationSender(ILogger<LogNotificationSender> logger) : INotificationSender
{
    public string Channel => "log";

    public Task SendAsync(NotificationMessage message, CancellationToken ct)
    {
        logger.LogInformation("[Notificación] Para: {To} | Asunto: {Subject}", message.ToEmail, message.Subject);
        return Task.CompletedTask;
    }
}

public sealed class SmtpNotificationSender(NotificationOptions options) : INotificationSender
{
    public string Channel => "smtp";

    public async Task SendAsync(NotificationMessage message, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.Smtp.Host))
        {
            throw new InvalidOperationException("Falta Notifications:Smtp:Host para enviar correos por SMTP.");
        }

        using var client = new SmtpClient(options.Smtp.Host, options.Smtp.Port)
        {
            EnableSsl = options.Smtp.EnableSsl,
            Credentials = string.IsNullOrWhiteSpace(options.Smtp.Username)
                ? CredentialCache.DefaultNetworkCredentials
                : new NetworkCredential(options.Smtp.Username, options.Smtp.Password),
        };
        using var mail = new MailMessage(options.FromEmail, message.ToEmail, message.Subject, message.Body);
        await client.SendMailAsync(mail, ct);
    }
}

public sealed class ResendNotificationSender(HttpClient http, NotificationOptions options) : INotificationSender
{
    public string Channel => "resend";

    public async Task SendAsync(NotificationMessage message, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.Resend.ApiKey))
        {
            throw new InvalidOperationException("Falta Notifications:Resend:ApiKey para enviar correos con Resend.");
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
        {
            Content = JsonContent.Create(new
            {
                from = options.FromEmail,
                to = new[] { message.ToEmail },
                subject = message.Subject,
                text = message.Body,
            }),
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Resend.ApiKey);
        using var res = await http.SendAsync(req, ct);
        res.EnsureSuccessStatusCode();
    }
}
