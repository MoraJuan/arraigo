namespace Arraigo.Domain;

/// <summary>Outcome of a single rule: what was observed vs. what the rule requires, in plain Spanish.</summary>
public sealed record RuleOutcome(string Rule, string Label, bool Passed, string? Observed, string? Required, string Message, string? Unit = null);

/// <summary>
/// Immutable record of "is this supplier local for this regime on this date, and why".
/// Never updated: every (re)evaluation appends a new row.
/// </summary>
public sealed class LocalityEvaluation
{
    private LocalityEvaluation() { }

    public LocalityEvaluation(Guid supplierId, Regime regime, string rulesVersion, DateTimeOffset evaluatedAt,
        DateOnly referenceDate, IReadOnlyList<RuleOutcome> outcomes, IReadOnlyList<Guid> documentIds,
        IReadOnlyDictionary<string, string>? attributes = null)
    {
        Id = Guid.NewGuid();
        SupplierId = supplierId;
        Regime = regime;
        RulesVersion = rulesVersion;
        EvaluatedAt = evaluatedAt;
        ReferenceDate = referenceDate;
        Outcomes = [.. outcomes];
        IsLocal = outcomes.Count > 0 && outcomes.All(o => o.Passed);
        DocumentIds = [.. documentIds];
        Attributes = attributes is null ? [] : new(attributes);
    }

    public Guid Id { get; private set; }
    public Guid SupplierId { get; private set; }
    public Regime Regime { get; private set; }
    public string RulesVersion { get; private set; } = "";
    public DateTimeOffset EvaluatedAt { get; private set; }
    public DateOnly ReferenceDate { get; private set; }
    public bool IsLocal { get; private set; }
    public List<RuleOutcome> Outcomes { get; private set; } = [];
    public List<Guid> DocumentIds { get; private set; } = [];

    /// <summary>Informative attributes that never exclude (e.g. community supplier, category).</summary>
    public Dictionary<string, string> Attributes { get; private set; } = [];

    public string Summary => IsLocal
        ? $"Es local para {RegimeNames.Of(Regime)}."
        : $"No es local para {RegimeNames.Of(Regime)}: {string.Join(" ", Outcomes.Where(o => !o.Passed).Select(o => o.Message))}";
}

public static class RegimeNames
{
    public static string Of(Regime regime) => regime switch
    {
        Regime.SanJuan2827M => "San Juan",
        Regime.Rigi => "el RIGI",
        _ => regime.ToString(),
    };
}

public sealed class AuditEntry
{
    private AuditEntry() { }

    public AuditEntry(Guid? userId, string action, string entity, Guid entityId, string? before, string? after,
        DateTimeOffset at)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        Action = action;
        Entity = entity;
        EntityId = entityId;
        Before = before;
        After = after;
        At = at;
    }

    public Guid Id { get; private set; }
    public Guid? UserId { get; private set; }
    public string Action { get; private set; } = "";
    public string Entity { get; private set; } = "";
    public Guid EntityId { get; private set; }
    public string? Before { get; private set; }
    public string? After { get; private set; }
    public DateTimeOffset At { get; private set; }
}

/// <summary>Idempotency record for outbound notifications (documents, expiry alerts, summaries).</summary>
public sealed class NotificationLog
{
    private NotificationLog() { }

    public NotificationLog(string deduplicationKey, string recipientEmail, string subject, string channel, DateTimeOffset sentAt)
    {
        Id = Guid.NewGuid();
        DeduplicationKey = deduplicationKey;
        RecipientEmail = recipientEmail;
        Subject = subject;
        Channel = channel;
        SentAt = sentAt;
    }

    public Guid Id { get; private set; }
    public string DeduplicationKey { get; private set; } = "";
    public string RecipientEmail { get; private set; } = "";
    public string Subject { get; private set; } = "";
    public string Channel { get; private set; } = "";
    public DateTimeOffset SentAt { get; private set; }
}
