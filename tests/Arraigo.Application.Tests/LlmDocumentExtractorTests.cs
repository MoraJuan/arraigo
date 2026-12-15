using System.Text.Json;

using Arraigo.Domain;
using Arraigo.Infrastructure.Extraction;

using FluentAssertions;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace Arraigo.Application.Tests;

public class LlmDocumentExtractorTests
{
    private const string ValidResponse = """{"data":{"cuit":"30-71234567-8"},"confidence":{"cuit":0.97,"razonSocial":1.4}}""";

    [Fact]
    public async Task Sends_the_document_with_the_type_schema_and_parses_data_and_confidence()
    {
        var chat = new StubChatClient(_ => Reply(ValidResponse));

        var result = await Extract(chat, "application/pdf");

        result.Error.Should().BeNull();
        JsonDocument.Parse(result.Json!).RootElement.GetProperty("cuit").GetString().Should().Be("30-71234567-8");
        result.FieldConfidence.Should().Contain("cuit", 0.97).And.Contain("razonSocial", 1.0);

        chat.Options!.ResponseFormat.Should().BeOfType<ChatResponseFormatJson>()
            .Which.Schema.Should().NotBeNull();
        var user = chat.Messages!.Single(m => m.Role == ChatRole.User);
        user.Contents.OfType<DataContent>().Single().MediaType.Should().Be("application/pdf");
        chat.Messages!.Should().Contain(m => m.Role == ChatRole.System);
    }

    [Fact]
    public async Task Images_keep_their_media_type()
    {
        var chat = new StubChatClient(_ => Reply(ValidResponse));

        await Extract(chat, "image/png");

        chat.Messages!.SelectMany(m => m.Contents).OfType<DataContent>().Single().MediaType.Should().Be("image/png");
    }

    [Fact]
    public async Task A_refusal_goes_to_manual_review()
    {
        var chat = new StubChatClient(_ => Reply("", ChatFinishReason.ContentFilter));

        var result = await Extract(chat);

        result.Json.Should().BeNull();
        result.Error.Should().Contain("no procesó");
    }

    [Fact]
    public async Task A_response_that_is_not_json_fails_instead_of_guessing()
    {
        var result = await Extract(new StubChatClient(_ => Reply("lo siento, no puedo")));

        result.Json.Should().BeNull();
        result.Error.Should().Contain("JSON");
    }

    [Fact]
    public async Task A_provider_error_fails_without_throwing()
    {
        var result = await Extract(Throwing(new HttpRequestException("boom")));

        result.Json.Should().BeNull();
        result.Error.Should().Contain("no respondió");
    }

    [Fact]
    public async Task A_rate_limit_is_reported_as_such()
    {
        var result = await Extract(Throwing(new HttpRequestException("429", null, System.Net.HttpStatusCode.TooManyRequests)));

        result.Error.Should().Contain("límite de tasa");
    }

    [Fact]
    public async Task A_slow_model_times_out()
    {
        var chat = new StubChatClient(async ct =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return Reply(ValidResponse);
        });
        var extractor = new LlmDocumentExtractor(chat, TimeSpan.FromMilliseconds(50), NullLogger<LlmDocumentExtractor>.Instance);

        var result = await extractor.ExtractAsync(DocumentType.ArcaCertificate, new MemoryStream([1, 2, 3]), "application/pdf", CancellationToken.None);

        result.Error.Should().Contain("tiempo de espera");
    }

    private static Task<ExtractionResult> Extract(IChatClient chat, string contentType = "application/pdf") =>
        new LlmDocumentExtractor(chat, TimeSpan.FromSeconds(5), NullLogger<LlmDocumentExtractor>.Instance)
            .ExtractAsync(DocumentType.ArcaCertificate, new MemoryStream([1, 2, 3]), contentType, CancellationToken.None);

    private static StubChatClient Throwing(Exception ex) => new(_ => Task.FromException<ChatResponse>(ex));

    private static ChatResponse Reply(string text, ChatFinishReason? finish = null) =>
        new(new ChatMessage(ChatRole.Assistant, text)) { FinishReason = finish ?? ChatFinishReason.Stop };

    private sealed class StubChatClient(Func<CancellationToken, Task<ChatResponse>> respond) : IChatClient
    {
        public StubChatClient(Func<CancellationToken, ChatResponse> respond) : this(ct => Task.FromResult(respond(ct))) { }

        public IList<ChatMessage>? Messages { get; private set; }
        public ChatOptions? Options { get; private set; }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Messages = messages.ToList();
            Options = options;
            return respond(cancellationToken);
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
