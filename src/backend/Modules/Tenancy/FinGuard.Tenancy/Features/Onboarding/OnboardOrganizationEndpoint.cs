using System.Security.Claims;
using FinGuard.BuildingBlocks.Http;
using FinGuard.Tenancy.Features.GetCurrentTenant;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace FinGuard.Tenancy.Features.Onboarding;

internal static class OnboardOrganizationEndpoint
{
    public static RouteGroupBuilder MapOnboardOrganization(this RouteGroupBuilder group)
    {
        // The one endpoint that calls its handler directly instead of the bus (ADR-0018, architecture allow-list).
        group.MapPost("/onboarding", async (
                OnboardingRequest request, ClaimsPrincipal user, OnboardOrganizationHandler handler, CancellationToken ct) =>
            {
                // The identity comes from the validated token, never from the body (AGENTS.md rule 7).
                var command = new OnboardOrganization(Claim(user, "iss"), Claim(user, "sub"), request.OrganizationName);
                var result = await handler.Handle(command, ct);
                return result.ToHttpResult(tenant => TypedResults.Created($"{ApiRoutes.V1}/tenancy/me", tenant));
            })
            .WithName("OnboardOrganization")
            .WithSummary("Onboard an organization")
            .WithDescription(
                "Creates the organization (tenant) for a signed-in user who has none yet. Errors: " +
                $"{OrganizationName.InvalidCode} (400), {OnboardOrganizationHandler.AlreadyOnboardedCode} (409), " +
                $"{OnboardOrganizationHandler.CapacityReachedCode} (503).")
            .Produces<CurrentTenantResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return group;
    }

    // Authentication guarantees both claims; a token without them is a fault, not a user error.
    private static string Claim(ClaimsPrincipal user, string type) =>
        user.FindFirst(type)?.Value is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"The validated token has no '{type}' claim.");
}
