using Aspire.Hosting.Azure;
using Azure.Provisioning;
using Azure.Provisioning.AppContainers;
using Azure.Provisioning.ApplicationInsights;
using Azure.Provisioning.CognitiveServices;
using Azure.Provisioning.ContainerRegistry;
using Azure.Provisioning.Expressions;
using Azure.Provisioning.KeyVault;
using Azure.Provisioning.OperationalInsights;
using Azure.Provisioning.PostgreSql;
using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// Publish target (D-454): required in publish mode, ignored by `aspire run`.
var target = DeploySettings.ReadTarget(builder);

// Compose (ADR-0022): the database lives on an external server; the Api gets ConnectionStrings__finguard from the
// environment and the Compose file has no PostgreSQL service.
var api = builder.AddDotnetProject("api", "../FinGuard.Api/FinGuard.Api.csproj");
if (target == DeployTarget.Compose)
{
    api.WithReference(builder.AddConnectionString("finguard"));
}
else
{
    var database = AddAzurePostgres(builder);
    api.WithReference(database).WaitFor(database);
}

// Entra External ID (ADR-0018, D-371): required to publish; locally only when the AppHost secret store sets Entra:TenantId.
var entra = builder.ExecutionContext.IsPublishMode || !string.IsNullOrWhiteSpace(builder.Configuration[EntraSettings.TenantIdKey])
    ? AddEntraAuthentication(builder, api)
    : null;

switch (target)
{
    case DeployTarget.Azure:
        AddAzureHosting(builder, api);
        break;
    case DeployTarget.Compose:
        AddComposeHosting(builder, api, entra!);
        break;
    default:
        // In publish mode the readiness probe registers the same /health check.
        api.WithHttpHealthCheck("/health");
        AddLocalOnlyResources(builder, api);
        break;
}

builder.Build().Run();

// Azure deployment (ADR-0017). `aspire run` keeps the local container on the same data volume; `aspire publish` and
// `aspire deploy` produce an Azure Database for PostgreSQL flexible server with Microsoft Entra authentication only.
static IResourceBuilder<AzurePostgresFlexibleServerDatabaseResource> AddAzurePostgres(IDistributedApplicationBuilder builder)
{
    var postgres = builder.AddAzurePostgresFlexibleServer("postgres")
        // The default volume name is the one the plain PostgreSQL container used, so local data survives.
        // The default volume name is the one the plain PostgreSQL container used, so local data survives.
        .RunAsContainer(container => container.WithDataVolume())
        .ConfigureInfrastructure(infra =>
        {
            var server = infra.GetProvisionableResources().OfType<PostgreSqlFlexibleServer>().Single();
            server.Name = $"psql-finguard-prod-{AzureNames.Region}";
            // PostgreSQL 18 is GA on flexible server; Azure.Provisioning.PostgreSql 1.1.1 has no enum member for it yet.
            server.Version = new BicepValue<PostgreSqlFlexibleServerVersion>(new StringLiteralExpression("18"));
            server.Sku = new PostgreSqlFlexibleServerSku { Name = "Standard_B1ms", Tier = PostgreSqlFlexibleServerSkuTier.Burstable };
            server.Storage = new PostgreSqlFlexibleServerStorage { StorageSizeInGB = 32 };
            server.HighAvailability = new PostgreSqlFlexibleServerHighAvailability
            {
                Mode = PostgreSqlFlexibleServerHighAvailabilityMode.Disabled,
            };
        });
    return postgres.AddDatabase("finguard");
}

// The Api validates Entra access tokens: authority on ciamlogin.com, audience = the API app's client id (D-370). The
// values are identifiers, not secrets: GitHub environment variables in CD, the AppHost secret store locally (D-371).
static EntraParameters AddEntraAuthentication(IDistributedApplicationBuilder builder, IResourceBuilder<Aspire.Hosting.Dotnet.DotnetProjectResource> api)
{
    TrimConfiguration(builder, EntraSettings.TenantIdKey, EntraSettings.TenantSubdomainKey, EntraSettings.ApiClientIdKey);
    var tenantId = builder.AddParameterFromConfiguration("entra-tenant-id", EntraSettings.TenantIdKey);
    var subdomain = builder.AddParameterFromConfiguration("entra-tenant-subdomain", EntraSettings.TenantSubdomainKey);
    var apiClientId = builder.AddParameterFromConfiguration("entra-api-client-id", EntraSettings.ApiClientIdKey);

    api.WithEnvironment("Authentication__Schemes__Bearer__Authority",
            ReferenceExpression.Create($"https://{subdomain}.ciamlogin.com/{tenantId}/v2.0"))
        .WithEnvironment("Authentication__Schemes__Bearer__Audience", apiClientId);
    return new EntraParameters(tenantId, subdomain, apiClientId);
}

