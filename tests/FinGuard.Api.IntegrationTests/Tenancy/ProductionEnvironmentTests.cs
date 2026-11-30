using System.Net;
using System.Net.Http.Json;

namespace FinGuard.Api.IntegrationTests.Tenancy;

// A second Api host in Production on the shared database (R-17: the development issuer must not leak).
public sealed class ProductionEnvironmentTests(ApiFixture fixture)
{
    [Fact]
    public async Task DevToken_ProductionEnvironment_IsNotServed()
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            new Uri("/dev/token", UriKind.Relative), new { user = "alice" }, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // No /dev/token endpoint exists, so the fallback policy answers before routing could return 404.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("accessToken", body, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar")]
    public async Task OpenApi_DisabledOutsideDevelopment_IsNotServed(string path)
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Not mapped (Api:Docs:Enabled defaults to false), so the fallback policy answers 401 before routing's 404.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("openapi", body, StringComparison.OrdinalIgnoreCase);
    }
}
