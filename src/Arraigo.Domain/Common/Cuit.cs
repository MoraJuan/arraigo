using System.Diagnostics.CodeAnalysis;

namespace Arraigo.Domain.Common;

/// <summary>
/// CUIT (Clave Única de Identificación Tributaria): 11 digits, the last one is a modulo-11 check digit.
/// </summary>
public sealed record Cuit
{
    private static readonly int[] Weights = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];

    private Cuit(string value) => Value = value;

    /// <summary>Normalized value: 11 digits, no dashes.</summary>
    public string Value { get; }

    public string Formatted => $"{Value[..2]}-{Value[2..10]}-{Value[10]}";

    /// <summary>Returns the check digit for the first 10 digits, or null when no valid digit exists.</summary>
    public static int? ComputeCheckDigit(string firstTenDigits)
    {
        if (firstTenDigits.Length != 10 || !firstTenDigits.All(char.IsAsciiDigit))
        {
            return null;
        }

        var sum = 0;
        for (var i = 0; i < 10; i++)
        {
            sum += (firstTenDigits[i] - '0') * Weights[i];
        }

        var digit = 11 - (sum % 11);
        return digit switch
        {
            11 => 0,
            10 => null,
            _ => digit,
        };
    }

    public static bool TryParse(string? input, [NotNullWhen(true)] out Cuit? cuit)
    {
        cuit = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var normalized = input.Trim().Replace("-", "", StringComparison.Ordinal);
        if (normalized.Length != 11 || !normalized.All(char.IsAsciiDigit))
        {
            return false;
        }

        if (ComputeCheckDigit(normalized[..10]) != normalized[10] - '0')
        {
            return false;
        }

        cuit = new Cuit(normalized);
        return true;
    }

    public static Cuit Create(string input) =>
        TryParse(input, out var cuit) ? cuit : throw new DomainException($"El CUIT '{input}' no es válido.");

    public override string ToString() => Formatted;
}
