# Phase 6 handover

> **Closed (2026-12-09, Brief #32).** Phase 6 shipped: FinGuard runs on the VPS `ms-prod-1` next to VestAlign, behind
> Dokploy's Traefik, with its own database on a shared PostgreSQL 18, deployed from `main` by CI through Tailscale and
> Dokploy and verified by commit SHA, with daily backups to R2 and UptimeRobot on `/health` (D-502 to D-513). It is
> released as `v2.0.0-vps`. The current documentation is the README "Deployment" section,
> [runbooks/vps-deploy.md](runbooks/vps-deploy.md), [architecture/overview.md](architecture/overview.md) (deployment
> view), [vps-joint-deploy-contract.md](vps-joint-deploy-contract.md) (v5, final) and the `marcosoria-infra` runbooks.
> The text below is kept as history.

State of FinGuard at the end of Phase 5 (December 2026), for the Phase 6 brief: FinGuard and VestAlign deployed
together on one VPS ([ADR-0021](adr/0021-phase-6-joint-vps-deployment.md)). Brief #29 (December 2026) prepared the
FinGuard side: see "Ready for the VPS (Brief #29)" below.

## Where Phase 5 ended
- Release `v1.0.0-azure` marks the Azure version; the videos are linked from the README.
- The Azure environment was torn down by the owner with [runbooks/azure-teardown.md](runbooks/azure-teardown.md).
  `rg-finguard-shared-cus` and the Entra External ID tenant are kept.
- `.github/workflows/cd.yml` still deploys to Azure, but only when the repository variable `AZURE_DEPLOY_ENABLED` is
  exactly `true` (D-443). It is `false`.

## What is ready
- **One Api image, configured by environment variables** (D-230): connection string, `Authentication__Schemes__Bearer__*`,
  `Cors__AllowedOrigins`, rate limits, `Tenancy:MaxTenants`. The Api applies its migrations at startup under a
  database lock and answers `/health` and `/alive` anonymously.
- **Database**: one PostgreSQL database with one schema per module (ADR-0007); it fits "one database per app" on a
  shared server as is. The AppHost models it as an Azure flexible server that runs as a container locally;
  Phase 6 needs a plain PostgreSQL resource for the Compose output.
- **Telemetry by configuration**: `OTEL_EXPORTER_OTLP_ENDPOINT` switches the Api to the OTLP exporter
  (`FinGuard.ServiceDefaults/Extensions.cs`); Azure Monitor is used only when its connection string is set.
- **Forwarded headers** with `ForwardLimit = 1` outside Development (D-316): correct behind exactly one reverse proxy;
  verify with the Phase 6 proxy.
- **Web app**: a static build plus `runtime-config.json` written at deploy time (Entra mode, Api URL). The security
  headers live in `public/staticwebapp.config.json` (Static Web Apps format): the proxy needs an equivalent.
- **Sign-in**: Entra External ID tenant, `FinGuard Api` and `FinGuard Web` registrations kept. Phase 6 adds the new
  origin as an SPA redirect URI (keep `http://localhost:4200`).
- **AI context**: `IAdvisoryNarrator` with the template narrator always on; the model paragraph is optional and off
  when no provider is configured (ADR-0014, ADR-0015).
- **Demo data**: `samples/demo/` with expected results (D-437); no database seeding.
- **Manual checks**: `docs/testing/manual-smoke.md` is meant for the VPS too; its VPS steps are not written yet.

## Ready for the VPS (Brief #29, [ADR-0022](adr/0022-compose-deployment-shape.md))
FinGuard against the joint contract's rows 1–16 (v5): [vps-joint-deploy-contract.md](vps-joint-deploy-contract.md),
section "FinGuard status".
- **Compose output**: `aspire publish` with `Deploy:Target=compose` writes `deploy/compose/docker-compose.yaml`
  (`scripts/compose-publish.ps1`): `api` (no host port) and `web` (the only published port) on the subnet
  `10.89.0.0/24`, no database service, no dashboard. Variables: `deploy/compose/.env.example` and its README.
- **Entry container**: `src/frontend/finguard-web/Dockerfile` (nginx-unprivileged, uid 101): SPA, `/api/`, `/health`,
  `/alive` forwarding, security headers, `runtime-config.json` from `AUTH_MODE` / `ENTRA_*`. The V2 proxy only routes
  by hostname and terminates TLS.
- **Two proxies**: set `TRUSTED_PROXY_CIDR` on `web` to the shared proxy's network; empty trusts nobody. The Api trusts
  only the Compose subnet (`ForwardedHeaders__KnownNetworks`). Check per-IP rate limiting with two clients (R-69).
- **Images**: `.github/workflows/images.yml` pushes `ghcr.io/<owner>/finguard-api` and `finguard-web` (commit SHA and
  `main`) after CI succeeds for a push to `main`; `platform` input for V1 (`linux/amd64` default). Packages start private.
- **Database**: one database and one login role on the shared server; pass the Npgsql connection string as
  `FINGUARD_DB_CONNECTION_STRING`. The Api migrates at startup.
- **AI context**: precomputed offline (ADR-0023). Compose sets `Advisory__Catalog__Enabled=true`. The paragraphs come
  from the embedded `context-catalog.json`, with no model and no key on the host (`docs/runbooks/context-catalog.md`).
- **V1 deploy check: fail while the catalog is a draft.** The deploy must stop when `reviewedOn` in
  `src/backend/Modules/Advisory/FinGuard.Advisory/Features/Refinement/context-catalog.json` is `null`. The api also
  logs it at start (`Advisory context provider catalog: ... reviewed False`).
- **Checks**: `scripts/compose-smoke.ps1` (also in CI) and `docs/testing/manual-smoke.md`, section "Compose (local)".
- **Entra**: add the VPS origin (and `http://localhost:8080` for a local Compose run) as SPA redirect URIs of
  `FinGuard Web`.

## What is open
| Topic | State | Where |
| --- | --- | --- |
| AI provider without Azure | Closed (D-470): precomputed offline catalog, 50 keys, served by the `catalog` provider. Reviewed by the owner in #60 (`reviewedOn` 2026-12-08); the V1 deploy check fails while `reviewedOn` is null | ADR-0023, runbooks/context-catalog.md |
| Model call missing from the upload trace | In Azure the model call did not appear in the upload's end-to-end trace (the workbook showed it). Check with the Phase 6 telemetry | R-67 |
| Aspire Docker Compose publisher | Done: `Aspire.Hosting.Docker` 17.0.0 (aligned with the AppHost) | ADR-0022 |
| Pinned packages | `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` 17.0.1 adopted; `CommunityToolkit.Aspire.OllamaSharp` stays 13.6.1 (17.0.0 needs `Microsoft.Extensions.AI` 11) | R-68 |
| Images | Done: `images.yml` builds once, smoke-tests the exact images and publishes them to GHCR (full-SHA and `main` tags, `linux/amd64`); `/version.json` and `/api/v1/version` for the V3 deploy check | ADR-0022, D-455, D-473, D-481, D-482 |
| Forwarded headers through two proxies | nginx `real_ip` from `TRUSTED_PROXY_CIDR`; verify with two real clients through the shared proxy | R-69 |
| Tooling | Deployment panel, proxy, VPS provider and size, backups, telemetry backend: chosen in the Phase 6 brief with current docs | ADR-0021 |
| Rate limits | Counters are in memory per replica; fine for one replica on one VPS | ADR-0016 |
