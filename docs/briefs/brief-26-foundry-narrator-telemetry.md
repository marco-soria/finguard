# Brief #26 — AI context from Azure AI Foundry, telemetry for the demo and final screenshots

How to run it (Windows, PowerShell 7, from the repo root):
1. Start from an up-to-date `main` and save this file as `docs/briefs/brief-26-foundry-narrator-telemetry.md`.
2. Start Claude Code: `claude`
3. Prompt: `Read docs/briefs/brief-26-foundry-narrator-telemetry.md and execute it. Present your plan first and wait for my approval.`
4. After the merge, follow Appendix B (CD run, model check, screenshots with the owner signing in).

| Item | Value |
| --- | --- |
| Branch | `feat/foundry-narrator-and-telemetry` |
| PR title (exact, becomes the squash commit) | `feat: write the AI context with Azure AI Foundry in production and prepare telemetry and screenshots` |
| Phase | Phase 5, fourth brief (#23–#25 done, **#26 Foundry, telemetry, screenshots**, #27 video support, release tag `v1.0.0-azure`, teardown and Phase 6 handover) |

---

## Goal
In Azure, the advisory's AI context paragraph (ADR-0015, D-293) is written by a small OpenAI model deployed in Azure
AI Foundry, reached by the Api's managed identity (no key), through the existing `AgentFrameworkNarrator` and the
existing validator; locally nothing changes (template, optional Ollama). Application Insights shows a readable story
for the video: one upload followed end to end, the refinement metric by outcome, and a small saved workbook. The
README screenshots are retaken from the deployed app. Small leftovers from #24–#25 are closed.

## Context
- Read first and treat as binding: `AGENTS.md`, `CLAUDE.md`, `.claude/rules/advisory.md`, `.claude/rules/backend-vsa.md`,
  `.claude/rules/testing.md`, `docs/decisions.md` (newest delta: D-408 to D-411), ADR-0002, ADR-0006, ADR-0015,
  ADR-0017, ADR-0019, `docs/dev-environment.md` ("Pinned packages").
- Narrator today: `NarratorModelRegistration` registers an `IChatClient` from Ollama (`AddOllamaApiClient`) only when
  the connection exists; otherwise `TemplateNarrator` only. `AgentFrameworkNarrator` wraps a `ChatClientAgent`
  (`Microsoft.Agents.AI`), prompt v2, `AiContextValidator`, refinement queue with parallelism 1, timeout, telemetry
  with sensitive data off, metric `finguard.advisory.refinements{outcome}`. AI is off by default locally
  (`FinGuard:Ai:Enabled`).
- AppHost publish mode models Container Apps, PostgreSQL, Application Insights, Key Vault, ACR; the Api has min 0 /
  max 1 replicas (D-301).
- Facts checked on 2026-12-01 (re-verify and report):
  - Aspire's Foundry hosting integration is `Aspire.Hosting.Foundry` (renamed from `Aspire.Hosting.Azure.AIFoundry`);
    its current versions are **preview** (`17.0.0-preview.*`). Our rule is stable packages only.
  - Global Standard deployments may process prompts in any region where the model is deployed; Central US offers
    current mini models (gpt-5 family, gpt-5.x mini/nano). gpt-4.1-mini was announced for retirement on 2026-10-14:
    do not use it.
  - Client side: the Azure OpenAI client (`Azure.AI.OpenAI`) with `DefaultAzureCredential`, adapted to `IChatClient`
    by `Microsoft.Extensions.AI.OpenAI`. Check that the chosen versions do **not** pull `Microsoft.Extensions.*` 11.x
    (same rule as R-51); if Aspire's client integration `Aspire.Azure.AI.OpenAI` 17.x is stable and stays on 10.x
    abstractions, it may be used instead.

## Decisions taken for this brief (Appendix A has the full delta)
| Topic | Decision | Rejected |
| --- | --- | --- |
| Provisioning | Hand-written `infra/foundry.bicep` (D-274 allows it for what Aspire does not model with stable packages): one Azure AI Foundry resource (`Microsoft.CognitiveServices/accounts`, kind `AIServices`, SKU S0, `disableLocalAuth: true`, name `aif-finguard-prod-cus`) in `rg-finguard-prod-cus`, one model deployment named **`narrator`** (D-272), Global Standard, small capacity (start at 10K TPM or the minimum the model allows), default content filter on; role assignment **Cognitive Services OpenAI User** for the Api's managed identity, scoped to the account. Deployed by CD with `az deployment group create` before `aspire deploy`; outputs the endpoint | `Aspire.Hosting.Foundry` (preview); keys (`disableLocalAuth` stays true) |
| Model | The newest **GA** mini chat model available as Global Standard in Central US with no announced retirement in the next six months (candidates: `gpt-5-mini`, a `gpt-5.x-mini`); version pinned in the Bicep; chosen in preflight and recorded. Reasoning effort minimal/low if the model supports it (latency) | gpt-4.1-mini (retiring); larger models (cost, latency) |
| Client | `IChatClient` over the Azure OpenAI client with `DefaultAzureCredential` (managed identity in Azure), registered in `Advisory/Infrastructure` when `Advisory:Foundry:Endpoint` and `Advisory:Foundry:Deployment` are set; Ollama registration unchanged for local; exactly one provider is active (startup fails if both are configured). The agent, prompt, validator, queue and timeout stay as they are | A second narrator class (the port already abstracts the provider) |
| Wiring | AppHost publish mode passes `Advisory__Foundry__Endpoint` (from CD, Bicep output) and `Advisory__Foundry__Deployment=narrator` to the Api; run mode unchanged | |
| Resilience | Keep D-292 (no standard resilience handler on the narrator client); narrator timeout 30 s in Azure; on 429 from the model: outcome `rate_limited`, template stays (no retry) | Retrying model calls |
| Cost guard | Model capacity is the hard cap; the existing upload rate limits and `MaxTenants` bound usage; budget alert already at 10 USD | |
| Telemetry | Verify end-to-end correlation in Application Insights (HTTP → Wolverine outbox → evaluation → advisory → model call), fixing propagation if a hop breaks; add an Application Insights **workbook** `infra/workbooks/finguard-demo.json` deployed by CD (requests and failures, p95 latency, refinement outcomes from the custom metric, model call duration, rate-limit 429s, cold starts), no PII and no amounts; trace sampling 100 % during Phase 5 | A custom dashboard app |
| Recording mode | CD input `min_replicas` (default `0`, allowed `0` or `1`) passed to the AppHost so the owner can deploy with one warm replica before recording (D-301) and back to zero afterwards | Manual portal edits |
| Screenshots | `scripts/capture-azure-screenshots.ps1` reuses the #25-fix sign-in check: headed, the owner signs in, then it uploads `valid-shares-heavy.csv` (fresh cut-off date), waits for the AI context, and saves `docs/images/evaluation-light.png`, `evaluation-dark.png`, `history-light.png`, plus a new `advisory-ai-light.png` cropped to the Advisory section. Organization shown: whatever the owner onboarded (recommend "Andes Capital Partners"); no emails visible | Local screenshots (no real sign-in, no Foundry) |
| Leftovers | `/me` for an unprovisioned identity: make code and docs agree (D-384 said 404; the Api answers 403) — choose the smaller change and record it; README "Live demo" link and status line; manual-smoke A9 rewritten as "Application Insights: one upload visible end to end; refinement outcome recorded" | |

## Environment rules
- AGENTS.md "Closing a work session" as usual; `-StartAspire` (AI off) for local checks.
- Claude Code never runs CD, never signs in to Azure, never creates resources. It may run `az bicep build` and
  `aspire publish` locally. Never print endpoints or ids in reports beyond resource names.
- No prompt, completion, organization name, amount or email in logs or traces (sensitive data stays off).
- New packages stable only, no 11.x abstractions (report the evidence). Actions pinned to SHAs. `decisions.md`
  append-only; planning IDs start after D-411.

## Preflight
```powershell
git switch main; git pull --ff-only
git switch -c feat/foundry-narrator-and-telemetry
scripts/dev-session.ps1 -Snapshot
dotnet build FinGuard.slnx -c Release; dotnet test --no-build -c Release      # baseline 761
```
Frontend baselines: Vitest 289, E2E 18. Report: model choice with version and retirement date, Bicep API versions,
client package versions with the dependency evidence, workbook approach.

## Tasks
1. **Bicep**: `infra/foundry.bicep` as decided (+ `az bicep build` in CI).
2. **Client registration**: Foundry `IChatClient` behind the existing port; single-provider rule; options validation.
3. **AppHost and CD**: Foundry step before `aspire deploy`; endpoint and deployment passed to the Api; `min_replicas`
   input; smoke test extended: upload is not possible without a user, so the smoke only checks that the Api starts
   with the Foundry settings (health 200) and that `/health` does not call the model.
4. **Telemetry**: correlation check (integration test with an in-memory exporter asserting one trace id across the
   HTTP request and the advisory handler); workbook JSON and its CD deployment.
5. **Screenshots script** and README update after the owner runs it (the script writes the files; the owner commits
   them in a follow-up commit on `main`, or Claude Code commits them if the owner shares them).
6. **Leftovers**: `/me` alignment, README live link, manual-smoke A9.
7. **Docs**: ADR-0020 "AI context in Azure: Foundry with managed identity" (+ index; amends ADR-0006's provider list);
   `docs/runbooks/azure-setup.md` (Foundry, recording mode, workbook); `docs/dev-environment.md` (pinned packages
   table updated); rule pair `advisory` (exactly one provider; no keys).

## Tests that prove it
- Unit: provider selection (none → template only; Ollama only; Foundry only; both → startup error); options
  validation (endpoint https, deployment name pattern); 429 → `rate_limited` outcome, template kept.
- Integration (fake `IChatClient` as today): refinement flow unchanged; correlation test (one trace id from upload to
  advisory handler).
- Architecture: Azure OpenAI and Agent Framework types only in `Advisory/Infrastructure`; no API key settings anywhere.
- AppHost tests: Foundry settings passed in publish mode; `min_replicas` honoured.
- CI: `az bicep build` for `foundry.bicep` and `static-web-app.bicep`; actionlint.
- E2E (dev mode) green twice, unchanged.
- Owner (Appendix B): AI context appears in Azure for shares-heavy; workbook shows the upload; screenshots captured.

## Acceptance criteria
- Backend and frontend gates green; E2E twice; Aspire stopped; Close-out with "Still running: none".
- After the owner's CD: the advisory in Azure shows "Written by an AI model (<model>) …" with a validated context
  paragraph for `valid-shares-heavy.csv` (or a documented `rejected_*` outcome visible in the workbook); no key exists
  on the Foundry resource (`disableLocalAuth`).

## Out of scope
Streaming; chat; tools or retrieval; Foundry projects or agents service; private endpoints; per-tenant model quotas;
video recording itself (#27); teardown (#27).

## Commit plan
1. `feat: provision an Azure AI Foundry model deployment with keyless access`
2. `feat: write the AI context with Foundry in production behind the narrator port`
3. `ci: deploy Foundry and the demo workbook and add a recording mode`
4. `feat: add an owner-assisted screenshot capture against Azure`
5. `docs: add ADR-0020 and align the docs with the Azure demo`

## Pull request
- **Title (exact):** `feat: write the AI context with Azure AI Foundry in production and prepare telemetry and screenshots`
- **Body:** `.git/finguard-pr-body.md`; Summary: model and version, keyless access, workbook, recording mode, owner steps.
- Close-out block with:
  `git push -u origin feat/foundry-narrator-and-telemetry` and
  `gh pr create --base main --head feat/foundry-narrator-and-telemetry --title "feat: write the AI context with Azure AI Foundry in production and prepare telemetry and screenshots" --body-file .git/finguard-pr-body.md`.

## Report back
Plan first (preflight answers above); wait for approval. At the end: test counts, two E2E runs, the execution delta,
the Close-out block and the owner steps.

---

## Appendix A — Decisions delta (session 43: Brief #26 planning)

| ID | Decision | Notes |
| --- | --- | --- |
| D-412 | Azure AI Foundry provisioned with a small hand-written Bicep (keyless, `disableLocalAuth`), deployment `narrator`, Global Standard in Central US; `Aspire.Hosting.Foundry` not used while it is preview | D-274 |
| D-413 | Model: newest GA mini chat model in Central US with no retirement announced within six months; gpt-4.1-mini excluded | Chosen in preflight |
| D-414 | The Api reaches Foundry with its managed identity (Cognitive Services OpenAI User); exactly one narrator provider is active per environment | ADR-0006 amended by ADR-0020 |
| D-415 | Model 429 → outcome `rate_limited`, template kept, no retry; narrator timeout 30 s in Azure | |
| D-416 | Application Insights workbook `finguard-demo` deployed by CD; 100 % sampling during Phase 5 | |
| D-417 | CD `min_replicas` input (0/1) for recording | D-301 |
| D-418 | README screenshots captured from Azure by an owner-assisted script | D-336 |
| D-419 | Alice and Bob stay development-only (ADR-0008); production uses only Entra sign-up; reviewers sign up with an email one-time code or watch the videos | Planning chat |
| D-420 | Videos: the product demo is embedded on marcosoria.dev's FinGuard section; the technical video is linked from there and from the README | Planning chat |

### Next step
Brief #27: recording support checklist, release tag `v1.0.0-azure` with GitHub Release, teardown of
`rg-finguard-prod-cus` (keeping `rg-finguard-shared-cus`), README "Phase 5 archived" state, Phase 6 kickoff notes.

---

## Appendix B — Owner steps after merge

1. **Model quota (portal, 2 minutes).** If the CD fails at the Foundry step with a quota error: Azure portal → Azure AI
   Foundry → Quota → Central US → request a small Global Standard quota for the chosen model, then rerun CD.
2. **Run CD** (min_replicas `0`). Expected: Foundry step green, health 200.
3. **Check the AI context.** Open `https://finguard.marcosoria.dev`, upload `valid-shares-heavy.csv` with a new
   cut-off date; within ~30 s the Advisory shows the "Context" subsection with "Written by an AI model …".
4. **Check telemetry.** Azure portal → `appi-finguard-prod-cus` → Workbooks → `finguard-demo`: the upload, the
   refinement outcome and the model call appear (data can take 2–5 minutes).
5. **Screenshots.** Run `pwsh scripts/capture-azure-screenshots.ps1`, sign in in the window that opens, wait for "Done".
   Commit the images (or send them to the planning chat).
6. Tell the planning chat "repo actualizado" with any odd result.
