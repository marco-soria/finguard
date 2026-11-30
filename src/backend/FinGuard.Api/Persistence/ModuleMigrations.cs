using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinGuard.Api.Persistence;

internal static partial class ModuleMigrations
{
    /// <summary>Turns startup migrations off (default on, D-352), for example when a migration job takes over.</summary>
    public const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    // Fixed key shared by every replica ("FGMIGRAT" as bytes); session-level, so it is held across all four contexts.
    private const long AdvisoryLockKey = 0x46474D4947524154;

    // Every environment (D-352): replicas serialise on a PostgreSQL advisory lock, so only the first one applies
    // pending migrations and the others find nothing to do.
    public static async Task ApplyModuleMigrationsAsync(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ModuleMigrations));
        if (!app.Configuration.GetValue(MigrateOnStartupKey, defaultValue: true))
        {
            LogSkipped(logger, MigrateOnStartupKey);
            return;
        }

        var cancellationToken = app.Lifetime.ApplicationStopping;
        await using var lockConnection = await app.Services.GetRequiredService<NpgsqlDataSource>()
            .OpenConnectionAsync(cancellationToken);
        await ExecuteLockCommandAsync(lockConnection, "SELECT pg_advisory_lock(@key)", cancellationToken);
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            foreach (var context in scope.ServiceProvider.GetServices<DbContext>())
            {
                await context.Database.MigrateAsync(cancellationToken);
                LogMigrated(logger, context.GetType().Name);
            }
        }
        finally
        {
            // Not cancellable: the lock must go back even when startup is aborted. Closing the session also frees it.
            await ExecuteLockCommandAsync(lockConnection, "SELECT pg_advisory_unlock(@key)", CancellationToken.None);
        }
    }

    private static async Task ExecuteLockCommandAsync(
        NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("key", AdvisoryLockKey);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applied migrations for {DbContext}")]
    private static partial void LogMigrated(ILogger logger, string dbContext);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Startup migrations are off ({Setting} = false)")]
    private static partial void LogSkipped(ILogger logger, string setting);
}
