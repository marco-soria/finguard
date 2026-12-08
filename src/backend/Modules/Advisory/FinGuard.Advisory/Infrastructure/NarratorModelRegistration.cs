using Azure.Identity;
using FinGuard.Advisory.Features.Refinement;
using FinGuard.Advisory.Features.WriteAdvisory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FinGuard.Advisory.Infrastructure;

internal static class NarratorModelRegistration
{
    /// <summary>The local Ollama model resource and connection string name (ADR-0015).</summary>
    public const string ConnectionName = "narrator";

    /// <summary>The Azure model deployment's connection string name (ADR-0020); the deployment itself is <c>narrator</c> (D-272).</summary>
    public const string FoundryConnectionName = "foundry-narrator";

    /// <summary>Turns on the precomputed <c>catalog</c> provider (ADR-0023); set by the compose publish target.</summary>
    public const string CatalogEnabledKey = "Advisory:Catalog:Enabled";

    // CommunityToolkit.Aspire.OllamaSharp 13.6.1 names its HttpClient "<connection name>_httpClient".
    private const string OllamaHttpClientSuffix = "_httpClient";

    /// <summary>
    /// Registers the context narrator over exactly one provider (D-414, ADR-0023): <see cref="AgentFrameworkNarrator"/>
    /// on Foundry when the <c>foundry-narrator</c> connection string exists (Azure, ADR-0020) or on Ollama when
    /// <c>narrator</c> does (local, ADR-0015), or <see cref="CatalogNarrator"/> when <c>Advisory:Catalog:Enabled</c> is
    /// true (non-Azure hosts, no model). Returns whether a provider is configured; without one the app writes template
    /// narratives only. Two at once fail the start.
    /// </summary>
    public static bool AddNarratorModel(this IHostApplicationBuilder builder)
    {
        var ollama = builder.Configuration.GetConnectionString(ConnectionName);
        var foundry = builder.Configuration.GetConnectionString(FoundryConnectionName);
        var catalog = builder.Configuration.GetValue(CatalogEnabledKey, defaultValue: false);
        var providers = new[] { !string.IsNullOrEmpty(ollama), !string.IsNullOrEmpty(foundry), catalog }.Count(p => p);
        if (providers > 1)
        {
            throw new InvalidOperationException(
                $"Configure exactly one narrator provider: the '{ConnectionName}' or '{FoundryConnectionName}' connection string, or {CatalogEnabledKey} (D-414, ADR-0023).");
        }

        if (catalog)
        {
            // Data only: no chat client is registered, so nothing in this app can call a model (ADR-0023).
            builder.Services.AddSingleton(_ => ContextCatalog.LoadEmbedded());
            builder.Services.AddSingleton<IAdvisoryNarrator, CatalogNarrator>();
            builder.Services.AddHostedService<ContextCatalogStartupLog>();
            return true;
        }

        if (!string.IsNullOrEmpty(foundry))
        {
            AddFoundryChatClient(builder, foundry);
        }
        else if (!string.IsNullOrEmpty(ollama))
        {
            AddOllamaChatClient(builder);
        }
        else
        {
            return false;
        }

        builder.Services.AddSingleton<IAdvisoryNarrator, AgentFrameworkNarrator>();
        return true;
    }

    // Keyless (D-414): the managed identity in Azure (AZURE_CLIENT_ID), the developer's sign-in elsewhere. The client does
    // not use IHttpClientFactory, so ServiceDefaults' resilience handler never applies (D-292); retries are off.
    private static void AddFoundryChatClient(IHostApplicationBuilder builder, string connectionString)
    {
        var connection = FoundryConnection.Parse(connectionString);
        var options = builder.Configuration.GetSection(FoundryNarratorOptions.Section).Get<FoundryNarratorOptions>()
            ?? new FoundryNarratorOptions();
        options.Validate();

        // Created on first use: the credential is never touched while the Api starts or answers /health.
        builder.Services.AddSingleton(_ => FoundryChatClient.Create(connection, options, new DefaultAzureCredential()));
    }

    private static void AddOllamaChatClient(IHostApplicationBuilder builder)
    {
        // No health check: the Api must stay healthy while the model downloads or is stopped.
        builder.AddOllamaApiClient(ConnectionName, settings => settings.DisableHealthChecks = true)
            // Traces keep model, timings and token counts, never prompts or completions: they contain amounts (D-287).
            .AddChatClient(telemetry => telemetry.EnableSensitiveData = false);
        // ServiceDefaults gives every HttpClient the standard resilience handler (10 s per attempt, retries): it cut local
        // model calls at 10 s and sent them again. The narrator's own timeout governs the call; there is no retry (D-282).
        // EXTEXP0001: the documented way to drop handlers added by ConfigureHttpClientDefaults; re-check on each upgrade
        // (D-292, NarratorHttpClientTests pins the result).
#pragma warning disable EXTEXP0001
        builder.Services.AddHttpClient(ConnectionName + OllamaHttpClientSuffix)
            .ConfigureHttpClient(client => client.Timeout = Timeout.InfiniteTimeSpan)
            .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
    }
}
