using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace FinGuard.Api.IntegrationTests.Tenancy;

// Entra-shaped token validation (D-370): issuer from metadata, audience = API client id, signing keys, scope.
public sealed class EntraAuthenticationTests(ApiFixture fixture)
{
    private static readonly Uri MeUri = new("/api/v1/tenancy/me", UriKind.Relative);

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ModuleEndpoint_ValidTokenProvisionedIdentity_Returns200()
    {
        var subject = Guid.NewGuid().ToString();
        var tenantId = await EntraTokens.ProvisionAsync(fixture.ConnectionString, subject, $"Entra {subject[..8]}", _ct);
        await using var factory = EntraTokens.CreateFactory(fixture.ConnectionString);
        using var client = EntraTokens.CreateClient(factory, EntraTokens.CreateToken(subject));

        using var response = await client.GetAsync(MeUri, _ct);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_ct));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(tenantId, body.RootElement.GetProperty("tenantId").GetGuid());
    }

    [Fact]
    public async Task ModuleEndpoint_TwoProvisionedIdentities_EachSeesOnlyItsOwnTenant()
    {
        var subjectA = Guid.NewGuid().ToString();
        var subjectB = Guid.NewGuid().ToString();
        var tenantA = await EntraTokens.ProvisionAsync(fixture.ConnectionString, subjectA, $"Entra A {subjectA[..8]}", _ct);
        var tenantB = await EntraTokens.ProvisionAsync(fixture.ConnectionString, subjectB, $"Entra B {subjectB[..8]}", _ct);
        await using var factory = EntraTokens.CreateFactory(fixture.ConnectionString);
        using var clientA = EntraTokens.CreateClient(factory, EntraTokens.CreateToken(subjectA));
        using var clientB = EntraTokens.CreateClient(factory, EntraTokens.CreateToken(subjectB));

        var seenByA = await clientA.GetFromJsonAsync<JsonElement>(new Uri($"{MeUri}?tenantId={tenantB}", UriKind.Relative), _ct);
        var seenByB = await clientB.GetFromJsonAsync<JsonElement>(MeUri, _ct);

        Assert.Equal(tenantA, seenByA.GetProperty("tenantId").GetGuid());
        Assert.Equal(tenantB, seenByB.GetProperty("tenantId").GetGuid());
    }

    [Theory]
    [InlineData("wrong-audience")]
    [InlineData("wrong-issuer")]
    [InlineData("expired")]
    [InlineData("unsigned")]
    public async Task ModuleEndpoint_InvalidToken_Returns401(string defect)
    {
        var subject = Guid.NewGuid().ToString();
        await EntraTokens.ProvisionAsync(fixture.ConnectionString, subject, $"Entra {subject[..8]}", _ct);
        var token = defect switch
        {
            "wrong-audience" => EntraTokens.CreateToken(subject, audience: "00000000-0000-4000-8000-0000000000ff"),
            "wrong-issuer" => EntraTokens.CreateToken(subject, issuer: "https://login.microsoftonline.com/other/v2.0"),
            "expired" => EntraTokens.CreateToken(subject, expires: DateTime.UtcNow.AddHours(-1)),
            "unsigned" => EntraTokens.CreateToken(subject, signed: false),
            _ => throw new ArgumentOutOfRangeException(nameof(defect)),
        };
        await using var factory = EntraTokens.CreateFactory(fixture.ConnectionString);
        using var client = EntraTokens.CreateClient(factory, token);

        using var response = await client.GetAsync(MeUri, _ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("openid profile")]
    public async Task ModuleEndpoint_TokenWithoutApiScope_Returns403(string? scope)
    {
        var subject = Guid.NewGuid().ToString();
        await EntraTokens.ProvisionAsync(fixture.ConnectionString, subject, $"Entra {subject[..8]}", _ct);
        await using var factory = EntraTokens.CreateFactory(fixture.ConnectionString);
        using var client = EntraTokens.CreateClient(factory, EntraTokens.CreateToken(subject, scope: scope));

        using var response = await client.GetAsync(MeUri, _ct);
        var body = await response.Content.ReadAsStringAsync(_ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain("NotProvisioned", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DevToken_AuthorityConfiguredInDevelopment_IsNotServed()
    {
        await using var factory = EntraTokens.CreateFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(new Uri("/dev/token", UriKind.Relative), new { user = "alice" }, _ct);

        // Not mapped: the fallback policy answers 401 before routing could answer 404.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
