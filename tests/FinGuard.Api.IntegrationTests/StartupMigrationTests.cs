using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FinGuard.Api.IntegrationTests;

// D-352: every environment migrates at startup under one advisory lock; Database:MigrateOnStartup=false skips it.
public sealed class StartupMigrationTests(ApiFixture fixture)
{
    // Same values as ModuleMigrations (internal to the Api): the setting name is part of the operations contract.
    private const string MigrateOnStartupKey = "Database:MigrateOnStartup";
    private const long AdvisoryLockKey = 0x46474D4947524154;

    [Fact]
    public async Task Startup_TwoReplicasConcurrently_ApplyEveryMigrationOnce()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connectionString = await ProductionApiFactory.CreateDatabaseAsync(fixture.ConnectionString, cancellationToken);
        await using var first = new ProductionApiFactory(connectionString);
        await using var second = new ProductionApiFactory(connectionString);

        // Both hosts boot at the same time; a migration race would throw "relation already exists" here.
        await Task.WhenAll(Task.Run(() => first.Server, cancellationToken), Task.Run(() => second.Server, cancellationToken));

        await using var scope = first.Services.CreateAsyncScope();
        foreach (var context in scope.ServiceProvider.GetServices<DbContext>())
        {
            var schema = context.Model.GetDefaultSchema();
            var expected = context.Database.GetMigrations().Count();
            Assert.Equal(expected, await ScalarAsync(connectionString,
                $"SELECT count(DISTINCT migration_id) FROM \"{schema}\".__ef_migrations_history", cancellationToken));
            Assert.Equal(expected, await ScalarAsync(connectionString,
                $"SELECT count(*) FROM \"{schema}\".__ef_migrations_history", cancellationToken));
        }

        // pg_locks is cluster-wide: other test classes migrate their own databases in the same container concurrently.
        Assert.Equal(0, await ScalarAsync(connectionString,
            "SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' " +
            "AND database = (SELECT oid FROM pg_database WHERE datname = current_database()) " +
            $"AND ((classid::bigint << 32) | objid::bigint) = {AdvisoryLockKey}",
            cancellationToken));
    }

    [Fact]
    public async Task Startup_MigrateOnStartupFalse_CreatesNoModuleSchema()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connectionString = await ProductionApiFactory.CreateDatabaseAsync(fixture.ConnectionString, cancellationToken);
        await using var factory = new ProductionApiFactory(connectionString,
            builder => builder.UseSetting(MigrateOnStartupKey, "false"));

        _ = factory.Server;

        Assert.Equal(0, await ScalarAsync(connectionString,
            "SELECT count(*) FROM information_schema.schemata WHERE schema_name IN ('tenancy', 'portfolio', 'compliance', 'advisory')",
            cancellationToken));
    }

    // Test-owned SQL only: schema names come from the module models, never from input.
    private static async Task<long> ScalarAsync(string connectionString, string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
    }
}
