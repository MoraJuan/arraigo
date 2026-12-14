namespace Arraigo.Domain.Documents;

public sealed record ValidationFinding(string Code, Severity Severity, string Message, IReadOnlyList<Guid> DocumentIds);

public static class FindingCodes
{
    public const string CuitMismatch = "CUIT_NO_COINCIDE";
    public const string CuitInvalid = "CUIT_INVALIDO";
    public const string Expired = "DOC_VENCIDO";
    public const string ExpiringSoon = "DOC_POR_VENCER";
    public const string PayrollMismatch = "NOMINA_NO_COINCIDE";
    public const string ArtInsufficient = "ART_INSUFICIENTE";
    public const string OutdatedPeriod = "PERIODO_DESACTUALIZADO";
    public const string LowConfidence = "BAJA_CONFIANZA_IA";
}

/// <summary>A document as seen by the validator: its id, type, parsed data and per-field confidence.</summary>
public sealed record DocumentInput(
    Guid Id,
    DocumentType Type,
    DocumentData Data,
    IReadOnlyDictionary<string, double> FieldConfidence);
