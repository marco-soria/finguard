# CI/CD

## CI today (`.github/workflows/ci.yml`)
Runs on every push to `main` and on every pull request. Superseded runs are cancelled. The token is read-only.

| Job | What it does | When it runs |
| --- | --- | --- |
| `hygiene` | Fails if `package-lock.json`, `yarn.lock` or `npm-shrinkwrap.json` is tracked (pnpm only). | Always |
| `detect` | Sets `dotnet` (a `.sln`/`.slnx` is tracked) and `frontend` (`src/frontend/finguard-web/package.json` exists). | Always |
| `backend` | `dotnet restore`, `format --verify-no-changes` (D-24), `build -c Release`, `test`, with the SDK from `global.json`. | `dotnet == 'true'` |
| `frontend` | pnpm (version from `packageManager`), Node from `.node-version`, `install --frozen-lockfile`, lint, test, build. | `frontend == 'true'` |
| `ci-gate` | Fails if any job failed or was cancelled; skipped jobs are fine. | Always |

`ci-gate` is the only status check to require in branch protection. Since Brief #2 (solution) and Brief #3 (Angular app)
both `backend` and `frontend` are active.

Dependabot (`.github/dependabot.yml`) opens weekly grouped minor/patch updates for NuGet, GitHub Actions and the web app
(`npm` ecosystem, which reads `pnpm-lock.yaml`). Web app majors of Angular, angular-eslint and TypeScript are ignored
(they go through `ng update`), and a 3-day cooldown keeps PRs past pnpm 11's `minimumReleaseAge` (D-46, R-12).

## Images and VPS deploy (`.github/workflows/images.yml`)
After CI succeeds for a push to `main`, the `images` job builds, smoke-tests and pushes both images (full-SHA tag and
`main`). The `deploy` job then deploys to the VPS through Tailscale and Dokploy and verifies the live SHA, gated by the
environment variable `DEPLOY_ENABLED` and the head of `main` (D-504, D-509). Details and rollback:
`docs/runbooks/vps-deploy.md`.

## CD (`.github/workflows/cd.yml`)
A manual deploy of the Api to Azure Container Apps (ADR-0017). One-time setup: `docs/runbooks/azure-setup.md`.

- **Trigger**: `workflow_dispatch` only. Nothing deploys on push during Phase 5 (D-349).
- **Switch (D-443)**: the first job, `guard`, fails unless the repository variable `AZURE_DEPLOY_ENABLED` is exactly
  `true`; `deploy` needs it. `guard` has no environment and no `id-token` permission. Since the Phase 5 teardown the
  variable is `false`; re-enabling: `docs/runbooks/azure-setup.md`. Cases: `scripts/check-deploy-enabled.test.sh` (CI `infra`).
- **Environment**: `production`, with the owner as required reviewer and `main` as the only deployment branch.
- **Concurrency**: group `cd-production`. A second run waits; it never cancels a running deploy.
- **Permissions**: `contents: read`, `id-token: write` (OIDC). No secrets: the environment holds identifiers only.

| Step | What it does |
| --- | --- |
| Checkout, .NET SDK | SDK from `global.json` |
| Aspire CLI | `dotnet tool install --global Aspire.Cli --version 17.0.0` (pinned in `ASPIRE_CLI_VERSION`) |
| Azure sign-in | `azure/login@v3` with `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` (workload identity federation) |
| Entra variables | Fails before deploying when `ENTRA_TENANT_ID`, `ENTRA_TENANT_SUBDOMAIN` or `ENTRA_API_CLIENT_ID` is not set (names only, never values) |
| Deploy | `aspire deploy --apphost src/backend/FinGuard.AppHost/FinGuard.AppHost.csproj --environment production --non-interactive` |
| Smoke | Reads the `api` container app's ingress FQDN, polls `GET /health` for up to five minutes, prints the URL in the job summary |
| Smoke 401 | `GET /api/v1/tenancy/me` without a token and with a garbage bearer token must both answer `401` (ADR-0018) |

The deploy step passes Aspire's Azure settings as environment variables:

| Variable | Value |
| --- | --- |
| `Azure__SubscriptionId` | `vars.AZURE_SUBSCRIPTION_ID` |
| `Azure__TenantId` | `vars.AZURE_TENANT_ID` |
| `Azure__Location` | `vars.AZURE_LOCATION` (`centralus`) |
| `Azure__ResourceGroup` | `vars.AZURE_RESOURCE_GROUP` (`rg-finguard-prod-cus`) |
| `Azure__AllowResourceGroupCreation` | `false`: the owner creates the group |
| `Azure__CredentialSource` | `AzureCli`: reuse the `azure/login` session |
| `Entra__TenantId` | `vars.ENTRA_TENANT_ID` (AppHost parameter `entra-tenant-id`, D-371) |
| `Entra__TenantSubdomain` | `vars.ENTRA_TENANT_SUBDOMAIN` (`entra-tenant-subdomain`) |
| `Entra__ApiClientId` | `vars.ENTRA_API_CLIENT_ID` (`entra-api-client-id`) |

To preview what a deploy would create without Azure, run `aspire publish` locally with placeholder `Entra__*` values
(`docs/dev-environment.md`). The Entra values are identifiers, not secrets; the setup is in `docs/runbooks/entra-setup.md`.

Lint workflow files locally with the pinned actionlint image (no npx, no pnpm dlx):
`docker run --rm -v "${PWD}:/repo" -w /repo rhysd/actionlint:1.7.12 -color`.

### Later in Phase 5
- #25: the Angular app on Static Web Apps.
- #27: a manual `teardown` workflow that deletes the resource group.
