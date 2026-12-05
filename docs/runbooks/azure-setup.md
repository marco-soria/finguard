# Azure setup runbook (owner, about 30 minutes)

> **Archived; reproducible.** The Phase 5 environment was torn down in December 2026 with
> [azure-teardown.md](azure-teardown.md) (D-444); the Azure version is the release `v1.0.0-azure`. The steps below
> still recreate it. The CD refuses to run until you re-enable it: see "Re-enabling the Azure deploy" at the end.

One-time setup before the first deploy (ADR-0017). Done in the Azure portal and on GitHub. Nothing here costs money
by itself. Agents never run these steps, never sign in to Azure and never run `aspire deploy`.

Write down the three ids from step 4: you need them in step 9.

## 0. Check the PostgreSQL SKU in the region
Before you choose a region, run this in Azure Cloud Shell (or a signed-in `az`):
```
az postgres flexible-server list-skus --location <region> --output table
```
Confirm that `Standard_B1ms` is listed. If it is not, pick another region. A SKU can be missing for one subscription
even where the region offers it in general.

Lesson (D-368): East US 2 was the first choice, and the first deploy failed with `SkuNotAvailable` because
`Standard_B1ms` was not offered to this subscription there. Every resource now lives in **Central US**. To change
region, change `AZURE_LOCATION`, the resource group, and the `AzureNames.Region` suffix in
`src/backend/FinGuard.AppHost/AppHost.cs` together.

## 1. Check free services
Azure portal: search "Free services". Confirm that "Azure Database for PostgreSQL flexible server" (B1MS, 750 hours)
is listed with hours left. If it is not, stop: the database would cost money every hour it runs.

## 2. Budget
Portal: Cost Management, then Budgets, then Add.
- Scope: your subscription.
- Name: `budget-finguard-monthly`.
- Reset: monthly. Amount: 10 USD.
- Alerts: 50 % actual (5 USD) and 100 % actual (10 USD), sent to your email.

## 3. Resource group
Portal: Resource groups, then Create.
- Name: `rg-finguard-prod-cus`.
- Region: **Central US**.
- Tags: `workload=finguard`, `env=prod`, `owner=marco-soria`, `managedBy=aspire`.

The deploy never creates a resource group (`Azure__AllowResourceGroupCreation=false` in `cd.yml`).

## 4. Deploy identity (app registration)
Portal: Microsoft Entra ID (your normal directory, not an external tenant), then App registrations, then New
registration.
- Name: `finguard-github-deploy`.
- Single tenant. No redirect URI.

Copy these three ids:
- From the app's Overview: **Application (client) ID** and **Directory (tenant) ID**.
- From Subscriptions: your **Subscription ID**.

## 5. Federated credential
In `finguard-github-deploy`: Certificates & secrets, then Federated credentials, then Add.
- Scenario: "GitHub Actions deploying Azure resources".
- Organization `marco-soria`, repository `finguard`.
- Entity type **Environment**, environment name `production`.
- Credential name: `github-production`.
- Audience: keep `api://AzureADTokenExchange`.

No client secret is ever created.

## 6. Role assignments on the resource group
`rg-finguard-prod-cus`: Access control (IAM), then Add role assignment. Add two assignments:
- **Contributor**. Member: `finguard-github-deploy`.
- **Role Based Access Control Administrator**. Member: `finguard-github-deploy`. On the conditions page, choose the
  option that allows assigning roles to service principals and managed identities only. Aspire assigns roles to two
  managed identities: `AcrPull` on the registry and `Key Vault Secrets User` on the vault.

## 7. Subscription-scope deployment role (R-57, before the first deploy)
The Bicep that Aspire generates (`main.bicep`) targets the subscription and declares the resource group. A deployment
at that scope needs `Microsoft.Resources/deployments/write` on the subscription, which the resource-group roles above
do not grant.

`aspire deploy` provisions each module straight into the existing group. Its code points that way, but no Azure run
has confirmed it yet. Until a run confirms it, give the deploy identity this one narrow role at subscription scope.

