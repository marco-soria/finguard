using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace FinGuard.Api.IntegrationTests;

/// <summary>The Api in <c>Production</c>, configured like Azure with an unreachable token authority.</summary>
internal sealed class ProductionApiFactory(string connectionString, Action<IWebHostBuilder>? configure = null)
    : WebApplicationFactory<Program>
{
    public const string TestAuthority = "https://login.invalid/finguard-tests";
    public const string SpaOrigin = "https://finguard.example";

    /// <summary>Creates an empty database in the shared container and returns its connection string.</summary>
    public static async Task<string> CreateDatabaseAsync(string serverConnectionString, CancellationToken cancellationToken)
    {
        var name = $"finguard_{Guid.NewGuid():N}";
        await using (var server = new NpgsqlConnection(serverConnectionString))
        {
            await server.OpenAsync(cancellationToken);
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", server);
            await create.ExecuteNonQueryAsync(cancellationToken);
        }

        return new NpgsqlConnectionStringBuilder(serverConnectionString) { Database = name }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:finguard", connectionString);
        builder.UseSetting("KeyVault:Uri", string.Empty);
        builder.UseSetting("APPLICATIONINSIGHTS_CONNECTION_STRING", string.Empty);
        // Never contacted: the requests carry no token, so no metadata is fetched.
        builder.UseSetting("Authentication:Schemes:Bearer:Authority", TestAuthority);
        builder.UseSetting("Authentication:Schemes:Bearer:Audience", "finguard-api");
        builder.UseSetting("Cors:AllowedOrigins", $"{SpaOrigin},https://finguard-default.azurestaticapps.net");
        configure?.Invoke(builder);
    }
}
