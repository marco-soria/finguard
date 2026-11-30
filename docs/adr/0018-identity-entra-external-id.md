# ADR-0018: Identity: Entra External ID, scope check, self-service onboarding

- Status: Accepted
- Date: 2026-11-30

## Context
Phase 5 needs real users (D-348). ADR-0008 left the Api ready for an external authority through
`Authentication:Schemes:Bearer`, and ADR-0004 maps every identity (`iss`, `sub`) to a tenant through
`tenancy.users`. Until now nobody could create that mapping except the development seed, and the Azure Api started
without an authority behind a temporary switch (D-357). The project must stay near zero cost (ADR-0005), store as
little personal data as possible, and keep one SPA build for every environment.

## Decision
1. **Identity provider (D-369).** Microsoft Entra External ID, in an external tenant whose billing link lives in its
   own resource group `rg-finguard-shared-cus` (D-378). User flow `SignUpSignIn`: email one-time passcode,
   self-service sign-up, no collected attributes. Setup steps: `docs/runbooks/entra-setup.md`.
2. **Token validation (D-370).** The Api keeps the built-in `JwtBearer` handler; there is no Microsoft.Identity.Web
   (an architecture test checks the dependency closure).
   - `Authority` is `https://<subdomain>.ciamlogin.com/<tenant-id>/v2.0`.
   - The issuer and signing keys come from that authority's metadata. The issuer it returns has the tenant id as host
     (`https://<tenant-id>.ciamlogin.com/<tenant-id>/v2.0`), so no issuer is configured by hand.
   - `Audience` is the FinGuard API app's client id, the `aud` of a v2 access token. The framework does not bind
     `Audience` from configuration (only `ValidAudiences`), so `AuthenticationSetup` sets it and fails fast without
     one.
   - Every endpoint except the anonymous ones requires the delegated scope `access_as_user` in `scp`, through the
     fallback policy `ApiUser` and the `TenantMember` policy. Development tokens carry the same scope. A token without
     it gets a plain 403.
   - With an `Authority` configured, Entra validation applies in every environment, Development included, and
     `/dev/token` is not mapped. Without one, Development uses the development issuer and every other environment
     fails at startup (D-60).
3. **Configuration (D-371).** The tenant id, tenant subdomain and API client id are identifiers, not secrets.
   - In CD they come from GitHub `production` environment variables (`ENTRA_TENANT_ID`, `ENTRA_TENANT_SUBDOMAIN`,
     `ENTRA_API_CLIENT_ID`), passed to `aspire deploy` as `Entra__*`.
   - The AppHost parameters `entra-tenant-id`, `entra-tenant-subdomain` and `entra-api-client-id` read them and set
     the Api's `Authentication__Schemes__Bearer__Authority` and `__Audience`. They are required in publish mode.
   - Locally they come from the AppHost secret store (`aspire secret set Entra:*`), only when testing Entra mode.
   - Nothing goes to Key Vault, and no value is committed.
4. **Switch removed (D-372).** `Authentication:AllowMissingAuthority` (D-357) and its AppHost setting are gone. Outside
   Development a missing `Authority` or `Audience` throws at startup again.
5. **Self-service onboarding (D-373).** `POST /api/v1/tenancy/onboarding` with `{ organizationName }` creates a tenant
   and the caller's `tenancy.users` row in one transaction. It serves an authenticated identity that has no tenant
   yet.
   - **Name rule:** NFC-normalized and trimmed, 2–100 characters, Unicode letters and combining marks, digits, spaces
     and `.,&'()-`. The first character is a letter or digit, so no formula trigger can lead.
   - **Responses:** an invalid name answers 400 `Tenancy.Onboarding.InvalidOrganizationName`. A repeat, or a
     concurrent duplicate caught by the unique `(issuer, subject)` index, answers 409 `Tenancy.AlreadyOnboarded`,
     which the SPA treats as success.
   - **Cap:** `Tenancy:MaxTenants` (200; 100000 in Development) answers 503 `Tenancy.CapacityReached`.
   - **Rate limit:** the global limiter's per-IP partition applies, since the caller has no tenant yet.
   - The organization name is tenant data: never logged, never in events, never sent to a model.
6. **Exception to the slice template (D-373).** Onboarding runs without Wolverine because no tenant exists for
   `InvokeForCurrentTenantAsync`.
   - The endpoint calls the internal `OnboardOrganizationHandler` directly. The handler returns `Result<T>` (same
     ProblemDetails mapping), saves with one `SaveChangesAsync` and publishes no events.
   - An architecture allow-list with exactly one entry enforces that no other endpoint calls a handler directly.
   - If a future brief needs an event on onboarding, it moves the slice back onto Wolverine with an explicit tenant
     id generated before the call.
7. **Unprovisioned callers (D-374).** Module endpoints answer 403 ProblemDetails `Tenancy.NotProvisioned`, and
   `GET /api/v1/tenancy/me` answers 404 with the same code. The SPA routes to `/onboarding` on that code. The tenancy
   endpoint group uses the `ApiUser` policy instead of `TenantMember`, because both of its endpoints serve callers
   without a tenant.
8. **Data stored (D-375).** `tenancy.users` keeps `issuer`, `subject`, the tenant id and a timestamp: no email and no
   name. An architecture test rejects personal-data properties on the mapping type.
9. **SPA (D-376, D-377).** `EntraAuthProvider` implements `AuthProvider` with `@azure/msal-browser` directly: redirect
   flow with PKCE, cache in `sessionStorage`, silent renewal when the guard finds an expired token, `logoutRedirect`.
   - MSAL is a lazy chunk fetched only in Entra mode. Guards and the bearer interceptor stay ours. `@azure/msal-angular`
     was not used: its guard, interceptor and broadcast service would duplicate ours.
   - The mode comes from `public/runtime-config.json` (`auth.mode: "dev" | "entra"`), loaded before bootstrap. A
     gitignored `runtime-config.local.json` overrides it, and an invalid file shows a startup error page. #25 writes
     the production file in CD.
   - Locally the web app listens on the fixed port 4200, the registered redirect URI.

## Consequences
- Anyone with an email address can create an account and an organization (R-61). The limits are the per-IP rate limit,
  `MaxTenants`, one tenant per identity, no personal data stored, and the Phase 5 teardown.
- The count-then-insert cap can be passed by a few concurrent sign-ups; acceptable for a demo bound
  (`shortcut:` comment in the handler).
- If a real token's `iss` ever differs from the metadata issuer (R-62), validation fails closed with 401. The
  integration tests pin the metadata issuer shape, and the owner's manual sign-in confirms it with a real token.
- No account deletion or data export yet (documented limitation). No roles, no admin, no social providers, no MFA
  policy.
- E2E stays on the development issuer. Entra mode is covered by integration tests with a test RSA key, unit tests with
  a fake MSAL instance, and the owner's manual check.

## Alternatives considered
- Microsoft.Identity.Web: rejected; a second abstraction over what JwtBearer already does.
- Email + password user flow: rejected; password resets and more attack surface.
- Collecting the display name or the company in the user flow: rejected; personal data we do not need, and the company
  is tenant data collected in the app.
- Naming the tenant after the email address automatically: rejected; personal data in tenant data.
- Build-time environments in Angular: rejected; one build per environment.
- Automating a real Entra sign-in in E2E: rejected; it needs real mailboxes.
