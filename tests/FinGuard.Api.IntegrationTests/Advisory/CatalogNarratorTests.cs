using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using FinGuard.Advisory.Features.GetAdvisory;
using FinGuard.Advisory.Features.Refinement;
using FinGuard.Api.DevAuth;
using FinGuard.Api.IntegrationTests.Portfolio;
using FinGuard.Portfolio.Features.ReceiveSubmission;
using FinGuard.Tenancy.Development;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Wolverine.Tracking;

namespace FinGuard.Api.IntegrationTests.Advisory;

/// <summary>
/// Brief #30 (ADR-0023): with the compose configuration (<c>Advisory:Catalog:Enabled</c>, no model connection) the
/// advisory's context paragraph comes from the embedded, precomputed catalog.
/// </summary>
public sealed class CatalogNarratorTests(CatalogNarratorHost host) : IClassFixture<CatalogNarratorHost>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Upload_DemoBreached_ContextComesFromTheCatalog()
    {
        var (_, advisory) = await UploadAsync(DevIdentities.Alice, "2026-06-30");

        // 03-breached.csv: Shares is reduced; Cash, Fixed income and Real estate receive.
        var entry = EmbeddedEntry(["Shares"], ["Cash", "Fixed income", "Real estate"]);
        var reviewed = ContextCatalog.LoadEmbedded().ReviewedOn is not null;
        Assert.Equal(
            ("Template", "Accepted", entry["text"]!.GetValue<string>(), entry["model"]!.GetValue<string>(), "Catalog", reviewed),
            (advisory.Narrator, advisory.Refinement, advisory.AiContext, advisory.Model, advisory.ContextSource, advisory.ContextReviewed));
    }

    [Fact]
    public async Task GetAdvisory_CatalogContextOfOtherTenant_ReturnsNotFound()
    {
        var (submissionId, _) = await UploadAsync(DevIdentities.Alice, "2026-05-31");
        using var bob = host.CreateClient(DevIdentities.Bob);

        using var response = await bob.GetAsync(PathFor(submissionId), _ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<(Guid SubmissionId, AdvisoryResponse Advisory)> UploadAsync(DevIdentity identity, string cutOffDate)
    {
        using var client = host.CreateClient(identity);
        SubmissionReceivedResponse? body = null;
        await host.Factory.Services.TrackActivity().Timeout(TimeSpan.FromSeconds(30))
            .DoNotAssertOnExceptionsDetected()
            .ExecuteAndWaitAsync((Func<Wolverine.IMessageContext, Task>)(async _ =>
            {
                using var response = await client.UploadAsync(
                    "portfolio.csv", _ct, AdvisoryTestData.Sample("demo/03-breached.csv"), cutOffDate);
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
                body = await response.Content.ReadFromJsonAsync<SubmissionReceivedResponse>(_ct);
            }));

        var advisory = await client.GetFromJsonAsync<AdvisoryResponse>(PathFor(body!.SubmissionId), _ct);
        return (body.SubmissionId, advisory!);
    }

    private static JsonObject EmbeddedEntry(string[] reduced, string[] receiving)
    {
        using var stream = typeof(ContextCatalog).Assembly.GetManifestResourceStream(ContextCatalog.ResourceName)!;
        var key = ContextCatalog.Key(reduced, receiving);
        return JsonNode.Parse(stream)!["entries"]!.AsArray().Select(e => e!.AsObject()).Single(e => ContextCatalog.Key(
            e["reduced"]!.AsArray().Select(n => n!.GetValue<string>()),
            e["receiving"]!.AsArray().Select(n => n!.GetValue<string>())) == key);
    }

    private static string PathFor(Guid submissionId) => $"/api/v1/advisory/submissions/{submissionId}/advisory";
}

/// <summary>The Api configured like the compose target (ADR-0023): catalog provider, no model. Own database.</summary>
public sealed class CatalogNarratorHost(ApiFixture fixture) : IAsyncLifetime
{
    private readonly string _databaseName = $"finguard_catalog_{Guid.NewGuid():N}";

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await using (var server = new NpgsqlConnection(fixture.ConnectionString))
        {
            await server.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {_databaseName}", server);
            await create.ExecuteNonQueryAsync();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = _databaseName }
            .ConnectionString;
        Factory = new ApiFixture.ApiFactory(connectionString, builder =>
            builder.UseSetting("Advisory:Catalog:Enabled", "true"));
        _ = Factory.Server;
    }

    public HttpClient CreateClient(DevIdentity identity)
    {
        var token = Factory.Services.GetRequiredService<DevTokenIssuer>()
            .CreateToken(identity, TimeProvider.System.GetUtcNow());
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }
    }
}
