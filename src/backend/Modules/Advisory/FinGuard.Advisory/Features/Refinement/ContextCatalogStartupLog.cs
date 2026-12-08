using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FinGuard.Advisory.Features.Refinement;

/// <summary>
/// Loads the context catalog on start and logs its state (ADR-0023), so a deployment shows which provider runs and
/// whether the catalog is complete and reviewed. Counts and the version only, never text (D-162).
/// </summary>
internal sealed partial class ContextCatalogStartupLog(ContextCatalog catalog, ILogger<ContextCatalogStartupLog> logger)
    : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        LogLoaded(logger, catalog.Version ?? "unreadable", catalog.Count, catalog.Dropped, catalog.ReviewedOn is not null);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Advisory context provider catalog: version {CatalogVersion}, {Entries} entries, {Dropped} dropped, reviewed {Reviewed}")]
    private static partial void LogLoaded(ILogger logger, string catalogVersion, int entries, int dropped, bool reviewed);
}
