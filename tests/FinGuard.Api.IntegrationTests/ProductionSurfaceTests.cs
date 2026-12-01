using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Npgsql;

namespace FinGuard.Api.IntegrationTests;

// What Azure serves (D-353, D-372): anonymous health endpoints, 401 everywhere else without a valid token.
public sealed class ProductionSurfaceTests(ApiFixture fixture)
{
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
    public void Startup_ProductionWithoutAuthorityAndRemovedSwitch_StillThrows()
    {
        // D-372: the D-357 switch is gone; setting its old key changes nothing.
        using var factory = new ProductionApiFactory(fixture.ConnectionString, builder =>
        {
            WithoutAuthority(builder);
            builder.UseSetting("Authentication:AllowMissingAuthority", "true");
        });

        var exception = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Contains("Authentication:Schemes:Bearer:Authority", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Startup_ProductionWithoutAudience_Throws()
    {
        using var factory = new ProductionApiFactory(fixture.ConnectionString,
            builder => builder.UseSetting("Authentication:Schemes:Bearer:Audience", string.Empty));

        var exception = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Contains("Authentication:Schemes:Bearer:Audience", exception.Message, StringComparison.Ordinal);
    }

    // A pasted trailing CR+LF in a GitHub variable once reached Entra (AADSTS500011): fail at startup instead.
    [Theory]
    [InlineData("Authentication:Schemes:Bearer:Authority", ProductionApiFactory.TestAuthority + "\r\n")]
    [InlineData("Authentication:Schemes:Bearer:Authority", " " + ProductionApiFactory.TestAuthority)]
    [InlineData("Authentication:Schemes:Bearer:Audience", "finguard-api\r\n")]
    [InlineData("Authentication:Schemes:Bearer:Audience", "finguard-api\t")]
    [InlineData("Authentication:Schemes:Bearer:Audience", "finguard\u0000api")]
    public void Startup_ProductionSettingWithWhitespaceOrControlCharacter_ThrowsNamingTheSettingOnly(string key, string value)
    {
        using var factory = new ProductionApiFactory(fixture.ConnectionString, builder => builder.UseSetting(key, value));

        var exception = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Equal($"'{key}' must not contain whitespace or control characters.", exception.Message);
    }

    [Fact]
    public async Task BusinessEndpoint_ProductionGarbageToken_Returns401()
    {
        await using var factory = new ProductionApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");

        using var response = await client.GetAsync(BusinessEndpoint, _ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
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