// Publish target compose (ADR-0022): the Api and the web entry container on one network, no database service, no
// dashboard. Only web publishes a port; the shared proxy on the host routes to it (D-453).
static void AddComposeHosting(IDistributedApplicationBuilder builder, IResourceBuilder<Aspire.Hosting.Dotnet.DotnetProjectResource> api, EntraParameters entra)
{
    builder.AddDockerComposeEnvironment("compose")
        // Telemetry goes to OTEL_EXPORTER_OTLP_ENDPOINT when the host sets one; the dashboard is another public surface.
        .WithDashboard(false)
        // A fixed subnet, so the Api can trust forwarded headers from this network only (ForwardedHeaders:KnownNetworks).
        .ConfigureComposeFile(file =>
        {
            foreach (var network in file.Networks.Values)
            {
                network.Ipam = new Aspire.Hosting.Docker.Resources.ServiceNodes.Ipam
                {
                    Config = [new Dictionary<string, string> { ["subnet"] = ComposeSettings.Subnet }],
                };
            }
        });

    api.WithEnvironment("ASPNETCORE_ENVIRONMENT", "Production")
        .WithEnvironment("ForwardedHeaders__KnownNetworks", ComposeSettings.Subnet)
        // AI context from the precomputed catalog (ADR-0023): no model and no key on the host.
        .WithEnvironment("Advisory__Catalog__Enabled", "true")
        // Same origin through web: no CORS (an empty Cors__AllowedOrigins allows no cross-origin caller).
        .PublishAsDockerComposeService((_, service) =>
        {
            // Inside the network only: no host port. 8080 is the .NET container default.
            service.Environment["HTTP_PORTS"] = ComposeSettings.ApiPort;
            // A readable variable name instead of the parameter's default (FINGUARD).
            service.Environment["ConnectionStrings__finguard"] = "${FINGUARD_DB_CONNECTION_STRING}";
            service.Expose = [ComposeSettings.ApiPort];
            service.Restart = "unless-stopped";
        });

    var webClientId = builder.AddParameter("entra-web-client-id");
    builder.AddDockerfile("web", "../../frontend/finguard-web")
        .WithHttpEndpoint(targetPort: 8080)
        .WithExternalHttpEndpoints()
        .WithEnvironment("AUTH_MODE", "entra")
        .WithEnvironment("ENTRA_CLIENT_ID", webClientId)
        .WithEnvironment("ENTRA_AUTHORITY", ReferenceExpression.Create($"https://{entra.Subdomain}.ciamlogin.com/{entra.TenantId}"))
        .WithEnvironment("ENTRA_API_SCOPE", ReferenceExpression.Create($"api://{entra.ApiClientId}/access_as_user"))
        .WaitFor(api)
        .PublishAsDockerComposeService((_, service) =>
        {
            // The shared proxy's address range on the VPS (D-453); empty trusts no proxy, so X-Forwarded-* is ignored.
            service.Environment["TRUSTED_PROXY_CIDR"] = "${TRUSTED_PROXY_CIDR:-}";
            service.Ports = ["${WEB_PORT:-8080}:8080"];
            service.Restart = "unless-stopped";
        });
}

