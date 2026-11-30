using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dapper;
using FinGuard.Api.DevAuth;
using FinGuard.Tenancy.Development;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FinGuard.Api.IntegrationTests.Tenancy;

// Self-service onboarding (D-373, D-374, D-375) through HTTP.
public sealed class OnboardingTests(ApiFixture fixture)
{
    private static readonly Uri OnboardingUri = new("/api/v1/tenancy/onboarding", UriKind.Relative);
    private static readonly Uri MeUri = new("/api/v1/tenancy/me", UriKind.Relative);

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Onboarding_NewIdentity_CreatesTenantAndUserAndResolvesIt()
    {
        var name = UniqueName("Onboarded");
        using var client = fixture.CreateClient(NewVisitor());

        using var response = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = name }, _ct);
        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_ct));
        var me = await client.GetFromJsonAsync<JsonElement>(MeUri, _ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/v1/tenancy/me", response.Headers.Location?.OriginalString);
        Assert.Equal(name, created.RootElement.GetProperty("tenantName").GetString());
        Assert.Equal(created.RootElement.GetProperty("tenantId").GetGuid(), me.GetProperty("tenantId").GetGuid());
        Assert.Equal(name, me.GetProperty("tenantName").GetString());
    }

    [Fact]
    public async Task Onboarding_TwoIdentities_EachGetsItsOwnTenant()
    {
        using var first = fixture.CreateClient(NewVisitor());
        using var second = fixture.CreateClient(NewVisitor());

        using var a = await first.PostAsJsonAsync(OnboardingUri, new { organizationName = UniqueName("First") }, _ct);
        using var b = await second.PostAsJsonAsync(OnboardingUri, new { organizationName = UniqueName("Second") }, _ct);
        var meA = await first.GetFromJsonAsync<JsonElement>(MeUri, _ct);
        var meB = await second.GetFromJsonAsync<JsonElement>(MeUri, _ct);

        Assert.Equal(HttpStatusCode.Created, a.StatusCode);
        Assert.Equal(HttpStatusCode.Created, b.StatusCode);
        Assert.NotEqual(meA.GetProperty("tenantId").GetGuid(), meB.GetProperty("tenantId").GetGuid());
    }

    [Fact]
    public async Task Onboarding_SecondCall_Returns409AlreadyOnboarded()
    {
        using var client = fixture.CreateClient(NewVisitor());
        using var first = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = UniqueName("Once") }, _ct);

        using var second = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = UniqueName("Twice") }, _ct);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("Tenancy.AlreadyOnboarded", await CodeAsync(second));
    }

    [Fact]
    public async Task Onboarding_SeededIdentity_Returns409AlreadyOnboarded()
    {
        using var client = fixture.CreateClient(DevIdentities.Alice);

        using var response = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = UniqueName("Again") }, _ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Onboarding_ConcurrentDoubleSubmit_CreatesOneTenant()
    {
        var visitor = NewVisitor();
        var name = UniqueName("Race");
        using var client = fixture.CreateClient(visitor);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => client.PostAsJsonAsync(OnboardingUri, new { organizationName = name }, _ct)));
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        var users = await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM tenancy.users WHERE subject = @Subject", new { visitor.Subject });
        var tenants = await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM tenancy.tenants WHERE name = @Name", new { Name = name });

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal(1, users);
        Assert.Equal(1, tenants);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("=cmd")]
    [InlineData("-Acme")]
    [InlineData("@Acme")]
    [InlineData("Acme\u0007Corp")]
    [InlineData("Acme\tCorp")]
    [InlineData("Acme\nCorp")]
    [InlineData("Acme <script>")]
    [InlineData("Acme; DROP")]
    public async Task Onboarding_InvalidName_Returns400(string name)
    {
        using var client = fixture.CreateClient(NewVisitor());

        using var response = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = name }, _ct);
        var body = await response.Content.ReadAsStringAsync(_ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Tenancy.Onboarding.InvalidOrganizationName", await CodeAsync(body));
    }

    [Fact]
    public async Task Onboarding_NameOf101Characters_Returns400()
    {
        using var client = fixture.CreateClient(NewVisitor());

        using var response = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = new string('a', 101) }, _ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Onboarding_MissingName_Returns400()
    {
        using var client = fixture.CreateClient(NewVisitor());

        using var response = await client.PostAsJsonAsync(OnboardingUri, new { }, _ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Compañía Andina S.A.")]
    [InlineData("Société Générale")]
    [InlineData("Müller & Co.")]
    [InlineData("O'Brien (Holdings) Ltd, 2026-A")]
    public async Task Onboarding_UnicodeAndPunctuationName_IsAccepted(string name)
    {
        // A suffix keeps the name unique per run (the database is shared).
        var unique = $"{name} {Suffix()}";
        using var client = fixture.CreateClient(NewVisitor());

        using var response = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = unique }, _ct);
        var me = await client.GetFromJsonAsync<JsonElement>(MeUri, _ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(unique, me.GetProperty("tenantName").GetString());
    }

    [Fact]
    public async Task Onboarding_NameAtBoundaries_IsTrimmedAndAccepted()
    {
        var name = $"Ab{Suffix()}".PadRight(100, 'x');
        using var client = fixture.CreateClient(NewVisitor());

        using var response = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = $"  {name}  " }, _ct);
        var me = await client.GetFromJsonAsync<JsonElement>(MeUri, _ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(name, me.GetProperty("tenantName").GetString());
    }

    [Fact]
    public async Task Onboarding_DecomposedName_IsStoredAsNfc()
    {
        var suffix = Suffix();
        var decomposed = $"Compañía {suffix}";
        using var client = fixture.CreateClient(NewVisitor());

        using var response = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = decomposed }, _ct);
        var me = await client.GetFromJsonAsync<JsonElement>(MeUri, _ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"Compañía {suffix}".Normalize(NormalizationForm.FormC), me.GetProperty("tenantName").GetString());
        Assert.True(me.GetProperty("tenantName").GetString()!.IsNormalized(NormalizationForm.FormC));
    }

    [Fact]
    public async Task Onboarding_TenantCapReached_Returns503CapacityReached()
    {
        // Own database: the development seed creates exactly two tenants, so a cap of two is already reached.
        var connectionString = await ProductionApiFactory.CreateDatabaseAsync(fixture.ConnectionString, _ct);
        await using var factory = new ApiFixture.ApiFactory(connectionString,
            builder => builder.UseSetting("Tenancy:MaxTenants", "2"));
        var token = factory.Services.GetRequiredService<DevTokenIssuer>()
            .CreateToken(NewVisitor(), TimeProvider.System.GetUtcNow());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.AccessToken);

        using var response = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = UniqueName("Full") }, _ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Tenancy.CapacityReached", await CodeAsync(response));
    }

    [Fact]
    public async Task Onboarding_Always_KeepsTheOrganizationNameOutOfLogs()
    {
        var name = UniqueName("Secretive");
        using var client = fixture.CreateClient(NewVisitor());

        using var response = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = name }, _ct);
        using var again = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = name }, _ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.DoesNotContain(fixture.Logs.GetSnapshot(), r =>
            r.Message.Contains(name, StringComparison.Ordinal)
            || r.StructuredState?.Any(kv => kv.Value?.Contains(name, StringComparison.Ordinal) == true) == true
            || r.Exception?.ToString().Contains(name, StringComparison.Ordinal) == true);
    }

    [Fact]
    public async Task ModuleEndpoint_UnprovisionedIdentity_Returns403NotProvisioned()
    {
        using var client = fixture.CreateClient(NewVisitor());

        using var response = await client.GetAsync(new Uri("/api/v1/portfolio/submissions", UriKind.Relative), _ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Tenancy.NotProvisioned", await CodeAsync(response));
    }

    [Fact]
    public async Task DevToken_Carol_IssuesANewUnprovisionedIdentityEachTime()
    {
        using var anonymous = fixture.Factory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 2; i++)
        {
            using var tokenResponse = await anonymous.PostAsJsonAsync(new Uri("/dev/token", UriKind.Relative), new { user = "carol" }, _ct);
            var token = (await tokenResponse.Content.ReadFromJsonAsync<JsonElement>(_ct)).GetProperty("accessToken").GetString();
            using var client = fixture.Factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
            using var onboarding = await client.PostAsJsonAsync(OnboardingUri, new { organizationName = UniqueName("Carol") }, _ct);
            statuses.Add(onboarding.StatusCode);
        }

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Created], statuses);
    }

    private static DevIdentity NewVisitor() => DevIdentities.NewVisitor();

    private static string Suffix() => Guid.NewGuid().ToString("N")[..8];

    private static string UniqueName(string prefix) => $"{prefix} {Suffix()}";

    private async Task<string?> CodeAsync(HttpResponseMessage response) => await CodeAsync(await response.Content.ReadAsStringAsync(_ct));

    private static Task<string?> CodeAsync(string body)
    {
        using var problem = JsonDocument.Parse(body);
        return Task.FromResult(problem.RootElement.GetProperty("code").GetString());
    }
}
