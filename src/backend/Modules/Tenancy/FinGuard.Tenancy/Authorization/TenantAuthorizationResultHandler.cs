using FinGuard.BuildingBlocks.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;

namespace FinGuard.Tenancy.Authorization;

/// <summary>
/// Answers 403 with code <c>Tenancy.NotProvisioned</c> when an authenticated caller has no tenant. Every other
/// outcome keeps the default behaviour.
/// </summary>
internal sealed class TenantAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    public const string NotProvisionedCode = "Tenancy.NotProvisioned";

    public const string NotProvisionedDetail = "The signed-in user is not provisioned to a tenant.";

    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden
            && context.User.Identity?.IsAuthenticated == true
            && authorizeResult.AuthorizationFailure?.FailedRequirements is { } failed
            && failed.OfType<TenantMemberRequirement>().Any()
            // A token without the Api scope gets the plain 403, whatever its tenant.
            && !failed.OfType<ApiScopeRequirement>().Any())
        {
            await TypedResults.Problem(
                    title: "Forbidden",
                    detail: NotProvisionedDetail,
                    statusCode: StatusCodes.Status403Forbidden,
                    extensions: new Dictionary<string, object?> { ["code"] = NotProvisionedCode })
                .ExecuteAsync(context);
            return;
        }

        await _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
