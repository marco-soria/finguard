using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FinGuard.AppHost.Tests;

// The AppHost model in run mode: built, never started.
public sealed class LocalRunModelTests : IAsyncLifetime
{
    private DistributedApplication _app = null!;
    private DistributedApplicationModel _model = null!;

    public async ValueTask InitializeAsync()
    {
        // Blank Entra:TenantId so local user secrets cannot switch Entra mode on for the test.
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.FinGuard_AppHost>(
            ["Entra:TenantId="], TestContext.Current.CancellationToken);
        _app = await builder.BuildAsync(TestContext.Current.CancellationToken);
        _model = _app.Services.GetRequiredService<DistributedApplicationModel>();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public void Web_RunMode_ListensOnFixedPort4200()
    {
        var web = _model.Resources.Single(r => r.Name == "web");

        // D-377: http://localhost:4200 is the redirect URI registered in Entra.
        var endpoint = Assert.Single(web.Annotations.OfType<EndpointAnnotation>(), e => e.Name == "http");
        Assert.Equal(4200, endpoint.Port);
    }

    [Fact]
    public void SpaOriginsParameter_RunMode_IsNotModelled()
    {
        // Locally the web app reaches the Api through its proxy (same origin): no CORS origins needed.
        Assert.DoesNotContain(_model.Resources.OfType<ParameterResource>(), p => p.Name == "spa-origins");
    }

    [Fact]
    public void EntraParameters_RunModeWithoutTenantId_AreNotModelled()
    {
        // Local development keeps the development token issuer unless the owner opts in (D-371).
        Assert.DoesNotContain(_model.Resources.OfType<ParameterResource>(), p => p.Name.StartsWith("entra-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("foundry")]
    [InlineData("foundry-narrator")]
    public void FoundryResources_RunMode_AreNotModelled(string name) =>
        // The Azure model is never provisioned locally: template, or the optional Ollama model (ADR-0020).
        Assert.DoesNotContain(_model.Resources, r => r.Name == name);
}
