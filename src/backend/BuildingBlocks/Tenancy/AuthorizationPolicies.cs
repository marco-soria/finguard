using Microsoft.AspNetCore.Authorization;

namespace FinGuard.BuildingBlocks.Tenancy;

public static class AuthorizationPolicies
{
    /// <summary>The caller is authenticated and mapped to a tenant. Required by every module endpoint group.</summary>
    public const string TenantMember = "TenantMember";

    /// <summary>
    /// The caller is authenticated with the Api scope but may have no tenant yet (onboarding, current tenant). It is
    /// also the fallback policy for endpoints that declare none.
    /// </summary>
    public const string ApiUser = "ApiUser";

    /// <summary>The delegated scope every access token must carry (D-370). Entra puts it in <c>scp</c>.</summary>
    public const string RequiredScope = "access_as_user";

    public const string ScopeClaim = "scp";

    /// <summary>Requires an authenticated user whose space-separated <c>scp</c> claim contains <see cref="RequiredScope"/>.</summary>
    public static AuthorizationPolicyBuilder RequireApiScope(this AuthorizationPolicyBuilder policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        return policy
            .RequireAuthenticatedUser()
            .AddRequirements(new ApiScopeRequirement());
    }
}

/// <summary>The token carries <see cref="AuthorizationPolicies.RequiredScope"/> in its <c>scp</c> claim.</summary>
public sealed class ApiScopeRequirement : AuthorizationHandler<ApiScopeRequirement>, IAuthorizationRequirement
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ApiScopeRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        var scopes = context.User.FindAll(AuthorizationPolicies.ScopeClaim)
            .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (scopes.Contains(AuthorizationPolicies.RequiredScope, StringComparer.Ordinal))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
