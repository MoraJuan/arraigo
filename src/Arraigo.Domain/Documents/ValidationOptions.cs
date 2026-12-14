namespace Arraigo.Domain.Documents;

/// <summary>Configurable thresholds for document coherence checks (spec §6.1).</summary>
public sealed record ValidationOptions
{
    public int ExpiringSoonDays { get; init; } = 15;
    public int ArcaValidityDays { get; init; } = 30;
    public int IibbValidityDays { get; init; } = 365;
    public int PayrollTolerance { get; init; }
    public double MinConfidence { get; init; } = 0.8;
}
