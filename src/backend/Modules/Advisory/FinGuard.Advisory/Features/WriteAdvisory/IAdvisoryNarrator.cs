using FinGuard.BuildingBlocks.Results;

namespace FinGuard.Advisory.Features.WriteAdvisory;

/// <summary>
/// The narrator port (ADR-0006): turns facts into plain-text English. A narrator only explains. The template writes
/// the narrative, every number from the facts' texts (<see cref="NarrativeValidator"/>); the model narrator writes
/// one context paragraph with no figures or statuses (<c>AiContextValidator</c>, D-293).
/// </summary>
public interface IAdvisoryNarrator
{
    /// <summary>The model that writes the text, or null for a narrator without a model (the template).</summary>
    string? ModelId { get; }

    Task<string> NarrateAsync(AdvisoryFacts facts, CancellationToken ct);

    /// <summary>
    /// The context paragraph with its provenance (ADR-0023). A live model answers with <see cref="ModelId"/> and
    /// <see cref="ContextSource.Model"/>; the precomputed catalog may also answer with an expected failure (a missing
    /// entry). Unexpected faults still throw.
    /// </summary>
    async Task<Result<NarratedContext>> NarrateDetailedAsync(AdvisoryFacts facts, CancellationToken ct)
    {
        var text = await NarrateAsync(facts, ct);
        return new NarratedContext(text, ModelId, ContextSource.Model, Reviewed: false);
    }
}

/// <summary>A context paragraph, the model that wrote it and where it came from (ADR-0023).</summary>
/// <param name="Reviewed">True only for a catalog the owner reviewed (<c>reviewedOn</c> set).</param>
public sealed record NarratedContext(string Text, string? ModelId, ContextSource Source, bool Reviewed)
{
    // Provenance only, never the text (D-162).
    public override string ToString() => $"{nameof(NarratedContext)} {{ Source = {Source}, Reviewed = {Reviewed} }}";
}

/// <summary>The values of <c>advisory.advisories.context_source</c>.</summary>
public enum ContextSource
{
    /// <summary>Written at runtime by a configured model (ADR-0015, ADR-0020).</summary>
    Model,

    /// <summary>Written offline, validated and shipped as data (ADR-0023).</summary>
    Catalog,
}
