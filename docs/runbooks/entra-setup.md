# Runbook: Entra External ID setup (ADR-0018)

Owner steps, about 30–40 minutes in the Entra admin center and GitHub, plus a local check. The values you write down
are identifiers, not passwords. Still, keep them out of the repo, of published screenshots and of shared
transcripts. This runbook uses placeholders only: `<tenant-id>`, `<subdomain>`, `<api-client-id>`, `<web-client-id>`.

## Part A: create the identity setup (once)

1. **Resource group for shared identity (D-378).** Azure portal: Resource groups, then Create.
   - Name `rg-finguard-shared-cus`, region Central US, tag `env=shared`.
   - The external tenant's billing link lives here, so deleting `rg-finguard-prod-cus` (Phase 5 teardown) never
     touches it.
2. **Create the external tenant.** Microsoft Entra admin center (entra.microsoft.com): Entra ID, Overview, Manage
   tenants, Create, then **External**, then "Use Azure subscription" (not the 30-day trial).
   - Tenant name `FinGuard`, domain name `finguardid` (or another free name), location United States.
   - Your subscription, resource group `rg-finguard-shared-cus`.
   - Creation can take up to 30 minutes. Write down the **tenant id** (`<tenant-id>`) and the **subdomain**
     (`<subdomain>`, the part before `.onmicrosoft.com`).
3. **Switch to the external tenant** (settings icon, Directories + subscriptions). Every step below happens there.
4. **Register the API.** App registrations, then New registration: name `FinGuard API`, accounts in this directory
   only, no redirect URI. Write down its Application (client) ID (`<api-client-id>`). Then:
   - Expose an API: Application ID URI, accept the default `api://<api-client-id>`, Save.
   - Add a scope: name `access_as_user`, who can consent "Admins only", display name "Access FinGuard as the signed-in
     user", state Enabled.
   - Manifest: set `"accessTokenAcceptedVersion": 2` (older manifests: `requestedAccessTokenVersion` under `api`),
     Save. Without v2 tokens, key retrieval fails (IDX20804).
5. **Register the web app.** App registrations, then New registration: name `FinGuard Web`, this directory only,
   platform **Single-page application**, redirect URI `http://localhost:4200`. Write down its Application (client)
   ID (`<web-client-id>`). Then:
   - API permissions: Add a permission, APIs my organization uses, `FinGuard API`, Delegated, `access_as_user`, Add.
     Then "Grant admin consent for FinGuard" and confirm the status shows Granted.
   - Authentication: no implicit grant box is ticked (MSAL uses the authorization code flow with PKCE).
6. **Email one-time passcode.** External Identities, All identity providers: confirm **Email one-time passcode** is
   enabled.
7. **User flow (D-369).** External Identities, User flows, New user flow.
   - Name `SignUpSignIn`, identity provider **Email accounts: Email one-time passcode**.
   - User attributes: **none** (leave every box unticked). Create.
   - Open the flow, then Applications, Add application, `FinGuard Web`.
