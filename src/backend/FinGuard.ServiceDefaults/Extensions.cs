using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

// Adds common Aspire services: service discovery, resilience, health checks, and OpenTelemetry.
// This project should be referenced by each service project in your solution.
// To learn more about using this project, see https://aka.ms/aspire/service-defaults
public static class Extensions
{
    private const string HealthEndpointPath = "/health";
    private const string AlivenessEndpointPath = "/alive";

    // Wolverine telemetry names (https://wolverine.netlify.app/guide/logging.html), kept as strings so this project
    // does not reference Wolverine. The meter is named "Wolverine:{ApplicationName}", hence the wildcard.
    private const string WolverineActivitySource = "Wolverine";
    private const string WolverineMeters = "Wolverine*";

    // FinGuard's own meters, for example "FinGuard.Advisory" (finguard.advisory.refinements).
    private const string FinGuardMeters = "FinGuard.*";

    // Microsoft.Extensions.AI chat client spans and metrics (model, timings, token counts; sensitive data off, D-287).
    private const string ChatClientTelemetry = "Experimental.Microsoft.Extensions.AI";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        // Cloud seam (ADR-0005): Key Vault only when KeyVault:Uri is set; otherwise no Azure call is made.
        var keyVaultEnabled = CloudSeams.IsKeyVaultEnabled(builder.Configuration);
        if (keyVaultEnabled)
        {
            builder.Configuration.AddAzureKeyVault(new Uri(builder.Configuration["KeyVault:Uri"]!), new DefaultAzureCredential());
        }

        builder.ConfigureOpenTelemetry();

        builder.AddDefaultHealthChecks();

        builder.Services.AddServiceDiscovery();

        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            // Turn on resilience by default
            http.AddStandardResilienceHandler();

            // Turn on service discovery by default
            http.AddServiceDiscovery();
        });

        var azureMonitorEnabled = CloudSeams.IsAzureMonitorEnabled(builder.Configuration);
        builder.Services.AddHostedService(sp => new CloudSeamsStartupLogger(
            sp.GetRequiredService<ILogger<CloudSeamsStartupLogger>>(), keyVaultEnabled, azureMonitorEnabled));

        return builder;
    }

    public static TBuilder ConfigureOpenTelemetry<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddMeter(WolverineMeters)
                    .AddMeter(FinGuardMeters)
                    .AddMeter(ChatClientTelemetry);
            })
            .WithTracing(tracing =>
            {
                tracing.AddSource(builder.Environment.ApplicationName)
                    .AddSource(WolverineActivitySource)
                    .AddSource(ChatClientTelemetry)
                    .AddAspNetCoreInstrumentation(tracing =>
                        // Exclude health check requests from tracing
                        tracing.Filter = context =>
                            !context.Request.Path.StartsWithSegments(HealthEndpointPath)
                            && !context.Request.Path.StartsWithSegments(AlivenessEndpointPath))
                    .AddHttpClientInstrumentation();
            });

        builder.AddOpenTelemetryExporters();

        return builder;
    }

    private static TBuilder AddOpenTelemetryExporters<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        var useOtlpExporter = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

        if (useOtlpExporter)
        {
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }

        // Cloud seam (ADR-0005): Azure Monitor only when the Application Insights connection string is set.
        if (CloudSeams.IsAzureMonitorEnabled(builder.Configuration))
        {
            // Every trace during Phase 5 (D-416): the demo follows single uploads end to end. The package's default is
            // rate-limited sampling, which TracesPerSecond would keep over SamplingRatio.
            builder.Services.AddOpenTelemetry().UseAzureMonitor(options =>
            {
                options.TracesPerSecond = null;
                options.SamplingRatio = 1.0F;
            });
        }

        return builder;
    }

    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            // Add a default liveness check to ensure app is responsive
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        return builder;
    }

    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        // Every environment (D-353): Container Apps probes need them. See https://aka.ms/aspire/healthchecks.
        // The default response writer returns the overall status as plain text only: no check names, data or exceptions.
        // All health checks must pass for app to be considered ready to accept traffic after starting
        app.MapHealthChecks(HealthEndpointPath).AllowAnonymous().DisableRateLimiting();

        // Only health checks tagged with the "live" tag must pass for app to be considered alive
        app.MapHealthChecks(AlivenessEndpointPath, new HealthCheckOptions
        {
            Predicate = r => r.Tags.Contains("live")
        }).AllowAnonymous().DisableRateLimiting();

        return app;
    }
}
