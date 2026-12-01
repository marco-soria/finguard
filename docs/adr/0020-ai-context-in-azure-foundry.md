# ADR-0020: AI context in Azure: Foundry model with managed identity

- Status: Accepted
- Date: 2026-12-01
- Amends: ADR-0006 (provider list), ADR-0015 (where the model runs)

## Context
ADR-0015 added one AI context paragraph beside the template narrative, written by a local Ollama model only when
configured, validated by `AiContextValidator` and never replacing the template. In Azure no model was configured, so
the deployed demo wrote template narratives only. ADR-0006 planned Azure AI Foundry with managed identity for Phase 5.
Constraints: stable packages only, no .NET 11 abstractions on net10.0 (R-51), no keys anywhere, near-zero cost
(ADR-0005), and the agent, prompt, validator, queue and timeout stay as they are.

Facts checked on 2026-12-01:
- `Aspire.Hosting.Foundry` (renamed from `Aspire.Hosting.Azure.AIFoundry`) and `Aspire.Azure.AI.OpenAI` are preview
  only. `Aspire.Hosting.Azure.CognitiveServices` 17.0.0 is stable, with 10.0.15 abstractions and no preview dependency.
- `Azure.AI.OpenAI`'s newest stable is 2.1.0, which pins `OpenAI` 2.1.0; `Microsoft.Extensions.AI.OpenAI` 10.11.0
  needs `OpenAI` >= 2.14.0. Everything newer of `Azure.AI.OpenAI` is beta (R-65).
- Microsoft's model retirement schedule (https://learn.microsoft.com/azure/foundry/openai/concepts/model-retirement-schedule,
  updated 2026-11-24): `gpt-5.4-mini` `2026-03-17` is GA, retires 2027-09-21, and is offered as Global Standard in
  Central US. `gpt-4.1-mini` is Deprecated (no new deployments).
- On this subscription `gpt-5.4-mini` has 0 Global Standard quota in Central US and `gpt-5-mini` has 500
  (`az cognitiveservices usage list --location centralus`, owner, after the first CD failed). `gpt-5-mini` `2025-08-07`
  is GA and retires 2027-02-06.

## Decision
1. **Provisioning (D-412).** The AppHost models the model in publish mode with the stable Azure OpenAI hosting
   integration: `AddAzureOpenAI("foundry")` and the deployment `narrator` (resource `foundry-narrator`). Aspire emits
   the account (kind `OpenAI`, S0, `disableLocalAuth: true`, name `foundry-<uniqueString>`), the deployment and the
   role assignment in the same `aspire deploy`; no hand-written Bicep, no extra CD step. Run mode never models it.
2. **Model (D-413, amended by D-430).** `gpt-5-mini` version `2025-08-07`, Global Standard, capacity 10 (thousand
   tokens per minute, the smallest), `versionUpgradeOption: NoAutoUpgrade`, default content filter. `gpt-5.4-mini`
   (D-413's choice) has no quota on this subscription; the six-month retirement rule does not apply because Phase 5 is
   torn down in Brief #27, before 2027-02-06. Reasoning effort `minimal` (option `Advisory:Foundry:ReasoningEffort`,
   one of `minimal`, `low`, `medium`, `high`); `minimal` exists only for the original gpt-5 models. Reasoning models do not
   accept a temperature, so the Foundry pipeline clears it; the agent's options stay the same for every provider.
3. **Keyless access (D-414).** The Api's user-assigned managed identity gets **Cognitive Services OpenAI User** on the
   account, its only role there. The client is the `OpenAI` SDK (2.14.0) on the Azure OpenAI v1 endpoint
   (`<endpoint>/openai/v1/`) with `BearerTokenPolicy(DefaultAzureCredential, scope)`, adapted to `IChatClient` by
   `Microsoft.Extensions.AI.OpenAI` 10.11.0 (R-65). The scope is an option (`Advisory:Foundry:TokenScope`, default
   `https://cognitiveservices.azure.com/.default`; `https://ai.azure.com/.default` without code if Azure answers 401).
   Endpoint and deployment come from the `foundry-narrator` connection string Aspire injects. Architecture tests
   reject key credential types and key settings.
4. **One provider (D-414).** `foundry-narrator` selects Foundry, `narrator` selects the local Ollama model, neither
   keeps the template only, both fail the start. The model client has no health check: `/health` never calls it.
5. **Failures (D-415).** No retry anywhere (the SDK's retry policy is off; no resilience handler, D-292). A 429 becomes
   the outcome `rate_limited`; the template stays. The narrator timeout is 30 s in Azure.
6. **Telemetry (D-416).** 100 % trace sampling during Phase 5; the chat client's spans and metrics (model, timings,
   tokens, never prompts or completions) are exported. One upload is one trace from the HTTP request through the
   Wolverine outbox to the refinement handler (integration test). A workbook `finguard-demo` (`infra/workbook.bicep`)
   shows requests, latency, one upload end to end, refinement outcomes, model calls with 429s and cold starts.
7. **Advisory label.** The SDK reports the deployment name; `Advisory:Foundry:ModelName` (set by the AppHost to the
   pinned model) is what the advisory shows: "Written by an AI model (gpt-5-mini)".

## Consequences
- The deployed demo shows the AI context; the model's capacity is the hard cost cap, with the upload rate limits,
  `MaxTenants` and the 10 USD budget alert.
- The first refinement after a fresh role assignment can fail with `model_error` while the role propagates.
- `OPENAI001` is suppressed in `FoundryChatClient.cs` only: `BearerTokenPolicy` with the OpenAI client and the
  reasoning effort are marked experimental in the SDK. Re-check on each `OpenAI` upgrade.
- When a stable `Azure.AI.OpenAI` or `Aspire.Hosting.Foundry` ships, moving is a registration or AppHost change.

## Alternatives considered
- `Aspire.Hosting.Foundry` (preview), `Aspire.Azure.AI.OpenAI` (preview), `Azure.AI.OpenAI` beta: stable-only rule.
- A hand-written `infra/foundry.bicep`: the role assignment needs the Api identity, which exists only after
  `aspire deploy`; the stable hosting integration emits both in one deployment.
- API keys: never; `disableLocalAuth` stays true.
- Retrying model calls: the template is always there; a retry only spends capacity.
