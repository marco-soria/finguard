using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FinGuard.AppHost.Tests;

// The AppHost model for the Compose target (ADR-0022, D-454): built, never started, nothing published.
public sealed class ComposePublishModelTests : IAsyncLifetime
{
    private DistributedApplication _app = null!;
    private DistributedApplicationModel _model = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.FinGuard_AppHost>(
            ["--operation", "publish", "Deploy:Target=compose"], TestContext.Current.CancellationToken);
        _app = await builder.BuildAsync(TestContext.Current.CancellationToken);
        _model = _app.Services.GetRequiredService<DistributedApplicationModel>();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public void Model_ComposeTarget_HasApiAndWebWithoutDatabaseOrAzureResources()
    {
        var environment = Assert.Single(_model.Resources.OfType<DockerComposeEnvironmentResource>());

        Assert.False(environment.DashboardEnabled);
        Assert.Contains(_model.Resources, r => r.Name == "api");
        Assert.IsType<ContainerResource>(_model.Resources.Single(r => r.Name == "web"), exactMatch: false);
        // The database is on an external server: a connection string, never a PostgreSQL container.
        Assert.DoesNotContain(_model.Resources, r => r is ContainerResource && r.Name.Contains("postgres", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(_model.Resources, r => r is AzureProvisioningResource);
        Assert.IsAssignableFrom<IResourceWithConnectionString>(Assert.Single(_model.Resources, r => r.Name == "finguard"));
    }

    [Fact]
    public async Task Api_ComposeTarget_TrustsOnlyTheComposeSubnetAndHasNoCorsOrigins()
    {
        var environment = await PublishEnvironmentAsync("api");

        Assert.Equal("Production", environment["ASPNETCORE_ENVIRONMENT"]);
        Assert.Equal("10.89.0.0/24", environment["ForwardedHeaders__KnownNetworks"]);
        Assert.DoesNotContain("ForwardedHeaders__TrustAllNetworks", environment.Keys);
        Assert.DoesNotContain("Cors__AllowedOrigins", environment.Keys);
        Assert.Contains("ConnectionStrings__finguard", environment.Keys);
    }

    [Fact]
    public async Task Api_ComposeTarget_UsesTheCatalogProviderAndNoModel()
    {
        var environment = await PublishEnvironmentAsync("api");

        // Precomputed AI context (ADR-0023): the catalog provider only. No narrator connection and no model resource,
        // so nothing in Compose can call a model (ContextCatalogTests.AddNarratorModel_CatalogOnly_*).
        Assert.DoesNotContain(environment.Keys, k => k.StartsWith("ConnectionStrings__", StringComparison.Ordinal) && k != "ConnectionStrings__finguard");
        Assert.Equal(["Advisory__Catalog__Enabled"], environment.Keys.Where(k => k.StartsWith("Advisory__", StringComparison.Ordinal)));
        Assert.Equal("true", environment["Advisory__Catalog__Enabled"]);
        Assert.DoesNotContain(_model.Resources, r => r.Name is "ollama" or "foundry" or "narrator" or "foundry-narrator");
    }

    [Fact]
    public async Task Web_ComposeTarget_GetsEntraRuntimeConfigFromParameters()
    {
        var environment = await PublishEnvironmentAsync("web");

        Assert.Equal("entra", environment["AUTH_MODE"]);
        Assert.Equal("{entra-web-client-id.value}", environment["ENTRA_CLIENT_ID"]);
        Assert.Equal("https://{entra-tenant-subdomain.value}.ciamlogin.com/{entra-tenant-id.value}", environment["ENTRA_AUTHORITY"]);
        Assert.Equal("api://{entra-api-client-id.value}/access_as_user", environment["ENTRA_API_SCOPE"]);
    }

    private async Task<Dictionary<string, string>> PublishEnvironmentAsync(string name)
    {
        var resource = (IResourceWithEnvironment)_model.Resources.Single(r => r.Name == name);
        var context = new EnvironmentCallbackContext(
            new DistributedApplicationExecutionContext(DistributedApplicationOperation.Publish));
        foreach (var callback in resource.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(context);
        }

        return context.EnvironmentVariables.ToDictionary(
            e => e.Key,
            e => e.Value switch
            {
                string text => text,
                IManifestExpressionProvider expression => expression.ValueExpression,
                var other => other.ToString() ?? string.Empty,
            });
    }
}