8. **GitHub variables (D-371).** Repository Settings, Environments, `production`. Add these variables (variables, not
   secrets):

   | Variable | Value |
   | --- | --- |
   | `ENTRA_TENANT_ID` | `<tenant-id>` |
   | `ENTRA_TENANT_SUBDOMAIN` | `<subdomain>` |
   | `ENTRA_API_CLIENT_ID` | `<api-client-id>` |
   | `ENTRA_WEB_CLIENT_ID` | `<web-client-id>` (the web app's runtime config, D-394) |

   The CD stops before deploying when one of them is missing. The web app's redirect URIs in Azure are added in
   `docs/runbooks/azure-setup.md`, step 11.

## Part B: check Entra sign-in locally

The web app is not in Azure until Brief #25, so a real sign-in is tried on `http://localhost:4200`.

1. Put the Api's identifiers in the AppHost secret store. Each command prompts for the value, so it stays out of the
   shell history:
   ```powershell
   aspire secret set Entra:TenantId --apphost src/backend/FinGuard.AppHost/FinGuard.AppHost.csproj
   aspire secret set Entra:TenantSubdomain --apphost src/backend/FinGuard.AppHost/FinGuard.AppHost.csproj
   aspire secret set Entra:ApiClientId --apphost src/backend/FinGuard.AppHost/FinGuard.AppHost.csproj
   ```
   With `Entra:TenantId` set, the Api validates Entra tokens and the development sign-in is off.
2. Create `src/frontend/finguard-web/public/runtime-config.local.json`. It is gitignored; never commit it.
   ```json
   {
     "auth": {
       "mode": "entra",
       "clientId": "<web-client-id>",
       "authority": "https://<subdomain>.ciamlogin.com/<tenant-id>",
       "apiScope": "api://<api-client-id>/access_as_user",
       "redirectUri": "http://localhost:4200"
     }
   }
   ```
   Create it before starting Aspire: the dev server reads `public/` when it starts.
3. Start: `pwsh scripts/dev-session.ps1 -StartAspire`. Open `http://localhost:4200`.
4. Click **Sign in**, then sign up with a real email address. Enter the code from the email.
5. "Set up your organization" appears. Enter a name (for example `Compañía Andina S.A.`). The submission history opens
   and the toolbar shows the name.
6. Upload `samples/portfolios/valid-balanced.csv`: Accepted and compliant.
7. Sign out. You return to the sign-in page. Sign in again with the same email: the same organization and upload
   appear, without onboarding.
8. Stop: `pwsh scripts/dev-session.ps1 -Stop`. To go back to development sign-in, delete the secret and the file:
   ```powershell
   aspire secret delete Entra:TenantId --apphost src/backend/FinGuard.AppHost/FinGuard.AppHost.csproj
   Remove-Item src/frontend/finguard-web/public/runtime-config.local.json
   ```

### Troubleshooting sign-in

- **Sign-in completes, then every call answers 401 and the app returns to the sign-in page.** The Api rejects the
  token. Check these first:
  - `apiScope` in `runtime-config.local.json` must use the API registration's client id, not the web app's. With the
    wrong id, Entra issues a token for another audience, and the Api answers 401.
  - The Api's `Entra:ApiClientId` secret must hold the same id.

  Next, compare the token's `iss` with the metadata issuer (R-62). Open
  `https://<subdomain>.ciamlogin.com/<tenant-id>/v2.0/.well-known/openid-configuration`. Then check the token's
  `iss` in the browser's developer tools; never paste the token into a website. Also check that `aud` is
  `<api-client-id>` and that `scp` contains `access_as_user`.
- **After signing out and in again, the toolbar shows the organization but the page still shows "Sign in".** Fixed
  by D-390. MSAL had navigated back to `/login`, where the sign-in started, and the sign-in page rendered for a
  signed-in session. Now `/login` sends a signed-in session to its return URL, or to `/`. After a redirect, the app
  replaces the `#code=...` address with that path. If you see this again, check that `handleRedirectPromise` still
  gets `navigateToLoginRequestUrl: false` and that the `/login` route keeps `guestGuard`.
- **`AADSTS500011` after "Sign in", and the authorize URL's `scope` contains `%0d%0a`.** A GitHub variable has a
  trailing newline, usually from copy-paste; Entra then looks for the resource `api://<id>\r\n`. Set the variable
  again with an explicit value, then run CD:
  ```powershell
  gh variable set ENTRA_API_CLIENT_ID --env production --body "<api-client-id>"
  ```
  Since D-408 CD trims every Entra variable and `SPA_ORIGINS`, warns with the variable's name when a value had
  surrounding whitespace, and fails on a bad format. The Api and the web app refuse such values at startup. To check
  the deployed app without DevTools, run `pwsh scripts/check-azure-signin.ps1` (`docs/runbooks/azure-setup.md`,
  "Check sign-in in Azure").
- **A new user briefly sees the submission history before landing on onboarding.** Fixed by D-409: `provisionedGuard`
  asks `GET /api/v1/tenancy/me` (once per session) before the history or detail page renders and sends a user without
  an organization to `/onboarding`. A progress bar shows while it waits; in Azure the first call can take several
  seconds (scale to zero). If the flash comes back, check that `''` and `submissions/:id` keep `provisionedGuard` and
  that onboarding clears the cached `/me` before reloading.

## Part C: after the merge

1. Run the CD workflow (Actions, CD, Run workflow) and approve the `production` environment.
2. The step "Smoke test 401 without a valid token" must print `No token: 401; garbage token: 401`.
3. Run the Azure checks A1 to A6 in `docs/testing/manual-smoke.md`.
