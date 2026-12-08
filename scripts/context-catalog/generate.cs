#:project ../../src/backend/Modules/Advisory/FinGuard.Advisory/FinGuard.Advisory.csproj
#:property PublishAot=false

// Offline generator of the precomputed AI context catalog (ADR-0023). Developer machine only: CI compiles it, never runs
// it. Run through scripts/generate-context-catalog.ps1 (docs/runbooks/context-catalog.md). For each reachable model input
// it asks any OpenAI-compatible chat endpoint for one paragraph with the runtime's own instructions and input
// (NarratorPrompt), keeps the first answer AiContextValidator accepts (up to 3 attempts) and writes a draft: reviewedOn is
// always null, because only the owner's review sets it.
//
// Arguments: <catalog path> [--keep-existing]. Environment: CONTEXT_CATALOG_ENDPOINT (default local Ollama),
// CONTEXT_CATALOG_MODEL (default llama3.2:3b), CONTEXT_CATALOG_API_KEY (optional; never written anywhere).
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FinGuard.Advisory.Features.Refinement;
using FinGuard.Advisory.Infrastructure;

const int MaxAttempts = 3;

if (args.Length is < 1 or > 2 || (args.Length == 2 && args[1] != "--keep-existing"))
{
    Console.Error.WriteLine("Usage: generate.cs <catalog path> [--keep-existing]");
    return 2;
}

var path = Path.GetFullPath(args[0]);
var keepExisting = args.Length == 2;
var endpoint = (Environment.GetEnvironmentVariable("CONTEXT_CATALOG_ENDPOINT") is { Length: > 0 } e ? e : "http://localhost:11434/v1").TrimEnd('/');
var model = Environment.GetEnvironmentVariable("CONTEXT_CATALOG_MODEL") is { Length: > 0 } m ? m : "llama3.2:3b";
var apiKey = Environment.GetEnvironmentVariable("CONTEXT_CATALOG_API_KEY");
var today = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

// --keep-existing: entries already in the file stay; only missing keys (for example ones the owner deleted) are generated.
var existing = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
if (keepExisting && File.Exists(path) && JsonNode.Parse(File.ReadAllText(path))?["entries"] is JsonArray old)
{
    foreach (var entry in old.OfType<JsonObject>())
    {
        var reduced = entry["reduced"]!.AsArray().Select(n => n!.GetValue<string>());
        var receiving = entry["receiving"]!.AsArray().Select(n => n!.GetValue<string>());
        existing[ContextCatalog.Key(reduced, receiving)] = entry;
    }
}

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
if (!string.IsNullOrEmpty(apiKey))
{
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
}

var entries = new JsonArray();
var failed = new List<string>();
var inputs = ContextCatalog.ReachableInputs().ToList();
foreach (var (index, (reduced, receiving)) in inputs.Index())
{
    var key = ContextCatalog.Key(reduced, receiving);
    if (existing.TryGetValue(key, out var kept))
    {
        entries.Add(kept.DeepClone());
        Console.WriteLine($"[{index + 1}/{inputs.Count}] {key}: kept");
        continue;
    }

    var input = NarratorPrompt.Input(ContextCatalog.ClassNames, reduced, receiving);
    string? accepted = null;
    string answeredBy = model;
    for (var attempt = 1; attempt <= MaxAttempts && accepted is null; attempt++)
    {
        var (text, responseModel) = await AskAsync(input);
        var normalized = AiContextValidator.Normalize(text);
        var result = AiContextValidator.Validate(normalized);
        Console.WriteLine($"[{index + 1}/{inputs.Count}] {key}: attempt {attempt} {(result.IsSuccess ? "accepted" : result.Error!.Code)}");
        if (result.IsSuccess)
        {
            accepted = normalized;
            answeredBy = responseModel ?? model;
        }
    }

    if (accepted is null)
    {
        failed.Add(key);
        continue;
    }

    entries.Add(new JsonObject
    {
        ["reduced"] = new JsonArray(reduced.Select(r => (JsonNode?)r).ToArray()),
        ["receiving"] = new JsonArray(receiving.Select(r => (JsonNode?)r).ToArray()),
        ["text"] = accepted,
        ["model"] = answeredBy,
        ["promptVersion"] = NarratorPrompt.Version,
        ["generatedOn"] = today,
    });
}

var catalog = new JsonObject
{
    ["version"] = today,
    // Any generation is a new draft: the owner sets reviewedOn after reading every paragraph (runbook).
    ["reviewedOn"] = null,
    ["entries"] = entries,
};
var json = catalog.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
File.WriteAllText(path, json.ReplaceLineEndings("\n") + "\n", new UTF8Encoding(false));
Console.WriteLine($"Wrote {entries.Count} of {inputs.Count} entries to {path} (draft, reviewedOn null).");
if (failed.Count > 0)
{
    Console.Error.WriteLine($"No valid paragraph after {MaxAttempts} attempts for: {string.Join("; ", failed)}. Re-run with --keep-existing.");
    return 1;
}

return 0;

async Task<(string Text, string? Model)> AskAsync(string input)
{
    // The runtime's settings (AgentFrameworkNarrator): fixed instructions, temperature 0.2, no tools.
    var request = new
    {
        model,
        temperature = 0.2,
        messages = new object[]
        {
            new { role = "system", content = NarratorPrompt.Instructions },
            new { role = "user", content = input },
        },
    };
    using var response = await http.PostAsJsonAsync($"{endpoint}/chat/completions", request);
    response.EnsureSuccessStatusCode();
    var body = await response.Content.ReadFromJsonAsync<JsonObject>()
        ?? throw new InvalidOperationException("The endpoint returned no JSON.");
    var text = body["choices"]?[0]?["message"]?["content"]?.GetValue<string>() ?? string.Empty;
    return (text, body["model"]?.GetValue<string>());
}
