using System.Net.Http.Headers;
using System.Security.Cryptography;
using Dapper;
using FinGuard.BuildingBlocks.Tenancy;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace FinGuard.Api.IntegrationTests.Tenancy;

/// <summary>
/// Stands in for Entra External ID (D-370): the Api is configured with a <c>ciamlogin.com</c> authority and audience like
/// production, and its metadata is replaced by a static document with a test RSA key, so nothing goes to the network.
/// Placeholder identifiers only.
/// </summary>
internal static class EntraTokens
{
    public const string TenantId = "00000000-0000-4000-8000-0000000000e1";
    public const string Authority = $"https://finguardtest.ciamlogin.com/{TenantId}/v2.0";

    /// <summary>The issuer the metadata document returns: the tenant id is the host (R-62).</summary>
    public const string Issuer = $"https://{TenantId}.ciamlogin.com/{TenantId}/v2.0";

    /// <summary>The API app's client id: the <c>aud</c> of a v2 access token.</summary>
    public const string Audience = "00000000-0000-4000-8000-0000000000a1";

    private static readonly RsaSecurityKey SigningKey = new(RSA.Create(2048)) { KeyId = "finguard-test-key" };

    /// <summary>The Api (Development, shared database) validating Entra-shaped tokens instead of development ones.</summary>
    public static WebApplicationFactory<Program> CreateFactory(string connectionString, Action<IWebHostBuilder>? configure = null) =>
        new ApiFixture.ApiFactory(connectionString, builder =>
        {
            builder.UseSetting("Authentication:Schemes:Bearer:Authority", Authority);
            builder.UseSetting("Authentication:Schemes:Bearer:Audience", Audience);
            builder.ConfigureTestServices(services => services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    var metadata = new OpenIdConnectConfiguration { Issuer = Issuer };
                    metadata.SigningKeys.Add(SigningKey);
                    options.Configuration = metadata;
                    options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(metadata);
                }));
            configure?.Invoke(builder);
        });

    public static string CreateToken(
        string subject,
        string issuer = Issuer,
        string audience = Audience,
        string? scope = AuthorizationPolicies.RequiredScope,
        DateTime? expires = null,
        bool signed = true)
    {
        var now = DateTime.UtcNow;
        var claims = new Dictionary<string, object> { ["sub"] = subject };
        if (scope is not null)
        {
            claims["scp"] = scope;
        }

        var notBefore = expires is { } e && e < now ? e.AddHours(-1) : now;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            IssuedAt = notBefore,
            NotBefore = notBefore,
            Expires = expires ?? now.AddHours(1),
            SigningCredentials = signed ? new SigningCredentials(SigningKey, SecurityAlgorithms.RsaSha256) : null,
        });
    }

    public static HttpClient CreateClient(WebApplicationFactory<Program> factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Test arrangement: a tenant and the Entra identity mapped to it, written directly.</summary>
    public static async Task<Guid> ProvisionAsync(string connectionString, string subject, string tenantName, CancellationToken ct)
    {
        var tenantId = Guid.CreateVersion7();
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO tenancy.tenants (id, name, created_at) VALUES (@TenantId, @TenantName, now());
            INSERT INTO tenancy.users (id, tenant_id, issuer, subject, created_at)
            VALUES (@UserId, @TenantId, @Issuer, @Subject, now());
            """,
            new { TenantId = tenantId, TenantName = tenantName, UserId = Guid.CreateVersion7(), Issuer, Subject = subject },
            cancellationToken: ct));
        return tenantId;
    }
}
