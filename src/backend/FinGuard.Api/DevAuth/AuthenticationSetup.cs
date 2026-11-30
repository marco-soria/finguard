using FinGuard.BuildingBlocks.Tenancy;
using FinGuard.Tenancy.Development;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace FinGuard.Api.DevAuth;

internal static class AuthenticationSetup
{
    internal const string AuthorityKey = "Authentication:Schemes:Bearer:Authority";
    internal const string AudienceKey = "Authentication:Schemes:Bearer:Audience";

    /// <summary>
    /// JWT bearer authentication (D-59, D-60, D-370) and a fallback policy that requires an authenticated user with the
    /// Api scope (D-61). With <c>Authentication:Schemes:Bearer:Authority</c> set, tokens are validated against that
    /// authority (Entra External ID) in every environment: issuer and signing keys from its metadata, the audience from
    /// <c>Authentication:Schemes:Bearer:Audience</c>. Without it, Development validates tokens from
    /// <see cref="DevTokenIssuer"/> and every other environment fails fast.
    /// </summary>
    public static WebApplicationBuilder AddFinGuardAuthentication(this WebApplicationBuilder builder)
    {
        var authentication = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme);

        if (!string.IsNullOrWhiteSpace(builder.Configuration[AuthorityKey]))
        {
            // The framework binds Authority from Authentication:Schemes:Bearer but not Audience (only ValidAudiences), so it
            // is set here; without one no token could be valid. The issuer comes from the authority's metadata document.
            var audience = builder.Configuration[AudienceKey];
            if (string.IsNullOrWhiteSpace(audience))
            {
                throw new InvalidOperationException($"'{AudienceKey}' is missing. Set it to the API app's client id.");
            }

            authentication.AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.Audience = audience;
            });
        }
        else if (builder.Environment.IsDevelopment())
        {
            var issuer = new DevTokenIssuer();
            builder.Services.AddSingleton(issuer);
            authentication.AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = DevIdentities.Issuer,
                    ValidAudience = DevIdentities.Audience,
                    IssuerSigningKey = issuer.SigningKey,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                };
            });
        }
        else
        {
            throw new InvalidOperationException(
                $"'{AuthorityKey}' is missing. Outside Development the Api needs an external token authority.");
        }

        builder.Services.AddSingleton<IAuthorizationHandler, ApiScopeRequirement>();
        var apiUser = new AuthorizationPolicyBuilder().RequireApiScope().Build();
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(AuthorizationPolicies.ApiUser, apiUser)
            .SetFallbackPolicy(apiUser);

        return builder;
    }

    /// <summary>True when the development issuer is active: Development without an external authority.</summary>
    public static bool UsesDevTokenIssuer(this WebApplication app) => app.Services.GetService<DevTokenIssuer>() is not null;
}
