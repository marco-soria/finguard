using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FinGuard.AppHost.Tests;

// D-408: a pasted trailing CR+LF once reached Entra inside the scope (AADSTS500011). The AppHost trims the values.
public sealed class EntraParameterTrimmingTests
{
    private const string ApiClientId = "00000000-0000-4000-8000-0000000000a1";

    [Fact]
    public async Task EntraApiClientId_PublishModeValueEndingInCrLf_IsTrimmed()
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.FinGuard_AppHost>(
            ["--operation", "publish", "Deploy:Target=azure", $"Entra:ApiClientId={ApiClientId}\r\n", "Spa:Origins=https://finguard.example\r\n"],
            ct);
        await using var app = await builder.BuildAsync(ct);
        var parameters = app.Services.GetRequiredService<DistributedApplicationModel>().Resources.OfType<ParameterResource>();

        var apiClientId = Assert.Single(parameters, p => p.Name == "entra-api-client-id");
        var spaOrigins = Assert.Single(parameters, p => p.Name == "spa-origins");

        Assert.Equal(ApiClientId, await apiClientId.GetValueAsync(ct));
        Assert.Equal("https://finguard.example", await spaOrigins.GetValueAsync(ct));
    }
}
