using System.Diagnostics.Metrics;
using FinGuard.Advisory.Features.WriteAdvisory;

namespace FinGuard.Advisory.Features.Refinement;

/// <summary>Counts refinements by outcome (D-287). Tags carry the outcome only, never text or amounts.</summary>
public static class RefinementMetrics
{
    public const string MeterName = "FinGuard.Advisory";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Counter<long> Refinements = Meter.CreateCounter<long>(
        "finguard.advisory.refinements", description: "AI context paragraphs by outcome.");

    public static void Record(RefinementOutcome outcome, ContextSource? source = null) =>
        Refinements.Add(1, new KeyValuePair<string, object?>("outcome", Tag(outcome, source)));

    /// <summary>An accepted paragraph from the precomputed catalog is <c>catalog_hit</c> (ADR-0023).</summary>
    public static string Tag(RefinementOutcome outcome, ContextSource? source = null) => outcome switch
    {
        RefinementOutcome.Accepted when source == ContextSource.Catalog => "catalog_hit",
        RefinementOutcome.Accepted => "accepted",
        RefinementOutcome.Timeout => "timeout",
        RefinementOutcome.ModelError => "model_error",
        RefinementOutcome.Digits => "rejected_digits",
        RefinementOutcome.Symbols => "rejected_symbols",
        RefinementOutcome.StatusWording => "rejected_status_wording",
        RefinementOutcome.Format => "rejected_format",
        RefinementOutcome.Length => "rejected_length",
        RefinementOutcome.RateLimited => "rate_limited",
        RefinementOutcome.CatalogMissing => "catalog_missing",
        _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
    };
}
