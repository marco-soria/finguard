# ADR-0017: Azure deployment: Aspire to Container Apps, passwordless PostgreSQL, startup migrations, OIDC CD

- Status: Accepted
- Date: 2026-11-30

## Context
Phase 5 puts FinGuard on Azure at near-zero cost (ADR-0005). The AppHost already describes the system for local runs.
A second description of the infrastructure (hand-written Bicep, `azd` templates) would drift from it. Production
needs a database without stored passwords, a way to apply the four module schemas, health endpoints that Container
Apps can probe, and a deploy that runs without a person's credentials and without a client secret. Identity (Entra
External ID) arrives in Brief #24, the SPA in #25.

## Decision
1. **The AppHost is the only infrastructure source (D-349).** `aspire deploy --environment production` provisions and
   deploys from it. Azure resources are added only in publish mode (`builder.ExecutionContext.IsPublishMode`), so
   `aspire run` behaves as before. The web app and Ollama are modelled only in run mode.
2. **Resources (publish mode).**

   | Resource | Name | SKU / settings |
   | --- | --- | --- |
   | Container Apps environment | `cae-finguard-prod-cus` | Consumption workload profile, no Aspire dashboard component |
   | Container app (Api) | `api` | External ingress, min 0 / max 1 replicas (D-301), liveness `/alive`, readiness `/health` |
   | Container registry | `crfinguardprodcus` | Basic (D-355); the environment's identity gets `AcrPull` |
   | PostgreSQL flexible server | `psql-finguard-prod-cus` | Version 18, `Standard_B1ms` (Burstable), 32 GB, no high availability, Entra authentication only, database `finguard` |
   | Log Analytics workspace | `log-finguard-prod-cus` | `PerGB2018`; also the environment's log destination |
   | Application Insights | `appi-finguard-prod-cus` | Workspace-based on the workspace above |
   | Key Vault | `kv-finguard-prod-cus` | Standard, RBAC authorization, holds no secret (D-354) |
   | Managed identities | generated (`api_identity-…`, `cae_mi-…`) | User-assigned: the Api's own, and the environment's pull identity |

   Names follow CAF (D-272) through `ConfigureInfrastructure`; only the identities keep generated names.

   Amendment 2026-11-30 (D-368): every resource is in **Central US** (`centralus`, suffix `cus`). The first deploy
   to East US 2 failed with `SkuNotAvailable`: `Standard_B1ms` is not offered to this subscription there, and
   `az postgres flexible-server list-skus` lists it in Central US. One region for everything, so there is no
   cross-region database traffic. The suffix is one AppHost constant (`AzureNames.Region`). The location comes
   from the deploy settings (`AZURE_LOCATION`), not from code.
3. **Passwordless PostgreSQL (D-350, D-351).** `AddAzurePostgresFlexibleServer` with `RunAsContainer` locally, on the
   same data volume as before. The Api registers one `NpgsqlDataSource` with `AddAzureNpgsqlDataSource`. In Azure the
   connection string has no password, so the data source gets Microsoft Entra tokens for the Api's managed identity.
   Locally the container's password is used. EF Core (`UseModuleNpgsql(NpgsqlDataSource, schema)`), Dapper and
   Wolverine all use that one data source. The Api's identity is the server's Entra administrator, so it owns the
   schemas it creates and no grants are needed.
4. **Startup migrations (D-352).** The Api applies every module's migrations at startup in every environment, inside a
   PostgreSQL session advisory lock on a fixed key. Concurrent replicas run them once. `Database:MigrateOnStartup=false`
   turns this off. The development seed stays Development-only.
5. **Health endpoints (D-353).** `/health` (readiness, includes the database) and `/alive` (liveness) are mapped in every
   environment. They are anonymous, never rate limited, and the body is the status word only.
6. **Telemetry.** Application Insights' connection string reaches the Api through `WithReference`, which turns on the
   existing Azure Monitor exporter (ADR-0005). Nothing new is logged.
7. **Key Vault (D-354).** The Api gets `KeyVault__Uri` and the `Key Vault Secrets User` role. The existing
   configuration source reads the vault with the managed identity. There are no secrets to put in it today.
8. **CD (D-349).** `.github/workflows/cd.yml` runs on `workflow_dispatch` only, in the `production` environment
   (owner approval). It signs in with `azure/login` over OIDC (no client secret) and runs `aspire deploy` into the
   owner's pre-created resource group (`Azure__AllowResourceGroupCreation=false`). It ends with a smoke test that waits
   for `GET /health` = 200 and prints the Api URL. The Aspire CLI is installed as the pinned .NET tool `Aspire.Cli`.
9. **Identity (D-357, superseded by D-372).** #23 started the Api without a token authority behind a temporary switch.
   Since #24 the Api validates Entra External ID tokens: the CD passes `ENTRA_*` variables to the AppHost's `entra-*`
   parameters, and the smoke step also expects 401 for a business endpoint without a token and with a garbage token
   (ADR-0018).

## Consequences
- One model for local and Azure. `aspire publish -o <folder>` shows the generated Bicep without signing in to Azure,
  and `FinGuard.AppHost.Tests` checks the publish model in CI.
- No password exists for the database, the registry or the deploy. The GitHub environment holds identifiers only.
- Scale to zero: the first request after idle waits for a replica and for the migration check (R-58).
- Rate limits stay per replica (R-54); the one-replica cap keeps them exact.
- The generated `main.bicep` targets the subscription and declares the resource group, so deploying that file directly
  (for example `azd` or `az deployment sub create`) needs subscription-scope deployment rights. `aspire deploy` itself
  provisions each module into the existing group. The runbook adds the smallest extra role (R-57).
- Key Vault and registry names are global. Key Vault keeps a deleted vault's name for its soft-delete period. A
  redeploy after deleting the resource group within that period needs the vault purged first, or a `-01` name.
- PostgreSQL allows connections from Azure services (`AllowAllAzureIps`, generated). Entra authentication still
  applies; private networking is out of scope for Phase 5.
- Aspire sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` on container apps. FinGuard's own forwarded-headers middleware
  steps aside when it is set, so the header is processed once (D-358, ADR-0016).

## Alternatives considered
- `azd` or hand-written Bicep: another tool or a second description of the system (D-274).
- Password authentication for PostgreSQL: a secret to store and rotate.
- A migration job (`PublishAsAzureContainerAppJob`) or EF migration bundles (`Aspire.Hosting.EntityFrameworkCore`,
  preview only on 2026-11-30): ordering with the deploy and grants for a second identity. Revisit when bundles have a
  stable 17.x.
- GHCR instead of ACR: Container Apps would need pull credentials (revisit in Phase 6).
