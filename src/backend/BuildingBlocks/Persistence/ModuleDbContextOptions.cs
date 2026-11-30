using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinGuard.BuildingBlocks.Persistence;

public static class ModuleDbContextOptions
{
    /// <summary>Aspire resource name of the single FinGuard database.</summary>
    public const string ConnectionName = "finguard";

    // Runtime and design time both go through here so EF is configured identically.
    // Never turn on EF sensitive data logging or Npgsql parameter logging.

    /// <summary>
    /// Runtime: every module DbContext uses the one registered <see cref="NpgsqlDataSource"/>, which carries Entra
    /// tokens in Azure and the password locally (D-351). Never pass a connection string at runtime.
    /// </summary>
    public static DbContextOptionsBuilder UseModuleNpgsql(
        this DbContextOptionsBuilder options, NpgsqlDataSource dataSource, string schema) =>
        options
            .UseNpgsql(dataSource, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", schema))
            .UseSnakeCaseNamingConvention();

    /// <summary>Design-time factories and test probe contexts only.</summary>
    public static DbContextOptionsBuilder UseModuleNpgsql(
        this DbContextOptionsBuilder options, string connectionString, string schema) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Placeholder used only by design-time DbContext factories; dotnet-ef never opens it.</summary>
public static class DesignTimeConnection
{
    public const string Placeholder = "Host=localhost;Database=finguard";
}
