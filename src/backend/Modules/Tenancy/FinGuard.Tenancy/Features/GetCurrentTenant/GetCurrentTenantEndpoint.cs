using FinGuard.BuildingBlocks.Http;
using FinGuard.BuildingBlocks.Messaging;
using FinGuard.BuildingBlocks.Results;
using FinGuard.BuildingBlocks.Tenancy;
using FinGuard.Tenancy.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Wolverine;

namespace FinGuard.Tenancy.Features.GetCurrentTenant;

internal static class GetCurrentTenantEndpoint
{
    private static readonly Result<CurrentTenantResponse> NotProvisioned = Error.NotFound(
        TenantAuthorizationResultHandler.NotProvisionedCode, TenantAuthorizationResultHandler.NotProvisionedDetail);

    public static RouteGroupBuilder MapGetCurrentTenant(this RouteGroupBuilder group)
    {
        group.MapGet("/me", async (IMessageBus bus, ITenantContext tenant, CancellationToken ct) =>
        {
            // No tenant yet: 404 with the code the SPA routes to onboarding on (D-374).
            var result = tenant.HasTenant
                ? await bus.InvokeForCurrentTenantAsync<Result<CurrentTenantResponse>>(tenant, new GetCurrentTenant(), ct)
                : NotProvisioned;
            return result.ToHttpResult(TypedResults.Ok);
        })
            .WithName("GetCurrentTenant")
            .WithSummary("Current tenant")
            .WithDescription(
                "The tenant of the signed-in user, taken from the token. Errors: " +
                $"{TenantAuthorizationResultHandler.NotProvisionedCode} (404) when the user has no tenant yet.")
            .Produces<CurrentTenantResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        return group;
    }
}
