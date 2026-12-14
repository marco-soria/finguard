# FinGuard

An entity uploads a CSV with its investment portfolio at a cut-off date. FinGuard validates it, evaluates it against
global maximum-allocation limits per asset class (`cash`, `fixed_income`, `shares`, `real_estate`; all in USD) on
**book value** ([ADR-0010](docs/adr/0010-valuation-basis-book-value.md)), returns `compliant` / `warning` /
`breached`, raises alerts near the limits and produces a rebalancing advisory: a deterministic proposal explained by
an AI narrative. It is a portfolio project built local-first, at near-zero cost until the Azure phase.

Live demo: [finguard.marcosoria.dev](https://finguard.marcosoria.dev) (VPS, deployed from `main` by CI). Azure version:
release `v1.0.0-azure` and the videos.

**Videos:** [Product demo](https://youtu.be/Cl98ECnwa0U) · [Technical deep dive](https://youtu.be/IaAAjGTLA6k)

## Status

| Phase | State | Scope |
| --- | --- | --- |
| 0 Foundations | ✓ Done | Solution skeleton, Aspire, PostgreSQL, module DbContexts, Wolverine outbox, CI |
| 1 Walking skeleton | ✓ Done | Development login, tenant resolution, Angular shell, file upload and submission history end to end |
| 2 Portfolio ingestion | ✓ Done | CSV validation, rejected files with errors, idempotent uploads, current submission per cut-off date, `SubmissionAccepted` event to Compliance |
| 3 Compliance | ✓ Done | Domain model and versioned global limit policy ([ADR-0012](docs/adr/0012-compliance-domain-model.md)), evaluation of every accepted submission with `EvaluationCompleted`, result API, result on the submission detail page, light and dark theme (one toolbar button; follows the operating system until you choose) |
| 4 Advisory | ✓ Done | Deterministic rebalance proposal ([ADR-0013](docs/adr/0013-rebalance-engine.md)) stored with every evaluation, in `EvaluationCompleted`, the API and the detail page. Template narrative for every evaluation, validated against its facts ([ADR-0014](docs/adr/0014-advisory-narrative.md)). Optional AI context paragraph from a local model, with no figures or statuses, shown only when it passes validation ([ADR-0015](docs/adr/0015-model-narrator.md)) |
| Pre-cloud hardening | ✓ Done | API under `/api/v1` with an OpenAPI document rendered by Scalar, paged and filtered submission history (Brief #20); rate limiting per tenant and per IP, forwarded headers behind the platform proxy, `xmin` row versioning on advisories ([ADR-0016](docs/adr/0016-request-protection.md), Brief #21); FG brand mark and favicon set (Brief #22) |
| 5 Azure | ✓ Done (archived) | Api on Container Apps with passwordless PostgreSQL, Application Insights and Key Vault, deployed from a manual OIDC workflow ([ADR-0017](docs/adr/0017-azure-deployment.md), Brief #23); sign-in with Microsoft Entra External ID (email one-time code) and self-service onboarding of a new organization ([ADR-0018](docs/adr/0018-identity-entra-external-id.md), Brief #24); the web app on Azure Static Web Apps at `finguard.marcosoria.dev` with CORS and security headers ([ADR-0019](docs/adr/0019-web-app-hosting.md), Brief #25); the AI context written by `gpt-5-mini` in Azure AI Foundry through the Api's managed identity, a `finguard-demo` Application Insights workbook and screenshots from Azure ([ADR-0020](docs/adr/0020-ai-context-in-azure-foundry.md), Brief #26). Released as `v1.0.0-azure` and torn down in December 2026 ([teardown runbook](docs/runbooks/azure-teardown.md)) |
| 6 VPS | ✓ Done (VPS, December 2026) | FinGuard and VestAlign deployed together on one VPS behind Dokploy's Traefik, each with its own database on a shared PostgreSQL ([ADR-0021](docs/adr/0021-phase-6-joint-vps-deployment.md), [ADR-0022](docs/adr/0022-compose-deployment-shape.md)); outside Azure the AI context comes from a precomputed, reviewed catalog, with no model on the server ([ADR-0023](docs/adr/0023-precomputed-ai-context.md), Brief #30); version endpoints and build-once images (Brief #31); CI deploys through Tailscale and Dokploy and verifies the live commit; daily backups and uptime monitoring. Released as `v2.0.0-vps` ([VPS deploy runbook](docs/runbooks/vps-deploy.md)) |

Event flow today: an accepted upload publishes `SubmissionAccepted` (class totals) through the outbox in the same
transaction, and Compliance stores its own portfolio snapshot from it ([ADR-0011](docs/adr/0011-portfolio-compliance-integration-contract.md)).
Compliance then evaluates the snapshot against the limit policy in force at the cut-off date, stores the evaluation and
publishes `EvaluationCompleted` with its rebalance proposal; `GET /api/v1/compliance/submissions/{id}/evaluation` returns it.

The detail page of an accepted submission shows its compliance result: overall status, policy version, one row per
asset class (book value, share, limit, utilization, status), the alerts and the rebalancing proposal (current,
proposed and signed change per class that moves, with a totals row), followed by the Advisory section: a plain-text
narrative of the result. Screenshots from the deployed app with the shares-heavy sample (template narrative plus the
AI context from Azure AI Foundry):

| Light | Dark |
| --- | --- |
| ![Detail page of the breached sample in the light theme: status, asset classes, alerts, rebalancing proposal with totals, advisory and footer](docs/images/evaluation-light.png) | ![The same detail page in the dark theme](docs/images/evaluation-dark.png) |

| History | Advisory with AI context |
| --- | --- |
| ![Submission history with Accepted, Current and Rejected rows](docs/images/history-light.png) | ![The Advisory section: the template narrative, then the Context subsection written by an AI model, labelled with the model name](docs/images/advisory-ai-light.png) |

How the AI context works ([ADR-0015](docs/adr/0015-model-narrator.md)): the template writes the whole narrative, every
figure and every status, and is never replaced, so the page never waits for a model. When the local model is switched
on (`dev-session.ps1 -StartAspire -WithAi`: Ollama in Aspire, `llama3.2:3b` by default), a separate step outside any
database transaction asks one Microsoft Agent Framework agent, with no tools, for one extra paragraph on the reasoning
behind the proposal. It sees class names only, never amounts, statuses or CSV content. The paragraph is shown under
"Context" only if it has no digits, no amount or percent words, no status wording, is plain text and one paragraph of
reasonable length; otherwise nothing is added and the reason is recorded. The model is off by default: CI, the tests
and a plain `-StartAspire` run with the template only. A first design that let the model rewrite the narrative was
dropped after live runs showed wrong per-class statuses that passed its checks.
Outside Azure no model runs on the server: the paragraph for each of the 50 possible proposal shapes is generated
offline, validated by the same rules and reviewed, then shipped as data ([ADR-0023](docs/adr/0023-precomputed-ai-context.md)).

Every decision is recorded in the [decisions log](docs/decisions.md) (append-only).

## Architecture at a glance

```mermaid
flowchart LR
  SPA["Angular SPA<br/>(Static Web Apps in Azure)"] -->|"HTTPS + bearer token<br/>(CORS, exact origins)"| API["Api<br/>Minimal APIs"]
  SPA -->|"sign-in"| Entra["Entra External ID"]
  subgraph Monolith["Modular monolith (.NET 10)"]
    API --> Tenancy
    API --> Portfolio
    API --> Compliance
    API --> Advisory
    Portfolio -. "integration events" .-> Outbox[("Wolverine<br/>outbox")]
    Outbox -.-> Compliance
    Compliance -.-> Outbox
    Outbox -.-> Advisory
  end
  subgraph DB["PostgreSQL (one database)"]
    S1[("tenancy")]
    S2[("portfolio")]
    S3[("compliance")]
    S4[("advisory")]
    S5[("wolverine")]
  end
  Tenancy --- S1
  Portfolio --- S2
  Compliance --- S3
  Advisory --- S4
  Outbox --- S5
```

- **Modular monolith with vertical slices**: one schema and DbContext per module, references only through
  `*.Contracts` ([ADR-0001](docs/adr/0001-modular-monolith-vsa.md)).
- **Wolverine with a PostgreSQL transactional outbox** for commands and integration events
  ([ADR-0003](docs/adr/0003-wolverine-messaging-outbox.md), [ADR-0009](docs/adr/0009-module-messaging-conventions.md)).
- **Tenant isolation**: `tenant_id` on every tenant-owned row, EF query filters, tenant only from the token
  ([ADR-0004](docs/adr/0004-multi-tenancy.md)).
- **EF Core for commands, Dapper for queries** with a mandatory `tenant_id` filter
  ([ADR-0007](docs/adr/0007-persistence-ef-commands-dapper-queries.md)).
- **Deterministic engine, AI narrator**: the model never computes amounts or decides compliance
  ([ADR-0002](docs/adr/0002-deterministic-engine-ai-narrator.md), [ADR-0006](docs/adr/0006-ai-stack-agent-framework.md)).
- **Local-first, Azure in Phase 5** ([ADR-0005](docs/adr/0005-local-first-cloud-ready.md)); development identity
  until then ([ADR-0008](docs/adr/0008-development-identity.md)).
- **Book value** is the valuation basis for limits ([ADR-0010](docs/adr/0010-valuation-basis-book-value.md)).

More diagrams: [architecture overview](docs/architecture/overview.md).

## Try it in two minutes

Prerequisites (Windows: .NET 10 SDK, Docker Desktop, Node 24 LTS with pnpm, Aspire CLI as a .NET global tool):
[development environment](docs/dev-environment.md).

```powershell
dotnet tool restore
aspire run            # Git Bash: aspire.cmd run
```

1. Open the dashboard URL printed on start, then the `web` resource URL.
2. Sign in as **Alice** (Acme Pension Fund).
3. Upload the files from [`samples/portfolios/`](samples/portfolios/README.md) with any cut-off date up to today:
   - `valid-balanced.csv`: accepted, 9 positions, marked **Current** for its date.
   - `valid-shares-heavy.csv`: accepted; its detail page shows **Breached** with a Shares alert and a **Full**
     rebalancing proposal that reduces Shares to 637,500.00.
   - `invalid-mixed.csv`: rejected; the detail page lists its 9 errors by row and column.
   - The same file again for the same date: "Already uploaded on …"; nothing new is stored.
   - Another valid file for the same date: it becomes the current one; the older one stays in the history.
4. Filter the history by status, cut-off date range or "Current only"; the filters stay in the URL. "Load more" shows
   older submissions, 25 at a time.
5. Sign in as **Bob** (Globex Insurance): Alice's submissions are not visible.
6. Sign in as **Carol (new organization)**: a new user without an organization each time. The app opens "Set up your
   organization"; enter a name and you land on an empty submission history for it.

## Sign-in and privacy

The web app reads `public/runtime-config.json` before it starts ([ADR-0018](docs/adr/0018-identity-entra-external-id.md)):
- `"mode": "dev"` (the committed file): the development sign-in page with Alice, Bob and Carol. The Api issues the
  tokens itself, in Development only ([ADR-0008](docs/adr/0008-development-identity.md)). E2E runs in this mode.
- `"mode": "entra"`: one **Sign in** button. Microsoft Entra External ID signs you up or in with your email address
  and a one-time code; no password. A signed-in user without an organization goes to "Set up your organization" once.

Privacy: FinGuard stores only the identity's issuer and subject (opaque ids) and the organization name you enter. It
stores no email address and no name, and the sign-up form collects nothing else. The organization name never appears
in logs. Account deletion and data export are not available yet; ask the owner to remove an organization.

Local Entra testing (owner, after the Entra tenant exists): put the identifiers in the AppHost secret store (`aspire secret set`) and the
SPA values in a gitignored `public/runtime-config.local.json`, then start Aspire. The steps are in
[`docs/runbooks/entra-setup.md`](docs/runbooks/entra-setup.md); the web app always runs on `http://localhost:4200`.

## API

Every endpoint lives under `/api/v1/<module>` (`tenancy`, `portfolio`, `compliance`, `advisory`). Changes stay
additive; a breaking change would add `/api/v2` (D-302). In Development the API serves its OpenAPI 3.1 document at
`/openapi/v1.json` and the reference at **`/scalar`** (open the `api` URL from the Aspire dashboard). Every call
needs a bearer token: `POST /dev/token` with `{"user":"alice"}`, then paste `accessToken` into Scalar's Bearer field.
The docs are mapped only when `Api:Docs:Enabled` is true (on in Development, off elsewhere) and make no third-party
calls. `docs/api/openapi.v1.json` pins the contract: a test fails when it changes, and
`scripts/update-openapi-snapshot.ps1` regenerates it for review.

`GET /api/v1/portfolio/submissions` pages the history with a cursor: `limit` (1 to 100, default 25), `cursor` (the
previous page's `nextCursor`, null on the last page), `status` (`Accepted` or `Rejected`), `cutOffFrom` and `cutOffTo`
(inclusive, `yyyy-MM-dd`) and `currentOnly`. Results are newest first; `isCurrent` is computed over all of the
tenant's submissions. An invalid value answers 400 with one code, checked in this order:

| Code | When |
| --- | --- |
| `Portfolio.Submissions.InvalidLimit` | `limit` is not a whole number from 1 to 100 |
| `Portfolio.Submissions.InvalidCursor` | `cursor` is not a cursor this API issued |
| `Portfolio.Submissions.InvalidStatus` | `status` is not `Accepted` or `Rejected` |
| `Portfolio.Submissions.InvalidCutOffRange` | a date is not `yyyy-MM-dd`, or `cutOffFrom` is after `cutOffTo` |
| `Portfolio.Submissions.InvalidCurrentOnly` | `currentOnly` is not `true` or `false` |

### Rate limits

Requests are limited per tenant and, without a tenant, per client IP ([ADR-0016](docs/adr/0016-request-protection.md)).
Over a limit the API answers `429` ProblemDetails with code `RateLimit.Exceeded` and a `Retry-After` header in seconds;
the app shows "Too many requests. Try again in N seconds." and keeps the selected file. Nothing retries
automatically. `/health` and `/alive` are never limited.

| Limit | Applies to | Production default | Development |
| --- | --- | --- | --- |
| `ReadsPerMinute` | every request of a tenant (fixed window) | 120 | 1200 |
| `AnonymousPerMinute` | every request without a tenant, per client IP (fixed window) | 20 | 300 |
| `UploadsPerMinute` | `POST /api/v1/portfolio/submissions` per tenant (token bucket, on top of reads) | 10 | 120 |
| `Tenancy:MaxTenants` | total organizations; `POST /api/v1/tenancy/onboarding` answers `503` `Tenancy.CapacityReached` at the cap | 200 | 100000 |

The rate values live in the `RateLimiting` configuration section; the organization cap lives in `Tenancy`. Counters are kept in memory per replica, so with N
replicas the effective limit is N times the configured one.

## Deployment

### VPS (current)

FinGuard runs on one VPS next to VestAlign, managed with Dokploy
([ADR-0021](docs/adr/0021-phase-6-joint-vps-deployment.md), [ADR-0022](docs/adr/0022-compose-deployment-shape.md),
[architecture](docs/architecture/overview.md#5-deployment-view-vps)):
- **Shape:** Dokploy's Traefik terminates TLS (Let's Encrypt) for `finguard.marcosoria.dev` → `web` (nginx serves the
  SPA and forwards `/api/`, `/health`, `/alive`) → `api` → FinGuard's own database and role on a PostgreSQL 18 server
  shared with VestAlign. Only `web` is reachable from the proxy; the api trusts forwarded headers only from its app network.
- **CI deploy:** after CI passes on `main`, `images.yml` builds both images once, smoke-tests them, pushes them to GHCR,
  then reaches Dokploy's API through Tailscale and verifies that the live `web` and `api` report the expected commit.
  Rollback is a redeploy of a full commit SHA ([VPS deploy runbook](docs/runbooks/vps-deploy.md)).
- **Backups:** a daily dump of each database and of the Dokploy server (with its encryption key) to Cloudflare R2 with
  a 7-day lock, a freshness check, and restore drills.
- **Monitoring:** UptimeRobot checks `/health` every 5 minutes and alerts by email.

Server setup, the shared PostgreSQL, backups, monitoring and the monthly maintenance checklist live in
[`marcosoria-infra`](https://github.com/marco-soria/marcosoria-infra) (`docs/runbooks/`).

### Azure (archived)

Phase 5 ran on Azure and is archived as the release `v1.0.0-azure` (see the videos above). The Azure environment was
torn down; the deploy below stays reproducible with the [setup runbook](docs/runbooks/azure-setup.md) and is guarded by
the repository variable `AZURE_DEPLOY_ENABLED`.

`aspire deploy`, run by the manual CD workflow, deploys the Api from the AppHost
([ADR-0017](docs/adr/0017-azure-deployment.md)). It creates these resources in `rg-finguard-prod-cus` (Central US):
- a Container Apps environment and the `api` container app (scales to zero, at most one replica)
- Azure Database for PostgreSQL flexible server 18 (B1ms, Microsoft Entra authentication only, no password anywhere)
- a Basic container registry
- Log Analytics with Application Insights
- a Key Vault
- an Azure OpenAI account (keys disabled) with the model deployment `narrator` (`gpt-5-mini`, Global Standard, the
  smallest capacity), called by the Api with its managed identity ([ADR-0020](docs/adr/0020-ai-context-in-azure-foundry.md))

The Api applies its migrations at startup under a database lock and answers `/health` and `/alive` anonymously.
Business endpoints accept only Entra External ID access tokens with the `access_as_user` scope; the CD smoke step
checks that a call without a token and one with a garbage token answer `401`.

The same workflow provisions the web app on Azure Static Web Apps (Free, `swa-finguard-prod-cus`) from
[`infra/static-web-app.bicep`](infra/static-web-app.bicep), builds it, writes its production `runtime-config.json`
(Entra mode, the Api URL) and uploads it with a deployment token read at run time and never stored. The web app sends
a strict Content Security Policy, HSTS and the other security headers; the Api accepts cross-origin calls only from
the web app's exact origins ([ADR-0019](docs/adr/0019-web-app-hosting.md)). The Api keeps its default Container Apps
hostname.
CD also deploys the Application Insights workbook `finguard-demo` ([`infra/workbook.bicep`](infra/workbook.bicep)):
requests and failures, latency, one upload followed end to end, AI context outcomes, model calls with 429s and cold
starts. Its input `min_replicas` (`0` or `1`) keeps one Api replica warm while recording.
The Entra external tenant lives in `rg-finguard-shared-cus`, so tearing down `rg-finguard-prod-cus` never deletes it.

Cost: PostgreSQL is in the 12-month free services, Container Apps stays within its free grant at demo traffic, and
the registry is about 5 USD per month. A 10 USD monthly budget alert is part of the
[setup runbook](docs/runbooks/azure-setup.md).

## Changing a limit

Limits change as code, not through an admin screen (D-300). Policy versions in `compliance.limit_policies` are global
and immutable: add a new version, never edit one.

1. In `ComplianceDbContext`, add a `LimitPolicyRow` to the `HasData` seed with the next `Version`, an `EffectiveFrom`
   date and all four limits, the alert threshold and the rebalance target ratio. The domain checks the policy
   invariants ([ADR-0012](docs/adr/0012-compliance-domain-model.md)).
2. Add a Compliance migration (command in `AGENTS.md`) and review the generated `InsertData`.
3. Note the change in `docs/decisions.md`.

An evaluation uses the policy in force at its cut-off date (the highest `EffectiveFrom` on or before it) and stores
the version and a snapshot of the limits, so earlier evaluations keep their version and results.

## Quality

| Suite | Command | Tests |
| --- | --- | --- |
| Backend unit | `dotnet test --project tests/FinGuard.UnitTests` | 440 |
| Backend integration (Testcontainers PostgreSQL, Docker required) | `dotnet test --project tests/FinGuard.Api.IntegrationTests` | 215 |
| Architecture | `dotnet test --project tests/FinGuard.ArchitectureTests` | 20 |
| Frontend (Vitest) | `pnpm test` in `src/frontend/finguard-web` | 172 |
| End to end (Playwright, against `aspire run`) | `$env:E2E_BASE_URL = '<web url>'; pnpm e2e` | 15 |

Counts as of Brief #22 (2026-11-30); the E2E count excludes the README screenshot specs (`@screenshots`). Architecture tests enforce module boundaries, tenant rules and messaging
conventions by convention-based discovery. Banned APIs (for example `IgnoreQueryFilters` and `DateTime.UtcNow`) fail
the build through `src/backend/BannedSymbols.txt` (RS0030). CI runs format, build, tests, lint and the frontend build
on every pull request.

## Repository map

```
src/backend/          Api, AppHost, ServiceDefaults, BuildingBlocks, Modules/<Module>(+ .Contracts)
src/frontend/         Angular app (finguard-web), Playwright E2E in e2e/
tests/                unit, integration and architecture tests
samples/portfolios/   sample CSV files with their expected outcomes
docs/                 ADRs, architecture, decisions log, briefs, workflow guides
scripts/              dev-session.ps1 (session snapshot, Aspire start and stop), OpenAPI snapshot, favicon renderer
.claude/ .cursor/     path-scoped rules for AI coding agents
```

## Working with AI agents

- `AGENTS.md`: shared rules for every agent (Claude Code, Cursor). `CLAUDE.md`: Claude Code specifics.
- `.claude/rules/` and `.cursor/rules/`: the same path-scoped rules for both tools
  ([AI rules guide](docs/ai-rules.md)).
- `docs/briefs/`: one brief per pull request. The agent presents a plan, waits for approval, works on its own branch
  and stops after local commits; the owner reviews, pushes and merges.
- Every session closes what it opened: `scripts/dev-session.ps1 -Snapshot` first, Aspire only via `-StartAspire`,
  `-Stop` before the final message, and a close-out block ("Still running: none").

## Documentation

- [Architecture decision records](docs/adr/README.md)
- [Architecture overview](docs/architecture/overview.md)
- [Decisions log](docs/decisions.md)
- [CI/CD](docs/ci-cd.md)
- [Azure setup runbook](docs/runbooks/azure-setup.md): owner steps before the first deploy
- [Azure teardown runbook](docs/runbooks/azure-teardown.md): owner steps to remove the Phase 5 environment
- Security updates: [monthly .NET servicing routine](docs/runbooks/security-updates.md) (SDK, runtime packages, pins,
  base image digest, vulnerable-package guard)
- Operations (VPS): [VPS deploy runbook](docs/runbooks/vps-deploy.md) (deploy, rollback, troubleshooting) and the
  [`marcosoria-infra` runbooks](https://github.com/marco-soria/marcosoria-infra/tree/main/docs/runbooks) (server,
  backups, monitoring, monthly maintenance)
- [Git workflow](docs/git-workflow.md)
- [Development environment](docs/dev-environment.md): prerequisites, shells, the local model, pinned packages,
  closing a session, resetting the dev database
- [Manual smoke checklist](docs/testing/manual-smoke.md): local, Azure and VPS
