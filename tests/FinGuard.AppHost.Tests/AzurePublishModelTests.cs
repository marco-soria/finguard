using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Testing;
using Azure.Provisioning.AppContainers;
using Microsoft.Extensions.DependencyInjection;

namespace FinGuard.AppHost.Tests;

// The AppHost model in publish mode (ADR-0017): built, never started, no Azure call.
public sealed class AzurePublishModelTests : IAsyncLifetime
{
    private DistributedApplication _app = null!;
    private DistributedApplicationModel _model = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.FinGuard_AppHost>(
            ["--operation", "publish", "Deploy:Target=azure"], TestContext.Current.CancellationToken);
        _app = await builder.BuildAsync(TestContext.Current.CancellationToken);
        _model = _app.Services.GetRequiredService<DistributedApplicationModel>();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public void Api_PublishMode_ReferencesAzurePostgresAndApplicationInsights()
    {
        var references = Api.Annotations.OfType<ResourceRelationshipAnnotation>()
            .Where(a => a.Type == "Reference")
            .Select(a => a.Resource)
            .ToList();

        var database = Assert.Single(references.OfType<AzurePostgresFlexibleServerDatabaseResource>());
        Assert.Equal("finguard", database.Name);
        Assert.Single(references.OfType<AzureApplicationInsightsResource>());
    }

    [Fact]
    public async Task Api_PublishMode_ReadsKeyVaultWithSecretsUserRoleOnly()
    {
        var environment = await PublishEnvironmentAsync();
        var roles = Assert.Single(Api.Annotations.OfType<RoleAssignmentAnnotation>(), a => a.Target is AzureKeyVaultResource);

        Assert.Contains("kv.outputs.vaultUri", environment["KeyVault__Uri"], StringComparison.Ordinal);
        Assert.Equal(["KeyVaultSecretsUser"], roles.Roles.Select(r => r.Name));
    }

    [Fact]
    public async Task Api_PublishMode_RunsInProductionWithoutTheRemovedAuthoritySwitch()
    {
        var environment = await PublishEnvironmentAsync();

        Assert.Equal("Production", environment["ASPNETCORE_ENVIRONMENT"]);
        // Container Apps ingress addresses are not fixed: Azure opts in to trusting any peer (Brief #29).
        Assert.Equal("true", environment["ForwardedHeaders__TrustAllNetworks"]);
        // D-372: the D-357 switch is gone.
        Assert.DoesNotContain(environment.Keys, k => k.Contains("AllowMissingAuthority", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Api_PublishMode_ValidatesEntraTokensFromTheEntraParameters()
    {
        var environment = await PublishEnvironmentAsync();

        // D-370, D-371: the authority on ciamlogin.com and the audience come from the entra-* parameters, never literals.
        Assert.Equal(
            "https://{entra-tenant-subdomain.value}.ciamlogin.com/{entra-tenant-id.value}/v2.0",
            environment["Authentication__Schemes__Bearer__Authority"]);
        Assert.Equal("{entra-api-client-id.value}", environment["Authentication__Schemes__Bearer__Audience"]);
        Assert.All(["entra-tenant-id", "entra-tenant-subdomain", "entra-api-client-id"],
            name => Assert.Single(_model.Resources.OfType<ParameterResource>(), p => p.Name == name));
    }

    [Fact]
    public async Task Api_PublishMode_ReadsCorsOriginsFromTheSpaOriginsParameter()
    {
        var environment = await PublishEnvironmentAsync();

        // D-395: exact origins from the production environment variable SPA_ORIGINS, never literals.
        Assert.Equal("{spa-origins.value}", environment["Cors__AllowedOrigins"]);
        Assert.Single(_model.Resources.OfType<ParameterResource>(), p => p.Name == "spa-origins");
    }

    [Fact]
    public void Api_PublishMode_ScalesFromZeroToOneReplica()
    {
        var containerApp = new ContainerApp("api");
        foreach (var customization in Api.Annotations.OfType<AzureContainerAppCustomizationAnnotation>())
        {
            customization.Configure(null!, containerApp);
        }

        Assert.Equal(0, containerApp.Template.Scale.MinReplicas.Value);
        Assert.Equal(1, containerApp.Template.Scale.MaxReplicas.Value);
    }

    [Fact]
    public async Task Api_PublishMode_ReferencesTheNarratorDeploymentWithTheOpenAIUserRoleOnly()
    {
        var environment = await PublishEnvironmentAsync();
        var deployment = Assert.Single(Api.Annotations.OfType<ResourceRelationshipAnnotation>()
            .Where(a => a.Type == "Reference")
            .Select(a => a.Resource)
            .OfType<AzureOpenAIDeploymentResource>());
        var roles = Assert.Single(Api.Annotations.OfType<RoleAssignmentAnnotation>(), a => a.Target is AzureOpenAIResource);

        // D-272, D-412, D-413: deployment "narrator", pinned model, Global Standard, smallest capacity.
        Assert.Equal(
            ("foundry-narrator", "narrator", "gpt-5-mini", "2025-08-07", "GlobalStandard", 10),
            (deployment.Name, deployment.DeploymentName, deployment.ModelName, deployment.ModelVersion, deployment.SkuName, deployment.SkuCapacity));
        // D-414: inference only, no contributor or key-reading role.
        Assert.Equal(["CognitiveServicesOpenAIUser"], roles.Roles.Select(r => r.Name));
        Assert.Contains("ConnectionStrings__foundry-narrator", environment.Keys);
        Assert.Equal("30", environment["Advisory__Narrator__TimeoutSeconds"]);
        Assert.Equal("gpt-5-mini", environment["Advisory__Foundry__ModelName"]);
        Assert.DoesNotContain(environment.Keys, k => k.Contains("Key", StringComparison.OrdinalIgnoreCase) && k.Contains("Foundry", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("web")]
    [InlineData("ollama")]
    public void LocalOnlyResources_PublishMode_AreNotModelled(string name) =>
        Assert.DoesNotContain(_model.Resources, r => r.Name == name);

    // Runs the Api's environment callbacks as publishing does; Azure outputs come back as manifest expressions.
    private async Task<Dictionary<string, string>> PublishEnvironmentAsync()
    {
        var context = new EnvironmentCallbackContext(
            new DistributedApplicationExecutionContext(DistributedApplicationOperation.Publish));
        foreach (var callback in Api.Annotations.OfType<EnvironmentCallbackAnnotation>())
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

    private IResourceWithEnvironment Api => (IResourceWithEnvironment)_model.Resources.Single(r => r.Name == "api");
}
