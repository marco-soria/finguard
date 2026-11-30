using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.Internal;

namespace FinGuard.Api.IntegrationTests;

// D-351: EF, Dapper and Wolverine share the registered NpgsqlDataSource (Entra tokens in Azure).
public sealed class SharedDataSourceTests(ApiFixture fixture)
{
    [Fact]
    public async Task ModuleDbContexts_Resolved_UseTheSharedDataSourceAndReadTheirHistory()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var shared = fixture.Factory.Services.GetRequiredService<NpgsqlDataSource>();
        await using var scope = fixture.Factory.Services.CreateAsyncScope();

        var contexts = scope.ServiceProvider.GetServices<DbContext>().ToList();

        Assert.Equal(4, contexts.Count);
        foreach (var context in contexts)
        {
#pragma warning disable EF1001 // Internal EF Core API: the only place the configured data source is visible.
            var dataSource = context.GetService<IDbContextOptions>().FindExtension<NpgsqlOptionsExtension>()?.DataSource;
#pragma warning restore EF1001
            Assert.Same(shared, dataSource);
            var schema = context.Model.GetDefaultSchema();
            // The schema is the module's own model schema, never user input; identifiers cannot be parameters.
#pragma warning disable EF1002
            var applied = await context.Database
                .SqlQueryRaw<string>($"SELECT migration_id AS \"Value\" FROM \"{schema}\".__ef_migrations_history")
                .ToListAsync(cancellationToken);
#pragma warning restore EF1002
            Assert.NotEmpty(applied);
        }
    }
}
