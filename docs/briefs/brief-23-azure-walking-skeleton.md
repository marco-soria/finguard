# Brief #23 — Azure walking skeleton: the Api on Container Apps with passwordless PostgreSQL, deployed from GitHub Actions

How to run it (Windows, PowerShell 7, from the repo root):
1. **First complete Appendix B (owner runbook)**: Azure budget, resource group, deploy identity, GitHub environment.
2. Start from an up-to-date `main` and save this file as `docs/briefs/brief-23-azure-walking-skeleton.md`.
3. Start Claude Code: `claude`
4. Prompt: `Read docs/briefs/brief-23-azure-walking-skeleton.md and execute it. Present your plan first and wait for my approval.`

| Item | Value |
| --- | --- |
| Branch | `feat/azure-walking-skeleton` |
| PR title (exact, becomes the squash commit) | `feat: deploy the Api to Azure Container Apps with passwordless PostgreSQL from GitHub Actions` |
| Phase | Phase 5, first brief. Plan: **#23 walking skeleton**, #24 identity (Entra External ID, tenant provisioning), #25 SPA on Static Web Apps, custom domains, CORS and security headers, #26 Azure AI Foundry narrator, telemetry and final screenshots, #27 video support, teardown and Phase 6 handover |

---

## Goal
One manual GitHub Actions run (`workflow_dispatch`, `production` environment with approval) signs in to Azure with
OIDC and runs `aspire deploy`, which provisions and deploys from the AppHost: a Container Apps environment, the Api as
a container app, Azure Database for PostgreSQL flexible server (Microsoft Entra authentication, no passwords), Log
Analytics with Application Insights, a container registry and Key Vault. The Api applies the module migrations at
startup under a database lock, exposes `/health` and `/alive` anonymously, and sends telemetry to Application
Insights. Local development (`aspire run`, `dev-session.ps1`) behaves exactly as today.

Business endpoints answer 401 in Azure until #24 brings Entra External ID: that is expected for the skeleton.