1. Subscription: Access control (IAM), then Add, then **Add custom role**.
2. Basics: name `FinGuard Subscription Deployments`. Baseline permissions: start from scratch.
3. JSON tab: replace the `permissions` and `assignableScopes` with the following. Replace `<subscription-id>` with your id.
   ```json
   "assignableScopes": [ "/subscriptions/<subscription-id>" ],
   "permissions": [
     {
       "actions": [
         "Microsoft.Resources/deployments/*",
         "Microsoft.Resources/subscriptions/read",
         "Microsoft.Resources/subscriptions/resourceGroups/read"
       ],
       "notActions": [],
       "dataActions": [],
       "notDataActions": []
     }
   ]
   ```
4. Review and create.
5. Subscription: Access control (IAM), then Add role assignment. Role: `FinGuard Subscription Deployments`. Member:
   `finguard-github-deploy`. Scope: the subscription.

This role creates and reads deployment records only. It grants no right to create, change or delete resources
outside `rg-finguard-prod-cus`: those actions still need Contributor, which exists only on the resource group.

After the first successful deploy you may test without it. Remove the assignment and run CD again. If the run still
succeeds, `aspire deploy` does not need the role: delete the assignment and the custom role, and record it in
`docs/decisions.md`.

## 8. Resource providers
Subscription: Settings, then Resource providers. Make sure these are **Registered**, and register any that is not:
`Microsoft.App`, `Microsoft.ContainerRegistry`, `Microsoft.DBforPostgreSQL`, `Microsoft.OperationalInsights`,
`Microsoft.Insights`, `Microsoft.KeyVault`, `Microsoft.ManagedIdentity`, `Microsoft.Web` (Static Web Apps, ADR-0019).

## 9. GitHub environment
Repo: Settings, then Environments, then New environment `production`.
- Required reviewers: you.
- Deployment branches: `main` only.
- Environment **variables** (not secrets: these are identifiers, not credentials):

  | Variable | Value |
  | --- | --- |
  | `AZURE_CLIENT_ID` | Application (client) ID from step 4 |
  | `AZURE_TENANT_ID` | Directory (tenant) ID from step 4 |
  | `AZURE_SUBSCRIPTION_ID` | Subscription ID from step 4 |
  | `AZURE_LOCATION` | `centralus` |
  | `AZURE_RESOURCE_GROUP` | `rg-finguard-prod-cus` |
  | `SPA_ORIGINS` | The web app's exact origins, comma separated, no spaces: see step 11 |

## 10. Deploy
After the deploy workflow is on `main`:
1. GitHub: Actions, then CD, then Run workflow (branch `main`).
2. Approve the `production` deployment.

The first run takes several minutes, because creating the PostgreSQL server is slow. The run ends with the Api URL
and the web app URL in the job summary, `/health` = 200, and the web app smoke test green. Then go through the Azure section of `docs/testing/manual-smoke.md`.

### If the deploy fails
- `AuthorizationFailed` on `Microsoft.Authorization/roleAssignments/write`: check step 6, in particular the RBAC
  Administrator condition.
- `AuthorizationFailed` on `Microsoft.Resources/deployments/write` at subscription scope: check step 7.
- `SkuNotAvailable` on the PostgreSQL server: check step 0 for the region in `AZURE_LOCATION`.
- A name that is already taken (`kv-finguard-prod-cus` or `crfinguardprodcus`): these names are global. Append `-01`
  to the Key Vault name (registry: `01`, no dash) in `src/backend/FinGuard.AppHost/AppHost.cs` through a PR. After
  deleting the resource group, Key Vault keeps the name for its soft-delete period. Purge the deleted vault (Key
  Vaults, then Manage deleted vaults) before deploying again.

## 11. Web app on Static Web Apps (ADR-0019)
CD creates the Free Static Web App `swa-finguard-prod-cus` from `infra/static-web-app.bicep`, uploads the build and
reads the deployment token at run time; there is no token to store. Its default hostname (`<name>.azurestaticapps.net`)
is only known after the first run.
1. **`SPA_ORIGINS`.** Environment `production`, add the variable. For the first run use only
   `https://finguard.marcosoria.dev`.
2. **First run.** Run CD (step 10). Note the default hostname in the step "Provision the Static Web App" or in the job
   summary.
