using System.Text;
using System.Text.Json.Nodes;
using FinGuard.Advisory.Features.Refinement;
using FinGuard.Advisory.Features.WriteAdvisory;
using FinGuard.Advisory.Infrastructure;
using FinGuard.Compliance.Contracts;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static FinGuard.UnitTests.Advisory.AdvisoryTestData;

namespace FinGuard.UnitTests.Advisory;

/// <summary>The precomputed AI context catalog and its provider (ADR-0023, D-470).</summary>
public sealed class ContextCatalogTests
{
    private const decimal Total = 1_000_000m;

    private static readonly decimal[] Limits = [0.40m, 0.30m, 0.25m, 0.25m];

    private static readonly AdvisoryFacts SharesHeavyFacts = AdvisoryFactsBuilder.From(SharesHeavy());

    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public void Key_ClassesInAnyOrder_SameKey()
    {
        Assert.Equal(
            ContextCatalog.Key(["Shares", "Cash"], ["Real estate", "Fixed income"]),
            ContextCatalog.Key(["Cash", "Shares"], ["Fixed income", "Real estate"]));
        Assert.NotEqual(ContextCatalog.Key(["Cash"], ["Shares"]), ContextCatalog.Key(["Shares"], ["Cash"]));
    }

    [Fact]
    public void RuleDerivedInputs_EachOneComesOutOfTheEngine()
    {
        // Every rule-derived combination is a real proposal: reducers at 0.95 of their limit, unchanged classes at 0.87
        // (above the 0.85 target, below the alert), receivers share the rest by limit, which keeps them below target.
        foreach (var (reduced, receiving) in RuleDerivedInputs())
        {
            var values = new decimal[4];
            var receivers = new List<int>();
            for (var i = 0; i < 4; i++)
            {
                var name = ContextCatalog.ClassNames[i];
                if (reduced.Contains(name))
                {
                    values[i] = 0.95m * Limits[i] * Total;
                }
                else if (receiving.Contains(name))
                {
                    receivers.Add(i);
                }
                else
                {
                    values[i] = 0.87m * Limits[i] * Total;
                }
            }

            var rest = Total - values.Sum();
            var receivingLimits = receivers.Sum(i => Limits[i]);
            foreach (var i in receivers)
            {
                values[i] = Math.Floor(rest * Limits[i] / receivingLimits * 100m) / 100m;
            }

            values[receivers[^1]] += Total - values.Sum();

            var facts = AdvisoryFactsBuilder.From(Event(values[0], values[1], values[2], values[3]));

            Assert.NotEqual(ProposalStatusCode.NotNeeded, facts.ProposalStatus);
            Assert.Equal(
                ContextCatalog.Key(reduced, receiving),
                ContextCatalog.Key(
                    facts.Classes.Where(c => c.Change < 0m).Select(c => c.Name),
                    facts.Classes.Where(c => c.Change > 0m).Select(c => c.Name)));
        }
    }

    [Fact]
    public void ReachableInputs_MatchTheRuleDerivedSet_Fifty()
    {
        var expected = RuleDerivedInputs().Select(i => ContextCatalog.Key(i.Reduced, i.Receiving)).Order().ToList();

        Assert.Equal(50, expected.Count);
        Assert.Equal(expected, ContextCatalog.ReachableInputs().Select(i => ContextCatalog.Key(i.Reduced, i.Receiving)).Order());
    }

    [Fact]
    public void EmbeddedCatalog_HasEveryReachableKey_AndDropsNothing()
    {
        var catalog = ContextCatalog.LoadEmbedded();

        // Load drops any entry that fails AiContextValidator, has an unknown class or repeats a key.
        Assert.Equal((50, 0), (catalog.Count, catalog.Dropped));
        Assert.Equal(50, RuleDerivedInputs().Count(i => catalog.Find(FactsFor(i.Reduced, i.Receiving)) is not null));
    }

