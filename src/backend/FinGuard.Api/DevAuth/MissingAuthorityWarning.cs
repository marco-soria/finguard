namespace FinGuard.Api.DevAuth;

/// <summary>One startup warning while the temporary missing-authority switch is on (D-357). No configuration values.</summary>
internal sealed partial class MissingAuthorityWarning(ILogger<MissingAuthorityWarning> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        LogNoAuthority(logger, AuthenticationSetup.AllowMissingAuthorityKey);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "{Setting} is on and no token authority is configured: every bearer token is rejected")]
    private static partial void LogNoAuthority(ILogger logger, string setting);
}
