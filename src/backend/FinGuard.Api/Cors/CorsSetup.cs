namespace FinGuard.Api.Cors;

/// <summary>
/// The web app on Static Web Apps calls the Api from another origin (ADR-0019, D-395). Policy <see cref="PolicyName"/>
/// allows only the exact origins in <see cref="AllowedOriginsKey"/>, GET and POST, the two headers the SPA sends, and
/// exposes <c>Retry-After</c> so the SPA can show the 429 delay (D-318). Bearer tokens, no cookies: no credentials.
/// </summary>
public static class CorsSetup
{
    public const string PolicyName = "Spa";

    /// <summary>Comma-separated origins, for example <c>https://finguard.example,https://x.azurestaticapps.net</c>.</summary>
    public const string AllowedOriginsKey = "Cors:AllowedOrigins";

    public static WebApplicationBuilder AddFinGuardCors(this WebApplicationBuilder builder)
    {
        var origins = ParseOrigins(builder.Configuration[AllowedOriginsKey]);
        // Development reaches the Api through the SPA's proxy (same origin); everywhere else a browser needs CORS.
        if (origins.Length == 0 && !builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                $"'{AllowedOriginsKey}' is missing. Outside Development set it to the web app's origins, comma separated.");
        }

        builder.Services.AddCors(options => options.AddPolicy(PolicyName, policy => policy
            .WithOrigins(origins)
            .WithMethods(HttpMethods.Get, HttpMethods.Post)
            .WithHeaders("Authorization", "Content-Type")
            .WithExposedHeaders("Retry-After")
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));
        return builder;
    }

    /// <summary>
    /// Only under <c>/api/</c>; health endpoints stay without CORS. Runs before authentication and rate limiting, so a
    /// preflight never needs a token and a 429 still carries the CORS headers.
    /// </summary>
    public static WebApplication UseFinGuardCors(this WebApplication app)
    {
        app.UseWhen(
            context => context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase),
            branch => branch.UseCors(PolicyName));
        return app;
    }

    /// <summary>Exact origins only: scheme and host (and port), no path, no wildcard; https except for localhost.</summary>
    internal static string[] ParseOrigins(string? value)
    {
        var origins = (value ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var origin in origins)
        {
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                || !string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrEmpty(uri.UserInfo)
                || (uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback))
            {
                // The value is configuration, not user input; naming the entry makes the fix obvious.
                throw new InvalidOperationException(
                    $"'{AllowedOriginsKey}' has an invalid origin '{origin}'. Use exact https origins such as https://app.example.com.");
            }
        }

        return origins;
    }
}
