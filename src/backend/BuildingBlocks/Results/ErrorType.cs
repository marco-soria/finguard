namespace FinGuard.BuildingBlocks.Results;

public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
    BusinessRule,

    /// <summary>A capacity or availability limit the caller cannot fix by changing the request (503).</summary>
    Unavailable,
}
