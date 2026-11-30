using System.Net;
using System.Net.Http.Headers;
using FinGuard.Api.DevAuth;
using FinGuard.Tenancy.Development;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Npgsql;

namespace FinGuard.Api.IntegrationTests;

// What Azure serves before #24 (D-353, D-357): anonymous health endpoints, 401 everywhere else.
public sealed class ProductionSurfaceTests(ApiFixture fixture)
{
    private const string AllowMissingAuthorityKey = "Authentication:AllowMissingAuthority";
    private const string WarningCategory = "FinGuard.Api.DevAuth.MissingAuthorityWarning";
    private static readonly Uri BusinessEndpoint = new("/api/v1/tenancy/me", UriKind.Relative);

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/health")]
    [InlineData("/alive")]
    public async Task HealthEndpoints_ProductionAnonymous_Return200WithStatusOnly(string path)
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), _ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(_ct));
    }

    [Fact]
    public async Task Health_ProductionDatabaseUnreachable_Returns503WithStatusOnly()
    {
        var connectionString = await ProductionApiFactory.CreateDatabaseAsync(fixture.ConnectionString, _ct);
        var database = new NpgsqlConnectionStringBuilder(connectionString).Database!;
        await using var factory = new ProductionApiFactory(connectionString);
        using var client = factory.CreateClient();
        await BlockDatabaseAsync(database);

        using var health = await client.GetAsync(new Uri("/health", UriKind.Relative), _ct);
        using var alive = await client.GetAsync(new Uri("/alive", UriKind.Relative), _ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);
        Assert.Equal("Unhealthy", await health.Content.ReadAsStringAsync(_ct));
        Assert.Equal(HttpStatusCode.OK, alive.StatusCode);
    }

    [Fact]
    public async Task HealthEndpoints_Production_AreNeverRateLimited()
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString,
            builder => builder.UseSetting("RateLimiting:AnonymousPerMinute", "1"));
        using var client = factory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        foreach (var path in new[] { "/health", "/alive", "/health", "/alive" })
        {
            using var response = await client.GetAsync(new Uri(path, UriKind.Relative), _ct);
            statuses.Add(response.StatusCode);
        }

        Assert.All(statuses, status => Assert.Equal(HttpStatusCode.OK, status));
    }

    [Fact]
    public async Task BusinessEndpoint_ProductionWithoutToken_Returns401()
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(BusinessEndpoint, _ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public void Startup_ProductionWithoutAuthority_Throws()
    {
        using var factory = new ProductionApiFactory(fixture.ConnectionString, WithoutAuthority);

        var exception = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Contains("Authentication:Schemes:Bearer:Authority", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Startup_ProductionWithoutAuthorityWithSwitch_ServesHealthRejectsTokensAndWarns()
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString, builder =>
        {
            WithoutAuthority(builder);
            builder.UseSetting(AllowMissingAuthorityKey, "true");
            builder.ConfigureServices(services => services.AddLogging(logging => logging.AddFakeLogging()));
        });
        using var client = factory.CreateClient();
        // A well-formed token signed by another issuer (the development one): there is no key it could match.
        var foreignToken = fixture.Factory.Services.GetRequiredService<DevTokenIssuer>()
            .CreateToken(DevIdentities.Alice, TimeProvider.System.GetUtcNow());

        using var health = await client.GetAsync(new Uri("/health", UriKind.Relative), _ct);
        using var anonymous = await client.GetAsync(BusinessEndpoint, _ct);
        using var request = new HttpRequestMessage(HttpMethod.Get, BusinessEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", foreignToken.AccessToken);
        using var withToken = await client.SendAsync(request, _ct);

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withToken.StatusCode);
        var warning = Assert.Single(factory.Services.GetFakeLogCollector().GetSnapshot(), r => r.Category == WarningCategory);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(AllowMissingAuthorityKey, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(fixture.ConnectionString, warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Startup_ProductionWithAuthorityAndSwitch_IgnoresTheSwitch()
    {
        using var factory = new ProductionApiFactory(fixture.ConnectionString, builder =>
        {
            builder.UseSetting(AllowMissingAuthorityKey, "true");
            builder.ConfigureServices(services => services.AddLogging(logging => logging.AddFakeLogging()));
        });

        var options = factory.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);

        Assert.Equal(ProductionApiFactory.TestAuthority, options.Authority);
        Assert.DoesNotContain(factory.Services.GetFakeLogCollector().GetSnapshot(), r => r.Category == WarningCategory);
    }

    private static void WithoutAuthority(IWebHostBuilder builder) =>
        builder.UseSetting("Authentication:Schemes:Bearer:Authority", string.Empty);

    // Makes the database refuse new sessions and ends the open ones: the next health probe cannot connect.
    private async Task BlockDatabaseAsync(string database)
    {
        await using var server = new NpgsqlConnection(fixture.ConnectionString);
        await server.OpenAsync(_ct);
        await using var block = new NpgsqlCommand(
            $"ALTER DATABASE {database} WITH ALLOW_CONNECTIONS false; " +
            $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{database}'", server);
        await block.ExecuteNonQueryAsync(_ct);
    }
}
