# ADR-0022: Compose deployment shape

- Status: Accepted
- Date: 2026-12-05
- Amends: ADR-0016 (trusted forwarded-headers peers), ADR-0019 (the security headers also live in the web image)

## Context
Phase 6 runs FinGuard and VestAlign on one VPS with Docker Compose, one shared reverse proxy and one shared PostgreSQL
server (ADR-0021). The joint deployment contract ([vps-joint-deploy-contract.md](../vps-joint-deploy-contract.md)) asks each app for one entry container, configuration by
environment variables only, and images from a registry. FinGuard's Azure path (ADR-0017 to ADR-0020) must keep working:
it is archived but reproducible (D-443).

## Decision
1. **Publish target (D-454).** The AppHost reads `Deploy:Target` in publish mode: `azure` (the existing Container Apps
   model) or `compose` (`Aspire.Hosting.Docker`). A missing or unknown value fails the publish. `aspire run` ignores it.
2. **Compose output.** `scripts/compose-publish.ps1` writes `deploy/compose/docker-compose.yaml`, which is committed:
   - `api`: the Api image, port 8080 inside the network only, `ASPNETCORE_ENVIRONMENT=Production`, the database from
     `FINGUARD_DB_CONNECTION_STRING` (an external server; no PostgreSQL service), Entra values from variables.
   - `web`: the entry container, the only published port (`WEB_PORT`, default 8080).
   - One bridge network with the fixed subnet `10.89.0.0/24`, no Aspire dashboard.
   `compose.local.yml` adds PostgreSQL 18 in tmpfs for local runs and the smoke test only.
3. **Entry container (D-453).** `src/frontend/finguard-web/Dockerfile`: a pnpm build, then
   `nginxinc/nginx-unprivileged` (stable, pinned by digest, uid 101). nginx serves the SPA with the SPA fallback,
   forwards `/api/`, `/health` and `/alive` to `http://api:8080` (Docker DNS, re-resolved), sets the headers of
   `staticwebapp.config.json` with `connect-src 'self'` (same origin, no CORS), and a start script writes
   `runtime-config.json` from `AUTH_MODE` and `ENTRA_*` with an empty `apiBaseUrl`. Invalid values stop the container.
4. **Two proxies in a row.** On the VPS a request passes the shared proxy, then nginx, then the Api. nginx takes the
   client address from `X-Forwarded-For` only when the TCP peer is in `TRUSTED_PROXY_CIDR` (`real_ip`, recursive;
   empty by default = trust nobody), and sends the Api a single `X-Forwarded-For: $remote_addr`, replacing what the
   caller sent. `X-Forwarded-Proto` is passed on only from a trusted peer and only as `http` or `https`; otherwise it is
   the connection's scheme.
5. **Trusted peers in the Api (amends ADR-0016).** Secure by default: with no setting the Api trusts loopback only
   (ASP.NET Core's default, restored even when `ASPNETCORE_FORWARDEDHEADERS_ENABLED` clears the lists).
   `ForwardedHeaders:KnownNetworks` (CIDR list) trusts those ranges: Compose sets the subnet above.
   `ForwardedHeaders:TrustAllNetworks=true` keeps the Phase 5 behaviour and is set only by the Azure AppHost path,
   where the ingress addresses are not fixed. Setting both fails the start. `ForwardLimit = 1` stays (D-316).
6. **CORS.** An empty `Cors:AllowedOrigins` is valid outside Development and allows no cross-origin caller. The Azure
   AppHost always sets the Static Web Apps origins (D-395).
7. **Api image.** .NET SDK container support (`dotnet publish -t:PublishContainer`), base
   `mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra`, pinned by digest (`ContainerBaseImage`): non-root
   `app` user, port 8080, ICU and tzdata kept.
   No Dockerfile. The Azure deploy builds the same image.
8. **Images (D-455).** `.github/workflows/images.yml` builds both images after CI succeeded for a push to `main`
   (`workflow_run`, the commit CI tested) and on manual dispatch, `linux/amd64` only (D-473), and pushes
   `ghcr.io/<owner>/finguard-api` and `finguard-web` tagged with the full commit SHA and `main`, never `latest`, with
   `GITHUB_TOKEN` (`packages: write`) only. Build once (D-482): each image is built once into the runner's engine,
   `scripts/compose-smoke.ps1` tests those exact images (including the version endpoints of D-481), and only then is the
   full-SHA tag pushed and `main` moved to the same digest. An existing full-SHA tag is reused, never overwritten.
9. **AI provider.** None in Compose: the template narrator writes every advisory (ADR-0014, ADR-0015). The provider for
   non-Azure hosts, and any credential it needs, is chosen in Phase 6 with the vendor (D-456 revised); ADR-0020's
   no-keys rule is unchanged.
10. **Telemetry.** No dashboard in the Compose output; `OTEL_EXPORTER_OTLP_ENDPOINT` on the api exports when set.

## Consequences
- `scripts/compose-smoke.ps1` proves the shape locally and in CI (`compose-smoke` job): SPA and CSP, SPA fallback,
  runtime config from the environment, `/health` through web, an anonymous 401, and a spoofed `X-Forwarded-For` that
  does not change the client address the Api sees.
- `docker-compose.yaml` is generated output: change the AppHost and rerun `compose-publish.ps1`, never edit it by hand.
- The VPS must set `TRUSTED_PROXY_CIDR` to the shared proxy's network, or every visitor shares one anonymous rate-limit
  partition (the proxy's address). Verify with two real clients in V2 (R-69).
- The Azure `aspire publish` output changes by one environment variable (`ForwardedHeaders__TrustAllNetworks`); the
  Azure deploy now needs `Deploy__Target=azure` (set in `cd.yml`).
- Static Web Apps keeps `staticwebapp.config.json`; the web image has its own copy of the headers in
  `docker/security-headers.conf`. A header change is made in both files.

## Alternatives considered
- **Two AppHosts, or deleting the Azure path**: duplicate wiring, or an archived deployment that cannot be reproduced.
- **PostgreSQL in the app's Compose file**: the VPS shares one server with one database and role per app (ADR-0021).
- **Caddy for the entry container**: its official image runs as root; nginx-unprivileged runs as uid 101 by default.
- **Baking the runtime config into the image**: one image per environment and ids in the registry.
- **Appending to `X-Forwarded-For` in nginx**: with `ForwardLimit = 1` the Api would see the shared proxy's address for
  every visitor and the anonymous limit would become global.
- **An OpenAI-compatible provider with an API key now**: conflicts with ADR-0020 (no keys); decided with the vendor in
  Phase 6.
