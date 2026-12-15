using System.ClientModel;
using System.Net;
using System.Reflection;
using System.Text.Json;

using Anthropic;
using Anthropic.Exceptions;

using Arraigo.Application;
using Arraigo.Domain;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using OpenAI;

namespace Arraigo.Infrastructure.Extraction;

/// <summary>
/// Reads a PDF or image with any model behind <see cref="IChatClient"/> and returns JSON constrained by a
/// per-type schema (structured output). The extractor does not know which provider it talks to.
/// Prompts and schemas are versioned files in Extraction/Prompts ({type}.v1.md / {type}.v1.schema.json).
/// Only ids and outcomes are logged, never the document or the extracted values.
/// </summary>
public sealed class LlmDocumentExtractor(
    IChatClient chat,
    TimeSpan timeout,
    ILogger<LlmDocumentExtractor> logger)
    : IDocumentExtractor
{
    public const string PromptVersion = "v1";

    public async Task<ExtractionResult> ExtractAsync(DocumentType type, Stream file, string contentType, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);

        ChatMessage[] messages =
        [
            new(ChatRole.System, PromptStore.Common),
            new(ChatRole.User, [new DataContent(buffer.ToArray(), contentType), new TextContent(PromptStore.Prompt(type))]),
        ];
        var options = new ChatOptions
        {
            MaxOutputTokens = 16000,
            ResponseFormat = ChatResponseFormat.ForJsonSchema(PromptStore.Schema(type), $"{type}_extraction"),
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        try
        {
            var response = await chat.GetResponseAsync(messages, options, timeoutCts.Token);

            if (response.FinishReason == ChatFinishReason.ContentFilter)
            {
                logger.LogWarning("Extracción LLM rechazada por el modelo ({Type})", type);
                return ExtractionResult.Failed("el modelo no procesó el documento");
            }

            using var json = JsonDocument.Parse(response.Text);
            var confidence = json.RootElement.GetProperty("confidence").EnumerateObject()
                .ToDictionary(p => p.Name, p => Math.Clamp(p.Value.GetDouble(), 0, 1));
            return new ExtractionResult(json.RootElement.GetProperty("data").GetRawText(), confidence);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Tiempo de espera agotado ({Timeout}s) al extraer {Type}", timeout.TotalSeconds, type);
            return ExtractionResult.Failed("tiempo de espera agotado en la lectura con IA");
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return ExtractionResult.Failed("la respuesta de la IA no es JSON válido");
        }
        catch (Exception ex) when (IsRateLimit(ex))
        {
            logger.LogWarning("Límite de tasa alcanzado en el proveedor de IA al extraer {Type}", type);
            return ExtractionResult.Failed("límite de tasa del servicio de IA alcanzado; requiere revisión manual");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError("Error del proveedor de IA al extraer {Type}: {Error}", type, ex.GetType().Name);
            return ExtractionResult.Failed("el servicio de lectura con IA no respondió");
        }
    }

    private static bool IsRateLimit(Exception ex) => ex switch
    {
        AnthropicRateLimitException => true,
        ClientResultException { Status: 429 } => true,
        HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => true,
        _ => false,
    };
}

internal static class PromptStore
{
    private static readonly Assembly Assembly = typeof(PromptStore).Assembly;

    public static string Common { get; } = Read($"_common.{LlmDocumentExtractor.PromptVersion}.md");

    public static string Prompt(DocumentType type) => Read($"{type}.{LlmDocumentExtractor.PromptVersion}.md");

    public static JsonElement Schema(DocumentType type) =>
        JsonSerializer.Deserialize<JsonElement>(Read($"{type}.{LlmDocumentExtractor.PromptVersion}.schema.json"));

    private static string Read(string name)
    {
        var resource = Assembly.GetManifestResourceNames().Single(r => r.EndsWith("Prompts." + name, StringComparison.Ordinal));
        using var reader = new StreamReader(Assembly.GetManifestResourceStream(resource)!);
        return reader.ReadToEnd();
    }
}

/// <summary>
/// Picks the model provider from configuration. <c>Anthropic</c> uses the official SDK; <c>OpenAI</c> speaks the
/// OpenAI API, which also covers compatible endpoints (Gemini, Mistral, OpenRouter, Azure, Ollama, LM Studio...).
/// API keys come from the environment and never live in the repository.
/// </summary>
public static class LlmExtractorRegistration
{
    public static IServiceCollection AddLlmExtractor(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Extraction:Llm");
        var provider = section["Provider"] ?? "Anthropic";
        var model = section["Model"];
        var timeout = TimeSpan.FromSeconds(Math.Max(5, section.GetValue("TimeoutSeconds", 60)));

        services.AddSingleton<IChatClient>(_ => provider.ToUpperInvariant() switch
        {
            // AnthropicClient reads ANTHROPIC_API_KEY from the environment.
            "ANTHROPIC" => new AnthropicClient().AsIChatClient(model ?? "claude-haiku-5-5"),
            "OPENAI" => CreateOpenAiClient(section, model),
            _ => throw new InvalidOperationException(
                $"Extraction:Llm:Provider '{provider}' no es válido. Valores posibles: Anthropic, OpenAI."),
        });
        services.AddSingleton<IDocumentExtractor>(sp => new LlmDocumentExtractor(
            sp.GetRequiredService<IChatClient>(), timeout, sp.GetRequiredService<ILogger<LlmDocumentExtractor>>()));
        return services;
    }

    private static IChatClient CreateOpenAiClient(IConfigurationSection section, string? model)
    {
        if (string.IsNullOrWhiteSpace(model))
            throw new InvalidOperationException("Extraction:Llm:Model es obligatorio con el proveedor OpenAI.");

        // Local servers such as Ollama ignore the key, but the client requires one.
        var apiKey = section["ApiKey"] ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "not-needed";
        var options = new OpenAIClientOptions();
        if (section["Endpoint"] is { Length: > 0 } endpoint)
            options.Endpoint = new Uri(endpoint);

        return new OpenAIClient(new ApiKeyCredential(apiKey), options).GetChatClient(model).AsIChatClient();
    }
}
