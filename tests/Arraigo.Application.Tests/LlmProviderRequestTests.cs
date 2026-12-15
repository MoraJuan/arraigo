using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Text.Json;

using Anthropic;

using Arraigo.Domain;
using Arraigo.Infrastructure.Extraction;

using FluentAssertions;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using OpenAI;

namespace Arraigo.Application.Tests;

/// <summary>
/// Pins what each provider adapter puts on the wire: the document travels as a file part and the
/// per-type JSON Schema as structured output. Nothing leaves the machine; the handler answers 400.
/// </summary>
public class LlmProviderRequestTests
{
    [Fact]
    public async Task Anthropic_receives_the_pdf_as_a_document_and_the_schema_as_output_format()
    {
        var handler = new CapturingHandler();
        var chat = new AnthropicClient { ApiKey = "test", MaxRetries = 0, HttpClient = new HttpClient(handler) }
            .AsIChatClient("claude-haiku-5-5");

        await Extract(chat);

        var body = handler.Body!.RootElement;
        body.GetProperty("model").GetString().Should().Be("claude-haiku-5-5");
        body.GetRawText().Should().Contain("\"type\":\"document\"").And.Contain("application/pdf");
        body.GetRawText().Should().Contain("json_schema").And.Contain("cuit");
    }

    [Fact]
    public async Task OpenAI_compatible_endpoints_receive_the_pdf_as_a_file_and_a_strict_json_schema()
    {
        var handler = new CapturingHandler();
        var options = new OpenAIClientOptions
        {
            Endpoint = new Uri("http://localhost:11434/v1"),
            Transport = new HttpClientPipelineTransport(new HttpClient(handler)),
            RetryPolicy = new ClientRetryPolicy(0),
        };
        var chat = new OpenAIClient(new ApiKeyCredential("test"), options).GetChatClient("gpt-5-mini").AsIChatClient();

        await Extract(chat);

        handler.Uri!.ToString().Should().StartWith("http://localhost:11434/v1/chat/completions");
        var body = handler.Body!.RootElement;
        body.GetProperty("model").GetString().Should().Be("gpt-5-mini");
        body.GetProperty("response_format").GetProperty("type").GetString().Should().Be("json_schema");
        body.GetRawText().Should().Contain("\"type\":\"file\"").And.Contain("application/pdf");
    }

    private static Task<ExtractionResult> Extract(IChatClient chat) =>
        new LlmDocumentExtractor(chat, TimeSpan.FromSeconds(5), NullLogger<LlmDocumentExtractor>.Instance)
            .ExtractAsync(DocumentType.ArcaCertificate, new MemoryStream("%PDF-1.7"u8.ToArray()), "application/pdf", CancellationToken.None);

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public Uri? Uri { get; private set; }
        public JsonDocument? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri;
            Body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("{}") };
        }
    }
}
