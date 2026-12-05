using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace FinGuard.Api.IntegrationTests.RateLimiting;

// The anonymous rate-limit partition is the client IP, so it shows whether X-Forwarded-For is honoured (D-316).
// Trusted peers (ADR-0022): loopback by default, ForwardedHeaders:KnownNetworks, or ForwardedHeaders:TrustAllNetworks.
public sealed class ForwardedHeadersTests(ApiFixture fixture)
{
    private const string ComposeNetwork = "10.89.0.0/24";
    private const string ComposePeer = "10.89.0.5";
    private const string OutsidePeer = "192.0.2.9";

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ForwardedFor_TrustAllNetworks_UsesForwardedIpForAnonymousPartition()
    {
        await using var factory = Host(ComposePeer, ("ForwardedHeaders:TrustAllNetworks", "true"));

        Assert.Equal(Honoured, await TwoForwardedCallersAsync(factory));
    }

    [Fact]
    public async Task ForwardedFor_NoTrustSettingNonLoopbackPeer_IgnoresHeader()
    {
        await using var factory = Host(ComposePeer);

        Assert.Equal(Ignored, await TwoForwardedCallersAsync(factory));
    }

    [Fact]
    public async Task ForwardedFor_NoTrustSettingLoopbackPeer_UsesForwardedIp()
    {
        await using var factory = Host("127.0.0.1");

        Assert.Equal(Honoured, await TwoForwardedCallersAsync(factory));
    }

    [Theory]
    [InlineData(ComposePeer, true)]
    [InlineData(OutsidePeer, false)]
    public async Task ForwardedFor_KnownNetworks_HonouredOnlyFromThatRange(string peer, bool honoured)
    {
        await using var factory = Host(peer, ("ForwardedHeaders:KnownNetworks", ComposeNetwork));

        Assert.Equal(honoured ? Honoured : Ignored, await TwoForwardedCallersAsync(factory));
    }

    [Fact]
    public async Task ForwardedFor_PlatformSwitchWithoutTrustSetting_StillIgnoresNonLoopbackPeer()
    {
        // ASPNETCORE_FORWARDEDHEADERS_ENABLED (set by Aspire) clears the trusted lists; the Api restores loopback only.
        await using var factory = Host(ComposePeer, ("ForwardedHeaders_Enabled", "true"));

        Assert.Equal(Ignored, await TwoForwardedCallersAsync(factory));
    }

    [Fact]
    public async Task ForwardedFor_Disabled_IgnoresHeader()
    {
        await using var factory = RateLimitingTests.LimitedHost(fixture, reads: 100, anonymous: 1, uploads: 100, forwardedHeaders: false);

        Assert.Equal(Ignored, await TwoForwardedCallersAsync(factory));
    }

    [Fact]
    public async Task ForwardedFor_PlatformMiddlewareAlsoOn_SpoofedLeftEntryDoesNotChangePartition()
    {
        // Aspire sets ASPNETCORE_FORWARDEDHEADERS_ENABLED=true, which adds ASP.NET Core's own forwarded-headers
        // middleware. The proxy appends the real IP last; whatever is left of it came from the client.
        await using var factory = Host(ComposePeer, ("ForwardedHeaders_Enabled", "true"), ("ForwardedHeaders:KnownNetworks", ComposeNetwork));
        using var first = factory.CreateClient();
        first.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.1, 203.0.113.10");
        using var spoofed = factory.CreateClient();
        spoofed.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.2, 203.0.113.10");

        using var firstResponse = await first.GetAsync(new Uri(RateLimitingTests.TenantPath, UriKind.Relative), _ct);
        using var spoofedResponse = await spoofed.GetAsync(new Uri(RateLimitingTests.TenantPath, UriKind.Relative), _ct);

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests), (firstResponse.StatusCode, spoofedResponse.StatusCode));
    }

    [Theory]
    [InlineData("10.89.0.0")]
    [InlineData("not-a-network")]
    public async Task Startup_InvalidKnownNetworks_FailsWithClearMessage(string value)
    {
        await using var factory = Host(ComposePeer, ("ForwardedHeaders:KnownNetworks", value));

        var error = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Contains("'ForwardedHeaders:KnownNetworks' must be a comma-separated list of CIDR ranges", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Startup_KnownNetworksAndTrustAll_Fails()
    {
        await using var factory = Host(ComposePeer, ("ForwardedHeaders:KnownNetworks", ComposeNetwork), ("ForwardedHeaders:TrustAllNetworks", "true"));

        var error = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Contains("not both", error.Message, StringComparison.Ordinal);
    }

    private static (HttpStatusCode, HttpStatusCode, HttpStatusCode) Honoured =>
        (HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests, HttpStatusCode.Unauthorized);

    private static (HttpStatusCode, HttpStatusCode, HttpStatusCode) Ignored =>
        (HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests);

    // One anonymous request per minute, forwarded headers on, every request arriving from the given peer address.
    private ApiFixture.ApiFactory Host(string peer, params (string Key, string Value)[] settings) =>
        new(fixture.ConnectionString, builder =>
        {
            builder.UseSetting("RateLimiting:AnonymousPerMinute", "1").UseSetting("ForwardedHeaders:Enabled", "true");
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            // TestServer has no peer address; set it before any forwarded-headers middleware, the platform's included.
            builder.ConfigureServices(services =>
                services.Insert(0, ServiceDescriptor.Singleton<IStartupFilter>(new PeerAddressFilter(IPAddress.Parse(peer)))));
        });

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

    private sealed class PeerAddressFilter(IPAddress peer) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = peer;
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
