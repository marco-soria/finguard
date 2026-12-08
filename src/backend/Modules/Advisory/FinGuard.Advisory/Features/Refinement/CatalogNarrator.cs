using FinGuard.Advisory.Features.WriteAdvisory;
using FinGuard.BuildingBlocks.Results;

namespace FinGuard.Advisory.Features.Refinement;

/// <summary>
/// The <c>catalog</c> provider (ADR-0023): answers from the precomputed <see cref="ContextCatalog"/>, never from a
/// model. A missing entry is an expected outcome (<see cref="Missing"/>, metric <c>catalog_missing</c>): the template
/// stays.
/// </summary>
public sealed class CatalogNarrator(ContextCatalog catalog) : IAdvisoryNarrator
{
    public static readonly Error Missing = Error.NotFound(
        "Advisory.Context.CatalogMissing", "The context catalog has no paragraph for this proposal.");

    /// <summary>Each entry names its own model; see <see cref="NarratedContext.ModelId"/>.</summary>
    public string? ModelId => null;

    // Only NarrateDetailedAsync is called; an empty text fails AiContextValidator if anything else ever calls this.
    public Task<string> NarrateAsync(AdvisoryFacts facts, CancellationToken ct) =>
        Task.FromResult(catalog.Find(facts)?.Text ?? string.Empty);

    public Task<Result<NarratedContext>> NarrateDetailedAsync(AdvisoryFacts facts, CancellationToken ct) =>
        Task.FromResult(catalog.Find(facts) is { } context ? (Result<NarratedContext>)context : Missing);
}