## Context
- Read first and treat as binding: `AGENTS.md`, `CLAUDE.md`, `.claude/rules/backend-vsa.md`, `.claude/rules/testing.md`,
  `docs/decisions.md` (newest delta: session 36, Brief #22 executed), ADR-0003, ADR-0004, ADR-0005, ADR-0007, ADR-0016.
- AppHost today: `AddPostgres("postgres").WithDataVolume()` + `AddDatabase("finguard")`, the Api project with
  `WithReference(database)`, optional Ollama (`FinGuard:Ai:Enabled`), the web app through `AddJavaScriptApp`.
- Api today: `builder.AddNpgsqlDataSource("finguard")` (Aspire.Npgsql); Wolverine persists through the container's
  data source (`PersistMessagesWithPostgresqlUsingDataSourceFromContainer`, schema `wolverine`); the four module
  DbContexts call `UseModuleNpgsql(connectionString, schema)` with the **connection string**, so they would not get
  Entra tokens. Migrations and the development seed run only in Development (`Program.cs`).
- `MapDefaultEndpoints` maps `/health` and `/alive` **only in Development** (template default): Container Apps probes
  need them in every environment.
- ADR-0005 seams already exist: Key Vault configuration source when `KeyVault:Uri` is set (`DefaultAzureCredential`),
  Azure Monitor exporter when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set, configurable JWT authority.
- `cd.yml` is a placeholder (`workflow_dispatch`, echo). `ci.yml` runs build and tests on PRs.
- Planning decisions D-271 to D-280 (region East US 2, CAF names, Aspire-generated Bicep, deploy from GitHub Actions,
  destroy the resource group after the videos) apply. The owner's subscription has about ten months of 12-month free
  services left (D-280).
- Facts checked on 2026-11-30 (re-verify in preflight; stop and report if any is wrong):
  - `aspire deploy` provisions Azure with Bicep, pushes images to Azure Container Registry and deploys to Container
    Apps; in GitHub Actions the documented sign-in is `azure/login` with OIDC (workload identity federation), and the
    workflow passes the Azure settings and AppHost parameters to the deploy step (aspire.dev "Deploy to Azure",
    "CI/CD overview").
  - `AddAzurePostgresFlexibleServer` defaults to Microsoft Entra ID authentication with password authentication
    disabled, SKU `Standard_B1ms`, 32 GB storage, version 16 (override to 18; PostgreSQL 18 is GA on flexible server).
  - The Azure Npgsql client integration (`Aspire.Azure.Npgsql`, `AddAzureNpgsqlDataSource`) uses Entra ID when the
    connection string has no user name and password, and the password otherwise, so one code path serves Azure and the
    local container.
  - `PublishAsAzureContainerAppJob` is stable since Aspire 13.4; `AddEFMigrations` / migration bundles exist in
    `Aspire.Hosting.EntityFrameworkCore` (check whether a stable 17.x exists; see the migrations decision).

## Decisions taken for this brief (Appendix A has the full delta)
| Topic | Decision | Rejected |
| --- | --- | --- |
| Deploy path | `aspire deploy --environment production` from GitHub Actions, AppHost as the single source of infrastructure (D-274). The AppHost adds an Azure Container Apps environment and Azure resources only in publish mode; run mode is unchanged | `azd` (another tool and file layout); hand-written Bicep |
| Database | `AddAzurePostgresFlexibleServer("postgres")` with `.RunAsContainer(...)` for local runs, **reusing the existing local data volume name** so development data survives; version 18, `Standard_B1ms`, 32 GB, no high availability, Entra authentication only. Database `finguard` | Password authentication (a secret to store and rotate); a separate server per module |
| Passwordless client | Api switches to `AddAzureNpgsqlDataSource("finguard")`; `UseModuleNpgsql` takes the registered `NpgsqlDataSource` instead of a connection string, so EF, Dapper and Wolverine all use one data source (Entra tokens in Azure, password locally). Design-time factories keep the placeholder | Per-DbContext connection strings (no Entra tokens) |
| Migrations | The Api applies every module's migrations at startup **in all environments**, wrapped in a PostgreSQL advisory lock (`pg_advisory_lock` on a fixed key) so concurrent replicas run them once; Wolverine builds its own schema as today. The development seed stays Development-only. Option `Database:MigrateOnStartup` (default true) to turn it off later. Same identity owns the schema, so no grants are needed | A migration job started by CD (ordering with `aspire deploy` and grants for a second identity); `AddEFMigrations` bundles (adopt later if a stable 17.x exists and the four-context setup fits; record what preflight found) |
| Health | `/health` (readiness, includes the database) and `/alive` (liveness) in every environment, anonymous, rate-limit exempt, minimal response body (status only, no check details or exceptions outside Development). Container app probes use them | Keeping the template's Development-only mapping |
| Telemetry | `AddAzureApplicationInsights` with a Log Analytics workspace; the Api gets the connection string; existing Azure Monitor exporter switch (ADR-0005). No change to what is logged | |
| Key Vault | Provisioned and referenced; the Api receives `KeyVault:Uri` and the existing configuration source reads it with its managed identity. **It holds no secret in this brief**: everything is passwordless. Kept because later briefs may need it and it documents the approach | Skipping it (locked decision lists Key Vault) |
| Registry | Azure Container Registry Basic, created by the Container Apps environment | GHCR (needs pull credentials in Container Apps; revisit in Phase 6) |
| Scale | Api min replicas 0, max 1 (D-301; rate limits are per replica, R-54). Cold start accepted (R-33) | |
| Names | CAF names from D-272 where Aspire lets them be set (`ConfigureInfrastructure` or naming options): `cae-finguard-prod-eus2`, `ca`/app `api`, `psql-finguard-prod-eus2`, `kv-finguard-prod-eus2` (add `-01` if taken), `log-`/`appi-finguard-prod-eus2`, registry `crfinguardprodeus2`. Where Aspire generates names, accept them and list them in the report | Fighting the generator for every resource |
| CD workflow | `cd.yml`: `workflow_dispatch` only, `environment: production` (owner approval), `permissions: id-token: write, contents: read`; steps: checkout, .NET SDK from `global.json`, Aspire CLI (documented install, pinned), `azure/login` (OIDC, client/tenant/subscription from the environment), `aspire deploy --environment production` with location and resource group from environment variables, then a smoke step that waits for `GET /health` = 200 and prints the Api URL. Concurrency group so two deploys never overlap | Deploy on every push to `main` (cost and surprise deploys during Phase 5) |
| Environment | Api runs with `ASPNETCORE_ENVIRONMENT=Production`: dev token endpoint, docs and seed are off; forwarded headers on (D-316, ingress is the only path); business endpoints answer 401 until #24 | |

## Environment rules
- AGENTS.md "Closing a work session" as usual. Local verification uses `-StartAspire` (AI off).
- **Claude Code never runs `aspire deploy`, never signs in to Azure and never creates or deletes Azure resources.**
  It may run `aspire publish -o <temp folder>` locally to inspect the generated Bicep (no Azure sign-in needed for
  publish; if it asks for one, stop and report). The owner runs the CD workflow after the merge.
- No secret, connection string, subscription id, tenant id or client id in the repo. Values come from the GitHub
  `production` environment (Appendix B).
- Never push, never open PRs, never change GitHub settings.
- Pinned-package check in the plan (R-45, R-51). New packages (Azure hosting integrations, `Aspire.Azure.Npgsql`):
  stable versions only, aligned with `AspireVersion`; if one has no stable 17.x, stop and report (same pattern as R-45).
- `docs/decisions.md` append-only; planning IDs in Appendix A start after D-347.

## Preflight
```powershell
git switch main; git pull --ff-only
git switch -c feat/azure-walking-skeleton
scripts/dev-session.ps1 -Snapshot
dotnet build FinGuard.slnx -c Release; dotnet test --no-build -c Release      # baseline 675
```
Frontend baselines: Vitest 172, E2E 15. Verify the facts in Context on aspire.dev / Microsoft Learn / NuGet and report:
the package list with versions, the exact `aspire deploy` parameters and environment variable names for CI, how the
resource group is selected or created (does the deploy identity need subscription scope, or is a pre-created resource
group with Contributor + Role Based Access Control Administrator enough?), and how to set the CAF names.

## Tasks
1. **Data source and migrations**: `AddAzureNpgsqlDataSource`; `UseModuleNpgsql(NpgsqlDataSource, schema)`; startup
   migrations under the advisory lock in all environments; seed stays Development-only. Local run unchanged.
2. **Health endpoints** in every environment as decided.
3. **AppHost publish model**: Container Apps environment, Azure PostgreSQL (`RunAsContainer` locally, same volume),
   Application Insights with Log Analytics, Key Vault, Api container app settings (min 0 / max 1, probes, environment
   `Production`). Ollama and the web app stay run-mode only in this brief (the SPA moves to Static Web Apps in #25;
   exclude it from publish with the documented API and say how).
4. **Generated Bicep review**: `aspire publish` to a temp folder; summarise the resources, names, SKUs and role
   assignments in the report (do not commit the output).
5. **CD workflow** as decided; README badge optional.
6. **Docs**: ADR-0017 "Azure deployment: Aspire to Container Apps, passwordless PostgreSQL, startup migrations, OIDC CD"
   (+ README index); `docs/runbooks/azure-setup.md` with Appendix B as written steps (the owner's runbook, kept in
   the repo); `docs/ci-cd.md` (CD section); `README.md` (Azure section: what is deployed, cost notes, that business
   endpoints need #24); `docs/dev-environment.md` (no local change, mention the publish inspection command).
   `.claude/rules/backend-vsa.md` + `.mdc`: DbContexts use the shared data source; never a connection string in code.

## Tests that prove it
- Unit/integration: the module DbContexts resolve from the shared `NpgsqlDataSource` (integration test opens each and
  queries `__ef_migrations_history`); startup migration runs once when two hosts start concurrently against the same
  Testcontainers database (both healthy, history rows once, no error); `Database:MigrateOnStartup=false` skips them.
- Health: in a `Production`-environment host, `/health` and `/alive` answer 200 anonymously with a status-only body;
  `/health` answers 503 when the database is unreachable; never rate limited (existing test extended).
- Production surface: in `Production`, `/dev/token`, `/openapi/v1.json` and `/scalar` are not served (existing D-310
  test) and a business endpoint without a token answers 401.
- Architecture: no module calls `UseNpgsql` with a string; only `BuildingBlocks` configures Npgsql.
- AppHost: a test (Aspire testing builder in publish mode, if supported; otherwise a manifest/publish inspection test)
  asserts the Api references the Azure PostgreSQL database, Application Insights and Key Vault, and has min replicas 0.
  If publish-mode testing is not supported, document the manual `aspire publish` check instead.
- Existing suites green; E2E twice locally (no behaviour change expected).
- Owner, after merge: run the CD workflow; it ends with `/health` = 200; Application Insights shows the requests
  (manual-smoke additions below).

## Acceptance criteria
- `dotnet build FinGuard.slnx -c Release` (0 warnings), `dotnet format --verify-no-changes`, `dotnet test -c Release` green.
- Frontend gates green; `-StartAspire` works with existing local data; `pnpm e2e` green twice; Aspire stopped;
  Close-out with "Still running: none".
- `aspire publish` output reviewed and summarised; `cd.yml` passes `actionlint` (or the repo's workflow lint, if any).
- `docs/testing/manual-smoke.md` gains an "Azure" column or section: health 200, 401 on business endpoints, telemetry
  visible, no secrets in configuration.

## Out of scope
Identity and tenant provisioning (#24); the SPA in Azure, custom domains, CORS and security headers (#25); Azure AI
Foundry (#26); teardown workflow and Phase 6 (#27); deploy on push; private networking; scaling beyond one replica.

## Commit plan
1. `refactor: share one Npgsql data source across EF, Dapper and Wolverine`
2. `feat: apply module migrations at startup under a database lock`
3. `feat: expose health endpoints outside Development`
4. `feat: model the Azure deployment in the AppHost`
5. `ci: deploy to Azure from GitHub Actions with OIDC`
6. `docs: add ADR-0017 and the Azure setup runbook`

## Pull request
- **Title (exact):** `feat: deploy the Api to Azure Container Apps with passwordless PostgreSQL from GitHub Actions`
- **Body:** `.git/finguard-pr-body.md`; Summary lists the resources, the passwordless approach, the startup migrations
  and the owner steps after merge (run CD, check health and Application Insights).
- Close-out block with:
  `git push -u origin feat/azure-walking-skeleton` and
  `gh pr create --base main --head feat/azure-walking-skeleton --title "feat: deploy the Api to Azure Container Apps with passwordless PostgreSQL from GitHub Actions" --body-file .git/finguard-pr-body.md`.

## Report back
Plan first (verified versions, deploy parameters, resource-group scope answer, naming approach); wait for approval. At
the end: the generated-resource summary, test counts, two local E2E runs, the execution delta, the Close-out block
and the exact owner steps to run the first deploy.

---

## Appendix A — Decisions delta (session 37: Phase 5 kickoff and Brief #23 planning)

| ID | Decision | Notes |
| --- | --- | --- |
| D-348 | Phase 5 plan: #23 walking skeleton, #24 identity, #25 SPA + domains + CORS + headers, #26 Foundry + telemetry + screenshots, #27 video support, teardown, Phase 6 handover | |
| D-349 | Deploy with `aspire deploy` from a manual GitHub Actions workflow (`production` environment with approval, OIDC); no deploy on push during Phase 5 | D-274 |
| D-350 | Azure PostgreSQL flexible server 18, `Standard_B1ms`, 32 GB, Entra authentication only; locally the same resource runs as a container on the existing volume | |
| D-351 | One shared `NpgsqlDataSource` (Azure Npgsql client) for EF, Dapper and Wolverine; module DbContexts never take a connection string | Enables Entra tokens |
| D-352 | Migrations at Api startup in every environment under a PostgreSQL advisory lock; `Database:MigrateOnStartup` switch; seed Development-only | Migration job or bundles revisited if needed |
| D-353 | `/health` and `/alive` in every environment, anonymous, rate-limit exempt, status-only bodies outside Development | |
| D-354 | Key Vault provisioned and wired as a configuration source but holds no secret (passwordless design) | |
| D-355 | ACR Basic for images in Phase 5; GHCR reconsidered in Phase 6 | |
| D-356 | Deploy identity: Entra app registration `finguard-github-deploy` with a GitHub OIDC federated credential for environment `production`, scoped to the resource group (Contributor + Role Based Access Control Administrator) unless preflight shows subscription scope is required | Appendix B |

### Risks
- **R-57 Deploy scope.** If `aspire deploy` needs subscription-level rights to create or deploy into the resource
  group, the deploy identity gets more than resource-group scope; preflight answers it and the runbook is adjusted.
- **R-58 Cold start plus startup migrations.** The first request after scale-to-zero waits for the container and
  for the migration check (no-op when current). Accepted; minimum one replica while recording (D-301).

### Next step
Owner completes Appendix B, Claude Code executes #23, owner merges and runs the CD workflow. Then Brief #24 with the
Entra External ID runbook.

---

## Appendix B — Owner runbook before Brief #23 (Azure portal and GitHub, about 30 minutes)

Do these in order. Nothing here costs money by itself. Write down the three ids from step 4.

1. **Check free services.** Azure portal → search "Free services". Confirm "Azure Database for PostgreSQL flexible
   server" (B1MS, 750 hours) appears with hours left. If it does not, tell the planning chat before continuing (the
   database would cost money every hour it runs).
2. **Budget.** Portal → Cost Management → Budgets → Add. Scope: your subscription. Name `budget-finguard-monthly`,
   reset monthly, amount 10 USD. Alerts: 50 % actual (5 USD) and 100 % actual (10 USD) to your email.
3. **Resource group.** Portal → Resource groups → Create. Name `rg-finguard-prod-eus2`, region **East US 2**. Tags:
   `workload=finguard`, `env=prod`, `owner=marco-soria`, `managedBy=aspire`.
4. **Deploy identity (app registration).** Portal → Microsoft Entra ID (your normal directory, not an external
   tenant) → App registrations → New registration. Name `finguard-github-deploy`, single tenant, no redirect URI.
   From its Overview copy: **Application (client) ID**, **Directory (tenant) ID**. From Subscriptions copy your
   **Subscription ID**.
5. **Federated credential.** In `finguard-github-deploy` → Certificates & secrets → Federated credentials → Add →
   scenario "GitHub Actions deploying Azure resources". Organization `marco-soria`, repository `finguard`, entity type
   **Environment**, environment name `production`, credential name `github-production`. Audience stays
   `api://AzureADTokenExchange`. (No client secret is ever created.)
6. **Role assignments on the resource group.** `rg-finguard-prod-eus2` → Access control (IAM) → Add role assignment:
   - **Contributor** → members: `finguard-github-deploy`.
   - **Role Based Access Control Administrator** → members: `finguard-github-deploy`; on the conditions page choose
     the option that allows assigning roles to service principals/managed identities only (Aspire creates role
     assignments for the Api's managed identity).
   If Claude Code's preflight says subscription scope is required, repeat these two at subscription level and tell
   the planning chat (R-57).
7. **Resource providers.** Subscription → Settings → Resource providers → make sure these are **Registered**:
   `Microsoft.App`, `Microsoft.ContainerRegistry`, `Microsoft.DBforPostgreSQL`, `Microsoft.OperationalInsights`,
   `Microsoft.Insights`, `Microsoft.KeyVault`, `Microsoft.ManagedIdentity`. Register any that is not.
8. **GitHub environment.** Repo → Settings → Environments → New environment `production`. Required reviewers: you.
   Deployment branches: `main` only. Environment **variables** (not secrets; these are identifiers, not credentials):
   `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` (from step 4), `AZURE_LOCATION=eastus2`,
   `AZURE_RESOURCE_GROUP=rg-finguard-prod-eus2`. If Claude Code's workflow names them differently, follow the workflow.
9. **Tell the planning chat** "runbook done", or report the step that failed.

After #23 is merged, the owner runs: GitHub → Actions → CD → Run workflow → approve the `production` deployment. The
first run takes several minutes (server creation). Expected result: the workflow ends with the Api URL and
`/health` = 200.