3. **Both origins.** Set `SPA_ORIGINS` to `https://finguard.marcosoria.dev,https://<default-hostname>` (no spaces, no
   trailing slash) and run CD again. The Api's CORS now accepts both hosts.
4. **Entra redirect URIs (D-397).** Entra admin center, switch to the external tenant, App registrations,
   `FinGuard Web`, Authentication, Single-page application: add `https://finguard.marcosoria.dev` and
   `https://<default-hostname>`, keep `http://localhost:4200`, Save. No redirect URI goes in the runtime config: the
   web app uses its own origin.
5. **Custom domain.** Follow the separate guide "Guía DNS: finguard.marcosoria.dev en Cloudflare": a CNAME to the
   default hostname, **DNS only** (grey cloud), then Static Web App, Custom domains, Add, "Custom domain on other DNS".
   Azure issues the certificate; a proxied record breaks validation and renewal.
6. **Check.** Run A7 to A11 in `docs/testing/manual-smoke.md`.

### Check sign-in in Azure
`scripts/check-azure-signin.ps1` checks the deployed sign-in without DevTools (D-410). It runs a Playwright spec
(`src/frontend/finguard-web/e2e-azure/signin.azure.ts`) in a visible Chromium window against
`https://finguard.marcosoria.dev`, locally only, never in CI. First time on this machine, from
`src/frontend/finguard-web`: `pnpm exec playwright install chromium`.
```powershell
pwsh scripts/check-azure-signin.ps1              # all four steps; you type the email and the code
pwsh scripts/check-azure-signin.ps1 -ChecksOnly  # (a) and (b) only, headless, no account needed
```
1. **(a)** `/runtime-config.json`: no auth value contains whitespace or control characters (only the field name is
   printed on failure).
2. **(b)** "Sign in": the authorize request to `*.ciamlogin.com` asks for exactly `api://<guid>/access_as_user` next to
   `openid profile offline_access`, with no `%0d`, `%0a` or spaces inside it.
3. **(c)** The window waits up to 5 minutes while you type your email and the one-time code. The script never asks for,
   reads or stores the code; no trace, screenshot or video is recorded.
4. **(d)** Back in FinGuard: an error in the redirect prints its `AADSTS` code and description (no tokens). Otherwise
   the history or onboarding page must load and `GET /api/v1/tenancy/me` must answer `200` or
   `Tenancy.NotProvisioned`.

Each step prints PASS or FAIL. A FAIL in (a) or (b) usually means a GitHub variable with a trailing newline:
`docs/runbooks/entra-setup.md`, "Troubleshooting sign-in".

### If the web app steps fail
- "The production environment variable SPA_ORIGINS is not set" or "is not valid": fix the variable (step 11.1 or
  11.3). The same messages name an `ENTRA_*` variable with a missing value or a bad format (D-408).
- A warning "has surrounding whitespace or a line break": the deploy used the trimmed value; set the variable again
  with `gh variable set <NAME> --env production --body "<value>"`.
- `MissingSubscriptionRegistration` for `Microsoft.Web`: register the provider (step 8).
- The upload works but sign-in returns `AADSTS50011` (redirect URI mismatch): add the host to `FinGuard Web` (step 11.4).
- The browser console shows a CSP violation: the fix is a header change in
  `src/frontend/finguard-web/public/staticwebapp.config.json` (R-64), through a PR.

## 12. AI context in Azure AI Foundry (ADR-0020)
`aspire deploy` creates an Azure OpenAI account (`foundry-<suffix>`, keys disabled) with the model deployment
`narrator` (`gpt-5-mini` `2025-08-07`, Global Standard, capacity 10) and gives the Api's managed identity the role
Cognitive Services OpenAI User on it. Nothing to configure: no key, no variable.
1. **Quota.** Before the first deploy, and if CD fails on the deployment with a quota error (`InsufficientQuota`),
   check the Global Standard quota of the model in the region (`limit` must be at least 10):
   ```powershell
   az cognitiveservices usage list --location centralus --query "[?contains(name.value, 'gpt-5-mini')]" --output table
   ```
   No quota: Azure portal, Azure AI Foundry, Quota, Central US, request a small Global Standard quota for `gpt-5-mini`,
   then run CD again. (`gpt-5.4-mini` had 0 on this subscription, D-430.)
