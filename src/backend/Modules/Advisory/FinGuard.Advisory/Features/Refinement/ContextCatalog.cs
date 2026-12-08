using System.Text.Json;
using FinGuard.Advisory.Features.WriteAdvisory;
using FinGuard.Compliance.Contracts;

namespace FinGuard.Advisory.Features.Refinement;

/// <summary>
/// The precomputed AI context (ADR-0023): one validated paragraph per model input, generated offline, reviewed by the
/// owner and embedded as <c>context-catalog.json</c>. The model input is class names only (<c>NarratorPrompt.Input</c>),
/// so the key is the sorted reduced classes and the sorted receiving classes. Loading never throws: a missing or
/// unreadable file gives an empty catalog, and an invalid entry is dropped, so a lookup misses and the template stays.
/// </summary>
public sealed class ContextCatalog
{
    public const string ResourceName = "FinGuard.Advisory.Features.Refinement.context-catalog.json";

    /// <summary>Most classes the proposal can reduce: all four in alert would need shares summing to more than one.</summary>
    public const int MaxReducedClasses = 3;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<string, Entry> _entries;

    private ContextCatalog(string? version, DateOnly? reviewedOn, Dictionary<string, Entry> entries, int dropped)
    {
        Version = version;
        ReviewedOn = reviewedOn;
        _entries = entries;
        Dropped = dropped;
    }

    /// <summary>The catalog's own version; null when the file could not be read.</summary>
    public string? Version { get; }

    /// <summary>The day the owner reviewed the whole catalog; null for a draft.</summary>
    public DateOnly? ReviewedOn { get; }

    /// <summary>Entries left out because they were invalid or repeated a key.</summary>
    public int Dropped { get; }

    public int Count => _entries.Count;

    /// <summary>The asset class names as the prompt input carries them, in <see cref="AssetClassCode"/> order.</summary>
    public static IReadOnlyList<string> ClassNames { get; } =
        Enum.GetValues<AssetClassCode>().Select(AdvisoryFactsBuilder.Name).ToArray();

    /// <summary>Order-insensitive key: sorted reduced classes, then sorted receiving classes.</summary>
    public static string Key(IEnumerable<string> reduced, IEnumerable<string> receiving) =>
        $"{string.Join(',', reduced.Order(StringComparer.Ordinal))}|{string.Join(',', receiving.Order(StringComparer.Ordinal))}";

    /// <summary>
    /// Every input a proposal can produce (D-470): each class is reduced, receiving or unchanged, with one to
    /// <see cref="MaxReducedClasses"/> reduced and at least one receiving class. Used by the offline generator.
    /// </summary>
    public static IEnumerable<(string[] Reduced, string[] Receiving)> ReachableInputs()
    {
        // Base-3 digit per class: 0 unchanged, 1 reduced, 2 receiving.
        var combinations = (int)Math.Pow(3, ClassNames.Count);
        for (var code = 0; code < combinations; code++)
        {
            var reduced = new List<string>();
            var receiving = new List<string>();
            for (int i = 0, rest = code; i < ClassNames.Count; i++, rest /= 3)
            {
                ((rest % 3) switch { 1 => reduced, 2 => receiving, _ => null })?.Add(ClassNames[i]);
            }

            if (reduced.Count is >= 1 and <= MaxReducedClasses && receiving.Count >= 1)
            {
                yield return (reduced.ToArray(), receiving.ToArray());
            }
        }
    }

    /// <summary>The embedded catalog of this assembly.</summary>
    public static ContextCatalog LoadEmbedded()
    {
        using var stream = typeof(ContextCatalog).Assembly.GetManifestResourceStream(ResourceName);
        return Load(stream);
    }

    public static ContextCatalog Load(Stream? stream)
    {
        CatalogFile? file;
        try
        {
            file = stream is null ? null : JsonSerializer.Deserialize<CatalogFile>(stream, Json);
        }
        catch (JsonException)
        {
            file = null;
        }

        if (file?.Entries is null)
        {
            return new ContextCatalog(null, null, [], 0);
        }

        var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        var dropped = 0;
        foreach (var entry in file.Entries)
        {
            if (entry is null || !IsValid(entry) || !entries.TryAdd(Key(entry.Reduced!, entry.Receiving!), entry))
            {
                dropped++;
            }
        }

        return new ContextCatalog(file.Version, file.ReviewedOn, entries, dropped);
    }

    /// <summary>The paragraph for these facts, or null when the catalog has none.</summary>
    public NarratedContext? Find(AdvisoryFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var key = Key(
            facts.Classes.Where(c => c.Change < 0m).Select(c => c.Name),
            facts.Classes.Where(c => c.Change > 0m).Select(c => c.Name));
        return _entries.TryGetValue(key, out var entry)
            ? new NarratedContext(entry.Text!, entry.Model, ContextSource.Catalog, ReviewedOn is not null)
            : null;
    }

    // The same checks a live model's paragraph passes, plus a well-formed reachable key.
    private static bool IsValid(Entry entry)
    {
        if (entry.Reduced is null || entry.Receiving is null || entry.Text is null
            || string.IsNullOrWhiteSpace(entry.Model) || entry.Model.Length > 64)
        {
            return false;
        }

        var classes = entry.Reduced.Concat(entry.Receiving).ToList();
        return entry.Reduced.Length is >= 1 and <= MaxReducedClasses && entry.Receiving.Length >= 1
            && classes.All(ClassNames.Contains) && classes.Distinct(StringComparer.Ordinal).Count() == classes.Count
            && AiContextValidator.Normalize(entry.Text) == entry.Text
            && AiContextValidator.Validate(entry.Text).IsSuccess;
    }

    private sealed record CatalogFile(string? Version, DateOnly? ReviewedOn, Entry?[]? Entries);

    /// <summary>One catalog entry as stored; <c>promptVersion</c> and <c>generatedOn</c> are provenance only.</summary>
    private sealed record Entry(
        string[]? Reduced, string[]? Receiving, string? Text, string? Model, string? PromptVersion, DateOnly? GeneratedOn);
}
