# ADR-0019: Web app hosting: Static Web Apps, CORS and security headers

- Status: Accepted; the Compose web image carries the same headers ([ADR-0022](0022-compose-deployment-shape.md))
- Date: 2026-11-30

## Context
Until Brief #25 the Angular app ran only locally, behind the Angular dev server's proxy, so the SPA and the Api shared
one origin. Phase 5 needs a public web app at `https://finguard.marcosoria.dev` with real Entra sign-in (ADR-0018).
The project must stay near zero cost (ADR-0005) and keep one SPA build for every environment (D-376). Aspire 17 has no
stable integration that deploys a Static Web App: the Community Toolkit package (9.5.0) only runs the local emulator.
ADR-0016 left one open item: a cross-origin SPA cannot read `Retry-After` unless the Api exposes it.

## Decision
1. **Hosting (D-391).** Azure Static Web Apps **Free**, `swa-finguard-prod-cus` in `rg-finguard-prod-cus` (Central US is
   only the management region; content is served globally). Free gives a managed certificate for the default host and
   each custom domain, 2 custom domains per app and 100 GB of bandwidth per month, enough for a demo.
   - Provisioned by `infra/static-web-app.bicep` (allowed by D-274 for what Aspire does not model), which CD deploys
     with `az deployment group create` before `aspire deploy`. Running it again changes nothing.
   - Rejected: serving the SPA from the Api container (couples the deploys), the Standard plan (cost), creating it in
     the portal (not repeatable).
2. **Deployment token (D-392).** Never stored. After the OIDC sign-in, CD reads it with `az staticwebapp secrets list`,
   masks it (`::add-mask::`) and passes it to `Azure/static-web-apps-deploy`, pinned to a commit SHA, with
   `skip_app_build: true`: the workflow builds with pnpm.
3. **Domains (D-393).** Only the web app gets `finguard.marcosoria.dev`: a Cloudflare CNAME to the default hostname,
   **DNS only** (a proxied record breaks certificate validation and renewal). The owner adds the record and the custom
   domain once; the workflow never touches DNS. The Api keeps its default Container Apps hostname in Phase 5, which
   amends D-273: a custom Api domain means a two-step certificate binding and more DNS steps for a cosmetic gain, and
   Phase 6 serves both under one origin.
4. **Api base URL (D-394).** `runtime-config.json` gains `apiBaseUrl`: an `https://` origin with no path, or empty for
   relative `/api/v1` calls through the dev proxy. The `API_BASE` token builds every API URL from it. The auth
   interceptor attaches the token only to URLs under `<apiBaseUrl>/api/`, never to Entra or any other origin.
5. **CORS (D-395).** Policy `Spa`, applied to `/api/*` only:
   - exact origins from `Cors:AllowedOrigins` (comma separated): the custom domain and the default
     `*.azurestaticapps.net` hostname; no wildcards, never `AllowAnyOrigin`;
   - methods GET and POST, headers `Authorization` and `Content-Type`, exposed header `Retry-After`;
   - no credentials (bearer tokens, no cookies), preflight cached for 10 minutes.

   The middleware runs before authentication and rate limiting: a preflight needs no token, and a 429 keeps its CORS
   headers, so the SPA can show the delay (D-318). Outside Development the Api fails at startup without valid origins.
   CD passes the GitHub `production` variable `SPA_ORIGINS` through the AppHost parameter `spa-origins`, which is
   required in publish mode and absent in run mode.
6. **Security headers and routing (D-396).** `public/staticwebapp.config.json`:
   - `Content-Security-Policy`: `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline';
     img-src 'self' data:; font-src 'self'; connect-src 'self' <Api origin> https://*.ciamlogin.com;
     frame-src https://*.ciamlogin.com; frame-ancestors 'none'; base-uri 'self'; form-action 'self'; object-src 'none'`.
     CD writes the Api origin into `connect-src`.
   - `style-src 'unsafe-inline'` stays: Angular and Angular Material insert component styles as `<style>` elements at
     run time. Removing it needs a per-request nonce (`ngCspNonce`), and a static host cannot generate one. Scripts
     stay strict: no `unsafe-inline`, no `unsafe-eval`.
   - `frame-src https://*.ciamlogin.com`: when the refresh token has expired, MSAL's `acquireTokenSilent` retries in a
     hidden iframe. If the browser blocks third-party cookies, that silent call fails and the user signs in again;
     this is accepted.
   - The production build turns off critical CSS inlining (`inlineCritical: false`): it adds an `onload` handler to
     the stylesheet link, which `script-src 'self'` blocks.
   - `Strict-Transport-Security: max-age=31536000; includeSubDomains`, `X-Content-Type-Options: nosniff`,
     `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy` with camera, microphone and geolocation
     off, `Cross-Origin-Opener-Policy: same-origin-allow-popups`. Sign-in uses `loginRedirect`, a top-level navigation
     that COOP does not affect.
   - `navigationFallback` rewrites client routes to `/index.html`, excluding `/assets/*` and
     `*.{js,css,png,svg,ico,json}`, so a missing file is a 404 (the absent `runtime-config.local.json` too).
     `runtime-config.json` is `no-store`; hashed bundles are cached for a year; `index.html` is `no-cache`.
7. **Redirect URI (D-397).** `redirectUri` is optional in `runtime-config.json` and defaults to the page origin, so CD
   does not write it. Both the custom domain and the default hostname are registered redirect URIs of `FinGuard Web`.
8. **Checks.** CI runs `az bicep build` on the template and `actionlint` from a digest-pinned image. Every action in CI
   and CD is pinned to a commit SHA, updated by Dependabot. After the upload, CD checks that the SPA answers 200 with
   the CSP, that `runtime-config.json` has exactly the entra fields, and that a preflight from the first SPA origin is
   allowed while one from `https://evil.example` is not.

## Consequences
- Two origins in Phase 5: every Api call is a CORS request, and the first call after idle also pays a preflight. The
  10-minute preflight cache limits the cost.
- Adding an origin (for example a second custom domain) is a change to `SPA_ORIGINS` and a CD run, plus an Entra
  redirect URI; no code change.
- A too-strict CSP or COOP shows up only in Azure (R-64). The fix is a header change in `staticwebapp.config.json`,
  not code.
- No pull request preview environments (staging is disabled); out of scope for Phase 5.
- The Bicep template is the only infrastructure outside the AppHost. If Aspire gains a stable Static Web Apps
  integration, move it into the AppHost and delete the template.
