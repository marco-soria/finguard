# Brief #29 — VPS readiness: Compose output, one entry container, images on GHCR, configurable AI provider

How to run it (Windows, PowerShell 7, from the repo root; Docker Desktop running):
1. `git switch main; git pull --ff-only` and save this file as `docs/briefs/brief-29-vps-readiness.md`.
2. Start Claude Code: `claude`
3. Prompt: `Read docs/briefs/brief-29-vps-readiness.md and execute it. Present your plan first and wait for my approval.`
4. After the merge: Appendix B (local Compose smoke with real sign-in). Then FinGuard pauses until VestAlign is ready.

| Item | Value |
| --- | --- |
| Branch | `feat/vps-readiness` |
| PR title (exact, becomes the squash commit) | `feat: produce a Docker Compose deployment with one entry container and images on GHCR` |
| Phase | Phase 6 preparation (FinGuard side). The joint VPS briefs (V1–V3) start when VestAlign is ready |

---

## Goal
FinGuard runs as a Docker Compose application on any Linux host with only environment variables: one **web** entry
container (SPA + `/api` forwarding + security headers + runtime config) and one **api** container, using an
external PostgreSQL database. Images are built and pushed to GHCR by GitHub Actions. The AI context provider is a
configuration choice. Proven locally with `docker compose up`; no VPS is involved.

## Context
- Read first and treat as binding: `AGENTS.md`, `CLAUDE.md`, `docs/phase-6-handover.md`, ADR-0021, ADR-0020,
  `docs/decisions.md` (newest delta up to D-450 / R-68), `docs/dev-environment.md` ("Pinned packages").
- The joint deployment contract (planning chat, `vps-joint-deploy-contract.md` v2) applies to FinGuard too; its
  checklist rows 1–14 are the acceptance frame. Key points: one entry container per app; the shared proxy only routes
  by hostname and terminates TLS; one PostgreSQL server with one database and one login role per app; config by env.
- The Azure path (`AddAzureHosting`, `cd.yml`, guard `AZURE_DEPLOY_ENABLED`) must keep compiling and publishing.

