---
paths:
  - "src/frontend/**"
---

# Frontend rules (Angular)

- Package manager is **pnpm** only. Never run `npm`, `yarn` or `npx`; use `pnpm`, `pnpm exec`, `pnpm dlx`.
  Respect the `packageManager` field in `package.json`, commit `pnpm-lock.yaml`, and use
  `pnpm install --frozen-lockfile` in CI and Dockerfiles.
- Follow current Angular practices: standalone components, signals for local state, `OnPush`, typed reactive forms,
  built-in control flow, lazy-loaded routes.
- UI text and error messages are in English.
- No business rules in the frontend. Status, utilization and rebalance numbers come from the API as-is.
- All HTTP goes through typed API services in `core/api/`. Two interceptors, in this order (D-80): `authInterceptor`
  (bearer token only on calls under the Api origin's `/api/`, relative in dev (D-394); 401 signs out;
  `Tenancy.NotProvisioned` routes to `/onboarding`), then `problemDetailsInterceptor` (typed `ApiError`).
- Show `title` and `detail` for 4xx through `errorMessage`; never show server text for 5xx (D-142). A 429 shows the
  `Retry-After` delay instead and is never retried automatically (D-318). Error codes are
  never visible text; use them only as data (for example `data-code`).
- Authentication sits behind an `AuthService` abstraction: `DevAuthProvider` or `EntraAuthProvider`
  (`@azure/msal-browser`), chosen by `public/runtime-config.json` before bootstrap (D-376). Only
  `entra-auth-provider.ts` imports MSAL, and it loads lazily in Entra mode. Never commit `runtime-config.local.json`.
- After sign-in the router decides where to go, never MSAL (D-390): `/login` keeps `guestGuard`, and every return URL
  goes through `safeReturnUrl` (same-app relative paths only).
- Money goes through `UsdPipe` (`shared/`), always USD (D-208). Ratios come from the API unrounded; the SPA formats
  them with `formatRatio` and never derives a status (D-207). Shares and limits use `formatPercent`.
- A status shows as text plus a pill coloured with the `--fg-status-*` tokens from `styles.css`; never colour alone
  (D-209).
- Semantic HTML, labelled inputs, keyboard-accessible controls.
- UI library: Angular Material + CDK (D-98). Use its components before writing custom ones; buttons use the
  `matButton` attribute API. No third-party font or icon CDNs (system font stack; CSP review in Phase 5).
- Component CSS uses `--mat-sys-*` and the app's `--fg-*` tokens only, never literal colors, so light and dark mode
  both work (D-106, D-209). `ThemeService` (`core/theme/`) owns `color-scheme` on `<html>` (D-210); nothing else
  sets it. No stored choice follows the OS; the toolbar icon button stores `light` or `dark` (D-319).
- Icons are inline SVGs (Material Symbols, attribution in `THIRD-PARTY-NOTICES.md`) registered once at startup with
  `MatIconRegistry.addSvgIconLiteral` from constant strings, shown with `<mat-icon svgIcon>`. No icon font, no icon
  library, no `bypassSecurityTrust*` on anything but those constants (D-320).
- Reads use `httpResource` created in the component's injection context (API services expose factories); writes use
  `HttpClient` (D-102). `ApiError` extends `Error`, so a resource's `error()` is the `ApiError` itself. Exception:
  a paged list whose "Load more" appends pages reads with `HttpClient` through the API service, subscribed in the
  component with `switchMap` and `takeUntilDestroyed` (D-309).
- API URLs come only from the `API_BASE` token (`core/api/api-base.ts`): the runtime config's `apiBaseUrl` origin plus
  `/api/v1` (D-302, D-394). Never hard-code `/api/` or an Api host.
- Security headers and the SPA fallback live in `public/staticwebapp.config.json` (D-396). No inline scripts or event
  handlers, no `eval`, no third-party origins: the CSP blocks them in Azure.
- Calendar dates (`cutOffDate`) stay `yyyy-MM-dd` strings: never `Date` or `DatePipe` (one-day shift west of UTC).
  Timestamps (`receivedAt`) render in local time with `DatePipe` (D-103).
- Client-side file checks (extension, empty, size) are UX only; the API is authoritative (D-104).
