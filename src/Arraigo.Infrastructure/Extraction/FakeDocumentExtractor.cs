using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;

using Arraigo.Application;
using Arraigo.Domain;

using Microsoft.Extensions.Logging;

namespace Arraigo.Infrastructure.Extraction;

/// <summary>
/// Offline extractor for tests and demos. Demo PDFs live next to a sidecar file
/// (<c>archivo.pdf</c> → <c>archivo.extraction.json</c>). Since uploads lose the original path, the uploaded file is
/// matched by SHA-256 against the demo directory. Unknown files return low confidence so they go to manual review.
/// </summary>
public sealed class FakeDocumentExtractor(string dataDirectory, ILogger<FakeDocumentExtractor> logger) : IDocumentExtractor
{
    private readonly ConcurrentDictionary<string, string> _index = new();
    private readonly ConcurrentDictionary<string, byte> _indexedFiles = new(StringComparer.OrdinalIgnoreCase);

    public async Task<ExtractionResult> ExtractAsync(DocumentType type, Stream file, string contentType, CancellationToken ct)
    {
        var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, ct));
        var sidecar = FindSidecar(hash);
        if (sidecar is null)
        {
            logger.LogWarning("FakeDocumentExtractor: archivo sin datos de demo ({Hash}).", hash[..12]);
            return new ExtractionResult("{}", new Dictionary<string, double>(), "Archivo desconocido para el extractor de demo.");
        }

        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(sidecar, ct));
        var root = json.RootElement;
        var confidence = root.TryGetProperty("confidence", out var c)
            ? c.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble())
            : [];
        return new ExtractionResult(root.GetProperty("data").GetRawText(), confidence);
    }

    private string? FindSidecar(string hash)
    {
        if (!_index.ContainsKey(hash))
        {
            IndexNewFiles();
        }

        return _index.GetValueOrDefault(hash);
    }

    /// <summary>Hashes only demo files not seen before, so repeated misses stay cheap.</summary>
    private void IndexNewFiles()
    {
        if (!Directory.Exists(dataDirectory))
        {
            return;
        }

        foreach (var pdf in Directory.EnumerateFiles(dataDirectory, "*.*", SearchOption.AllDirectories)
                     .Where(f => !f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
        {
            var sidecar = Path.Combine(Path.GetDirectoryName(pdf)!, Path.GetFileNameWithoutExtension(pdf) + ".extraction.json");
            if (File.Exists(sidecar) && _indexedFiles.TryAdd(pdf, 0))
            {
                using var stream = File.OpenRead(pdf);
                _index[Convert.ToHexStringLower(SHA256.HashData(stream))] = sidecar;
            }
        }
    }
}
