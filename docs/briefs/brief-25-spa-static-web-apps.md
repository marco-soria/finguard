# Brief #25 — The web app on Azure Static Web Apps at finguard.marcosoria.dev, with CORS and security headers

How to run it (Windows, PowerShell 7, from the repo root):
1. Start from an up-to-date `main` and save this file as `docs/briefs/brief-25-spa-static-web-apps.md`.
2. Start Claude Code: `claude`
3. Prompt: `Read docs/briefs/brief-25-spa-static-web-apps.md and execute it. Present your plan first and wait for my approval.`
4. After the merge, follow the owner steps in Appendix B (first CD run, then DNS with the separate Cloudflare guide).

| Item | Value |
| --- | --- |
| Branch | `feat/spa-on-static-web-apps` |
| PR title (exact, becomes the squash commit) | `feat: publish the web app on Azure Static Web Apps with CORS and security headers` |
| Phase | Phase 5, third brief (#23 skeleton, #24 identity done, **#25 web app in Azure**, #26 Foundry narrator, telemetry and final screenshots, #27 video support, release tag and teardown) |

---

## Goal
The CD workflow also provisions an Azure Static Web App (Free plan), builds the Angular app, writes the production
`runtime-config.json` (Entra mode, API URL) and uploads the build. The Api accepts cross-origin calls only from the
web app's origins and exposes `Retry-After`. The web app sends strict security headers and falls back to
`index.html` for client routes. After the owner adds one Cloudflare record, the app is served at
`https://finguard.marcosoria.dev` and a visitor can sign up, onboard, upload and see the evaluation end to end in Azure.

## Context
- Read first and treat as binding: `AGENTS.md`, `CLAUDE.md`, `.claude/rules/frontend.md`, `.claude/rules/backend-vsa.md`,
  `.claude/rules/testing.md`, `docs/decisions.md` (newest delta: session 40, post-login navigation, D-390), ADR-0005,
  ADR-0016, ADR-0017, ADR-0018, `docs/runbooks/azure-setup.md`, `docs/runbooks/entra-setup.md`.
- `cd.yml` today: manual, `production` environment, OIDC sign-in, Entra variables check, `aspire deploy`, smoke tests
  for `/health` and 401. The Api's FQDN is read with `az resource show`.
- The web app: `public/runtime-config.json` (`auth.mode: "dev"` committed); `EntraAuthProvider` reads `clientId`,
  `authority`, `apiScope`, `redirectUri` from it; API calls use relative `/api/v1` paths today (same origin through the
  dev proxy). In Azure the Api is on another origin, so the API base must come from runtime config.
- The Api has no CORS policy yet; `Retry-After` must be exposed for the 429 message (D-306 note in ADR-0016).
- Static Web Apps: free TLS certificates are created for the default domain and every custom domain; a subdomain on
  an external DNS provider is validated with a CNAME to the app's default hostname. The upload action needs the app's
  deployment token.
- Planning change: **the Api keeps its default Container Apps hostname** (no `api.finguard.marcosoria.dev`), see the
  decisions table.

## Decisions taken for this brief (Appendix A has the full delta)
| Topic | Decision | Rejected |
| --- | --- | --- |
| Hosting | Azure Static Web Apps **Free**, region Central US (only the management region; content is served globally), name `swa-finguard-prod-cus`, in `rg-finguard-prod-cus` | Serving the SPA from the Api container (couples deploys); Standard plan (cost) |
| Provisioning | A small hand-written `infra/static-web-app.bicep` (allowed by D-274 for what Aspire does not model) deployed by CD with `az deployment group create`; idempotent. Claude Code first checks whether Aspire 17 models Static Web Apps; if a stable integration exists, use it instead and say so | Creating it by hand in the portal |
| Deployment token | Never stored: CD reads it at run time with `az staticwebapp secrets list` after OIDC sign-in, masks it (`::add-mask::`) and passes it to `Azure/static-web-apps-deploy` pinned to a commit SHA, with `skip_app_build: true` (the workflow builds with pnpm) | A long-lived GitHub secret |
| Order in CD | 1) provision the Static Web App and read its default hostname; 2) `aspire deploy` with the allowed origins; 3) read the Api FQDN; 4) `pnpm build` and write `runtime-config.json` (mode `entra`, Entra values from environment variables, `apiBaseUrl`, `redirectUri` = the public origin); 5) upload; 6) smoke tests | |
| Api domain | **Default Container Apps hostname**; no custom domain for the Api in Phase 5. Amends D-273 | `api.finguard.marcosoria.dev` (managed certificate binding in two phases, more DNS steps for a cosmetic gain; Phase 6 serves both under one origin) |
| SPA domain | `finguard.marcosoria.dev` → CNAME to the default hostname, Cloudflare **DNS only**. The owner adds the record and the custom domain once (separate Cloudflare guide); the workflow does not touch DNS | Proxied Cloudflare records (break certificate validation and renewal) |
| API base URL | Runtime config gains `apiBaseUrl` (empty in dev = relative paths, unchanged behaviour); every `*-api.ts` builds URLs from it; the auth interceptor attaches the token only to URLs under `apiBaseUrl` (or relative `/api/` in dev), never to other origins | Build-time environment files |
| CORS | Policy `Spa`: origins from configuration `Cors:AllowedOrigins` (the custom domain and the default `*.azurestaticapps.net` hostname, exact values, no wildcards), methods GET/POST, headers `Authorization`, `Content-Type`, exposed header `Retry-After`, no credentials (bearer tokens, no cookies), preflight cache 10 minutes. Applied to `/api/*` only. Origins come from a GitHub environment variable through an AppHost parameter | `AllowAnyOrigin` |
| Security headers (`staticwebapp.config.json`) | `Content-Security-Policy`: `default-src 'self'`; `script-src 'self'`; `style-src 'self' 'unsafe-inline'` (Angular/Material inline styles; verify whether it can be removed); `img-src 'self' data:`; `font-src 'self'`; `connect-src 'self' <Api origin> https://*.ciamlogin.com`; `frame-ancestors 'none'`; `base-uri 'self'`; `form-action 'self'`; `object-src 'none'`. Plus `Strict-Transport-Security: max-age=31536000; includeSubDomains`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy` (camera, microphone, geolocation off), `Cross-Origin-Opener-Policy: same-origin-allow-popups` (check MSAL redirect still works). The Api origin in `connect-src` is written by CD | Report-only CSP (no protection) |
| Routing and caching | `navigationFallback` → `/index.html`, excluding `/assets/*`, `*.{js,css,png,svg,ico,json}`; `runtime-config.json` served with `Cache-Control: no-store`; hashed bundles cacheable | |
| Entra redirect URIs | Owner adds `https://finguard.marcosoria.dev` and the default `https://<name>.azurestaticapps.net` to `FinGuard Web` (SPA platform). Runtime config `redirectUri` = `window.location.origin` at run time, so both hosts work | |
| Smoke tests | After upload: the SPA URL answers 200 with the CSP header; `runtime-config.json` has `mode: "entra"` and no secret; a CORS preflight from the SPA origin to `/api/v1/tenancy/me` answers with `Access-Control-Allow-Origin` = that origin; a preflight from `https://evil.example` gets none | |

## Environment rules
- AGENTS.md "Closing a work session" as usual; `-StartAspire` (AI off) for local checks.
- Claude Code never runs the CD, never signs in to Azure, never changes DNS or Entra. It may run `aspire publish` and
  `az bicep build` locally (no sign-in) to validate templates.
- No secret in the repo or in logs: the deployment token is read and masked at run time. Identifiers (client ids,
  tenant id) are not secrets but stay out of committed files and reports; CD reads them from the `production`
  environment.
- Actions pinned to commit SHAs. Pinned-package check (R-45, R-51). `docs/decisions.md` append-only; planning IDs
  start after D-390.

## Preflight
```powershell
git switch main; git pull --ff-only
git switch -c feat/spa-on-static-web-apps
scripts/dev-session.ps1 -Snapshot
dotnet build FinGuard.slnx -c Release; dotnet test --no-build -c Release      # baseline 739
```
Frontend baselines: Vitest 245, E2E 18. Verify: Aspire 17 support for Static Web Apps (stable or not), the
`Azure/static-web-apps-deploy` current release SHA, `az staticwebapp` commands, the Free plan limits that matter
(custom domains per app, bandwidth), and whether MSAL redirect works with the chosen COOP value.

## Tasks
1. **Runtime config and API base**: `apiBaseUrl`, URL building in every API client, interceptor origin check; dev
   behaviour unchanged.
2. **CORS** in the Api (policy, configuration, AppHost parameter `spa-origins` required in publish mode).
3. **`staticwebapp.config.json`** with headers, fallback and caching; CD substitutes the Api origin into `connect-src`.
4. **`infra/static-web-app.bicep`** (Free SKU, tags, outputs default hostname) unless Aspire models it.
5. **CD**: the ordered steps above, token handling, smoke tests. New environment variable `SPA_ORIGINS` (comma
   separated) documented; the workflow fails early with a clear message if it is missing.
6. **Docs**: ADR-0019 "Web app hosting: Static Web Apps, CORS and security headers" (+ README index; record the Api
   domain decision); `docs/runbooks/azure-setup.md` (SWA and Entra redirect steps); README (live URL, architecture
   diagram with the SPA in Azure); `manual-smoke.md` (Azure column: sign-up, onboarding, upload, evaluation, headers);
   rule pairs (`frontend`: API URLs only through `apiBaseUrl`; `backend-vsa`: CORS origins only from configuration).

## Tests that prove it
- Api integration: allowed origin preflight → 204 with `Access-Control-Allow-Origin` and `Access-Control-Expose-Headers`
  containing `Retry-After`; unknown origin → no CORS headers; `/health` unaffected; configuration with no origins in
  Production → startup fails with a clear message (fail fast).
- AppHost tests: `spa-origins` parameter required in publish mode and passed to the Api; Static Web Apps resource if
  modelled.
- Vitest: `apiBaseUrl` empty → relative URLs; set → absolute URLs; interceptor adds the token for the API origin and
  never for `https://*.ciamlogin.com` or any other origin; runtime config validation accepts `apiBaseUrl` only as an
  `https://` origin in entra mode.
- Config tests (Vitest or a small Node script run in CI): `staticwebapp.config.json` contains every required header,
  no `unsafe-eval`, `frame-ancestors 'none'`, and the fallback exclusions.
- `az bicep build` of the template in CI (no deploy); `actionlint` through the pinned Docker image.
- E2E (dev mode) green twice, unchanged behaviour.
- Owner (Appendix B): CD green with the new smoke tests; DNS guide completed; end-to-end sign-up in Azure.

## Acceptance criteria
- Backend and frontend gates green; E2E twice; Aspire stopped; Close-out with "Still running: none".
- After the owner's first run: `https://<default>.azurestaticapps.net` serves the app; after the DNS guide:
  `https://finguard.marcosoria.dev` serves it with a valid certificate; securityheaders-style check of the response
  shows CSP, HSTS, nosniff, Referrer-Policy and Permissions-Policy.

## Out of scope
Api custom domain; Azure AI Foundry (#26); preview environments for pull requests (SWA staging slots); Cloudflare
proxy or WAF; Phase 6.

## Commit plan
1. `feat: read the API base URL from runtime configuration`
2. `feat: allow cross-origin calls from the web app origins only`
3. `feat: add Static Web Apps configuration with security headers`
4. `ci: provision and deploy the web app to Static Web Apps`
5. `docs: add ADR-0019 and the web app hosting steps`

## Pull request
- **Title (exact):** `feat: publish the web app on Azure Static Web Apps with CORS and security headers`
- **Body:** `.git/finguard-pr-body.md`; Summary: hosting, token handling, CORS, headers, the Api domain decision and
  the owner steps after merge.
- Close-out block with:
  `git push -u origin feat/spa-on-static-web-apps` and
  `gh pr create --base main --head feat/spa-on-static-web-apps --title "feat: publish the web app on Azure Static Web Apps with CORS and security headers" --body-file .git/finguard-pr-body.md`.

## Report back
Plan first (Aspire SWA support, action SHA, Free plan limits, COOP check); wait for approval. At the end: test counts,
two E2E runs, the execution delta, the Close-out block and the exact owner steps.

---

## Appendix A — Decisions delta (session 41: Brief #25 planning)

| ID | Decision | Notes |
| --- | --- | --- |
| D-391 | Web app on Azure Static Web Apps Free (`swa-finguard-prod-cus`), provisioned by a small Bicep from CD unless Aspire models it | D-144, D-274 |
| D-392 | SWA deployment token read at run time after OIDC sign-in and masked; never stored as a secret | |
| D-393 | The Api keeps its default Container Apps hostname in Phase 5; only the web app gets `finguard.marcosoria.dev`. Amends D-273 | Fewer DNS steps; Phase 6 uses one origin |
| D-394 | Runtime config `apiBaseUrl`; the interceptor sends the token only to the API origin | |
| D-395 | CORS policy `Spa`: exact origins from configuration (`SPA_ORIGINS`), GET/POST, `Authorization` and `Content-Type`, exposes `Retry-After`, no credentials; fail fast without origins in Production | ADR-0016 note closed |
| D-396 | Security headers and SPA fallback in `staticwebapp.config.json`; CSP without `unsafe-eval`, `connect-src` limited to self, the Api origin and `*.ciamlogin.com` | |
| D-397 | Entra `redirectUri` = the page origin at run time; both the custom domain and the default SWA hostname are registered redirect URIs | |

### Risks
- **R-62 closed**: the owner's real sign-in worked locally (tokens validated against the metadata issuer).
- **R-64 CSP and MSAL.** A too-strict CSP or COOP can break the redirect flow or Angular styles. The owner's Azure
  check confirms it; the fix is a header change, not code.

### Next step
Brief #26: Azure AI Foundry narrator through managed identity, telemetry views for the video, final screenshots.

---

## Appendix B — Owner steps after merge

1. **Variables.** GitHub → Settings → Environments → `production` → add `SPA_ORIGINS` with both origins, comma
   separated, no spaces: `https://finguard.marcosoria.dev,https://<default-hostname>` (the default hostname is known
   after the first run; for the first run use only `https://finguard.marcosoria.dev` and update it after step 3).
2. **First CD run.** Actions → CD → Run workflow → approve. Note the default hostname it prints.
3. **Update `SPA_ORIGINS`** with the default hostname and run CD again (CORS now accepts both).
4. **Entra redirect URIs.** Entra admin center (external tenant) → App registrations → `FinGuard Web` → Authentication
   → Single-page application → add `https://finguard.marcosoria.dev` and `https://<default-hostname>` → Save.
5. **DNS.** Follow the separate guide "Guía DNS: finguard.marcosoria.dev en Cloudflare".
6. **End-to-end check in Azure.** Open `https://finguard.marcosoria.dev` in a private window: sign up with an email,
   onboard, upload `valid-shares-heavy.csv`, see the evaluation and the advisory, sign out, sign in. Report anything
   odd with a screenshot of the browser console (no tokens).
