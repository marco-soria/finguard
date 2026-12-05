using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Testing;
using Azure.Provisioning.AppContainers;
using Microsoft.Extensions.DependencyInjection;

namespace FinGuard.AppHost.Tests;

// CD's min_replicas input (D-417): 0 scales to zero, 1 keeps one warm replica for recording; nothing else publishes.
public sealed class RecordingModeTests
{
    [Theory]
    [InlineData(null, 0)]
    [InlineData("0", 0)]
    [InlineData("1", 1)]
    [InlineData(" 1 ", 1)]
    public async Task Api_MinReplicasSetting_ScalesTheContainerApp(string? setting, int expected)
    {
        await using var app = await BuildPublishModelAsync(setting);
        var api = app.Services.GetRequiredService<DistributedApplicationModel>().Resources.Single(r => r.Name == "api");

        var containerApp = new ContainerApp("api");
        foreach (var customization in api.Annotations.OfType<AzureContainerAppCustomizationAnnotation>())
        {
            customization.Configure(null!, containerApp);
        }

        Assert.Equal((expected, 1), (containerApp.Template.Scale.MinReplicas.Value, containerApp.Template.Scale.MaxReplicas.Value));
    }

    [Theory]
    [InlineData("2")]
    [InlineData("-1")]
    [InlineData("one")]
    public async Task Api_InvalidMinReplicasSetting_FailsThePublish(string setting) =>
        await Assert.ThrowsAnyAsync<InvalidOperationException>(async () => await (await BuildPublishModelAsync(setting)).DisposeAsync());

    private static async Task<DistributedApplication> BuildPublishModelAsync(string? minReplicas)
    {
        string[] args = minReplicas is null
            ? ["--operation", "publish", "Deploy:Target=azure"]
            : ["--operation", "publish", "Deploy:Target=azure", $"Deploy:MinReplicas={minReplicas}"];
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.FinGuard_AppHost>(
            args, TestContext.Current.CancellationToken);
        return await builder.BuildAsync(TestContext.Current.CancellationToken);
    }
}