// Publish mode only: the Container Apps environment, telemetry, Key Vault and the Api's container app settings.
static void AddAzureHosting(IDistributedApplicationBuilder builder, IResourceBuilder<Aspire.Hosting.Dotnet.DotnetProjectResource> api)
{
    var logs = builder.AddAzureLogAnalyticsWorkspace("logs")
        .ConfigureInfrastructure(infra =>
            infra.GetProvisionableResources().OfType<OperationalInsightsWorkspace>().Single().Name = $"log-finguard-prod-{AzureNames.Region}");

    // Basic registry (D-355); the environment gives its identity AcrPull on it.
    var registry = builder.AddAzureContainerRegistry("acr")
        .ConfigureInfrastructure(infra =>
            infra.GetProvisionableResources().OfType<ContainerRegistryService>().Single().Name = $"crfinguardprod{AzureNames.Region}");

    builder.AddAzureContainerAppEnvironment("cae")
        .WithAzureLogAnalyticsWorkspace(logs)
        .WithAzureContainerRegistry(registry)
        // Telemetry goes to Application Insights; no dashboard component (preview API, one more public surface).
        .WithDashboard(false)
        .ConfigureInfrastructure(infra =>
            infra.GetProvisionableResources().OfType<ContainerAppManagedEnvironment>().Single().Name = $"cae-finguard-prod-{AzureNames.Region}");

    var appInsights = builder.AddAzureApplicationInsights("appi", logs)
        .ConfigureInfrastructure(infra =>
            infra.GetProvisionableResources().OfType<ApplicationInsightsComponent>().Single().Name = $"appi-finguard-prod-{AzureNames.Region}");

    // Holds no secret in #23 (D-354): the Api reads it as a configuration source with its managed identity.
    var keyVault = builder.AddAzureKeyVault("kv")
        .ConfigureInfrastructure(infra =>
            infra.GetProvisionableResources().OfType<KeyVaultService>().Single().Name = $"kv-finguard-prod-{AzureNames.Region}");

    // The web app's exact origins (D-395): the production environment variable SPA_ORIGINS, comma separated.
    TrimConfiguration(builder, SpaSettings.OriginsKey);
    var spaOrigins = builder.AddParameterFromConfiguration("spa-origins", SpaSettings.OriginsKey);

    // The model for the AI context paragraph (ADR-0020, D-412, D-413): keyless (Aspire sets disableLocalAuth), Global
    // Standard with the smallest capacity, which is also the cost cap. The Api reads endpoint and deployment from the
    // connection string and calls it with its managed identity; Cognitive Services OpenAI User is its only role here.
    var foundry = builder.AddAzureOpenAI("foundry")
        // The pinned version stays until a deploy changes it: Azure's default upgrades it when a new default ships.
        .ConfigureInfrastructure(infra =>
        {
            foreach (var deployment in infra.GetProvisionableResources().OfType<CognitiveServicesAccountDeployment>())
            {
                deployment.Properties.VersionUpgradeOption = DeploymentModelVersionUpgradeOption.NoAutoUpgrade;
            }
        });
    var narrator = foundry.AddDeployment(NarratorSettings.ConnectionName, NarratorSettings.ModelName, NarratorSettings.ModelVersion)
        .WithProperties(deployment =>
        {
            deployment.DeploymentName = NarratorSettings.DeploymentName;
            deployment.SkuName = "GlobalStandard";
            deployment.SkuCapacity = NarratorSettings.Capacity;
        });
    var minReplicas = ReadMinReplicas(builder);

    api.WithReference(appInsights)
        .WithReference(narrator)
        .WithRoleAssignments(foundry, CognitiveServicesBuiltInRole.CognitiveServicesOpenAIUser)
        // The SDK reports the deployment name; the advisory names the model ("Written by an AI model (...)").
        .WithEnvironment("Advisory__Foundry__ModelName", NarratorSettings.ModelName)
        // A refinement call longer than this keeps the template only (D-415).
        .WithEnvironment("Advisory__Narrator__TimeoutSeconds", NarratorSettings.TimeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture))
        .WithEnvironment("Cors__AllowedOrigins", spaOrigins)
        .WithEnvironment("KeyVault__Uri", keyVault.Resource.VaultUri)
        .WithRoleAssignments(keyVault, KeyVaultBuiltInRole.KeyVaultSecretsUser)
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Production")
        // Container Apps ingress addresses are not fixed: Azure opts in to trusting any peer (Brief #29).
        .WithEnvironment("ForwardedHeaders__TrustAllNetworks", "true")
        .WithExternalHttpEndpoints()
#pragma warning disable ASPIREPROBES001 // Experimental probe API; it maps to the container app's probes.
        .WithHttpProbe(ProbeType.Liveness, "/alive")
        .WithHttpProbe(ProbeType.Readiness, "/health")
#pragma warning restore ASPIREPROBES001
        .PublishAsAzureContainerApp((_, app) =>
        {
            // Scale to zero, one replica at most: rate limits are per replica (D-301, R-54). Cold start accepted (R-33);
            // CD's min_replicas input keeps one replica warm while recording (D-417).
            app.Template.Scale.MinReplicas = minReplicas;
            app.Template.Scale.MaxReplicas = 1;
        });
}

// CD's min_replicas input (D-417): 0 (default, scale to zero) or 1 (one warm replica for recording). Anything else fails
// the publish instead of deploying an unexpected scale.
static int ReadMinReplicas(IDistributedApplicationBuilder builder)
{
    var value = builder.Configuration[DeploySettings.MinReplicasKey]?.Trim();
    return value switch
    {
        null or "" or "0" => 0,
        "1" => 1,
        _ => throw new InvalidOperationException($"{DeploySettings.MinReplicasKey} must be 0 or 1."),
    };
}

// Pasted values can carry a trailing CR+LF, which once reached Entra inside the scope (AADSTS500011). CD trims and
// validates them too (D-408); this is the backstop for every other way of setting them.
static void TrimConfiguration(IDistributedApplicationBuilder builder, params string[] keys)
{
    foreach (var key in keys)
    {
        if (builder.Configuration[key] is { } value)
        {
            builder.Configuration[key] = value.Trim();
        }
    }
}

