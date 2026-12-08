using System.Net;
using FinGuard.Api.IntegrationTests.RateLimiting;

namespace FinGuard.Api.IntegrationTests.Versioning;

// Release verification (D-481, contract row 15): anonymous, only the SHA, never cached. Test builds report "dev".
public sealed class VersionTests(ApiFixture fixture)
{
    private static readonly Uri VersionPath = new("/api/v1/version", UriKind.Relative);

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Version_Anonymous_ReturnsOnlyTheShaWithNoStore()
    {
        using var client = fixture.Factory.CreateClient();

        using var response = await client.GetAsync(VersionPath, _ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("""{"sha":"dev"}""", await response.Content.ReadAsStringAsync(_ct));
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Version_ProductionAnonymous_Returns200()
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(VersionPath, _ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"sha":"dev"}""", await response.Content.ReadAsStringAsync(_ct));
    }

    [Fact]
    public async Task Version_OverAnonymousLimit_Returns429()
    {
        await using var factory = RateLimitingTests.LimitedHost(fixture, reads: 100, anonymous: 2, uploads: 100, forwardedHeaders: false);
        using var client = factory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            using var response = await client.GetAsync(VersionPath, _ct);
            statuses.Add(response.StatusCode);
        }

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], statuses);
    }
}
