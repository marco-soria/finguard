using System.Reflection;
using FinGuard.BuildingBlocks.Http;

namespace FinGuard.Api.Versioning;

/// <summary>
/// Release verification (D-481, contract row 15): the commit SHA baked into this build. The deploy check compares it with
/// the expected SHA. Anonymous and rate-limited like any anonymous request; nothing but the SHA.
/// </summary>
internal static class VersionEndpoints
{
    public const string Path = ApiRoutes.V1 + "/version";
    public const string MetadataKey = "FinGuardSha";

    // Set at build time by -p:FinGuardSha (FinGuard.Api.csproj); "dev" for local builds.
    internal static readonly string Sha = typeof(VersionEndpoints).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == MetadataKey).Value!;

    public static IEndpointRouteBuilder MapVersionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path, (HttpContext context) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return TypedResults.Ok(new VersionResponse(Sha));
            })
            .AllowAnonymous()
            .WithName("GetVersion")
            .WithTags("Release")
            .WithSummary("Release version")
            .WithDescription("Anonymous. The full commit SHA this api was built from, or \"dev\" for a local build.")
            .Produces<VersionResponse>()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
        return endpoints;
    }
}

internal sealed record VersionResponse(string Sha);
