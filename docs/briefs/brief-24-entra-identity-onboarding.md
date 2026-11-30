# Brief #24 — Sign-in with Microsoft Entra External ID and self-service tenant onboarding

How to run it (Windows, PowerShell 7, from the repo root):
1. **First complete Appendix B (owner runbook)**: external tenant, two app registrations, user flow, GitHub variables.
2. Start from an up-to-date `main` and save this file as `docs/briefs/brief-24-entra-identity-onboarding.md`.
3. Start Claude Code: `claude`
4. Prompt: `Read docs/briefs/brief-24-entra-identity-onboarding.md and execute it. Present your plan first and wait for my approval.`

| Item | Value |
| --- | --- |
| Branch | `feat/entra-sign-in-and-onboarding` |
| PR title (exact, becomes the squash commit) | `feat: sign in with Entra External ID and onboard new organizations` |
| Phase | Phase 5, second brief (#23 walking skeleton done, **#24 identity**, #25 SPA on Static Web Apps with domains, CORS and headers, #26 Foundry, telemetry and screenshots, #27 video support and teardown) |

---

## Goal
Real users sign up and sign in with Microsoft Entra External ID (email one-time passcode). The Api validates Entra
access tokens (issuer, audience, signing keys, `access_as_user` scope). A signed-in identity with no tenant goes
through a one-step onboarding ("Organization name") that creates its tenant and user mapping; from then on the
existing tenant resolution (`iss` + `sub`, ADR-0004) works unchanged. The SPA gets an Entra auth provider behind the
existing `AuthProvider` abstraction, selected by runtime configuration; development keeps the dev token issuer and
the E2E suite stays on it. The temporary `Authentication:AllowMissingAuthority` switch (D-357) is removed.

## Context
- Read first and treat as binding: `AGENTS.md`, `CLAUDE.md`, `.claude/rules/backend-vsa.md`, `.claude/rules/frontend.md`,
  `.claude/rules/testing.md`, `docs/decisions.md` (newest delta: session 38, Central US), ADR-0004, ADR-0008 (and its
  amendment), ADR-0016, ADR-0017, `docs/runbooks/azure-setup.md`.
- Api auth today (`FinGuard.Api/DevAuth/AuthenticationSetup.cs`): JwtBearer bound from
  `Authentication:Schemes:Bearer` (Authority, Audience); fail-fast without an Authority outside Development unless
  `Authentication:AllowMissingAuthority` (D-357, set by the AppHost publish model; **remove it in this brief**).
  Development adds the dev token issuer (ADR-0008).
- Tenancy: `tenancy.tenants`, `tenancy.users` (`issuer`, `subject`, `tenant_id`); `TenantResolutionMiddleware` maps
  `iss` + `sub` to a tenant; unknown identities leave the context empty and are logged as "not provisioned";
  `TenantMemberRequirement` guards module endpoints; `GET /api/v1/tenancy/...` current tenant slice exists; the
  development seed creates Alice and Bob.
- SPA auth: `AuthProvider` (abstract: `users`, `signIn(user)`, `restore()`, `signOut()`), `DevAuthProvider`,
  `FakeAuthProvider`, `AuthService`, `auth.guard`, an interceptor that adds the bearer token to `/api/` calls. The
  token lives in `sessionStorage` (R-22). The web app runs under Aspire with a dynamic port (`WithHttpEndpoint(env:
  "PORT")`); Entra redirect URIs need a fixed one.
- Azure: the Api runs in `rg-finguard-prod-cus` (Central US) and is deployed by the manual CD; the SPA is not in Azure
  yet (#25), so there is no CORS and no public SPA URL in this brief.
- Facts checked on 2026-11-30 (re-verify in preflight and report):
  - External tenants issue tokens from `{subdomain}.ciamlogin.com`; the metadata document is
    `https://{subdomain}.ciamlogin.com/{tenant-id}/v2.0/.well-known/openid-configuration`. Read the `issuer` from that
    document and configure validation to match it exactly.
  - Web APIs registered in an external tenant must accept v2 access tokens (`accessTokenAcceptedVersion: 2` in the API
    app manifest); otherwise key retrieval fails (IDX20804). The runbook sets it.
  - `@azure/msal-angular` v5 requires Angular 19 or later; check its peer range against Angular 22.3 before using it.
    `@azure/msal-browser` is the underlying library.

## Decisions taken for this brief (Appendix A has the full delta)
| Topic | Decision | Rejected |
| --- | --- | --- |
| Sign-in method | User flow `SignUpSignIn` with **email one-time passcode**; the flow collects **no attributes** (no names, no extra fields). Self-service sign-up on | Email + password (password resets, more surface); collecting display name or company in the user flow (personal data we do not need; company is tenant data, collected in the app) |
| Api token validation | Keep the existing `JwtBearer` (no Microsoft.Identity.Web): Authority `https://{subdomain}.ciamlogin.com/{tenant-id}/v2.0`, Audience = the API app's client id (and its `api://` URI if tokens carry it; report which), issuer validated against the metadata value, lifetime and signing keys as default. Authorization policy for module endpoints requires `scp` containing `access_as_user` (dev tokens get the same scope so behaviour matches) | Microsoft.Identity.Web (a second abstraction over what JwtBearer already does) |
| Configuration | Authority and audience are identifiers, not secrets: AppHost parameters fed from the GitHub `production` environment variables in CD (`ENTRA_TENANT_ID`, `ENTRA_TENANT_SUBDOMAIN`, `ENTRA_API_CLIENT_ID`) and set as Api environment variables; locally from the AppHost's user secrets only when testing Entra mode. Nothing in Key Vault (no secret exists: SPA and Api are public client and resource) | Storing them in the repo |
| Fail-fast | Remove `Authentication:AllowMissingAuthority` and its AppHost setting; outside Development a missing Authority throws again (D-60) | |
| Onboarding | New Tenancy slice `POST /api/v1/tenancy/onboarding` `{ organizationName }` for an **authenticated identity with no tenant**: trims, 2–100 characters, letters/digits/spaces and `.,&'()-`, no control characters; creates `Tenant` + `User(iss, sub)` in one transaction; unique `(issuer, subject)` makes a repeat return 409 `Tenancy.AlreadyOnboarded` (the SPA treats it as success and reloads). The organization name is tenant data: never logged, never in events, never sent to a model | Collecting it in the user flow; auto-creating a tenant named after the email (personal data) |
| Not provisioned | Module endpoints answer **403 ProblemDetails `Tenancy.NotProvisioned`** for an authenticated identity without a tenant (today it is a generic denial); `GET /api/v1/tenancy/current` answers 404 `Tenancy.NotProvisioned`. The SPA routes to `/onboarding` on that code | Silent 403s |
| Abuse limits | Onboarding is rate limited by the anonymous/IP partition rules (no tenant yet) and capped by `Tenancy:MaxTenants` (default 200, 503 ProblemDetails `Tenancy.CapacityReached` when hit) to bound demo database growth (R-23) | Unlimited self-service tenants |
| Data stored | `tenancy.users` keeps only `issuer`, `subject`, timestamps; **no email, no name**. README privacy note | Copying profile claims into our database |
| SPA provider | `EntraAuthProvider` implements `AuthProvider` with **`@azure/msal-browser` directly** (redirect flow, PKCE, `sessionStorage` cache), so guards and the existing interceptor stay ours. Use `@azure/msal-angular` only if its peer range includes Angular 22 and it removes code; say which in the plan | Two parallel auth stacks in the SPA |
| SPA config | Runtime file `public/runtime-config.json` (`auth.mode: "dev" | "entra"`, `clientId`, `authority`, `apiScope`, `redirectUri`) loaded before bootstrap; the committed file has `mode: "dev"` and no Entra values; a gitignored `runtime-config.local.json` overrides it when present (document how). #25 generates the production file in CD | Build-time environments (one build per environment) |
| Local Entra testing | Fixed web port 4200 in run mode (proxy port; `WithHttpEndpoint(port: 4200, env: "PORT")`) so `http://localhost:4200` can be a registered redirect URI. To test Entra locally: Api with the Entra Authority from AppHost user secrets, SPA with `runtime-config.local.json` | Testing Entra only in Azure (no SPA there until #25) |
| E2E | Stays on dev mode; Entra mode is covered by unit and integration tests with a test signing key and a manual owner check (Appendix B, step 10) | Automating a real Entra sign-in (needs real mailboxes) |

## Environment rules
- AGENTS.md "Closing a work session" as usual; `-StartAspire` (AI off) for local checks.
- No Azure sign-in, no `aspire deploy`, no changes in the Entra tenant by Claude Code. Identifiers (tenant id,
  client ids) are never committed, logged or printed in reports; use placeholders in docs.
- No token, id token, email, name or organization name in logs, traces, ProblemDetails or `ToString()`.
- New npm package (`@azure/msal-browser`, maybe `@azure/msal-angular`): stable, exact version, pnpm only. Ask before
  adding anything else.
- Pinned-package check (R-45, R-51). `docs/decisions.md` append-only; planning IDs start after D-368.

## Preflight
```powershell
git switch main; git pull --ff-only
git switch -c feat/entra-sign-in-and-onboarding
scripts/dev-session.ps1 -Snapshot
dotnet build FinGuard.slnx -c Release; dotnet test --no-build -c Release      # baseline 694
```
Frontend baselines: Vitest 172, E2E 15. Verify the facts in Context and report the package versions and the exact
issuer format (from the public metadata of a placeholder-free example or the docs; do not fetch the owner's tenant).

## Tasks
1. **Api auth**: Entra-shaped JwtBearer configuration, scope policy, removal of the D-357 switch (code, AppHost,
   tests, docs), fail-fast restored; dev issuer issues `scp=access_as_user`.
2. **Not provisioned**: 403/404 with `Tenancy.NotProvisioned` as decided.
3. **Onboarding slice**: validation, transaction, uniqueness, `MaxTenants`, rate limiting, OpenAPI metadata and
   snapshot update.
4. **AppHost**: Entra parameters (publish mode required, run mode optional), Api environment variables; fixed web
   port 4200 in run mode. Update `FinGuard.AppHost.Tests`.
5. **CD**: pass the three Entra variables to `aspire deploy`; the smoke step also checks that a business endpoint
   without a token answers 401 and with a garbage token answers 401.
6. **SPA**: runtime config loader, `EntraAuthProvider`, login page per mode (dev: user buttons; entra: one "Sign in"
   button), `/onboarding` page (one field, accessible errors), redirect handling, sign-out (`logoutRedirect`), routing
   on `Tenancy.NotProvisioned`, `AlreadyOnboarded` treated as success.
7. **Docs**: ADR-0018 "Identity: Entra External ID, scope check, self-service onboarding" (+ README index);
   `docs/runbooks/entra-setup.md` (Appendix B as written steps); README (sign-in, privacy note, local Entra testing);
   `docs/dev-environment.md`; `manual-smoke.md` (Entra steps); rules (`backend-vsa`, `frontend`, pairs).

## Tests that prove it
Api (integration, test signing key standing in for Entra; issuer/audience configured like Entra):
- valid token with `access_as_user` → 200 on a module endpoint for a provisioned identity;
- wrong audience, wrong issuer, expired, unsigned, missing scope → 401 / 403 as appropriate;
- provisioned identity of tenant A cannot read tenant B (existing isolation tests run under the Entra-shaped config);
- not provisioned → 403 `Tenancy.NotProvisioned` on a module endpoint, 404 on `tenancy/current`;
- onboarding: creates tenant and user; second call 409 `Tenancy.AlreadyOnboarded`; invalid names 400 (empty, 1 char,
  101 chars, control characters, `=cmd`); concurrent double submit creates one tenant; `MaxTenants` reached → 503;
  the organization name never appears in captured logs.
- Production without an Authority throws at startup; `Authentication:AllowMissingAuthority` no longer exists
  (configuration key ignored, test proves startup still throws).
Architecture: no `Microsoft.Identity.Web`; no type in `tenancy.users` mapping has email/name properties.
AppHost tests: Entra parameters wired in publish mode; the switch is gone; web port 4200 in run mode.
Vitest: runtime config loading (dev default, local override, invalid file → clear error page); `EntraAuthProvider`
with a mocked MSAL instance (redirect start, redirect result, silent token, expiry, sign-out, storage blocked);
login page per mode; onboarding form validation and success/409 handling; routing on `Tenancy.NotProvisioned`.
E2E (dev mode): existing suite green twice; add one test for the onboarding page using a dev identity that has no
tenant (add a third dev user "Carol" without a tenant to the development seed).
Owner manual check (Appendix B step 10): sign up with a real email, onboard, upload a sample, sign out, sign in again.

## Acceptance criteria
- `dotnet build FinGuard.slnx -c Release` (0 warnings), `dotnet format --verify-no-changes`, `dotnet test -c Release` green.
- Frontend gates green; `pnpm e2e` green twice (dev mode); Aspire stopped; Close-out with "Still running: none".
- Owner: after merge, CD green with the Entra variables; smoke shows 401 for missing and garbage tokens; local Entra
  check passes.

## Out of scope
SPA in Azure, CORS, custom domains, security headers (#25); branding of the Entra sign-in page (#26, optional);
account deletion and data export (documented as a limitation); social identity providers; MFA policies; app roles or
an admin role; email or name storage.

## Commit plan
1. `feat: validate Entra External ID tokens and require the access_as_user scope`
2. `feat: onboard a new organization for a signed-in identity without a tenant`
3. `feat: wire Entra settings through the AppHost and the deploy workflow`
4. `feat: sign in with Entra External ID in the web app with runtime configuration`
5. `docs: add ADR-0018 and the Entra setup runbook`

## Pull request
- **Title (exact):** `feat: sign in with Entra External ID and onboard new organizations`
- **Body:** `.git/finguard-pr-body.md`; Summary: token validation rules, onboarding, removal of the D-357 switch,
  privacy (no email or name stored), owner steps after merge.
- Close-out block with:
  `git push -u origin feat/entra-sign-in-and-onboarding` and
  `gh pr create --base main --head feat/entra-sign-in-and-onboarding --title "feat: sign in with Entra External ID and onboard new organizations" --body-file .git/finguard-pr-body.md`.

## Report back
Plan first (versions, issuer format, msal-angular vs msal-browser choice); wait for approval. At the end: test counts,
two E2E runs, screenshots of the dev login, the Entra-mode login button and the onboarding page, the execution delta,
the Close-out block and the owner steps (CD run, local Entra check).

---

## Appendix A — Decisions delta (session 39: Brief #24 planning)

| ID | Decision | Notes |
| --- | --- | --- |
| D-369 | Entra External ID user flow `SignUpSignIn`: email one-time passcode, self-service sign-up, no collected attributes | Privacy by default |
| D-370 | Api validates Entra v2 access tokens with JwtBearer (Authority on `ciamlogin.com`, audience = API client id, issuer from metadata) and requires scope `access_as_user` | No Microsoft.Identity.Web |
| D-371 | Entra identifiers are configuration, not secrets: GitHub environment variables → AppHost parameters → Api environment; nothing in Key Vault | D-354 unchanged |
| D-372 | `Authentication:AllowMissingAuthority` removed; fail-fast outside Development restored | Closes D-357 |
| D-373 | Self-service onboarding: `POST /api/v1/tenancy/onboarding` creates tenant + user for an unprovisioned identity; organization name validated, never logged or sent to a model; 409 on repeat; `Tenancy:MaxTenants` cap (200) | |
| D-374 | Unprovisioned identities get 403 `Tenancy.NotProvisioned` on module endpoints and 404 on `tenancy/current`; the SPA routes to onboarding | |
| D-375 | `tenancy.users` stores only issuer, subject and timestamps (no email, no name) | |
| D-376 | SPA: `EntraAuthProvider` on `@azure/msal-browser` behind `AuthProvider`; runtime `runtime-config.json` selects `dev` or `entra`; local override file gitignored | |
| D-377 | Web app fixed to port 4200 in run mode for a stable Entra redirect URI | |
| D-378 | The Entra external tenant lives in its own resource group `rg-finguard-shared-cus`, never in `rg-finguard-prod-cus`, so the Phase 5 teardown does not delete it (D-275) | Appendix B |

### Risks
- **R-61 Public self-service sign-up.** Anyone can create an account and a tenant. Mitigated by rate limits,
  `MaxTenants`, no personal data stored, and the teardown at the end of Phase 5.
- **R-62 External tenant issuer format.** If the token `iss` differs from the metadata issuer (as reported in 2023),
  validation fails closed with 401; the integration tests pin the configured value and the owner's manual check
  confirms it with a real token.

### Next step
Brief #25: SPA on Static Web Apps, custom domains on Cloudflare (step-by-step DNS), CORS, security headers,
production `runtime-config.json`, SPA redirect URI registered.

---

## Appendix B — Owner runbook before Brief #24 (Entra admin center and GitHub, about 30–40 minutes)

Write down the values in **bold**; you will paste them into GitHub and into local files. They are identifiers, not
passwords, but keep them out of screenshots you publish.

1. **Resource group for shared identity.** Azure portal → Resource groups → Create `rg-finguard-shared-cus`, region
   Central US, same tags (`env=shared`). The external tenant's billing link lives here so deleting
   `rg-finguard-prod-cus` never touches it.
2. **Create the external tenant.** Microsoft Entra admin center (entra.microsoft.com) → Entra ID → Overview → Manage
   tenants → Create → **External** → "Use Azure subscription" (not the 30-day trial). Tenant name `FinGuard`, domain
   name `finguardid` (try `marcosoriafinguard` if taken), location **United States**, subscription yours, resource
   group `rg-finguard-shared-cus`. Creation can take up to 30 minutes. Record the **tenant id** and the **subdomain**
   (the part before `.onmicrosoft.com`).
3. **Switch to the external tenant** (settings icon → Directories + subscriptions). Everything below happens there.
4. **Register the API.** App registrations → New registration: name `FinGuard API`, accounts in this directory only,
   no redirect URI. Record its **Application (client) ID**. Then:
   - Expose an API → Application ID URI → accept the default `api://<client-id>` → Save.
   - Add a scope: name `access_as_user`, who can consent "Admins only", display name "Access FinGuard as the signed-in
     user", state Enabled.
   - Manifest → set `"accessTokenAcceptedVersion": 2` (older manifests: `requestedAccessTokenVersion` under `api`) →
     Save.
5. **Register the web app.** App registrations → New registration: name `FinGuard Web`, this directory only, platform
   **Single-page application**, redirect URI `http://localhost:4200`. Record its **Application (client) ID**. Then:
   - API permissions → Add a permission → APIs my organization uses → `FinGuard API` → Delegated → `access_as_user` →
     Add. Then "Grant admin consent for FinGuard" → confirm the status shows Granted.
   - Authentication → make sure no implicit grant boxes are ticked (MSAL uses auth code + PKCE).
6. **Email one-time passcode.** External Identities → All identity providers → confirm **Email one-time passcode** is
   enabled.
7. **User flow.** External Identities → User flows → New user flow: name `SignUpSignIn`, identity provider **Email
   accounts → Email one-time passcode**, user attributes: **none** (leave every box unticked) → Create. Open it →
   Applications → Add application → `FinGuard Web`.
8. **GitHub variables.** Repo → Settings → Environments → `production` → add variables `ENTRA_TENANT_ID`,
   `ENTRA_TENANT_SUBDOMAIN`, `ENTRA_API_CLIENT_ID` (and `ENTRA_WEB_CLIENT_ID` for #25). If Claude Code's workflow names
   them differently, follow the workflow.
9. **Tell the planning chat** "runbook B done" (or the step that failed), then run Brief #24.
10. **After #24 is merged** (local Entra check): follow `docs/runbooks/entra-setup.md` to put the Authority and API
    client id in the AppHost user secrets and the SPA values in `runtime-config.local.json`, run `-StartAspire`, open
    `http://localhost:4200`, sign up with a real email, receive the code, onboard an organization, upload a sample,
    sign out and sign in again. Then run the CD workflow and check its smoke step.
