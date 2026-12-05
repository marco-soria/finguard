using Aspire.Hosting.Testing;

namespace FinGuard.AppHost.Tests;

// D-454: publishing needs an explicit target; nothing falls back to Azure or Compose.
public sealed class DeployTargetTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kubernetes")]
    public async Task Publish_MissingOrUnknownTarget_FailsWithTheSettingName(string? target)
    {
        string[] args = target is null ? ["--operation", "publish"] : ["--operation", "publish", $"Deploy:Target={target}"];

        var error = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.FinGuard_AppHost>(
                args, TestContext.Current.CancellationToken);
            await using var app = await builder.BuildAsync(TestContext.Current.CancellationToken);
        });

        Assert.Contains("Deploy:Target must be 'azure' or 'compose'", Unwrap(error).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Azure")]
    [InlineData(" compose ")]
    public async Task Publish_KnownTargetAnyCaseOrPadding_Builds(string target)
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.FinGuard_AppHost>(
            ["--operation", "publish", $"Deploy:Target={target}"], TestContext.Current.CancellationToken);
        await using var app = await builder.BuildAsync(TestContext.Current.CancellationToken);
    }

    private static Exception Unwrap(Exception error) => error.InnerException is { } inner ? Unwrap(inner) : error;
}
