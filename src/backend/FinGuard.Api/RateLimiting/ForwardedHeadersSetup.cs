using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace FinGuard.Api.RateLimiting;

/// <summary>
/// Reads the client IP and scheme from <c>X-Forwarded-For</c> / <c>X-Forwarded-Proto</c> when
/// <c>ForwardedHeaders:Enabled</c> is true (off in Development, where no proxy exists; ADR-0016, D-316).
/// Trusted peers, secure by default (ADR-0022): loopback only; <c>ForwardedHeaders:KnownNetworks</c> (CIDR list) for
/// the Compose network; <c>ForwardedHeaders:TrustAllNetworks</c> only where the proxy address is not fixed (Azure).
/// </summary>
internal static class ForwardedHeadersSetup
{
    public const string EnabledKey = "ForwardedHeaders:Enabled";
    public const string KnownNetworksKey = "ForwardedHeaders:KnownNetworks";
    public const string TrustAllNetworksKey = "ForwardedHeaders:TrustAllNetworks";

    // ASP.NET Core's own switch: environment variable ASPNETCORE_FORWARDEDHEADERS_ENABLED.
    private const string PlatformEnabledKey = "ForwardedHeaders_Enabled";

    public static IHostApplicationBuilder AddFinGuardForwardedHeaders(this IHostApplicationBuilder builder)
    {
        // Parsed here so a bad value fails the start, not the first request.
        var trustAll = builder.Configuration.GetValue<bool>(TrustAllNetworksKey);
        var knownNetworks = ParseNetworks(builder.Configuration[KnownNetworksKey]);
        if (trustAll && knownNetworks.Length > 0)
        {
            throw new InvalidOperationException($"Set either '{KnownNetworksKey}' or '{TrustAllNetworksKey}', not both.");
        }

        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            // Only the entry the trusted proxy appended: anything further left was written by the client.
            options.ForwardLimit = 1;
            // Set the lists in full every time: ASPNETCORE_FORWARDEDHEADERS_ENABLED clears them before this runs.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            if (trustAll)
            {
                // Azure only: the Api is reachable solely through Container Apps ingress, whose addresses are not fixed.
                return;
            }

            if (knownNetworks.Length > 0)
            {
                foreach (var network in knownNetworks)
                {
                    options.KnownIPNetworks.Add(network);
                }

                return;
            }

            // ASP.NET Core's defaults: a proxy on the same machine only.
            options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Loopback, 8));
            options.KnownProxies.Add(IPAddress.IPv6Loopback);
        });
        return builder;
    }

    /// <summary>First in the pipeline, so every later middleware (rate limiting included) sees the client IP.</summary>
    public static WebApplication UseFinGuardForwardedHeaders(this WebApplication app)
    {
        // ASPNETCORE_FORWARDEDHEADERS_ENABLED (set by Aspire on Container Apps and in Compose) already runs the same
        // middleware first, with these options. Running it twice would consume a second, client-written entry.
        if (app.Configuration.GetValue<bool>(EnabledKey) && !app.Configuration.GetValue<bool>(PlatformEnabledKey))
        {
            app.UseForwardedHeaders();
        }

        return app;
    }

    /// <summary>Comma-separated CIDR ranges such as <c>10.89.0.0/24</c>; the message names the key, not the value.</summary>
    internal static System.Net.IPNetwork[] ParseNetworks(string? value)
    {
        var entries = (value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var networks = new System.Net.IPNetwork[entries.Length];
        for (var i = 0; i < entries.Length; i++)
        {
            if (!System.Net.IPNetwork.TryParse(entries[i], out networks[i]))
            {
                throw new InvalidOperationException($"'{KnownNetworksKey}' must be a comma-separated list of CIDR ranges such as 10.89.0.0/24.");
            }
        }

        return networks;
    }
}
