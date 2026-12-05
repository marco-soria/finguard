using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FinGuard.AppHost.Tests;

// D-446: `dev-session.ps1 -DevAuth` sets Entra__TenantId to a single space for `aspire start` (Windows deletes an
// empty variable, so the secret store's tenant would win). The AppHost must read that space as "no tenant" and keep
// the development token issuer. The value arrives here as a command-line argument: same configuration key, same value.
public sealed class DevAuthSwitchTests
{
    [Fact]
    public async Task EntraParameters_RunModeWithWhitespaceTenantId_AreNotModelled()
    {
        var parameters = await BuildRunModeParameterNamesAsync("Entra:TenantId= ");

        Assert.DoesNotContain(parameters, p => p.StartsWith("entra-", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EntraParameters_RunModeWithTenantId_AreModelled()
    {
        // Control: the same check sees Entra mode when a tenant is set, so the test above cannot pass by accident.
        var parameters = await BuildRunModeParameterNamesAsync("Entra:TenantId=00000000-0000-0000-0000-000000000001");

        Assert.Contains("entra-tenant-id", parameters);
    }

    private static async Task<string[]> BuildRunModeParameterNamesAsync(string tenantArgument)
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.FinGuard_AppHost>(
            [tenantArgument], TestContext.Current.CancellationToken);
        await using var app = await builder.BuildAsync(TestContext.Current.CancellationToken);
        var model = app.Services.GetRequiredService<DistributedApplicationModel>();
        return [.. model.Resources.OfType<ParameterResource>().Select(p => p.Name)];
    }
}