## Decisions taken for this brief (Appendix A has the full delta)
| Topic | Decision | Rejected |
| --- | --- | --- |
| Publish target | The AppHost selects the compute environment with a setting `Deploy:Target` = `azure` or `compose` (no default in publish mode: missing or unknown value fails `aspire publish` with a clear message). Compose uses `Aspire.Hosting.Docker` (stable, aligned with the AppHost's Aspire version; report it) | Two AppHosts; deleting the Azure path |
| Database in Compose | The api receives `ConnectionStrings__finguard` from the environment (external server). The generated Compose has **no** PostgreSQL service; a separate `deploy/compose/compose.local.yml` adds PostgreSQL 18 only for the local smoke | Bundling PostgreSQL in the app's Compose (the VPS shares one server) |
| Entry container | New `web` image: multi-stage (pnpm build, then an unprivileged static server, e.g. `nginx-unprivileged` or Caddy; choose with current docs and report). It serves the SPA with SPA fallback, forwards `/api/` to `http://api:8080`, sets the security headers now in `staticwebapp.config.json` (CSP with `ciamlogin.com`, etc.), and writes `runtime-config.json` at container start from env vars (`AUTH_MODE`, `ENTRA_*`; `apiBaseUrl` empty = same origin) | Baking config at build time; CORS in production |
| Api container | Built with the .NET SDK container support (non-root, chiseled or the default .NET 10 runtime image; report the choice). Listens on 8080 inside the network only | A hand-written API Dockerfile unless SDK containers cannot meet the contract |
| Forwarded headers | Trust exactly one proxy hop (`ForwardLimit = 1`, D-316) through the entry container; known networks from config `ForwardedHeaders__KnownNetworks` (CIDR list) | Trusting all networks |
| CORS | Off when the SPA is same-origin (`Cors__AllowedOrigins` empty is valid in Compose mode) | |
| Images | Workflow `images.yml`: on push to `main` and manual dispatch, build `api` and `web` for `linux/amd64` (architecture is a workflow input for V1), push to `ghcr.io/<owner>/finguard-api` and `finguard-web` tagged with the commit SHA and `main`; only `GITHUB_TOKEN` with `packages: write` | Pushing from local machines; `latest` tags |
| AI provider | Generalize the Foundry client to an **OpenAI-compatible endpoint** provider: `Advisory:Model:Endpoint`, `Advisory:Model:Name`, auth `managed-identity` (Azure, existing) or `api-key` (key from env `Advisory__Model__ApiKey`, never logged); Ollama stays for local. Exactly one provider active (D-414). Default in Compose: **no provider** (template only). The real provider is chosen in Phase 6 | Choosing a vendor now |
| Telemetry | OTLP endpoint from env (already supported); Compose output without the Aspire dashboard by default | |
| Pinned packages (R-68) | Try `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` 17.x and `CommunityToolkit.Aspire.OllamaSharp` 17.x; adopt each only if it brings no `Microsoft.Extensions.*` 11.x; record the result either way | |

## Environment rules
- AGENTS.md "Closing a work session"; Aspire runs use `-StartAspire -DevAuth` when dev auth is needed.
- Docker: only containers and images this session creates; `docker compose down` at the end; never remove volumes
  the owner did not create in this session.
- Never push images, never run workflows, never change GitHub settings, Entra or DNS.
- No ids or secrets in committed files; `.env.example` with placeholders only.
- `decisions.md` append-only; planning IDs start after D-450 / R-68.

## Preflight
```powershell
git switch main; git pull --ff-only
git switch -c feat/vps-readiness
scripts/dev-session.ps1 -Snapshot
dotnet build FinGuard.slnx -c Release; dotnet test --no-build -c Release
```
Report: baselines; the `Aspire.Hosting.Docker` version and what `aspire publish` generates today for our model;
the static server choice for `web` with its image and user; the .NET container base image; the package check (R-68).

## Tasks
1. AppHost `Deploy:Target` and the Compose environment (api only, external database, no dashboard).
2. `web` image (Dockerfile under `src/frontend/finguard-web/`), server config, runtime-config entrypoint script.
3. Api container settings (SDK container properties), forwarded headers config, CORS optional.
4. `deploy/compose/`: generated `docker-compose.yaml` (committed output of `aspire publish`, regenerated by a script),
   `compose.local.yml` (PostgreSQL 18 for the smoke), `.env.example`, `README.md` (how to run locally).
5. `images.yml` workflow (+ actionlint).
6. AI provider generalization and options validation.
7. Docs: ADR-0022 "Compose deployment shape" (+ index), `phase-6-handover.md` updated (what is now ready),
   `manual-smoke.md` section "Compose (local)".

## Tests that prove it
- Unit: provider selection (none, Ollama, managed identity, API key; two configured → startup error); API key never
  appears in logs (log capture test); `Deploy:Target` validation.
- AppHost tests: compose target has api and no PostgreSQL service; azure target unchanged (existing tests green).
- Integration: forwarded headers honoured only from a configured network.
- Container smoke (scripted, `scripts/compose-smoke.ps1`): build both images, `docker compose up` with
  `compose.local.yml`, then: `GET /` returns the SPA with the CSP header; `GET /runtime-config.json` reflects env;
  `GET /api/v1/health` (or `/health` through the entry) 200; anonymous protected endpoint 401; `docker compose down`.
- CI: actionlint; the smoke script runs in CI on Linux (Docker available on GitHub runners).
- Existing suites green; E2E twice (dev mode, unchanged).

## Acceptance criteria
- Gates and the compose smoke green; E2E twice; Close-out with "Still running: none" and "compose stack down: yes".
- `aspire publish` succeeds for both targets; `azure` output unchanged except intended edits.
- Contract rows 1–14 answered in the PR body (met / not applicable / deferred to V1–V3 with reason).

## Out of scope
VPS, shared reverse proxy, TLS, DNS, backups, uptime monitor, CD to the VPS, choosing the AI vendor, VestAlign.

## Commit plan
1. `feat: select the publish target and add a Docker Compose environment`
2. `feat: add the web entry container with same-origin api forwarding and runtime config`
3. `feat: make the AI context provider an OpenAI-compatible configuration`
4. `ci: build and push the api and web images to GHCR`
5. `test: add a local Compose smoke test`
6. `docs: add ADR-0022 and update the Phase 6 handover`

## Pull request
- **Title (exact):** `feat: produce a Docker Compose deployment with one entry container and images on GHCR`
- **Body:** `.git/finguard-pr-body.md` (contract checklist + owner steps).
- Close-out block with:
  `git push -u origin feat/vps-readiness` and
  `gh pr create --base main --head feat/vps-readiness --title "feat: produce a Docker Compose deployment with one entry container and images on GHCR" --body-file .git/finguard-pr-body.md`.

## Report back
Plan first (preflight answers); wait for approval. At the end: counts, two E2E runs, the compose smoke output,
the execution delta, the Close-out block.

---

## Appendix A — Decisions delta (session 46: Phase 6 preparation)

| ID | Decision | Notes |
| --- | --- | --- |
| D-451 | VestAlign goes from local straight to the VPS; no Azure phase; its videos are recorded on the VPS | Planning chat (option B) |
| D-452 | VestAlign uses Entra External ID; recommended its own external tenant (`vestalignid`), fallback: FinGuard's tenant with new registrations | Contract v2 |
| D-453 | Each app exposes one entry container (SPA + `/api` forwarding + headers + runtime config); the shared proxy routes by hostname only | Contract v2 |
| D-454 | AppHost publish target chosen by `Deploy:Target` (`azure` / `compose`); Compose output has no database service | |
| D-455 | Images built by GitHub Actions and pushed to GHCR, tagged by commit SHA; architecture decided in V1 | ADR-0021 |
| D-456 | AI context provider is an OpenAI-compatible configuration (managed identity or API key); default in Compose: none | Vendor chosen in Phase 6 |

### Next step
Owner runs Appendix B. FinGuard then pauses. When VestAlign meets the contract, paste its checklist status here and
the joint briefs start: V1 VPS bootstrap, V2 proxy + PostgreSQL + both apps + DNS, V3 CD + backups + monitoring.

---

## Appendix B — Owner steps after merge

1. **Local Compose with real sign-in (optional but recommended, 10 minutes):** in the Entra admin center
   (`finguardid` tenant) add `http://localhost:8080` as an SPA redirect URI of `FinGuard Web`. Then follow
   `deploy/compose/README.md` with Entra values in your local `.env` (never committed), open `http://localhost:8080`,
   sign in, upload `samples/demo/03-breached.csv`, check the evaluation (no AI context: provider off). Stop with
   `docker compose down`.
2. **Images:** after the merge, GitHub → Actions → `images` should be green and two packages appear under your
   profile → Packages (`finguard-api`, `finguard-web`). Keep them **private** for now.
3. Tell the planning chat "repo actualizado".
