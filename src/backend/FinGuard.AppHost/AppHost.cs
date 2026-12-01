using Azure.Provisioning;
using Azure.Provisioning.AppContainers;
using Azure.Provisioning.ApplicationInsights;
using Azure.Provisioning.ContainerRegistry;
using Azure.Provisioning.Expressions;
using Azure.Provisioning.KeyVault;
using Azure.Provisioning.OperationalInsights;
using Azure.Provisioning.PostgreSql;
using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// Azure deployment (ADR-0017). `aspire run` keeps the local container on the same data volume; `aspire publish` and
// `aspire deploy` produce an Azure Database for PostgreSQL flexible server with Microsoft Entra authentication only.
var postgres = builder.AddAzurePostgresFlexibleServer("postgres")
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
var database = postgres.AddDatabase("finguard");

var api = builder.AddDotnetProject("api", "../FinGuard.Api/FinGuard.Api.csproj")
    .WithReference(database)
    .WaitFor(database);

// Entra External ID (ADR-0018, D-371): required to publish; locally only when the AppHost secret store sets Entra:TenantId.
if (builder.ExecutionContext.IsPublishMode || !string.IsNullOrWhiteSpace(builder.Configuration[EntraSettings.TenantIdKey]))
{
    AddEntraAuthentication(builder, api);
}

if (builder.ExecutionContext.IsPublishMode)
{
    AddAzureHosting(builder, api);
}
else
{
    // In publish mode the readiness probe below registers the same /health check.
    api.WithHttpHealthCheck("/health");
    AddLocalOnlyResources(builder, api);
}

builder.Build().Run();

// The Api validates Entra access tokens: authority on ciamlogin.com, audience = the API app's client id (D-370). The
// values are identifiers, not secrets: GitHub environment variables in CD, the AppHost secret store locally (D-371).
static void AddEntraAuthentication(IDistributedApplicationBuilder builder, IResourceBuilder<Aspire.Hosting.Dotnet.DotnetProjectResource> api)
{
    TrimConfiguration(builder, EntraSettings.TenantIdKey, EntraSettings.TenantSubdomainKey, EntraSettings.ApiClientIdKey);
    var tenantId = builder.AddParameterFromConfiguration("entra-tenant-id", EntraSettings.TenantIdKey);
    var subdomain = builder.AddParameterFromConfiguration("entra-tenant-subdomain", EntraSettings.TenantSubdomainKey);
    var apiClientId = builder.AddParameterFromConfiguration("entra-api-client-id", EntraSettings.ApiClientIdKey);

    api.WithEnvironment("Authentication__Schemes__Bearer__Authority",
            ReferenceExpression.Create($"https://{subdomain}.ciamlogin.com/{tenantId}/v2.0"))
        .WithEnvironment("Authentication__Schemes__Bearer__Audience", apiClientId);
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

    api.WithReference(appInsights)
        .WithEnvironment("Cors__AllowedOrigins", spaOrigins)
        .WithEnvironment("KeyVault__Uri", keyVault.Resource.VaultUri)
        .WithRoleAssignments(keyVault, KeyVaultBuiltInRole.KeyVaultSecretsUser)
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Production")
        .WithExternalHttpEndpoints()
#pragma warning disable ASPIREPROBES001 // Experimental probe API; it maps to the container app's probes.
        .WithHttpProbe(ProbeType.Liveness, "/alive")
        .WithHttpProbe(ProbeType.Readiness, "/health")
#pragma warning restore ASPIREPROBES001
        .PublishAsAzureContainerApp((_, app) =>
        {
            // Scale to zero, one replica at most: rate limits are per replica (D-301, R-54). Cold start accepted (R-33).
            app.Template.Scale.MinReplicas = 0;
            app.Template.Scale.MaxReplicas = 1;
        });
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

// Configuration key of the web app origins (environment variable Spa__Origins in CD).
internal static class SpaSettings
{
    public const string OriginsKey = "Spa:Origins";
}
