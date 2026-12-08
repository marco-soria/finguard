# Runbook: the precomputed AI context catalog (ADR-0023)

Outside Azure, FinGuard runs no model. The AI context paragraph comes from
`src/backend/Modules/Advisory/FinGuard.Advisory/Features/Refinement/context-catalog.json`, embedded in the Api. The
catalog is generated offline on the developer machine, checked by the same `AiContextValidator` as a live model's
paragraph, reviewed by the owner and committed as data. CI compiles the generator and never runs it.

## What the catalog holds

The model input is class names only (`NarratorPrompt.Input`): which classes the proposal reduces and which receive
money. Each class is reduced, receiving or unchanged. One to three classes can be reduced, and at least one class
receives, so there are **50 keys** (`ContextCatalog.ReachableInputs`). A proposal of `NotNeeded` asks for no context
(D-295), so it has no key.

Each entry: `reduced`, `receiving`, `text`, `model`, `promptVersion`, `generatedOn`. The catalog itself: `version` and
`reviewedOn`. `reviewedOn` is `null` for a draft. The advisory then says "Written offline by an AI model (<model>)". Once
`reviewedOn` is set it says "… and reviewed". The V1 deploy check fails while `reviewedOn` is `null`
(`docs/phase-6-handover.md`).

## 1. Generate a draft

The generator reads three environment variables. It never writes the key anywhere.

| Variable | Default | Meaning |
| --- | --- | --- |
| `CONTEXT_CATALOG_ENDPOINT` | `http://localhost:11434/v1` | Any OpenAI-compatible base URL ending in `/v1` |
| `CONTEXT_CATALOG_MODEL` | `llama3.2:3b` | The model name |
| `CONTEXT_CATALOG_API_KEY` | none | Optional bearer key for a hosted endpoint; set it in the shell only |

Use a larger local model than `llama3.2:3b` when the machine allows it. The validator checks rules (no digits, no
status words, length, plain text), not quality. Your review is the final gate.

With the local Ollama from Aspire:

```powershell
pwsh scripts/dev-session.ps1 -StartAspire -DevAuth -WithAi
# The Ollama port changes per run: read it from the dashboard (resource "ollama") or from docker ps.
$env:CONTEXT_CATALOG_ENDPOINT = 'http://127.0.0.1:<port>/v1'
$env:CONTEXT_CATALOG_MODEL = 'llama3.2:3b'   # or a larger model you pulled into that Ollama
pwsh scripts/generate-context-catalog.ps1
```

For each of the 50 inputs it sends the runtime's own instructions and input (`NarratorPrompt`, temperature 0.2). It
tries up to 3 times until `AiContextValidator` accepts the answer, then writes the whole file with `reviewedOn: null`.
If an input still fails after 3 attempts, the script lists its key and exits non-zero. Run it again with
`-KeepExisting` to fill only the missing keys.

## 2. Review checklist

Read every paragraph in the git diff (about 2,200 words). For each one:

- It reads well as one short paragraph for a finance reader.
- It names only the classes in its `reduced` and `receiving` arrays, in the right role: a reduced class is never
  described as receiving money, and the other way round.
- It gives no advice: no buy or sell, no timing, no forecasts, no products.
- It contains no figures, percentages, amounts or statuses (the validator already rejects most of these).

To replace a paragraph, edit its `text` by hand. Or delete the entry and run
`pwsh scripts/generate-context-catalog.ps1 -KeepExisting`. Any full generation writes a new draft and clears
`reviewedOn`.

When every entry passes, set `"reviewedOn": "<yyyy-MM-dd>"` (today, UTC).

## 3. Test and commit

```powershell
dotnet test --project tests/FinGuard.UnitTests --filter-class "*ContextCatalogTests"
```

The tests check that all 50 keys are present and that no entry is dropped. They also check that every entry passes
`AiContextValidator` and uses the current `NarratorPrompt.Version`. Changing the prompt therefore makes the catalog
fail until it is regenerated and reviewed again.

Commit the file in a small `chore:` PR (Appendix B of brief #30). Then stop the session with
`pwsh scripts/dev-session.ps1 -Stop`.
