using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace FinGuard.Api.IntegrationTests;

// The web app calls the Api from another origin (ADR-0019, D-395): exact origins only, Retry-After exposed.
public sealed class CorsTests(ApiFixture fixture)
{
    private const string BusinessPath = "/api/v1/tenancy/me";
    private const string Origin = ProductionApiFactory.SpaOrigin;

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Preflight_AllowedOrigin_Returns204WithThatOrigin()
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(Preflight(Origin, BusinessPath), _ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(Origin, Header(response, "Access-Control-Allow-Origin"));
        Assert.Contains("GET", Header(response, "Access-Control-Allow-Methods"), StringComparison.Ordinal);
        Assert.Equal("600", Header(response, "Access-Control-Max-Age"));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("https://finguard.example.evil.example")]
    [InlineData("http://finguard.example")]
    public async Task Preflight_UnknownOrigin_HasNoCorsHeaders(string origin)
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(Preflight(origin, BusinessPath), _ct);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Request_AllowedOrigin_ExposesRetryAfter()
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        // Exposed headers go on the actual response, not on the preflight (Fetch standard).
        using var response = await client.SendAsync(Get(Origin, BusinessPath), _ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(Origin, Header(response, "Access-Control-Allow-Origin"));
        Assert.Contains("Retry-After", Header(response, "Access-Control-Expose-Headers"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Request_OverRateLimitFromAllowedOrigin_Returns429ReadableBySpa()
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString,
            builder => builder.UseSetting("RateLimiting:AnonymousPerMinute", "1"));
        using var client = factory.CreateClient();

        using var first = await client.SendAsync(Get(Origin, BusinessPath), _ct);
        using var limited = await client.SendAsync(Get(Origin, BusinessPath), _ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal(Origin, Header(limited, "Access-Control-Allow-Origin"));
        Assert.Contains("Retry-After", Header(limited, "Access-Control-Expose-Headers"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Health_AnyOrigin_HasNoCorsHeaders()
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(Get(Origin, "/health"), _ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" , ")]
    public async Task Preflight_ProductionWithoutOrigins_AllowsNoCrossOriginCaller(string origins)
    {
        // Compose serves the SPA from the Api's origin (ADR-0022): no origins is valid and allows nobody.
        await using var factory = new ProductionApiFactory(fixture.ConnectionString,
            builder => builder.UseSetting("Cors:AllowedOrigins", origins));
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(Preflight(Origin, BusinessPath), _ct);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("*")]
    [InlineData("https://*.azurestaticapps.net")]
    [InlineData("https://finguard.example/app")]
    [InlineData("http://finguard.example")]
    [InlineData("finguard.example")]
    public async Task Startup_InvalidOrigin_FailsWithClearMessage(string origins)
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString,
            builder => builder.UseSetting("Cors:AllowedOrigins", origins));

        var error = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Contains("'Cors:AllowedOrigins' has an invalid origin", error.Message, StringComparison.Ordinal);
    }

    private static HttpRequestMessage Preflight(string origin, string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, new Uri(path, UriKind.Relative));
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");
        return request;
    }

    private static HttpRequestMessage Get(string origin, string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Add("Origin", origin);
        return request;
    }

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : string.Empty;
}
