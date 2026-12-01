using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using FinGuard.Api.IntegrationTests.Portfolio;
using FinGuard.Tenancy.Development;
using Wolverine.Tracking;

namespace FinGuard.Api.IntegrationTests.Advisory;

/// <summary>
/// D-416: Application Insights follows one upload end to end. Every hop, from the HTTP request through the Wolverine
/// outbox to the evaluation, the advisory and the handler that calls the model, carries the request's trace id. An
/// in-process <see cref="ActivityListener"/> stands in for the exporter: it sees the spans OpenTelemetry would export.
/// </summary>
public sealed class TraceCorrelationTests : IClassFixture<ModelNarratorHost>, IDisposable
{
    private const string Context =
        "Holding too much of the portfolio in Shares concentrates its risk in one kind of asset, so a fall in that " +
        "market would weigh heavily on the whole portfolio. Moving Shares back to a fixed safety margin below its " +
        "maximum allocation spreads that money across Cash, Fixed income and Real estate, which keeps the portfolio " +
        "diversified and leaves room for market movements before any class reaches its maximum again.";

    private readonly ModelNarratorHost _host;
    private readonly ConcurrentBag<Activity> _activities = [];
    private readonly ActivityListener _listener;
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public TraceCorrelationTests(ModelNarratorHost host)
    {
        _host = host;
        _listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _activities.Add,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    [Fact]
    public async Task Upload_SharesHeavy_OneTraceFromTheRequestToTheModelHandler()
    {
        _host.ChatClient.Respond = _ => Task.FromResult(Context);
        var traceId = ActivityTraceId.CreateRandom();
        using var client = _host.CreateClient(DevIdentities.Alice);
        // The caller's trace (as the SPA's request would start one): the Api must continue it, never start another.
        client.DefaultRequestHeaders.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");

        await _host.Factory.Services.TrackActivity().Timeout(TimeSpan.FromSeconds(30))
            .DoNotAssertOnExceptionsDetected()
            .ExecuteAndWaitAsync((Func<Wolverine.IMessageContext, Task>)(async _ =>
            {
                using var response = await client.UploadAsync(
                    "portfolio.csv", _ct, AdvisoryTestData.Sample("valid-shares-heavy.csv"), "2026-07-31");
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            }));

        var trace = _activities.Where(a => a.TraceId == traceId).ToList();
        var names = string.Join(", ", trace.Select(a => a.DisplayName).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        Assert.Contains(trace, a => a.Source.Name == "Microsoft.AspNetCore");
        // Each Wolverine hop: Portfolio -> Compliance -> Advisory -> the refinement queue and back to store the outcome.
        Assert.All(
            ["SubmissionAccepted", "EvaluationCompleted", "RefineNarrative", "StoreRefinedNarrative"],
            message => Assert.True(
                trace.Any(a => a.Source.Name == "Wolverine" && Mentions(a, message)),
                $"No Wolverine span for {message} in trace {traceId}: {names}"));
    }

    public void Dispose() => _listener.Dispose();

    private static bool Mentions(Activity activity, string messageType) =>
        activity.DisplayName.Contains(messageType, StringComparison.Ordinal)
        || activity.TagObjects.Any(t => t.Value?.ToString()?.Contains(messageType, StringComparison.Ordinal) == true);
}
