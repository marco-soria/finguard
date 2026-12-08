using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using System.Text.Json;
using Azure.Core;
using FinGuard.Advisory;
using FinGuard.Advisory.Features.WriteAdvisory;
using FinGuard.Advisory.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using OllamaSharp;
using static FinGuard.UnitTests.Advisory.AdvisoryTestData;

namespace FinGuard.UnitTests.Advisory;

/// <summary>The Azure narrator (ADR-0020, D-414, D-415): one provider, keyless, v1 endpoint, no retry. Never a real model.</summary>
public sealed class FoundryNarratorTests
{
    private const string OllamaConnection = "Endpoint=http://127.0.0.1:9;Model=llama3.2:3b";
    private const string FoundryConnectionString = "Endpoint=https://example.openai.azure.com/;Deployment=narrator";

    private static readonly AdvisoryFacts Facts = AdvisoryFactsBuilder.From(SharesHeavy());

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public void AddNarratorModel_NoConnection_RegistersTemplateOnly()
    {
        var (registered, services) = Register(new());

        Assert.False(registered);
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IAdvisoryNarrator));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IChatClient));
    }

    [Fact]
    public void AddNarratorModel_OllamaOnly_RegistersTheOllamaClient()
    {
        var (registered, services) = Register(new() { ["ConnectionStrings:narrator"] = OllamaConnection });

        Assert.True(registered);
        Assert.Contains(services, d => d.ServiceType == typeof(IOllamaApiClient));
        Assert.Single(services, d => d.ServiceType == typeof(IAdvisoryNarrator));
    }

    [Fact]
    public void AddNarratorModel_FoundryOnly_RegistersTheFoundryClientWithoutAHealthCheck()
    {
        var (registered, services) = Register(new() { ["ConnectionStrings:foundry-narrator"] = FoundryConnectionString });
        using var provider = services.BuildServiceProvider();

        Assert.True(registered);
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IOllamaApiClient));
        Assert.Single(services, d => d.ServiceType == typeof(IChatClient));
        // /health never calls the model (D-353): the narrator adds no check.
        Assert.Empty(provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations);
    }

    [Fact]
    public void AddNarratorModel_BothProviders_FailsTheStart()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Register(new()
        {
            ["ConnectionStrings:narrator"] = OllamaConnection,
            ["ConnectionStrings:foundry-narrator"] = FoundryConnectionString,
        }));

        Assert.Contains("exactly one narrator provider", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Endpoint=https://example.openai.azure.com;Deployment=narrator")]
    [InlineData("Endpoint=https://example.openai.azure.com/;Deployment=narrator")]
    [InlineData("Endpoint=https://example.openai.azure.com/openai/v1;Deployment=narrator")]
    [InlineData("Endpoint=https://example.openai.azure.com/openai/v1/;Deployment=narrator")]
    public void Parse_AnyEndpointForm_AppendsTheV1PathOnce(string connectionString)
    {
        var connection = FoundryConnection.Parse(connectionString);

        Assert.Equal(new Uri("https://example.openai.azure.com/openai/v1/"), connection.Endpoint);
        Assert.Equal("narrator", connection.Deployment);
    }

    [Theory]
    [InlineData("Endpoint=http://example.openai.azure.com/;Deployment=narrator")]
    [InlineData("Endpoint=example.openai.azure.com;Deployment=narrator")]
    [InlineData("Deployment=narrator")]
    [InlineData("Endpoint=https://example.openai.azure.com/")]
    [InlineData("Endpoint=https://example.openai.azure.com/;Deployment=-narrator")]
    [InlineData("Endpoint=https://example.openai.azure.com/;Deployment=nar rator")]
    public void Parse_InvalidConnection_FailsWithoutEchoingIt(string connectionString)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => FoundryConnection.Parse(connectionString));

        Assert.DoesNotContain("example", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_Defaults_PassWithMinimalEffortAndTheCognitiveServicesScope()
    {
        var options = new FoundryNarratorOptions();

        options.Validate();

        Assert.Equal(("https://cognitiveservices.azure.com/.default", "minimal"), (options.TokenScope, options.ReasoningEffort));
    }

    [Theory]
    [InlineData("minimal")]
    [InlineData("low")]
    [InlineData("medium")]
    [InlineData("high")]
    public void Validate_EffortGpt5MiniAccepts_Passes(string effort) =>
        new FoundryNarratorOptions { ReasoningEffort = effort, ModelName = "gpt-5-mini" }.Validate();

    [Theory]
    [InlineData("http://ai.azure.com/.default", "low", null)]
    [InlineData("https://ai.azure.com/", "low", null)]
    [InlineData("ai.azure.com/.default", "low", null)]
    [InlineData("https://ai.azure.com/.default", "none", null)]
    [InlineData("https://ai.azure.com/.default", "LOW", null)]
    [InlineData("https://ai.azure.com/.default", "low", "gpt 5")]
    public void Validate_InvalidSetting_FailsTheStart(string scope, string effort, string? modelName)
    {
        var options = new FoundryNarratorOptions { TokenScope = scope, ReasoningEffort = effort, ModelName = modelName };

        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    [Fact]
    public async Task Create_Call_SendsABearerTokenToTheV1EndpointWithReasoningEffortAndNoTemperature()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, CompletionJson("Model text."));
        var narrator = Narrator(handler, new FoundryNarratorOptions { ModelName = "gpt-5-mini" });

        var text = await narrator.NarrateAsync(Facts, _ct);

        Assert.Equal(("Model text.", "gpt-5-mini"), (text, narrator.ModelId));
        var request = Assert.Single(handler.Requests);
        Assert.Equal(new Uri("https://example.openai.azure.com/openai/v1/chat/completions"), request.Uri);
        Assert.Equal("Bearer fake-token", request.Authorization);
        Assert.Null(request.ApiKey);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("narrator", body.RootElement.GetProperty("model").GetString());
        Assert.Equal("minimal", body.RootElement.GetProperty("reasoning_effort").GetString());
        Assert.False(body.RootElement.TryGetProperty("temperature", out _));
    }

    [Fact]
    public async Task Create_ModelAnswers429_ThrowsRateLimitedWithoutRetrying()
    {
        var handler = new RecordingHandler(HttpStatusCode.TooManyRequests, """{"error":{"code":"429","message":"Rate limit"}}""");

        await Assert.ThrowsAsync<NarratorRateLimitedException>(
            () => Narrator(handler, new FoundryNarratorOptions()).NarrateAsync(Facts, _ct));

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Create_ModelAnswers500_ThrowsAModelErrorWithoutRetrying()
    {
        var handler = new RecordingHandler(HttpStatusCode.InternalServerError, """{"error":{"message":"boom"}}""");

        var exception = await Assert.ThrowsAnyAsync<Exception>(
            () => Narrator(handler, new FoundryNarratorOptions()).NarrateAsync(Facts, _ct));

        Assert.IsNotType<NarratorRateLimitedException>(exception);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public void Create_NoModelName_ReportsTheDeployment()
    {
        using var client = FoundryChatClient.Create(
            FoundryConnection.Parse(FoundryConnectionString), new FoundryNarratorOptions(), new FakeCredential(),
            new HttpClientPipelineTransport(new HttpClient(new RecordingHandler(HttpStatusCode.OK, "{}"))));

        Assert.Equal("narrator", client.GetService<ChatClientMetadata>()?.DefaultModelId);
    }

    private static (bool Registered, IServiceCollection Services) Register(Dictionary<string, string?> settings)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        var registered = builder.AddNarratorModel();
        return (registered, builder.Services);
    }

    private static AgentFrameworkNarrator Narrator(RecordingHandler handler, FoundryNarratorOptions options)
    {
        var client = FoundryChatClient.Create(
            FoundryConnection.Parse(FoundryConnectionString), options, new FakeCredential(),
            new HttpClientPipelineTransport(new HttpClient(handler)));
        return new AgentFrameworkNarrator(
            client, Options.Create(new AdvisoryOptions { TimeoutSeconds = 30 }), new FakeTimeProvider());
    }

    private static string CompletionJson(string text) => JsonSerializer.Serialize(new
    {
        id = "chatcmpl-1",
        @object = "chat.completion",
        created = 1,
        model = "gpt-5-mini-2025-08-07",
        choices = new[]
        {
            new { index = 0, finish_reason = "stop", message = new { role = "assistant", content = text } },
        },
    });

    private sealed record RecordedRequest(Uri Uri, string? Authorization, string? ApiKey, string Body);

    private sealed class RecordingHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new RecordedRequest(
                request.RequestUri!,
                request.Headers.Authorization?.ToString(),
                request.Headers.TryGetValues("api-key", out var keys) ? string.Join(",", keys) : null,
                request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class FakeCredential : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            new("fake-token", DateTimeOffset.UtcNow.AddHours(1));

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }
}
