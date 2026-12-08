# ADR-0023: Precomputed AI context for non-Azure hosts

- Status: Accepted
- Date: 2026-12-07
- Amends: ADR-0006 and ADR-0015 (provider list: a third provider, `catalog`, that runs no model). ADR-0020 unchanged.

## Context
Outside Azure (the Phase 6 VPS, ADR-0021, ADR-0022) the advisory should still show the AI context paragraph
(ADR-0015). There are two runtime options. A model on the VPS does not fit the memory budget, and the joint contract now
forbids model containers (VA-AR-004). A hosted API needs a key, which ADR-0020 forbids.

The model's input is **class names only** (`NarratorPrompt.Input`): the asset classes, which classes the proposal
reduces, which receive money, and the target in words. It carries no amounts, no statuses, no tenant data and no free
text. So every possible input is known in advance. Each class is reduced, receiving or unchanged. One to three
classes can be reduced (all four in alert would need shares summing to more than one, ADR-0013), and the engine
always picks at least one receiver. That gives 50 inputs. A `NotNeeded` proposal asks for no context (D-295), so it
needs no entry.

## Decision
1. **Provider `catalog`.** A versioned JSON catalog, `Features/Refinement/context-catalog.json`, is embedded in
   `FinGuard.Advisory`. It maps the normalized key (sorted reduced classes, sorted receiving classes) to one paragraph.
   `CatalogNarrator` implements `IAdvisoryNarrator`. `Advisory:Catalog:Enabled=true` turns it on, and it counts in the
   "exactly one provider" rule (D-414): the catalog plus a model connection string fails the start. No chat client is
   registered, so no code path can call a model. The compose publish target sets it; the azure target and local runs
   are unchanged.
2. **Shape.** Each entry has `reduced`, `receiving`, `text`, `model`, `promptVersion` and `generatedOn`. The catalog
   has `version` and `reviewedOn`. Loading never throws. A missing or unreadable file gives an empty catalog. An
   invalid entry (unknown class, impossible key, repeated key, or text that fails `AiContextValidator`) is dropped.
3. **Outcomes.** `IAdvisoryNarrator.NarrateDetailedAsync` returns `Result<NarratedContext>` (text, model, source,
   reviewed). A missing key is an expected failure, never an exception. `RefineNarrativeHandler` maps it to the
   outcome `CatalogMissing` (metric `catalog_missing`), and the template stays. A hit is `Accepted` (metric
   `catalog_hit`).
4. **Provenance.** Advisories store `context_source` (`Model` or `Catalog`) and `context_reviewed`. The API returns
   them as `contextSource` and `contextReviewed`. The SPA labels a catalog paragraph "Written offline by an AI model
   (<model>)". It adds "and reviewed" only when the catalog's `reviewedOn` is set.
5. **Validation at build time.** Unit tests derive the 50 keys from the engine's rules, prove each one comes out of
   the rebalance engine, and require the embedded file to hold all 50 with nothing dropped. They also require every
   entry to pass `AiContextValidator` and to carry the current `NarratorPrompt.Version`, so a prompt change forces a
   new catalog.
6. **Generation offline only.** `scripts/generate-context-catalog.ps1` (a .NET file-based app that reuses
   `NarratorPrompt` and `AiContextValidator`) runs on the developer machine against any OpenAI-compatible endpoint
   given by environment variables. The default is local Ollama. It retries an entry up to 3 times until the validator
   accepts it and writes a draft with `reviewedOn: null`. The owner reviews it (`docs/runbooks/context-catalog.md`).
   CI compiles the generator and never runs it. No key is committed or read by the app.

## Consequences
- The VPS shows AI-written context with no model, no key and no extra memory. The paragraphs are data, and the git
  diff is their review.
- The text no longer varies per evaluation: the same proposal shape always gets the same paragraph. The input never
  carried more than the shape, so nothing is lost.
- A prompt change or a new asset class needs a new catalog and a new review. The tests fail until then.
- The V1 deploy check must fail while `reviewedOn` is null (`docs/phase-6-handover.md`).
- Live-model advisories store `context_source = Model`. The migration backfills it for paragraphs stored before this
  ADR.

## Alternatives considered
- **A model on the VPS** (Ollama, small CPU model): over the memory budget, slow, and against VA-AR-004.
- **A hosted API with a key**: against ADR-0020. It would need its own ADR change for credentials.
- **Generating at runtime on first use and caching**: still needs a model or a key on the host.
- **Hiding that the text is precomputed**: rejected. The label says it was written offline.
