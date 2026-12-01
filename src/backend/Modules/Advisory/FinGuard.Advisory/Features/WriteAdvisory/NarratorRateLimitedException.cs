namespace FinGuard.Advisory.Features.WriteAdvisory;

/// <summary>
/// Thrown by a model <see cref="IAdvisoryNarrator"/> when the model refuses the call for rate or quota (HTTP 429). The
/// refinement records <c>rate_limited</c> and keeps the template; nothing retries (D-415).
/// </summary>
public sealed class NarratorRateLimitedException : Exception
{
    public NarratorRateLimitedException()
    {
    }

    public NarratorRateLimitedException(string message)
        : base(message)
    {
    }

    public NarratorRateLimitedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