2. **Check.** Upload `valid-shares-heavy.csv` with a new cut-off date: within about 30 s the Advisory shows "Context"
   and "Written by an AI model (gpt-5-mini) ...". The step "Check the narrator model is keyless" in CD prints the
   account name and `disableLocalAuth=True` (az prints booleans capitalized; the check ignores case, D-431). It fails
   on `False`, an empty value or no account. Its cases run in CI (`bash scripts/check-model-keyless.test.sh`); to try
   it by hand: `printf 'foundry-x\tTrue\n' | bash scripts/check-model-keyless.sh` (exit 0).
3. **No context?** Read the outcome in the workbook (step 13) or in the Api's logs (`Refined advisory <id>: <outcome>`):
   - `ModelError` right after the first deploy: the role assignment can take a few minutes to apply; upload again.
   - `ModelError` that stays, with `401` on the model call in the workbook: set the Api's
     `Advisory__Foundry__TokenScope` to `https://ai.azure.com/.default` (container app, Environment variables, new
     revision), check, then make it permanent in `AppHost.cs` through a PR.
   - `RateLimited`: the deployment's capacity is the cost cap; wait a minute. Nothing retries.
   - `Timeout`: the call took more than 30 s; a cold start of the model is possible, upload again.

## 13. Telemetry workbook and recording mode
- **Workbook.** CD deploys `finguard-demo` from `infra/workbook.bicep`: Application Insights `appi-finguard-prod-cus`,
  Workbooks. "Recent uploads" lists the last uploads; paste an operation id into the parameter to follow that upload
  end to end. Every trace is kept during Phase 5 (100 % sampling, D-416). Data appears after 2 to 5 minutes.
- **Recording mode (D-417).** Run CD with `min_replicas` = `1` before recording: one Api replica stays warm, so no cold
  start on camera. It is billed while it runs (vCPU and memory seconds beyond the free grant), so run CD again with
  `0` right after recording.

## Cost notes
| Resource | Expected cost |
| --- | --- |
| PostgreSQL B1MS, 32 GB | Free for 12 months (750 hours and 32 GB per month), then billed hourly |
| Container Apps (consumption, min 0 replicas) | Within the monthly free grant at demo traffic |
| Container registry Basic | About 5 USD per month (billed daily, no free tier) |
| Log Analytics and Application Insights | Free up to 5 GB of ingestion per month |
| Key Vault | Cents: operations only, it stores nothing |
| Azure OpenAI `narrator` (Global Standard) | Per token, cents at demo traffic; capacity 10K tokens per minute is the hard cap |
| Container Apps with `min_replicas` = 1 | Billed while the warm replica runs; deploy with `0` after recording |
| Static Web Apps Free | Free: 100 GB of bandwidth per month, 2 custom domains, managed certificates |

The 10 USD budget alert covers the registry with room to spare. Delete the resource group when the videos are done
(D-280).

## Re-enabling the Azure deploy
Since the Phase 5 teardown, the first CD job (`guard`) fails with "The Azure deploy is disabled" unless the
**repository** variable `AZURE_DEPLOY_ENABLED` is exactly `true` (lowercase, no spaces; D-443). It stops before the
`production` environment, so a blocked run uses no Azure credential.
1. Run steps 0 to 9 again: the teardown removed the resource group, the deploy identity and its subscription role.
   Its federated credential, its ids and the GitHub variables `AZURE_CLIENT_ID` and `AZURE_TENANT_ID` change.
2. Check the model in step 12 is still deployable: `gpt-5-mini` `2025-08-07` retires on 2027-02-06 (ADR-0020).
3. `gh variable set AZURE_DEPLOY_ENABLED --body true`, then run CD (step 10) and step 11 (DNS and Entra redirect URIs).
4. When you are done, `gh variable set AZURE_DEPLOY_ENABLED --body false` and follow
   [azure-teardown.md](azure-teardown.md) again.

The switch has cases in `scripts/check-deploy-enabled.test.sh`, run by CI; to try it by hand:
`bash scripts/check-deploy-enabled.sh false` (exit 1) and `bash scripts/check-deploy-enabled.sh true` (exit 0).
