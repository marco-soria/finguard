using System.Net;
using System.Net.Http.Json;
using FinGuard.Api.IntegrationTests.Portfolio;
using FinGuard.Compliance.Features.GetEvaluation;
using FinGuard.Portfolio.Features.ListSubmissions;
using FinGuard.Tenancy.Development;

namespace FinGuard.Api.IntegrationTests.Compliance;

/// <summary>
/// Brief #27 (D-432): each file in <c>samples/demo/</c> produces the result its README promises, through the real
/// pipeline from upload to evaluation (template narrator only, no model). A new demo file without an entry in
/// <see cref="Expected"/> fails <see cref="DemoFolder_EveryFile_HasAnExpectedResult"/>.
/// </summary>
[Collection(SubmissionEvents.Collection)]
public sealed class DemoPortfolioTests(ApiFixture fixture)
{
    private const string RecordingCutOffDate = "2026-09-30";

    // File -> overall status and the alerted classes (asset class, class status), in presentation order.
    private static readonly Dictionary<string, (string Status, (string AssetClass, string Status)[] Alerts)> Expected =
        new()
        {
            ["01-compliant.csv"] = ("Compliant", []),
            ["02-warning.csv"] = ("Warning", [("Shares", "Warning")]),
            ["03-breached.csv"] = ("Breached", [("Shares", "Breached")]),
            ["04-resubmission.csv"] = ("Compliant", []),
        };

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public static TheoryData<string> DemoFiles => new(Expected.Keys);

    [Fact]
    public void DemoFolder_EveryFile_HasAnExpectedResult()
    {
        var files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "samples", "demo"), "*.csv")
            .Select(Path.GetFileName)
            .Order(StringComparer.Ordinal);

        Assert.Equal(Expected.Keys.Order(StringComparer.Ordinal), files);
    }

    [Theory]
    [MemberData(nameof(DemoFiles))]
    public async Task Upload_DemoFile_ProducesItsExpectedStatusAndAlerts(string file)
    {
        using var client = fixture.CreateClient(await fixture.ProvisionTenantAsync(_ct));

        var evaluation = await EvaluationAsync(client, await UploadAsync(client, file, RecordingCutOffDate));

        Assert.Equal(Expected[file].Status, evaluation.OverallStatus);
        Assert.Equal(Expected[file].Alerts, evaluation.Alerts.Select(a => (a.AssetClass, a.Status)));
    }

    [Fact]
    public async Task Upload_Breached_ProposalIsFullAndMovesMoneyToAtLeastTwoClasses()
    {
        using var client = fixture.CreateClient(await fixture.ProvisionTenantAsync(_ct));

        var evaluation = await EvaluationAsync(client, await UploadAsync(client, "03-breached.csv", RecordingCutOffDate));

        Assert.NotNull(evaluation.Proposal);
        Assert.Equal("Full", evaluation.Proposal.Status);
        Assert.True(evaluation.Proposal.Moves.Count(m => m.Change > 0m) >= 2);
        Assert.Equal(0m, evaluation.Proposal.Moves.Sum(m => m.Change));
    }

    [Fact]
    public async Task Upload_ResubmissionOnBreachedCutOffDate_IsCompliantAndBecomesCurrent()
    {
        using var client = fixture.CreateClient(await fixture.ProvisionTenantAsync(_ct));
        var breached = await UploadAsync(client, "03-breached.csv", RecordingCutOffDate);

        var corrected = await UploadAsync(client, "04-resubmission.csv", RecordingCutOffDate);

        Assert.Equal("Compliant", (await EvaluationAsync(client, corrected)).OverallStatus);
        var current = await CurrentByIdAsync(client);
        Assert.Equal((false, true), (current[breached], current[corrected]));
    }

    [Fact]
    public async Task GetEvaluation_OtherTenantsDemoUpload_Returns404()
    {
        using var owner = fixture.CreateClient(await fixture.ProvisionTenantAsync(_ct));
        var submissionId = await UploadAsync(owner, "03-breached.csv", RecordingCutOffDate);
        using var other = fixture.CreateClient(DevIdentities.Bob);

        using var response = await other.GetAsync(EvaluationPath(submissionId), _ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static Uri EvaluationPath(Guid submissionId) =>
        new($"/api/v1/compliance/submissions/{submissionId}/evaluation", UriKind.Relative);

    // Tracked, so the evaluation is stored before the GET.
    private async Task<Guid> UploadAsync(HttpClient client, string file, string cutOffDate)
    {
        var content = await File.ReadAllBytesAsync(
            Path.Combine(AppContext.BaseDirectory, "samples", "demo", file), _ct);
        var (_, response) = await SubmissionEvents.UploadTrackedAsync(
            fixture, client, content, cutOffDate, HttpStatusCode.Created, _ct);
        return response.SubmissionId;
    }

    private async Task<EvaluationResponse> EvaluationAsync(HttpClient client, Guid submissionId) =>
        (await client.GetFromJsonAsync<EvaluationResponse>(EvaluationPath(submissionId), _ct))!;

    private async Task<Dictionary<Guid, bool>> CurrentByIdAsync(HttpClient client)
    {
        var body = await client.GetFromJsonAsync<SubmissionListResponse>(
            new Uri(SubmissionTestData.Path, UriKind.Relative), _ct);
        return body!.Items.ToDictionary(i => i.SubmissionId, i => i.IsCurrent);
    }
}
