using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FinGuard.Advisory.Features.WriteAdvisory;
using FinGuard.Advisory.Infrastructure;
using static FinGuard.UnitTests.Advisory.AdvisoryTestData;

namespace FinGuard.UnitTests.Advisory;

/// <summary>D-284, D-293: the model sees class names and the target in words only: no figures, statuses or ids.</summary>
public sealed class NarratorPromptTests
{
    // Snapshot of the instructions. Changing them is a prompt change: bump NarratorPrompt.Version and this hash.
    private const string InstructionsSha256 = "77610B73BA5A72617028E13C57886FF540480B3E28F0174896A2A24CBC998B82";
    private const string ExpectedVersion = "2026-12-01.3";

    [Fact]
    public void Input_SharesHeavy_NamesReducedAndReceivingClasses()
    {
        var root = JsonDocument.Parse(NarratorPrompt.Input(AdvisoryFactsBuilder.From(SharesHeavy()))).RootElement;

        Assert.Equal(["Cash", "Fixed income", "Shares", "Real estate"], Names(root, "assetClasses"));
        Assert.Equal(["Shares"], Names(root, "reducedClasses"));
        Assert.Equal(["Cash", "Fixed income", "Real estate"], Names(root, "receivingClasses"));
        Assert.Equal(NarratorPrompt.TargetInWords, root.GetProperty("rebalancingTarget").GetString());
    }

    [Fact]
    public void Input_Balanced_HasNoReducedOrReceivingClasses()
    {
        var root = JsonDocument.Parse(NarratorPrompt.Input(AdvisoryFactsBuilder.From(Balanced()))).RootElement;

        Assert.Equal((0, 0), (Names(root, "reducedClasses").Length, Names(root, "receivingClasses").Length));
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void Input_AnySample_HasNoDigitsStatusesOrIds(string sample)
    {
        var facts = AdvisoryFactsBuilder.From(Sample(sample));

        var json = NarratorPrompt.Input(facts);

        Assert.DoesNotContain(json, char.IsDigit);
        Assert.DoesNotContain("tenant", json, StringComparison.OrdinalIgnoreCase);
        foreach (var status in new[] { "Compliant", "Warning", "Breached" })
        {
            Assert.DoesNotContain(status, json, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static TheoryData<string> Samples => new() { "SharesHeavy", "Balanced", "WarningOnly" };

    [Fact]
    public void Instructions_Always_MatchTheVersionedSnapshot()
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(NarratorPrompt.Instructions)));

        Assert.Equal((ExpectedVersion, InstructionsSha256), (NarratorPrompt.Version, hash));
    }

    [Fact]
    public void Instructions_Always_ContainNoDigits()
    {
        // A number in the instructions could be copied into the paragraph (no few-shot numbers, D-284).
        Assert.DoesNotContain(NarratorPrompt.Instructions, char.IsDigit);
    }

    [Fact]
    public void Instructions_Always_AskForTwoOrThreeShortSentences()
    {
        Assert.Contains("exactly one paragraph of two or three short sentences", NarratorPrompt.Instructions,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Instructions_WordTarget_IsBelowTheValidatorCap()
    {
        // The prompt has no digits, so its target is in words; the margin absorbs a model that overshoots (D-433).
        const int promptWordTarget = 45;

        Assert.Contains("Write at most forty-five words.", NarratorPrompt.Instructions, StringComparison.Ordinal);
        Assert.True(promptWordTarget < FinGuard.Advisory.Features.Refinement.AiContextValidator.MaxWords);
    }

    private static FinGuard.Compliance.Contracts.Events.EvaluationCompleted Sample(string name) => name switch
    {
        "SharesHeavy" => SharesHeavy(),
        "Balanced" => Balanced(),
        _ => WarningOnly(),
    };

    private static string[] Names(JsonElement root, string property) =>
        root.GetProperty(property).EnumerateArray().Select(e => e.GetString()!).ToArray();
}
