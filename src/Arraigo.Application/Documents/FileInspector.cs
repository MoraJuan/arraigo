using System.Text.RegularExpressions;

namespace Arraigo.Application.Documents;

/// <summary>Checks the real file type from its magic bytes (never trust the extension or the client's MIME).</summary>
public static partial class FileInspector
{
    public const long MaxBytes = 10 * 1024 * 1024;

    private static readonly (string Mime, byte[] Magic)[] Signatures =
    [
        ("application/pdf", "%PDF-"u8.ToArray()),
        ("image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        ("image/jpeg", [0xFF, 0xD8, 0xFF]),
    ];

    /// <summary>Returns the detected MIME type, or null when the content is not PDF, PNG or JPEG.</summary>
    public static string? DetectMime(ReadOnlySpan<byte> header)
    {
        foreach (var (mime, magic) in Signatures)
        {
            if (header.StartsWith(magic))
            {
                return mime;
            }
        }

        return null;
    }

    /// <summary>Keeps only safe characters and strips any path component.</summary>
    public static string SanitizeFileName(string? name)
    {
        var baseName = Path.GetFileName((name ?? "").Replace('\\', '/').Split('/').Last());
        var clean = UnsafeChars().Replace(baseName, "_").Trim('.', '_', ' ');
        if (clean.Length > 120)
        {
            clean = clean[^120..];
        }

        return string.IsNullOrEmpty(clean) ? "documento" : clean;
    }

    [GeneratedRegex(@"[^\w.\- ]", RegexOptions.CultureInvariant)]
    private static partial Regex UnsafeChars();
}
