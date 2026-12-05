# Azure teardown runbook (owner, about 20 minutes plus a check after 48 hours)

Removes the Phase 5 environment (D-444). Done by the owner in Cloudflare, the Azure portal or a signed-in `az`, and the
Entra admin center. Agents never run these steps. Placeholders in `<angle brackets>`: take the values from the portal,
never from this repository.

**Before you start**
- The release `v1.0.0-azure` exists (`gh release view v1.0.0-azure`). Delete nothing before it does.
- The CD is switched off: `gh variable get AZURE_DEPLOY_ENABLED` prints `false` (D-443). A run now fails in the `guard`
  job and cannot recreate what you delete.
- Write down the Static Web App's default hostname (`swa-finguard-prod-cus`, Overview, URL): step 1 needs it.

**Kept on purpose:** `rg-finguard-shared-cus` with the Entra External ID tenant, its app registrations (`FinGuard Api`,
`FinGuard Web`) and its users; the GitHub `production` environment and its variables; the budget
`budget-finguard-monthly`. Phase 6 reuses the sign-in (ADR-0021).

**Rollback:** there is none for deleted resources. Redeploying is [azure-setup.md](azure-setup.md) ("Re-enabling the
Azure deploy"). The database content (demo organizations and uploads) is lost; the demo files are in `samples/demo/`.

## 1. DNS first: remove the CNAME in Cloudflare
A CNAME that points to a deleted Static Web App is a dangling record: someone else could claim the hostname and serve
content under `finguard.marcosoria.dev`. Remove it while the app still exists.
1. Cloudflare, zone `marcosoria.dev`, DNS, Records.
2. Delete the `CNAME` record `finguard` (target `<default-hostname>`).
3. Check, after a few minutes:
   ```powershell
   Resolve-DnsName finguard.marcosoria.dev -Type CNAME
   ```
   Expected: `DNS name does not exist` (or no `CNAME` answer). `marcosoria.dev` itself is unchanged.

## 2. Delete the resource group
Deletes everything `aspire deploy` and CD created: Container Apps environment and `api`, PostgreSQL server, registry,
Log Analytics, Application Insights and the `finguard-demo` workbook, Key Vault, the Azure OpenAI account with
`narrator`, the Static Web App with its custom domain, the managed identities and every role assignment scoped to the
group.
1. Portal: Resource groups, `rg-finguard-prod-cus`, Delete resource group, type the name. Or:
   ```powershell
   az group delete --name rg-finguard-prod-cus --yes
   ```
2. It takes 10 to 20 minutes (PostgreSQL is the slowest). Check:
   ```powershell
   az group exists --name rg-finguard-prod-cus
   ```
   Expected: `false`.
3. Check the shared group is still there: `az group exists --name rg-finguard-shared-cus` prints `true`.

## 3. Purge the soft-deleted Key Vault and Azure OpenAI account
Both stay soft-deleted after step 2. They cost nothing, but they reserve their names, and a soft-deleted vault blocks a
redeploy with the same name.
1. Key Vault:
   ```powershell
   az keyvault list-deleted --resource-type vault --query "[].name" --output tsv
   az keyvault purge --name kv-finguard-prod-cus --location centralus
   ```
   Expected: the first command lists `kv-finguard-prod-cus`; after the purge it lists nothing. If the purge fails
   because purge protection is on, wait for the retention period to end: the vault is then removed by Azure.
2. Azure OpenAI account (`foundry-<suffix>`):
   ```powershell
   az cognitiveservices account list-deleted --query "[].{name:name, location:location}" --output table
   az cognitiveservices account purge --name <foundry-account-name> --resource-group rg-finguard-prod-cus --location centralus
   ```
   Expected: after the purge, `list-deleted` no longer shows the account.

## 4. Remove the deploy identity and its subscription role
In your normal directory (not the external tenant).
1. Subscription, Access control (IAM), Role assignments: remove the assignment of `FinGuard Subscription Deployments`
   to `finguard-github-deploy` (azure-setup.md step 7). Or:
   ```powershell
   az role assignment list --scope /subscriptions/<subscription-id> --role "FinGuard Subscription Deployments" --query "[].id" --output tsv
   az role assignment delete --ids <assignment-id>
   ```
2. Subscription, Access control (IAM), Roles: delete the custom role `FinGuard Subscription Deployments`. Or:
   `az role definition delete --name "FinGuard Subscription Deployments" --scope /subscriptions/<subscription-id>`
3. Microsoft Entra ID, App registrations, `finguard-github-deploy`, Delete. Its federated credential
   `github-production` goes with it. Then Deleted applications: delete it permanently (optional; it is purged after
   30 days anyway).
4. Check: `az ad app list --display-name finguard-github-deploy --query "[].appId" --output tsv` prints nothing, and
   `az role definition list --custom-role-only true --query "[].roleName" --output tsv` does not list the role.

The GitHub variables `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID` now point to nothing. Keep them:
they are identifiers, not credentials, and a redeploy replaces them (azure-setup.md step 9).

## 5. Clean up the SPA redirect URIs in Entra
Entra admin center, switch to the external tenant, App registrations, `FinGuard Web`, Authentication, Single-page
application.
1. Remove `https://finguard.marcosoria.dev` and `https://<default-hostname>`.
2. Keep `http://localhost:4200` (local Entra mode, D-377). Save.
3. Check: the list shows only `http://localhost:4200`.

## 6. Check the cost after 48 hours
Azure portal, Cost Management, Cost analysis, scope: the subscription, group by resource group, last 7 days.
- Expected: daily cost of `rg-finguard-prod-cus` at zero from the day after the deletion (billing lags up to 48 hours).
- Anything else billed under the FinGuard tags (`workload=finguard`): find it in Resource graph or All resources and
  delete it.
- Keep the 10 USD budget alert until a full month shows zero.

Then record the outcome in `docs/decisions.md` (a new delta; the file is append-only).
