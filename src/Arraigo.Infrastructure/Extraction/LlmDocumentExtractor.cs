using System.Reflection;
using System.Text.Json;

using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;

using Arraigo.Application;
using Arraigo.Domain;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Arraigo.Infrastructure.Extraction;

/// <summary>
/// Reads a PDF or image with Claude and returns JSON constrained by a per-type schema (structured outputs).
/// Prompts and schemas are versioned files in Extraction/Prompts ({type}.v1.md / {type}.v1.schema.json).
/// Only ids and outcomes are logged, never the document or the extracted values.
/// </summary>
public sealed class LlmDocumentExtractor(
    AnthropicClient client,
    string model,
    TimeSpan timeout,
    ILogger<LlmDocumentExtractor> logger)
    : IDocumentExtractor
{
    public const string PromptVersion = "v1";

    public async Task<ExtractionResult> ExtractAsync(DocumentType type, Stream file, string contentType, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var base64 = Convert.ToBase64String(buffer.ToArray());

        ContentBlockParam source = contentType == "application/pdf"
            ? new DocumentBlockParam { Source = new Base64PdfSource { Data = base64 } }
            : new ImageBlockParam
            {
                Source = new Base64ImageSource
                {
                    Data = base64,
                    MediaType = contentType == "image/png" ? MediaType.ImagePng : MediaType.ImageJpeg,
                },
            };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        try
        {
            var response = await client.Messages.Create(new MessageCreateParams
            {
                Model = model,
                MaxTokens = 16000,
                System = PromptStore.Common,
                OutputConfig = new OutputConfig { Effort = Effort.Low, Format = new JsonOutputFormat { Schema = PromptStore.Schema(type) } },
                Messages =
                [
                    new UserMessageParam
                    {
                        Content = new List<ContentBlockParam> { source, new TextBlockParam { Text = PromptStore.Prompt(type) } },
                    },
                ],
            }, timeoutCts.Token);

            if (response.StopReason == "refusal")
            {
                logger.LogWarning("Extracción LLM rechazada por el modelo ({Type})", type);
                return ExtractionResult.Failed("el modelo no procesó el documento");
            }

            var text = string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
            using var json = JsonDocument.Parse(text);
            var confidence = json.RootElement.GetProperty("confidence").EnumerateObject()
                .ToDictionary(p => p.Name, p => Math.Clamp(p.Value.GetDouble(), 0, 1));
            return new ExtractionResult(json.RootElement.GetProperty("data").GetRawText(), confidence);
        }
        catch (AnthropicRateLimitException)
        {
            logger.LogWarning("Límite de tasa alcanzado en la API de Claude al extraer {Type}", type);
            return ExtractionResult.Failed("límite de tasa del servicio de IA alcanzado; requiere revisión manual");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Tiempo de espera agotado ({Timeout}s) al extraer {Type} con Claude", timeout.TotalSeconds, type);
            return ExtractionResult.Failed("tiempo de espera agotado en la lectura con IA");
        }
        catch (AnthropicApiException ex)
        {
            logger.LogError("Error de la API de Claude al extraer {Type}: {Status}", type, ex.GetType().Name);
            return ExtractionResult.Failed("el servicio de lectura con IA no respondió");
        }
        catch (JsonException)
        {
            return ExtractionResult.Failed("la respuesta de la IA no es JSON válido");
        }
    }
}

internal static class PromptStore
{
    private static readonly Assembly Assembly = typeof(PromptStore).Assembly;

    public static string Common { get; } = Read($"_common.{LlmDocumentExtractor.PromptVersion}.md");

    public static string Prompt(DocumentType type) => Read($"{type}.{LlmDocumentExtractor.PromptVersion}.md");

    public static Dictionary<string, JsonElement> Schema(DocumentType type) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Read($"{type}.{LlmDocumentExtractor.PromptVersion}.schema.json"))!;

    private static string Read(string name)
    {
        var resource = Assembly.GetManifestResourceNames().Single(r => r.EndsWith("Prompts." + name, StringComparison.Ordinal));
        using var reader = new StreamReader(Assembly.GetManifestResourceStream(resource)!);
        return reader.ReadToEnd();
    }
}

public static class LlmExtractorRegistration
{
    public static IServiceCollection AddLlmExtractor(this IServiceCollection services, IConfiguration configuration)
    {
        // AnthropicClient reads ANTHROPIC_API_KEY from the environment; the key never lives in the repository.
        var model = configuration["Extraction:Llm:Model"] ?? "claude-haiku-5-5";
        var timeoutSeconds = configuration.GetValue("Extraction:Llm:TimeoutSeconds", 60);
        services.AddSingleton(_ => new AnthropicClient());
        services.AddSingleton<IDocumentExtractor>(sp => new LlmDocumentExtractor(sp.GetRequiredService<AnthropicClient>(), model,
            TimeSpan.FromSeconds(Math.Max(5, timeoutSeconds)), sp.GetRequiredService<ILogger<LlmDocumentExtractor>>()));
        return services;
    }
}