    [Fact]
    public void EmbeddedCatalog_EveryEntry_PassesTheValidatorAndUsesTheCurrentPrompt()
    {
        foreach (var entry in EmbeddedEntries())
        {
            var text = entry["text"]!.GetValue<string>();
            Assert.Equal(text, AiContextValidator.Normalize(text));
            Assert.True(AiContextValidator.Validate(text).IsSuccess, $"{entry["reduced"]!.ToJsonString()} {entry["receiving"]!.ToJsonString()}");
            Assert.Equal(NarratorPrompt.Version, entry["promptVersion"]!.GetValue<string>());
            Assert.False(string.IsNullOrWhiteSpace(entry["model"]!.GetValue<string>()));
        }
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"version\":\"x\",\"entries\":null}")]
    public void Load_UnreadableFile_EmptyCatalog(string json)
    {
        var catalog = Load(json);

        Assert.Equal((0, (DateOnly?)null), (catalog.Count, catalog.ReviewedOn));
        Assert.Null(catalog.Find(SharesHeavyFacts));
    }

    [Fact]
    public void Load_NoStream_EmptyCatalog() => Assert.Equal(0, ContextCatalog.Load(null).Count);

    [Theory]
    [InlineData("[\"Shares\"]", "[\"Cash\"]", "It has 3 digits.")]
    [InlineData("[\"Shares\"]", "[\"Gold\"]", null)]
    [InlineData("[\"Shares\"]", "[\"Shares\"]", null)]
    [InlineData("[]", "[\"Cash\"]", null)]
    [InlineData("[\"Shares\"]", "[]", null)]
    [InlineData("[\"Cash\",\"Fixed income\",\"Shares\",\"Real estate\"]", "[\"Cash\"]", null)]
    public void Load_InvalidEntry_IsDroppedNotThrown(string reduced, string receiving, string? text)
    {
        var catalog = Load(CatalogJson(null, Entry(reduced, receiving, text ?? ValidText)));

        Assert.Equal((0, 1), (catalog.Count, catalog.Dropped));
    }

    [Fact]
    public void Load_DuplicateKey_KeepsTheFirst()
    {
        var catalog = Load(CatalogJson(null,
            Entry("[\"Shares\"]", "[\"Cash\",\"Fixed income\",\"Real estate\"]", ValidText),
            Entry("[\"Shares\"]", "[\"Real estate\",\"Fixed income\",\"Cash\"]", ValidText)));

        Assert.Equal((1, 1), (catalog.Count, catalog.Dropped));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("\"2026-12-08\"", true)]
    public async Task RefineAsync_CatalogHit_AcceptsWithEntryModelSourceAndReviewState(string? reviewedOn, bool reviewed)
    {
        var catalog = Load(CatalogJson(reviewedOn, Entry("[\"Shares\"]", "[\"Cash\",\"Fixed income\",\"Real estate\"]", ValidText)));

        var result = await RefineNarrativeHandler.RefineAsync(Guid.NewGuid(), SharesHeavyFacts, new CatalogNarrator(catalog), _ct);

        Assert.Equal(
            (RefinementOutcome.Accepted, ValidText, "offline-model", (ContextSource?)ContextSource.Catalog, reviewed),
            (result.Outcome, result.AiContext, result.ModelId, result.Source, result.Reviewed));
        Assert.Equal("catalog_hit", RefinementMetrics.Tag(result.Outcome, result.Source));
    }

    [Fact]
    public async Task RefineAsync_CatalogMissingKey_RejectsAsCatalogMissing()
    {
        var catalog = Load(CatalogJson(null, Entry("[\"Cash\"]", "[\"Shares\"]", ValidText)));

        var result = await RefineNarrativeHandler.RefineAsync(Guid.NewGuid(), SharesHeavyFacts, new CatalogNarrator(catalog), _ct);

        Assert.Equal((RefinementOutcome.CatalogMissing, (string?)null), (result.Outcome, result.AiContext));
        Assert.Equal("catalog_missing", RefinementMetrics.Tag(result.Outcome, result.Source));
    }

    [Fact]
    public void AddNarratorModel_CatalogOnly_RegistersTheCatalogNarratorAndNoChatClient()
    {
        var (registered, services) = Register(new() { [NarratorModelRegistration.CatalogEnabledKey] = "true" });
        using var provider = services.BuildServiceProvider();

        Assert.True(registered);
        Assert.IsType<CatalogNarrator>(provider.GetRequiredService<IAdvisoryNarrator>());
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IChatClient));
    }

    [Theory]
    [InlineData("ConnectionStrings:narrator", "Endpoint=http://localhost:11434;Model=llama3.2:3b")]
    [InlineData("ConnectionStrings:foundry-narrator", "Endpoint=https://example.openai.azure.com;Deployment=narrator")]
    public void AddNarratorModel_CatalogAndAModel_FailsTheStart(string key, string value)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Register(new()
        {
            [NarratorModelRegistration.CatalogEnabledKey] = "true",
            [key] = value,
        }));

        Assert.Contains("exactly one narrator provider", exception.Message, StringComparison.Ordinal);
    }

    // Derived from the engine's rules, independently of ContextCatalog.ReachableInputs: each class is reduced, receiving
    // or unchanged; one to three classes are reduced (four in alert would need shares summing to more than one) and at
    // least one class receives (the engine always picks a receiver). NotNeeded asks for no context (D-295).
    private static IEnumerable<(string[] Reduced, string[] Receiving)> RuleDerivedInputs()
    {
        var names = ContextCatalog.ClassNames;
        var roles = new[] { 'u', 'd', 'r' };
        return from a in roles
               from b in roles
               from c in roles
               from d in roles
               let assigned = new[] { a, b, c, d }
               let reduced = names.Where((_, i) => assigned[i] == 'd').ToArray()
               let receiving = names.Where((_, i) => assigned[i] == 'r').ToArray()
               where reduced.Length is >= 1 and <= 3 && receiving.Length >= 1
               select (reduced, receiving);
    }

    private static AdvisoryFacts FactsFor(string[] reduced, string[] receiving) =>
        SharesHeavyFacts with
        {
            Classes = SharesHeavyFacts.Classes
                .Select(c => c with { Change = reduced.Contains(c.Name) ? -1m : receiving.Contains(c.Name) ? 1m : 0m })
                .ToList(),
        };

    private static List<JsonObject> EmbeddedEntries()
    {
        using var stream = typeof(ContextCatalog).Assembly.GetManifestResourceStream(ContextCatalog.ResourceName)!;
        return JsonNode.Parse(stream)!["entries"]!.AsArray().Select(e => e!.AsObject()).ToList();
    }

    private const string ValidText =
        "Holding too much of the portfolio in one asset class concentrates its risk. Moving the reduced class back " +
        "toward a safety margin below its maximum allocation spreads that money across the other classes and keeps " +
        "the portfolio diversified.";

    private static string Entry(string reduced, string receiving, string text) =>
        $$"""{"reduced":{{reduced}},"receiving":{{receiving}},"text":"{{text}}","model":"offline-model","promptVersion":"p","generatedOn":"2026-12-07"}""";

    private static string CatalogJson(string? reviewedOn, params string[] entries) =>
        $$"""{"version":"test","reviewedOn":{{reviewedOn ?? "null"}},"entries":[{{string.Join(',', entries)}}]}""";

    private static ContextCatalog Load(string json) => ContextCatalog.Load(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    private static (bool Registered, IServiceCollection Services) Register(Dictionary<string, string?> settings)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        var registered = builder.AddNarratorModel();
        return (registered, builder.Services);
    }
}