// Run mode only: Azure serves the web app from Static Web Apps (ADR-0019); the local model is never deployed (ADR-0015).
static void AddLocalOnlyResources(IDistributedApplicationBuilder builder, IResourceBuilder<Aspire.Hosting.Dotnet.DotnetProjectResource> api)
{
    // Local model for the AI context paragraph (ADR-0015). Off by default (D-293): opt in with FinGuard:Ai:Enabled=true
    // (`dev-session.ps1 -StartAspire -WithAi`).
    // The model name is read like an Aspire parameter (`Parameters:narrator-model`), so it changes without code.
    if (builder.Configuration.GetValue("FinGuard:Ai:Enabled", defaultValue: false))
    {
        var modelName = builder.Configuration["Parameters:narrator-model"] ?? "llama3.2:3b";
        // The data volume keeps the downloaded model across sessions; never remove it to "clean up".
        var narrator = builder.AddOllama("ollama")
            .WithDataVolume()
            // Unload the model (about 3 GB of RAM) after two idle minutes instead of Ollama's default five.
            .WithEnvironment("OLLAMA_KEEP_ALIVE", "2m")
            .AddModel("narrator", modelName);
        // No WaitFor: the Api starts and serves template advisories while the model downloads or is stopped.
        api.WithReference(narrator);
    }

    builder.AddJavaScriptApp("web", "../../frontend/finguard-web", runScriptName: "start")
        .WithPnpm(installArgs: ["--frozen-lockfile"])
        // Fixed proxy port: http://localhost:4200 is the SPA redirect URI registered in Entra (D-377).
        .WithHttpEndpoint(port: 4200, env: "PORT")
        .WithReference(api)
        .WaitFor(api);
}

// CAF name suffix for every Azure resource (D-272, D-368). The location itself comes from the deploy settings
// (`Azure__Location`); keep this suffix in step with it.
internal static class AzureNames
{
    public const string Region = "cus";
}

// Configuration keys of the Entra identifiers (environment variables Entra__TenantId and so on in CD).
internal static class EntraSettings
{
    public const string TenantIdKey = "Entra:TenantId";
    public const string TenantSubdomainKey = "Entra:TenantSubdomain";
    public const string ApiClientIdKey = "Entra:ApiClientId";
}

// The Azure model deployment (D-272, D-413). The connection name differs from the local Ollama one ("narrator") so the
// Api can tell the providers apart; the deployment in Azure is still named "narrator".
internal static class NarratorSettings
{
    public const string ConnectionName = "foundry-narrator";
    public const string DeploymentName = "narrator";
    // GA, Global Standard in Central US, retirement 2027-02-06. gpt-5.4-mini has no Global Standard quota on this
    // subscription; Phase 5 is torn down before the retirement (D-430).
    public const string ModelName = "gpt-5-mini";
    public const string ModelVersion = "2025-08-07";
    // Thousands of tokens per minute: the smallest Global Standard capacity, the hard cost cap (D-412).
    public const int Capacity = 10;
    public const int TimeoutSeconds = 30;
}

// Configuration keys of the deployment (environment variables Deploy__MinReplicas and Deploy__Target).
internal static class DeploySettings
{
    public const string MinReplicasKey = "Deploy:MinReplicas";
    public const string TargetKey = "Deploy:Target";

    /// <summary>
    /// The publish target (D-454): <c>azure</c> or <c>compose</c>, case-insensitive. Null in run mode. In publish mode a
    /// missing or unknown value fails, so a publish never falls back to a target nobody chose.
    /// </summary>
    public static DeployTarget? ReadTarget(IDistributedApplicationBuilder builder)
    {
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return null;
        }

        return builder.Configuration[TargetKey]?.Trim().ToLowerInvariant() switch
        {
            "azure" => DeployTarget.Azure,
            "compose" => DeployTarget.Compose,
            _ => throw new InvalidOperationException(
                $"{TargetKey} must be 'azure' or 'compose' to publish (environment variable Deploy__Target)."),
        };
    }
}

internal enum DeployTarget
{
    Azure,
    Compose,
}

// The Compose output (ADR-0022).
internal static class ComposeSettings
{
    // Outside Docker's default address pools, so it does not collide with networks Docker creates on its own.
    public const string Subnet = "10.89.0.0/24";
    public const string ApiPort = "8080";
}

internal sealed record EntraParameters(
    IResourceBuilder<ParameterResource> TenantId,
    IResourceBuilder<ParameterResource> Subdomain,
    IResourceBuilder<ParameterResource> ApiClientId);

// Configuration key of the web app origins (environment variable Spa__Origins in CD).
internal static class SpaSettings
{
    public const string OriginsKey = "Spa:Origins";
}
