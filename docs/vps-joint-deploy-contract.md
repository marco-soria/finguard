# Joint VPS deployment contract — FinGuard + VestAlign (v5)

Superseded (2026-12-22) by marco-soria/marcosoria-infra docs/app-platform-contract.md (v6). This file is kept as the
Phase 6 record; its 'Open for Phase 6' list was resolved there.

**v5, final for Phase 6** (2026-12-09, FinGuard Brief #32): both apps are live on the VPS and deployed by CI (D-510,
D-513). FinGuard's status table below is final; later changes belong to each app's own records.

v5 (2026-12-07, FinGuard Brief #31): rows 15 (version endpoint) and 16 (build once, smoke, publish) are added so a
deploy can prove which commit is live and the published images are exactly the smoke-tested ones (D-481, D-482); a
memory note on Dokploy's control plane is added under "Shape of the deployment" (R-72).

v4 (2026-12-07, FinGuard Brief #30): VestAlign's amendments VA-AR-001 (pgvector PostgreSQL 18 image by digest),
VA-AR-003 (the V2 bootstrap creates `vector`) and VA-AR-004 (no model container; AI options per app) are accepted
(D-469). The new section "Networking with the shared proxy (Dokploy Traefik)" records the agreed networks (D-472).
FinGuard's AI context outside Azure is precomputed offline ([ADR-0023](adr/0023-precomputed-ai-context.md)).

v3 (2026-12-05, after FinGuard Brief #29): row 7 now covers two proxies in a row, the private subnet is per app, the
AI provider note follows D-456 (revised), the reusable list includes the Compose files, and "FinGuard status" records
FinGuard against rows 1–14. FinGuard's side: [ADR-0022](adr/0022-compose-deployment-shape.md),
[phase-6-handover.md](phase-6-handover.md).

Purpose: paste this into the VestAlign planning project so VestAlign is built to deploy next to FinGuard on one VPS
without per-project infrastructure work. It records what both projects must provide. Tooling choices (VPS provider and
size, Dokploy or plain Compose, reverse proxy, AI provider) are decided in the joint Phase 6 with current docs.

## Paths to the VPS (agreed 2026-12-05)

- **FinGuard**: local → Azure (Phase 5, archived as `v1.0.0-azure`) → VPS.
- **VestAlign**: local → VPS directly. No Azure deployment, no Azure-hosted services. Its videos are recorded on the
  VPS. The only Azure-side dependency is its Entra External ID tenant (free core tier, first 50,000 monthly active
  users).

## Shape of the deployment (agreed direction)

- One Linux VPS running Docker Compose.
- One reverse proxy terminating TLS for both apps; one subdomain per app under `marcosoria.dev`
  (`finguard.marcosoria.dev`, `vestalign.marcosoria.dev`).
- One PostgreSQL 18 server from the `pgvector/pgvector:pg18` image
  (a superset of `postgres:18`), pinned by digest (VA-AR-001), with one database and one login role per app; no
  cross-database access. The V2 bootstrap creates, as a superuser and before VestAlign's api starts,
  `CREATE EXTENSION IF NOT EXISTS vector SCHEMA public` in the `vestalign` database (VA-AR-003). App roles are never
  superusers.
- Each app's Compose network has its own fixed private subnet (FinGuard `10.89.0.0/24`, VestAlign `10.90.0.0/24`; see
  "Networking with the shared proxy").
- Container images built in each repository's GitHub Actions and pushed to GHCR.
- Microsoft Entra External ID for both apps (see "Identity for VestAlign").
- Backups and uptime monitoring shared (decided in Phase 6).
- Memory: Dokploy's control plane (panel, its database, Traefik) can use about 1.5 GB of RAM at rest (reference course
  measurement); the 8 GB VPS keeps headroom. Measure in V1.

## What each app must provide (VestAlign checklist)

| #   | Requirement                                                                                                                                                                                                                                                       | Why                                                                          |
| --- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------- |
| 1   | Aspire AppHost that publishes to **Docker Compose** (`Aspire.Hosting.Docker`, `aspire publish`), with a stable package version aligned with the Aspire version in use                                                                                             | One generation path for both apps                                            |
| 2   | **One entry container per app**: a web container serves the SPA at `/` and forwards `/api/...` (versioned, e.g. `/api/v1`) to the API container on the app's private network. The shared proxy only routes by hostname to that entry container and terminates TLS | No CORS in production; the shared proxy knows nothing about each app's paths |
| 3   | All configuration from **environment variables** (12-factor); no secrets in images or the repo; a documented `.env.example`                                                                                                                                       | The VPS injects config; secrets live in the VPS secret store                 |
| 4   | Health endpoints `/health` (readiness, checks the database) and `/alive` (liveness), unauthenticated, never calling an AI model                                                                                                                                   | Proxy and uptime checks                                                      |
| 5   | **Database migrations at startup** guarded by a PostgreSQL advisory lock, idempotent                                                                                                                                                                              | Zero manual DB steps on deploy                                               |
| 6   | Connection string per app pointing to its own database and role; schema names may repeat across apps                                                                                                                                                              | Isolation on a shared server                                                 |
| 7   | Two proxies in a row (shared proxy → entry container → API): the entry container takes the client IP from `X-Forwarded-For` only when the peer is the shared proxy's network (env var, empty = trust nobody) and sends the API **one** value, replacing the caller's header, never appending; `X-Forwarded-Proto` only from the trusted proxy. The API trusts forwarded headers only from its own private network (known network list, `ForwardLimit = 1`), loopback when unset. HTTPS assumed at the proxy | Correct client IPs for rate limits and logs; an appended header would make every visitor the proxy's IP and the per-IP limit global |
| 8   | Structured logs to stdout; OpenTelemetry via OTLP endpoint taken from env vars (exporter optional)                                                                                                                                                                | One observability setup for both                                             |
| 9   | Auth: JWT bearer against Entra External ID with authority/audience/scope from env vars; dev-only auth that cannot be enabled in production                                                                                                                        | Same identity setup as FinGuard                                              |
| 10  | SPA reads runtime config from a `runtime-config.json` served by the container (API base `/api`, Entra client ids), not baked at build time                                                                                                                        | One image for every environment                                              |
| 11  | Images: non-root user, pinned base images, `pnpm` for the Angular build, multi-stage builds, image size reasonable                                                                                                                                                | Security and pull time on a small VPS                                        |
| 12  | Memory budget: the API runs within ~512 MB; no in-process model; AI calls (if any) go to an external endpoint or stay off by a setting. No model container runs on the VPS (VA-AR-004)                                                                                                                            | Two apps + PostgreSQL share one small VPS                                    |
| 13  | Rate limiting and upload limits enabled in production defaults                                                                                                                                                                                                    | Public internet exposure                                                     |
| 14  | CD workflow: build, test, push images to GHCR with an immutable tag (commit SHA); deployment step added in Phase 6                                                                                                                                                | Same pipeline shape for both                                                 |
| 15  | **Version endpoint**: The full commit SHA is baked into every image at build time. The entry container serves `/version.json` and the api serves a version endpoint (FinGuard: `/api/v1/version`), both anonymous, returning only `{ "sha": "<40 chars>" }`. The deploy verification compares both with the expected SHA. | Anyone can prove which commit is live |
| 16  | **Build once, smoke, publish**: CI builds each image once, smoke-tests that exact image (health, entry, version), then publishes it with an immutable full-SHA tag (never overwritten) and a moving tag, and records the digest. Nothing is built on the VPS. | The published image is the tested one |

## FinGuard status (after V3)

| #   | Status | Where / what is left |
| --- | --- | --- |
| 1   | Met | `Aspire.Hosting.Docker` 17.0.0 = `AspireVersion`; `Deploy:Target=compose`, `scripts/compose-publish.ps1` |
| 2   | Met | `web` (nginx) serves `/` and forwards `/api/`, `/health`, `/alive` to `api:8080`; only `web` publishes a port |
| 3   | Met | `deploy/compose/.env.example`; no ids or secrets in images or the repo |
| 4   | Met | `/health` checks the database (Npgsql data source); `/alive` is the self check; no model call; anonymous |
| 5   | Met | `pg_advisory_lock` around every module's migrations at startup (`ModuleMigrations`, D-352) |
| 6   | Met | `FINGUARD_DB_CONNECTION_STRING`; module schemas inside FinGuard's own database. Database and role created in V2 |
| 7   | Met | `TRUSTED_PROXY_CIDR` on `web`, `ForwardedHeaders__KnownNetworks=10.89.0.0/24` on the api. Proven in V2 with two real clients: the 21st anonymous request from one IP answered 429, another IP answered 200 (R-69 closed, D-502) |
| 8   | Partly | Logs go to stdout as plain console text (message templates, not JSON); OTLP from `OTEL_EXPORTER_OTLP_ENDPOINT`, with no telemetry backend on the VPS. Does not block Phase 6: JSON console logs in Production and a telemetry backend, if needed, are open items (D-513) |
| 9   | Met | Authority and audience from env; the `access_as_user` scope is fixed in code (D-370) and the SPA's scope comes from env; `/dev/token` exists only in Development |
| 10  | Met | `runtime-config.json` written at container start; `apiBaseUrl` empty = same origin (`/api/v1`) |
| 11  | Met | Non-root (web uid 101, api uid 1654), multi-stage pnpm build, every base image pinned by digest (the api's `ContainerBaseImage` keeps the tag beside the digest); sizes web 61 MB, api 239 MB |
| 12  | Met | No in-process model and no model container; the AI context comes from the precomputed catalog, which is data only (ADR-0023). `compose-smoke.ps1` prints `docker stats` for the api: about 84 MiB after startup, migrations and the smoke requests (three runs, 2026-12-05). On the VPS the api uses about 330 MiB at rest; `mem_limit` 768m (D-508) |
| 13  | Met | Rate limits on by default (120 reads, 20 anonymous, 10 uploads per minute), upload 5 MB (nginx 6 MB envelope) |
| 14  | Met | `images.yml` runs on `workflow_run` of CI, only when CI succeeded for a push to `main` in this repository, and builds the commit CI tested (full-SHA and `main` tags, linux/amd64); also `workflow_dispatch`. Deployment step: the `deploy` job runs after the push (gate `DEPLOY_ENABLED` and head of `main`), reaches Dokploy through Tailscale (`tag:ci`) and verifies the live SHA with `verify-release.ps1 -WaitSeconds 300` (`docs/runbooks/vps-deploy.md`). Verified 8/8 in V3; rollback by full SHA proven (D-510) |
| 15  | Met | Both images take the full SHA at build time (api `-p:FinGuardSha`, web `--build-arg FINGUARD_SHA`; `dev` locally) and carry it as the `org.opencontainers.image.revision` label. `web` serves `/version.json`, the api `GET /api/v1/version` (anonymous, rate-limited like other anonymous requests, `Cache-Control: no-store`). Every CI deploy verifies both against the expected SHA (`verify-release.ps1`) |
| 16  | Met | `images.yml` builds both images once into the runner's engine, runs `scripts/compose-smoke.ps1` against those images (health, entry, both version endpoints and labels equal the SHA), then pushes the full-SHA tag and `main` from that same image, checked to share one digest; digests in the job summary. An existing full-SHA tag is reused, never overwritten; a registry error fails the job (`scripts/ghcr-tag-state.sh`) |

## Identity for VestAlign

| Option                                                           | Setup                                                                                                                    | Trade-off                                                         |
| ---------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------ | ----------------------------------------------------------------- |
| **A. Its own external tenant, e.g. `vestalignid`** (recommended) | About 30 minutes following FinGuard's `docs/runbooks/entra-setup.md`; link it to the same Azure subscription for billing | Sign-in URL and branding say VestAlign; the apps stay independent |

Separate SPA and API app registrations, email one-time code, self-service sign-up user flow, API scope
`access_as_user`, redirect URIs `http://localhost:4200` and the VPS origin.

## Reusable from the FinGuard repository (copy and adapt, do not reference)

- Runbook: `docs/runbooks/entra-setup.md`.
- Frontend auth: `AuthProvider` abstraction over `@azure/msal-browser`, `runtime-config.json` loading, guest guard with
  safe `returnUrl`, provisioned guard with `/me` cache.
- Backend: JWT bearer setup with required scope, dev-only auth isolated from production, `ForwardedHeaders`, rate
  limiting partitions, ProblemDetails errors, startup migrations under an advisory lock, `/health` and `/alive`.
- Tooling: `scripts/dev-session.ps1` (snapshot, start, stop, `-DevAuth`), `AGENTS.md` session rules, PR body flow.
- Security headers (CSP, frame-src for `ciamlogin.com`): already re-expressed for nginx in
  `src/frontend/finguard-web/docker/security-headers.conf`.
- Entry container (Brief #29): `src/frontend/finguard-web/Dockerfile` (pnpm build, `nginx-unprivileged` by digest),
  `docker/default.conf` (SPA fallback, `/api/` forwarding, cache rules), `docker/proxy.conf` (single `X-Forwarded-For`),
  `docker/40-finguard-config.sh` (`runtime-config.json` and trusted-proxy settings from env vars).
- Compose and CI (Brief #29): `Deploy:Target` in the AppHost, `scripts/compose-publish.ps1`, `deploy/compose/`
  (`compose.local.yml`, `.env.example`, README), `scripts/compose-smoke.ps1`, `.github/workflows/images.yml`, the
  SDK container properties in `FinGuard.Api.csproj`.

## Networking with the shared proxy (Dokploy Traefik)

- Each app's `web` joins two networks: its own app network (fixed subnet: FinGuard `10.89.0.0/24`, VestAlign
  `10.90.0.0/24`) and the external `dokploy-network`, where Traefik runs. `api` joins only its app network (and its
  database network). Traefik labels go on `web` only, with `traefik.docker.network=dokploy-network`.
- Row 7 on the VPS: `TRUSTED_PROXY_CIDR` of each `web` = the subnet of `dokploy-network` (read with
  `docker network inspect` in V1 and recorded); the api keeps trusting only its app subnet.
- Dokploy "Isolated Deployments" stays **off** (it renames networks and would break the fixed subnets); no
  `container_name` in compose files.
- Each app reaches PostgreSQL through its own network shared only with the database container
  (`finguard-db-net`, `vestalign-db-net`), so the two apis never share a network.
- Images are pulled by immutable SHA tag from GHCR; nothing is built on the VPS. Packages are public (the repositories
  are public and images hold no secrets).

## Open for Phase 6 (do not decide earlier)

- VPS provider and size; Dokploy vs plain Compose + proxy; Caddy vs Traefik.
- AI options per app: **off** (template only), **precomputed offline**
  (generated on the developer machine with any model, validated, reviewed, shipped as data), or **a hosted API**
  (requires the app's own ADR change for credentials). FinGuard uses precomputed offline (ADR-0023).
- Backup target and schedule; uptime monitor.
- Whether both apps share one Compose project or two projects on one Docker network.
