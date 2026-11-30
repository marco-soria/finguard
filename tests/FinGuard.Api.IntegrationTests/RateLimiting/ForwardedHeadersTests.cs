using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace FinGuard.Api.IntegrationTests.RateLimiting;

// The anonymous rate-limit partition is the client IP, so it shows whether X-Forwarded-For is honoured (D-316).
public sealed class ForwardedHeadersTests(ApiFixture fixture)
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ForwardedFor_Enabled_UsesForwardedIpForAnonymousPartition()
    {
        await using var factory = RateLimitingTests.LimitedHost(fixture, reads: 100, anonymous: 1, uploads: 100, forwardedHeaders: true);

        var (first, again, other) = await TwoForwardedCallersAsync(factory);

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests, HttpStatusCode.Unauthorized), (first, again, other));
    }

    [Fact]
    public async Task ForwardedFor_Disabled_IgnoresHeader()
    {
        await using var factory = RateLimitingTests.LimitedHost(fixture, reads: 100, anonymous: 1, uploads: 100, forwardedHeaders: false);

        var (first, again, other) = await TwoForwardedCallersAsync(factory);

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests), (first, again, other));
    }

    [Fact]
    public async Task ForwardedFor_PlatformMiddlewareAlsoOn_SpoofedLeftEntryDoesNotChangePartition()
    {
        // Aspire sets ASPNETCORE_FORWARDEDHEADERS_ENABLED=true on Container Apps, which adds ASP.NET Core's own
        // forwarded-headers middleware. The proxy appends the real IP last; whatever is left of it came from the client.
        await using var factory = new ApiFixture.ApiFactory(fixture.ConnectionString, builder => builder
            .UseSetting("RateLimiting:AnonymousPerMinute", "1")
            .UseSetting("ForwardedHeaders:Enabled", "true")
            .UseSetting("ForwardedHeaders_Enabled", "true"));
        using var first = factory.CreateClient();
        first.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.1, 203.0.113.10");
        using var spoofed = factory.CreateClient();
        spoofed.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.2, 203.0.113.10");

        using var firstResponse = await first.GetAsync(new Uri(RateLimitingTests.TenantPath, UriKind.Relative), _ct);
        using var spoofedResponse = await spoofed.GetAsync(new Uri(RateLimitingTests.TenantPath, UriKind.Relative), _ct);

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests), (firstResponse.StatusCode, spoofedResponse.StatusCode));
    }

    // Caller A twice, then caller B once, each with its own X-Forwarded-For (documentation addresses, RFC 5737).
    private async Task<(HttpStatusCode First, HttpStatusCode Again, HttpStatusCode Other)> TwoForwardedCallersAsync(
        ApiFixture.ApiFactory factory)
    {
        using var callerA = factory.CreateClient();
        callerA.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.10");
        using var callerB = factory.CreateClient();
        callerB.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.20");

        using var first = await callerA.GetAsync(new Uri(RateLimitingTests.TenantPath, UriKind.Relative), _ct);
        using var again = await callerA.GetAsync(new Uri(RateLimitingTests.TenantPath, UriKind.Relative), _ct);
        using var other = await callerB.GetAsync(new Uri(RateLimitingTests.TenantPath, UriKind.Relative), _ct);
        return (first.StatusCode, again.StatusCode, other.StatusCode);
    }
}
