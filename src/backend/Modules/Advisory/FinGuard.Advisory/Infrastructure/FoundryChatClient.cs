using System.ClientModel;
using System.ClientModel.Primitives;
using System.Data.Common;
using System.Text.RegularExpressions;
using Azure.Core;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;

namespace FinGuard.Advisory.Infrastructure;

/// <summary>Foundry narrator settings (ADR-0020), section <c>Advisory:Foundry</c>. Endpoint and deployment come from the connection string.</summary>
internal sealed class FoundryNarratorOptions
{
    public const string Section = "Advisory:Foundry";

    /// <summary>Entra scope of the token. Switch to <c>https://ai.azure.com/.default</c> without code if Azure answers 401.</summary>
    public string TokenScope { get; set; } = "https://cognitiveservices.azure.com/.default";

    /// <summary>Reasoning effort sent to the model; <c>minimal</c> keeps latency down (D-430).</summary>
    public string ReasoningEffort { get; set; } = "minimal";

    /// <summary>The model shown beside the context paragraph ("Written by an AI model (...)"); the deployment name if empty.</summary>
    public string? ModelName { get; set; }

    /// <summary>The values gpt-5-mini accepts through the Chat Completions API (<c>minimal</c> exists only for the gpt-5 models).</summary>
    public static readonly IReadOnlyList<string> ReasoningEfforts = ["minimal", "low", "medium", "high"];

    /// <summary>Fails the start with a fixed message per setting; never echoes the value.</summary>
    public void Validate()
    {
        if (!Uri.TryCreate(TokenScope, UriKind.Absolute, out var scope) || scope.Scheme != Uri.UriSchemeHttps
            || !TokenScope.EndsWith("/.default", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{Section}:TokenScope must be an https scope ending with /.default.");
        }

        if (!ReasoningEfforts.Contains(ReasoningEffort, StringComparer.Ordinal))
        {
            throw new InvalidOperationException(
                $"{Section}:ReasoningEffort must be one of: {string.Join(", ", ReasoningEfforts)}.");
        }

        if (!string.IsNullOrEmpty(ModelName) && !FoundryConnection.NamePattern().IsMatch(ModelName))
        {
            throw new InvalidOperationException($"{Section}:ModelName must be a model name such as gpt-5-mini.");
        }
    }
}

/// <summary>The <c>foundry-narrator</c> connection string Aspire injects: <c>Endpoint=https://...;Deployment=narrator</c>.</summary>
internal sealed partial record FoundryConnection(Uri Endpoint, string Deployment)
{
    private const string V1Path = "openai/v1/";

    /// <summary>Parses and checks the connection string; messages never echo it.</summary>
    public static FoundryConnection Parse(string connectionString)
    {
        var parts = new DbConnectionStringBuilder { ConnectionString = connectionString };
        var endpoint = parts.TryGetValue("Endpoint", out var e) ? e as string : null;
        var deployment = parts.TryGetValue("Deployment", out var d) ? d as string : null;

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("The Foundry narrator connection needs an absolute https Endpoint.");
        }

        if (deployment is null || !NamePattern().IsMatch(deployment))
        {
            throw new InvalidOperationException("The Foundry narrator connection needs a valid Deployment name.");
        }

        return new FoundryConnection(V1Endpoint(uri), deployment);
    }

    /// <summary>The Azure OpenAI v1 endpoint: <c>/openai/v1/</c> appended once, always with a trailing slash.</summary>
    public static Uri V1Endpoint(Uri endpoint)
    {
        var path = endpoint.AbsolutePath.Trim('/');
        path = path.Length == 0 ? V1Path
            : path.EndsWith(V1Path.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) ? path + "/"
            : path + "/" + V1Path;
        return new UriBuilder(endpoint) { Path = path, Query = string.Empty, Fragment = string.Empty }.Uri;
    }

    // Azure deployment and model names: letters, digits, dot, dash, underscore; at most 64 characters.
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$", RegexOptions.CultureInvariant)]
    internal static partial Regex NamePattern();
}

/// <summary>Builds the keyless Foundry chat client (ADR-0020): the OpenAI SDK on the Azure OpenAI v1 endpoint (R-65).</summary>
internal static class FoundryChatClient
{
    /// <summary>
    /// The whole client pipeline: options adapted for reasoning models, then telemetry without prompts or completions
    /// (D-287), then the SDK client. <paramref name="transport"/> is for tests only; null uses the SDK's HttpClient.
    /// </summary>
    public static IChatClient Create(
        FoundryConnection connection, FoundryNarratorOptions options, TokenCredential credential, PipelineTransport? transport = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(options);
        var clientOptions = new OpenAIClientOptions
        {
            Endpoint = connection.Endpoint,
            // No retry, a 429 included: the narrator's timeout governs the call and the template stays (D-282, D-415).
            RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
        };
        if (transport is not null)
        {
            clientOptions.Transport = transport;
        }

        // OPENAI001: BearerTokenPolicy with an OpenAI client is Microsoft's documented keyless way to call the Azure
        // OpenAI v1 endpoint; the API is marked experimental in the OpenAI SDK. Re-check on each OpenAI upgrade.
#pragma warning disable OPENAI001
        var client = new ChatClient(
            model: connection.Deployment,
            authenticationPolicy: new BearerTokenPolicy(credential, options.TokenScope),
            options: clientOptions);
#pragma warning restore OPENAI001
        return new NamedModelChatClient(client.AsIChatClient(), options.ModelName ?? connection.Deployment)
            .AsBuilder()
            .ConfigureOptions(chat => Configure(chat, options.ReasoningEffort))
            .UseOpenTelemetry(configure: telemetry => telemetry.EnableSensitiveData = false)
            .Build();
    }

    /// <summary>
    /// gpt-5.x models are reasoning models: they reject a temperature, and accept a reasoning effort instead. The agent's
    /// options stay as they are for every provider; this step adapts them for Foundry only.
    /// </summary>
    public static void Configure(ChatOptions options, string reasoningEffort)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Temperature = null;
        var previous = options.RawRepresentationFactory;
        options.RawRepresentationFactory = client =>
        {
            var raw = previous?.Invoke(client) as ChatCompletionOptions ?? new ChatCompletionOptions();
#pragma warning disable OPENAI001 // Reasoning effort is marked experimental in the OpenAI SDK.
            raw.ReasoningEffortLevel = new ChatReasoningEffortLevel(reasoningEffort);
#pragma warning restore OPENAI001
            return raw;
        };
    }

    /// <summary>True when the model refused the call for rate or quota (HTTP 429).</summary>
    public static bool IsRateLimited(Exception exception) => exception is ClientResultException { Status: 429 };

    // The SDK reports the deployment name as the model; the advisory shows the model itself.
    private sealed class NamedModelChatClient(IChatClient inner, string modelName) : DelegatingChatClient(inner)
    {
        public override object? GetService(Type serviceType, object? serviceKey = null) =>
            serviceType == typeof(ChatClientMetadata) && serviceKey is null
                ? new ChatClientMetadata("azure.ai.openai", null, modelName)
                : base.GetService(serviceType, serviceKey);
    }
}
