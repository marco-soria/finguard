# Phase 6 handover

State of FinGuard at the end of Phase 5 (December 2026), for the Phase 6 brief: FinGuard and VestAlign deployed
together on one VPS ([ADR-0021](adr/0021-phase-6-joint-vps-deployment.md)). Nothing of Phase 6 is built yet.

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

## What is open
| Topic | State | Where |
| --- | --- | --- |
| AI provider without Azure | Undecided: Ollama on the VPS (CPU, small model), a hosted API with a key, or template only. The model never computes amounts or decides compliance (ADR-0014) | ADR-0006, ADR-0015, ADR-0020 |
| Model call missing from the upload trace | In Azure the model call did not appear in the upload's end-to-end trace (the workbook showed it). Check with the Phase 6 telemetry | R-67 |
| Aspire Docker Compose publisher | `Aspire.Hosting.Docker` 17.0.1 is stable on NuGet (checked 2026-12-04). Align it with the AppHost's Aspire 17 version and check what it generates (proxy, PostgreSQL, the web app) before relying on it | ADR-0021, D-277 |
| Pinned packages | Stable `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` 17.0.1 and `CommunityToolkit.Aspire.OllamaSharp` 17.0.0 exist; check their `Microsoft.Extensions.*` 11 dependencies first | R-45, R-51, R-68 |
| Images | GHCR, built by GitHub Actions; workflow not written. The Azure CD uses `aspire deploy` and ACR | ADR-0021, D-355 |
| Tooling | Deployment panel, proxy, VPS provider and size, backups, telemetry backend: chosen in the Phase 6 brief with current docs | ADR-0021 |
| Rate limits | Counters are in memory per replica; fine for one replica on one VPS | ADR-0016 |
