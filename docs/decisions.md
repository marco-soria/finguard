# FinGuard — decisions log

Paste this file into the Claude Project knowledge and update it at the end of every session
("Decisions delta"). Newest delta first.

## Delta 2026-12-22 (session 60: security fix GHSA-r5w3-c3gf-w53h / CVE-2026-142212)

Branch `fix/yamldotnet-ghsa-r5w3`. Maintenance, no brief file. High: stack exhaustion in YamlDotNet before 18.1.2 when
loading a crafted YAML document. NuGetAudit failed restore (NU1903) on PR #69, a docs-only change.

### Decisions (session 60)
| ID | Decision | Notes |
| --- | --- | --- |
| D-521 | Security fix: transitive pin `YamlDotNet` 18.1.2 (was 18.1.0) in "Security pins". It arrives through `Aspire.Hosting` 17.0.1 and `KubernetesClient` 19.0.2, only in `FinGuard.AppHost` and `FinGuard.AppHost.Tests`; the Api does not reference it. Drop the pin once the parents resolve 18.1.2 or later without it | https://github.com/advisories/GHSA-r5w3-c3gf-w53h. Rejected: `NuGetAuditSuppress` (a fix exists, D-516) |

### Results
- `dotnet restore` clean; vulnerable-package guard `RESULT: PASS (0 blocking, 0 warnings, 0 suppressed)`.
- `dotnet format --verify-no-changes` clean; Release build 0 warnings; 865 tests passed (0 failed, 0 skipped).
- `scripts/compose-publish.ps1`: `deploy/compose/docker-compose.yaml` unchanged.
- `scripts/compose-smoke.ps1`: both images built, 12 PASS.

## Delta 2026-12-13 (session 59: Aspire 17.0.1 patch)

Branch `chore/aspire-17-0-1`. Maintenance, no brief file. Aspire 17.0.1 (patch, released 2026-12-04).

### Decisions (session 59)
| ID | Decision | Notes |
| --- | --- | --- |
| D-520 | Aspire 17.0.0 → 17.0.1: `AspireVersion` 17.0.1 (all `Aspire.*` packages, including `Aspire.Hosting.Testing`); `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` back on `AspireVersion` (property `AspireNpgsqlEfVersion` removed, version unchanged); `CommunityToolkit.Aspire.Hosting.Ollama` on its own property `AspireOllamaHostingVersion` 17.0.0 (no stable 17.0.1 on NuGet). Aspire CLI pin 17.0.1 (`cd.yml`, `docs/ci-cd.md`, `docs/dev-environment.md`) | Owner-approved. Moves the Ollama hosting package back to `AspireVersion` when a matching stable patch exists |

### Results
- NuGet (2026-12-13): 17.0.1 stable for every `Aspire.*` package used and `Aspire.Cli`;
  `CommunityToolkit.Aspire.Hosting.Ollama` newest 17.0.0. `CommunityToolkit.Aspire.OllamaSharp` stays 13.6.1 (R-51).
- No AppHost-under-MTP workaround property existed in the repo; nothing to remove. `.github/dependabot.yml` has no
  `Aspire.*` ignore rule (only the semver-major rules); no doc sentence needed a change.
- `dotnet format --verify-no-changes` clean; Release build 0 warnings; 865 tests passed (0 failed, 0 skipped);
  vulnerable-package guard `RESULT: PASS (0 blocking, 0 warnings, 0 suppressed)`.
- AppHost started once (`-StartAspire -DevAuth`, SDK 17.0.1): `api`, `postgres`, `finguard`, `web` Running/Healthy,
  `/health` 200.
- `scripts/compose-publish.ps1` with Aspire CLI 17.0.1: `deploy/compose/docker-compose.yaml` identical to `main`
  (no changes; the infra repo's `apps/finguard` compose and check-drift are unaffected).
- `scripts/compose-smoke.ps1`: both images built, smoke passed.
- Git Bash still needs `aspire.cmd` with CLI 17.0.1 (the shim is still a `.cmd`).

## Delta 2026-12-13 (session 58: December 2026 .NET security update, Brief #33)

Branch `fix/december-2026-security-update`. Brief `docs/briefs/brief-33-december-security-update.md`. The December 8,
2026 servicing release (runtime 10.0.16, SDK 10.0.405 / 10.0.116) fixes 23 CVEs per the official 10.0
`releases.json`, among them CVE-2026-128145 (GHSA-jhxf-6qff-p2jg, .NET DoS) and CVE-2026-136567 (NuGet client RCE, SDK
only). Most of the brief had already shipped in session 57 (D-514 pin and base image, D-515 guards, D-516 escape
hatch); this session closes the gaps. The brief's Appendix A IDs (D-522–D-525) are not used: the next free ID was D-517.

### Decisions (session 58)
| ID | Decision | Notes |
| --- | --- | --- |
| D-517 | SDK to the December 2026 SDK in the same feature band: `global.json` 10.0.403 → 10.0.405 (source: official 10.0 `releases.json`, release 2026-12-08); CI reads it only through `global-json-file`. `ContainerBaseImage` keeps the verified index digest `sha256:ec3eec86…` (equal for `10.0.16-noble-chiseled-extra` and `10.0-noble-chiseled-extra`), and its tag text now names the patch version (`10.0.16-noble-chiseled-extra`) | Rejected: jumping feature band; leaving the SDK on 10.0.403 (exposed to CVE-2026-136567) |
| D-518 | `MicrosoftNet10Version` 10.0.15 → 10.0.16. The `Microsoft.Bcl.Cryptography` 10.0.16 pin stays: it arrives through `Microsoft.IdentityModel.Tokens` 8.19.2 (via JwtBearer), and without the pin it still resolves 10.0.2 (restore fails with NU1903). The guard script prints `RESULT: PASS\|FAIL (<n> blocking, <n> warnings, <n> suppressed)`, fails closed on empty output too, and is tested by Pester 5 (`check-vulnerable-packages.Tests.ps1`, 10 cases, no network) in CI's `infra` job | Rejected: dropping the pin with the bump (the parent package does not bring 10.0.16) |
| D-519 | Monthly security-update routine for maintenance mode: `docs/runbooks/security-updates.md` (release metadata, SDK in band, runtime packages, try every pin, base image digest, guards, deploy, verify), linked from the README | Rejected: tribal knowledge |
| Open | `pnpm audit --audit-level high` for the frontend in CI (follow-up; may fail on existing advisories) | |

### Results
- `dotnet list FinGuard.slnx package --vulnerable --include-transitive`: before and after, no vulnerable packages (the
  session 57 pin was already on `main`); without the pin, `Microsoft.Bcl.Cryptography` 10.0.2 High in Api,
  Api.IntegrationTests and ArchitectureTests.
- `Microsoft.AspNetCore.Grpc.JsonTranscoding`, `System.Security.Cryptography.Cose`, `System.Net.Http.WinHttpHandler`:
  not referenced by any project.
- `dotnet format --verify-no-changes` clean; Release build 0 warnings; 865 tests passed (0 failed, 0 skipped).
- Guard on the solution: `RESULT: PASS (0 blocking, 0 warnings, 0 suppressed)`; against a nonexistent solution:
  `RESULT: FAIL`, exit 1 (not committed). Pester 10/10 on Pester 5.9.2 and 6.3.0. actionlint (pinned image) clean.
- NU1903 demo: with the pin removed, restore failed with `error NU1903` for GHSA-jhxf-6qff-p2jg in the three projects.
- Api image built as in `images.yml` (`-t:PublishContainer`, linux-x64) on `10.0.16-noble-chiseled-extra@sha256:ec3eec86…`;
  `docker run --rm --entrypoint /usr/share/dotnet/dotnet <image> --list-runtimes` lists Microsoft.NETCore.App and
  Microsoft.AspNetCore.App 10.0.16.

## Delta 2026-12-09 (session 57: security fix GHSA-jhxf-6qff-p2jg / CVE-2026-128145)

Branch `fix/cve-2026-128145`. High, unauthenticated DoS via crafted JSON/CBOR; affected .NET runtime, System.Text.Json,
System.Formats.Cbor and Microsoft.Bcl.Cryptography 10.0.0–10.0.15; fixed in 10.0.16. Reported by VestAlign's CI.

### Decisions (session 57)
| ID | Decision | Notes |
| --- | --- | --- |
| D-514 | Security fix: transitive pin `Microsoft.Bcl.Cryptography` 10.0.16 (the only package NuGet reported; was 10.0.2 in Api, Api.IntegrationTests, ArchitectureTests); api base image `aspnet:10.0-noble-chiseled-extra` moved from `sha256:34effe1d…` (runtime 10.0.15) to `sha256:ec3eec86…` (`DOTNET_VERSION`/`ASPNET_VERSION` 10.0.16 per `docker image inspect`, also in the built `finguard-api:smoke`) | https://github.com/advisories/GHSA-jhxf-6qff-p2jg |
| D-515 | Two vulnerability guards. NU1903/NU1904 removed from `WarningsNotAsErrors` (NuGetAudit errors on High/Critical). Plus `scripts/check-vulnerable-packages.ps1` in CI's `backend` job: parses `dotnet list package --vulnerable --include-transitive --format json`, fails on High/Critical, warns on Low/Moderate in the job summary, honours `NuGetAuditSuppress`, fails closed when the source cannot be reached; tested by `check-vulnerable-packages.test.ps1` in the `infra` job. Reason: NuGetAudit's database lagged the package metadata; on 2026-12-09, with the pin removed, restore passed while `dotnet list` reported the advisory | Owner, this session |
| D-516 | Emergency escape hatch: suppress only the blocking advisory with `<NuGetAuditSuppress Include="<advisory URL>" />` in `Directory.Build.props`, record it here with an expiry date and the link, remove it when a fix ships; never put NU1903/NU1904 back into `WarningsNotAsErrors` | Runbook `vps-deploy.md`, "Base image digest and vulnerable packages" |

### Results
- `dotnet list FinGuard.slnx package --vulnerable --include-transitive`: before, `Microsoft.Bcl.Cryptography` 10.0.2
  High in 3 projects; after, no vulnerable packages in any project.
- build (0 warnings), 865 tests passed, `dotnet format --verify-no-changes`, compose smoke on the new base (12 PASS),
  actionlint (pinned image) clean, `check-vulnerable-packages.test.ps1` 8/8.
- Preflight: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` newest 17.x is 17.0.1 (pinned, no change);
  `CommunityToolkit.Aspire.OllamaSharp` newest is 17.0.0, so it stays on 13.6.1.

## Delta 2026-12-09 (session 56: Phase 6 close-out, Brief #32 Part A)

Branch `docs/phase-6-close-out`. Brief `docs/briefs/brief-32-phase-6-close-out.md`, Part A. Docs only.

### Decisions (session 56)
| ID | Decision | Notes |
| --- | --- | --- |
| D-510 | V3 closed: CI deploys through Tailscale and Dokploy verified for both apps; rollback by full SHA proven | Owner report 2026-12-09 |
| D-511 | Backups running (daily per database + Dokploy Web Server with encryption key to R2, 7-day lock); freshness 3/3; VestAlign restore proven | |
| D-512 | UptimeRobot monitors on `/health` for both apps | |
| D-513 | Phase 6 closed; release `v2.0.0-vps` marks the VPS version; FinGuard enters maintenance mode (monthly checklist in `marcosoria-infra`) | This brief |
| R-74 | Closed: 9.0 MB upload through Traefik in 1.96 s | |
| Open | Count-comparison restore drill for VestAlign and one for FinGuard; UptimeRobot DOWN/UP test alerts; calendar reminders for the Dokploy API keys (1 year) and R2 tokens; JSON console logs in Production (VestAlign already has them) and a telemetry backend, if needed | First monthly maintenance |

### Results
- Joint contract v5 marked final for Phase 6. FinGuard rows 7 and 12 are Met; row 8 stays Partly (plain-text console
  logs, no telemetry backend) and does not block Phase 6 (owner decision); its remainder is in the Open row.
- README "Azure" section renamed "Deployment" (VPS current, Azure archived); deployment view added to
  `docs/architecture/overview.md`; `docs/phase-6-handover.md` marked closed; release notes
  `.github/release-notes/v2.0.0-vps.md`.
- Mermaid diagram checked by hand against GitHub's syntax; the owner confirms it renders in the PR preview.
- Preflight: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` newest 17.x is 17.0.1 (pinned, no change);
  `CommunityToolkit.Aspire.OllamaSharp` newest is 17.0.0, so it stays on 13.6.1.

## Delta 2026-12-09 (session 55: V2 closed, V3 planning; Part A2 VPS deploy)

Branch `feat/vps-deploy`. Brief `docs/briefs/brief-v3-ci-deploy-backups-monitoring.md`, Part A2 (Part A1 merged in
`marcosoria-infra` as `d03b584`).

### Planning decisions (session 55)
| ID | Decision | Notes |
| --- | --- | --- |
| D-502 | V2 closed: both apps live on `ms-prod-1` (FinGuard `057c8fd…`, VestAlign `c2bb5ce…`), verify-release 8/8 each, networks and ports as designed, real-IP rate limiting proven (R-69 closed) | Owner report 2026-12-09 |
| D-503 | HTTP→HTTPS redirect configured on Traefik's `web` entrypoint in Dokploy's `traefik.yml`; documented in `marcosoria-infra` | Manual change in V2 |
| D-504 | CI deploy per app repo after the image push, through Tailscale (`tag:ci` → `ms-prod-1:3000` only) and Dokploy's API, verified by SHA + health with the infra repo script | Notes 09–10 |
| D-505 | Dokploy `IMAGE_TAG=main`; rollback by full SHA; supersedes D-501 for normal deploys | |
| D-506 | Backups: R2 `ms-prod-backups`, daily per database + Dokploy Web Server with encryption key, lock 7 d / keep 8, freshness check in GitHub Actions, one restore drill per database | Notes 11–12 |
| D-507 | UptimeRobot on `/health` for both apps; monthly maintenance checklist | Note 13 |
| D-508 | FinGuard api `mem_limit` 768m (330 MiB at rest on the VPS) | Watch in maintenance |
| R-74 | Still open: 11 MB was rejected by the API (413) as designed; a ~9 MB upload time through Traefik is measured in B8 | |

### Implementation decisions (Part A2)
| ID | Decision | Notes |
| --- | --- | --- |
| D-509 | `images.yml` `deploy` job: `needs: images`, runs on `workflow_run` or `workflow_dispatch` with `deploy: true`, environment `production`, concurrency `ms-prod-finguard` without cancelling. `DEPLOY_ENABLED` is read by the first step, not a job-level `if` (environment variables are not available there); the step writes "disabled", "stale commit" or "Deploying <sha>" to the summary. Tailscale action v4.4.0 by SHA (OAuth, `tag:ci`; the action creates the key with `ephemeral=true&preauthorized=true`); Dokploy `POST /api/compose.deploy` with the `x-api-key` header and `curl --fail-with-body`; `verify-release.ps1` from `marcosoria-infra` at `d03b584` with `-WaitSeconds 300`, receipt in the summary | `docs/runbooks/vps-deploy.md`; contract row 14 met |

### Results
- actionlint (pinned image) clean. No workflow run, no call to Tailscale, Dokploy or the VPS: the owner checks the first
  run in B4.
- Preflight: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` newest 17.x is 17.0.1 (pinned, no change);
  `CommunityToolkit.Aspire.OllamaSharp` 17.0.0 needs `Microsoft.Extensions.AI` 11.0.0, so it stays on 13.6.1.

## Delta 2026-12-08 (session 52: first real `images.yml` run after #61)

Branch `fix/images-move-main`. The first run after the merge failed closed in "Move main and record the digests":
`ghcr.io/marco-soria/finguard-api:main is sha256:c521bb67…, expected sha256:0ce69788…`. Both full-SHA tags were
pushed (the exists check answered `missing` for both, the smoke passed); `finguard-api:main` was left on the new index,
`finguard-web:main` was not moved.

| ID | Decision | Notes |
| --- | --- | --- |
| D-490 | Supersedes the `imagetools create` part of D-488. `main` is moved by `docker push` of the image behind the full-SHA tag: the image built in this run, or, when that tag already existed, the registry's image pulled first (never this run's rebuild). The digest check stays. Cause: with one source, `docker buildx imagetools create` wrapped the pushed image manifest in a new index (run log: `pushing sha256:c521…` after `copying sha256:0ce6…`); reproduced against a local `registry:2`, and with `--prefer-index=false` an existing tag was not always moved. `docker push` of the same image, and pull then push, kept the digest in every local try (overlay2 store, as on the runners) | `images.yml` |
| R-73 | Closed: on GHCR the exists check answered `missing` for new tags with `GITHUB_TOKEN`, as expected | |

### Results
- actionlint (pinned image) clean. Local `registry:2` tries: default `imagetools create` changed the digest once; `docker push` of the same image and pull-tag-push kept it every time. Not run in GitHub: the owner checks the next `images.yml` run.

## Delta 2026-12-08 (session 51: course notes review; Brief #31 release verification, joint contract v5)

Branch `feat/release-verification` (after #60). ADR-0022 item 8 amended (build once, `linux/amd64` only). Joint
contract v5 (rows 15–16, Dokploy memory note).

### Planning decisions (session 51: course notes review)
| ID | Decision | Notes |
| --- | --- | --- |
| D-481 | Release verification: full SHA baked into images; `/version.json` (entry) and `/api/v1/version` (api); deploy verified by SHA + readiness | Contract row 15 |
| D-482 | Build once: the published images are exactly the smoke-tested ones; immutable full-SHA tags, digests recorded | Contract row 16 |
| D-483 | The owner's course notes (`notasvps/`, Project only) are the reference for V1–V3; the FinGuard planning project adapts them; VestAlign receives only the contract | |
| D-484 | Dokploy domains through its Domains tab (it injects the Traefik labels and `dokploy-network`), auto-deploy off; deploys triggered by CI through Dokploy's private API over Tailscale (`tag:ci` limited to port 3000) | Notes 06–10 |
| D-485 | Shared PostgreSQL runs as a Dokploy Compose service so Dokploy's built-in backups to R2 cover each database; plus Dokploy Web Server backups with the encryption key | Notes 11–12; closes an open item |
| R-71 | The reference setup relies on a provider firewall because Docker-published ports can bypass UFW; confirm in V1 that netcup offers one, otherwise block port 3000 and others before Dokploy starts | V1 preflight |
| R-72 | Dokploy idle memory: ~1.5 GB per the course versus ~0.4 GB in VestAlign's estimate; measure in V1 | |

### Execution decisions (owner answers to the plan)
| ID | Decision | Notes |
| --- | --- | --- |
| D-486 | The api's SHA is the MSBuild property `FinGuardSha` (default `dev`) compiled in as `AssemblyMetadata`, not `SourceRevisionId` (SourceLink fills that from git, so local builds would not say `dev`); the SDK's own revision label is off and `ContainerLabel` sets `org.opencontainers.image.revision`. Both images refuse any value but 40 lowercase hex or `dev` at build time | `FinGuard.Api.csproj`, web `Dockerfile` |
| D-487 | `GET /api/v1/version` is mapped in the Api composition root (`Versioning/`, as `.gitignore` ignores `Release/` folders), anonymous, under the global anonymous limiter, `no-store`, with a 429 problem response in the OpenAPI document. The compose smoke's anonymous limit goes from 2 to 3 because the version check uses one permit | |
| D-488 | Exists check (owner): `scripts/ghcr-tag-state.sh` classifies `docker buildx imagetools inspect`: success = exists, `ERROR: <ref>: not found` or `manifest unknown` = missing, anything else fails the job; cases in `ghcr-tag-state.test.sh`, run by CI's infra job. Both tags exist: no build, `main` moved. Either missing: both built and smoke-tested, only missing full-SHA tags pushed. `main` is moved registry-side with `imagetools create` to the full-SHA digest and checked equal | `images.yml` |
| D-489 | Images are `linux/amd64` only (owner, D-473): the `platform` input and `setup-qemu-action` are removed | |
| R-73 | The first real `images.yml` run is unverified: the not-found message for a GHCR package that does not exist yet, read with `GITHUB_TOKEN`, was only checked against Docker Hub (`ERROR: <ref>: not found`). A different message fails closed; the owner watches the first run after merge | PR body |

### Results
- Preflight: NuGet `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` 17.0.1 (already adopted), `CommunityToolkit.Aspire.OllamaSharp` 17.0.0 still needs `Microsoft.Extensions.AI` 11; nothing upgraded.
- Backend `dotnet test --solution FinGuard.slnx -c Release`: 865 / 865 (+3 `VersionTests`: exact `{"sha":"dev"}` with `no-store`, anonymous in Production, 429 over the anonymous limit); `dotnet format --verify-no-changes` clean, Release build 0 warnings; OpenAPI snapshot updated (`GetVersion`, `VersionResponse`).
- Frontend: lint clean, 292 / 292, build ok. E2E (`pnpm e2e`, `-StartAspire -DevAuth`): 18 / 18 twice. `GET /api/v1/version` under Aspire: `{"sha":"dev"}`, `no-store`.
- `compose-smoke.ps1` (local, `dev`): 12 / 12 PASS (new: both version endpoints and both revision labels), compose stack down.
- `images.yml` dry run (nothing pushed): api built as in the workflow with `-p:FinGuardSha=<40 hex>`, web with `--build-arg`, then `compose-smoke.ps1 -ApiImage -WebImage -Sha` on those exact images: 12 / 12 PASS; with a different `-Sha` the four version checks FAIL and the script exits 1, so the push step never runs. A bad SHA fails both builds. `ghcr-tag-state.test.sh` 9 / 9; actionlint (pinned image) clean.
- `phase-6-handover.md`: the catalog line now records the owner review in #60; the Images row records build once.

## Delta 2026-12-07 (session 49: Brief #30 precomputed AI context, joint contract v4)

Branch `feat/precomputed-context` (after #58). ADR-0023 added; ADR-0006 and ADR-0015 amended (provider list); ADR-0020
unchanged. Joint contract v4.

### Planning decisions (session 49: joint deployment planning)
| ID | Decision | Notes |
| --- | --- | --- |
| D-469 | Accept VA-AR-001 (pgvector PG18 image by digest), VA-AR-003 (V2 bootstrap creates `vector` as superuser), VA-AR-004 (no model container on the VPS; AI options off / precomputed / hosted API) | Contract v4 |
| D-470 | FinGuard's AI context outside Azure is **precomputed offline**: 50-key catalog (the brief said 51; see D-475), validated and owner-reviewed, served by a `catalog` provider; D-456 resolved; ADR-0020 unchanged | ADR-0023 |
| D-471 | Reference stack for Phase 6: Ubuntu LTS VPS, Dokploy (Traefik), Tailscale for SSH/panel/CI, GHCR, Cloudflare R2 backups with restore tests, UptimeRobot | Milan Jovanović's setup, adapted |
| D-472 | Networking: `web` on its app network + `dokploy-network`; `api` on app network + its own DB network; Isolated Deployments off; `TRUSTED_PROXY_CIDR` = `dokploy-network` subnet | Row 7 |
| D-473 | GHCR packages public; images `linux/amd64` | V1 applies |
| D-474 | VPS: 8 GB x86. First choice netcup VPS 1000 G12.5; alternative A Hostinger KVM 2 (São Paulo); alternative B Vultr hourly. Bought by the owner in V1 after re-checking price and terms | Planning chat |
| R-70 | netcup first order requires identity verification (Stripe) or prepayment; prices changed in 2026 (G12 → G12.5): re-check at checkout | |
| Open | Location (Manassas vs Nuremberg); Dokploy Domains tab vs labels in the compose file; PostgreSQL as a Dokploy database service vs a plain compose project; backup job design | V1/V2 |

### Execution decisions (owner answers to the plan)
| ID | Decision | Notes |
| --- | --- | --- |
| D-475 | **50 keys, not 51.** Verified against `RebalanceEngine`: reducers are the Warning and Breached classes (1 to 3; four in alert need shares summing to at least 1.08), and the engine always has a receiver (fallback to the non-reducer with the largest headroom). All 50 combinations are reachable; the "no proposal" key is dropped because `NotNeeded` never requests context (D-295). The coverage test derives the set from these rules, not from a list, and proves each key comes out of the engine | Brief counts updated |
| D-476 | Provenance stored: `advisory.advisories.context_source` (`Model` / `Catalog`, null without context) and `context_reviewed` (bool), migration `AddContextSource` (backfills `Model` for existing contexts); API fields `contextSource`, `contextReviewed` (additive) | Owner answer 1 |
| D-477 | The catalog is served while it is a draft, and the label follows its state: `reviewedOn` null gives "Written offline by an AI model (<model>). It contains no figures or statuses; all figures above come from the evaluation."; `reviewedOn` set gives "... (<model>) and reviewed. ...". The V1 deploy check must fail while `reviewedOn` is null (`phase-6-handover.md`) | Owner answer 2 (option c) |
| D-478 | Generator: .NET 10 file-based app `scripts/context-catalog/generate.cs` (`#:project` on `FinGuard.Advisory`, `PublishAot=false`) behind `scripts/generate-context-catalog.ps1`; it reuses `NarratorPrompt` (new public `Input(classes, reduced, receiving)` overload) and `AiContextValidator`, and calls `/chat/completions` with plain `HttpClient` (endpoint, model and optional key from `CONTEXT_CATALOG_*` env vars; temperature 0.2 as at runtime). `-KeepExisting` fills only missing keys. CI compiles it, never runs it | Owner answer 3 |
| D-479 | A missing key is an expected outcome, not an exception: `IAdvisoryNarrator.NarrateDetailedAsync` (default interface method; live models keep `NarrateAsync`) returns `Result<NarratedContext>`; `CatalogNarrator.Missing` maps to `RefinementOutcome.CatalogMissing` (stored reason `CatalogMissing`, metric `catalog_missing`); a catalog hit is `Accepted` with metric `catalog_hit` | Owner adjustment |
| D-480 | Provider switch `Advisory:Catalog:Enabled` (compose: `Advisory__Catalog__Enabled: "true"`, regenerated `docker-compose.yaml`). The catalog loads once, never throws, drops invalid or repeated entries, and the api logs `Advisory context provider catalog: version …, N entries, N dropped, reviewed …` at start, which `compose-smoke.ps1` checks (the smoke cannot sign in) | |

### Results
- Preflight: baseline backend 838 / 838, frontend 289 / 289, lint clean. NuGet: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` 17.0.1 (already adopted), `CommunityToolkit.Aspire.OllamaSharp` 17.0.0 still needs `Microsoft.Extensions.AI` 11; nothing upgraded.
- Draft catalog generated by Claude Code with local Ollama `llama3.2:3b` (`-StartAspire -DevAuth -WithAi`): 50 / 50 entries, 2,145 words (37 to 48 per paragraph), `reviewedOn` null, `version` 2026-12-08 (UTC date). Not reviewed: Appendix B.
- Backend `dotnet test --solution FinGuard.slnx -c Release`: 862 / 862 (+24: 22 `ContextCatalogTests`, 2 `CatalogNarratorTests` integration incl. tenant isolation); `dotnet format --verify-no-changes` clean, Release build 0 warnings; generator compiles. OpenAPI snapshot updated.
- Frontend: lint clean, 292 / 292 (+3 label tests), build ok. E2E (`pnpm e2e`, `-StartAspire -DevAuth`): 18 / 18 twice.
- `compose-smoke.ps1`: 8 / 8 PASS (new: catalog provider with 50 entries, 0 dropped), api about 86 MiB, compose stack down.
- Contract v4 also states VestAlign's subnet `10.90.0.0/24` in the "Shape" bullet, matching the new networking section. The first "Open for Phase 6" bullet (Dokploy vs Compose, Caddy vs Traefik) was left as the brief did not list it; D-471 now answers it.
- The draft catalog is in commit 1 (with the provider), because its tests need it; the generator that produced it is commit 2.

### Next step
Owner: merge, then Appendix B of Brief #30 (generate with a larger model if possible, review, set `reviewedOn`, small
`chore:` PR). VestAlign finishes rows 1–14 with contract v4. Then V1 (VPS bootstrap).

## Delta 2026-12-05 (session 48: Brief #29 VPS readiness)

Branch `feat/vps-readiness` (after #53). ADR-0022 added; ADR-0016 and ADR-0019 amended. The brief's Appendix A is
labelled "session 46"; recorded here as session 48 (sessions 46 and 47 already exist).

### Planning decisions (session 48: Phase 6 preparation)
| ID | Decision | Notes |
| --- | --- | --- |
| D-451 | VestAlign goes from local straight to the VPS; no Azure phase; its videos are recorded on the VPS | Planning chat (option B) |
| D-452 | VestAlign uses Entra External ID; recommended its own external tenant (`vestalignid`), fallback: FinGuard's tenant with new registrations | Contract v2 |
| D-453 | Each app exposes one entry container (SPA + `/api` forwarding + headers + runtime config); the shared proxy routes by hostname only | Contract v2 |
| D-454 | AppHost publish target chosen by `Deploy:Target` (`azure` / `compose`); Compose output has no database service | ADR-0022 |
| D-455 | Images built by GitHub Actions and pushed to GHCR, tagged by commit SHA; architecture decided in V1 | ADR-0021, ADR-0022 |
| D-456 | **Revised during execution (owner):** the AI provider for non-Azure hosts, and any credential type it needs, are decided in Phase 6 with the chosen vendor; an API key would require amending ADR-0020 then. Compose runs template only | Replaces the brief's "OpenAI-compatible configuration (managed identity or API key)" |

### Risks and flags
| ID | Risk | Notes |
| --- | --- | --- |
| R-69 | Per-IP rate limiting through two proxies (shared proxy, nginx, Api) is proven only by the smoke's spoofing check and unit/integration tests. Verify with two real clients through the shared proxy in V2, with `TRUSTED_PROXY_CIDR` set | Owner addition |

### Decisions and approved deviations (execution)
| ID | Decision | Notes |
| --- | --- | --- |
| D-457 | `Deploy:Target` is trimmed and case-insensitive; missing, empty or unknown fails publish with "Deploy:Target must be 'azure' or 'compose'". `cd.yml` sets `Deploy__Target: azure`; publish-mode AppHost tests pass `Deploy:Target=azure` | D-454 |
| D-458 | `web` is part of the generated Compose (`AddDockerfile`, compose target only), not a hand-written addition | Owner answer 1 |
| D-459 | Forwarded headers, secure by default: no setting = loopback only (restored even after `ASPNETCORE_FORWARDEDHEADERS_ENABLED` clears the lists); `ForwardedHeaders:KnownNetworks` (CIDR list, invalid fails the start); `ForwardedHeaders:TrustAllNetworks=true` set only by the Azure AppHost path; both fail the start. `ForwardLimit = 1` unchanged | Owner answer 2; amends ADR-0016's trust assumption |
| D-460 | An empty `Cors:AllowedOrigins` is valid outside Development and means no cross-origin access; no extra switch | Owner answer 3 |
| D-461 | nginx with two proxies: `set_real_ip_from` from `TRUSTED_PROXY_CIDR` (empty = trust nobody), `real_ip_header X-Forwarded-For`, `real_ip_recursive on`; the Api gets `X-Forwarded-For: $remote_addr` (replaced, not appended); `X-Forwarded-Proto` from the caller only when the peer is trusted and the value is `http` or `https`, else `$scheme` | Owner addition |
| D-462 | Compose details: subnet `10.89.0.0/24` (outside Docker's default pools); api `HTTP_PORTS=8080`, expose only; database variable `FINGUARD_DB_CONNECTION_STRING` (instead of Aspire's default `FINGUARD`); web port `${WEB_PORT:-8080}`; `restart: unless-stopped`; `docker-compose.yaml` committed with a "generated" header | ADR-0022 |
| D-463 | Images: web on `nginxinc/nginx-unprivileged:stable-alpine` (nginx 1.30.6) by digest, uid 101; `runtime-config.json` written to `/tmp/finguard` and served by alias; missing static files 404; Docker DNS re-resolved every 10 s. Api via SDK containers on `aspnet:10.0-noble-chiseled-extra` (uid 1654, port 8080); the Azure deploy builds the same image. Dependabot watches the web base image digests | Owner-approved choices |
| D-464 | Task 3 (OpenAI-compatible provider) dropped: `FoundryNarratorOptions` and the Azure path unchanged, ADR-0020's no-keys rule intact. `ComposePublishModelTests.Api_ComposeTarget_HasNoModelProvider` pins template only in Compose | Owner decision |
| D-465 | `images.yml`: push to `main` and `workflow_dispatch` (`platform`: `linux/amd64` default, `linux/arm64`); `permissions: {}` at the top, `contents: read` + `packages: write` in the job; api by `dotnet publish -t:PublishContainer` (registry login from `docker/login-action`), web by `docker/build-push-action`; tags SHA and `main`; actions pinned by SHA | D-455 |
| D-466 | `compose-smoke.ps1`: PostgreSQL in tmpfs (no volume), a temporary override with `RateLimiting__AnonymousPerMinute=2` for the spoofing check, always `docker compose down` without `-v`; CI job `compose-smoke` on Linux. The brief's `dotnet test --no-build -c Release` needs `--solution FinGuard.slnx` (two solution files at the root) | |
| D-468 | The joint deployment contract lives in `docs/vps-joint-deploy-contract.md` (moved from `docs/briefs/`: it is a cross-project reference, not a brief), now v3 with row 7 for two proxies, a private subnet per app, the D-456 revision and a "FinGuard status" table for rows 1–14. Closed before the merge (owner): row 11, the api's `ContainerBaseImage` pinned by the multi-arch digest of `aspnet:10.0-noble-chiseled-extra` (Dependabot does not update it: refresh in each majors review); row 14, `images.yml` runs on `workflow_run` of CI (success, event `push`, branch `main`, same repository) or `workflow_dispatch`, checking out and tagging the commit CI tested; row 12, `compose-smoke.ps1` prints `docker stats` for the api, about 84 MiB (informational, no threshold). Status: met 1–7, 9–11, 13, 14; row 8 (plain-text console logs) stays for V3 | Owner request |
| D-467 | Packages (R-68): `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` 17.0.1 adopted (net10.0 deps 10.0.15, Npgsql 10.0.4); `CommunityToolkit.Aspire.OllamaSharp` stays 13.6.1 (17.0.0 needs `Microsoft.Extensions.AI` 11.0.0); `Aspire.Hosting.Docker` 17.0.0, aligned with `AspireVersion` | Closes R-68 |

### Results
- Preflight spike (reverted): the plain Compose publish added the Aspire dashboard (nightly image), Azure PostgreSQL outputs with a JDBC Azure plugin, a `${API_PORT}` parameter and a network without subnet; the JS `web` app failed build-only validation. All handled as above.
- Backend `dotnet test --solution FinGuard.slnx -c Release`: 838 / 838 (821 before: +9 AppHost compose and target, +8 forwarded headers). `dotnet format --verify-no-changes` clean, Release build 0 warnings. Frontend: lint clean, 289 / 289, build ok.
- `aspire publish` azure: identical to `main` except `ForwardedHeaders__TrustAllNetworks` in `api.bicep`. Compose publish ok.
- `compose-smoke.ps1`: 7 / 7 PASS, "compose stack down: yes". actionlint 1.7.12 (pinned image) clean.
- E2E (`pnpm e2e`) with `-StartAspire -DevAuth`: 18 / 18 twice.
- No image pushed, no workflow run, no GitHub, Entra or DNS change.

### Next step
Owner: merge, then Appendix B of Brief #29 (local Compose with real sign-in, check the `images` run and the two private
packages). FinGuard then pauses until VestAlign meets the contract; the joint briefs V1 to V3 follow.

## Delta 2026-12-04 (session 47: Brief #28 release and teardown)

Branch `chore/release-and-teardown` (after #50). ADR-0021 added. Phase 5 closes; Phase 6 waits for VestAlign.

### Planning decisions (session 45: Phase 5 close)
| ID | Decision | Notes |
| --- | --- | --- |
| D-442 | Videos published on YouTube and linked from the README and marcosoria.dev | D-435 |
| D-443 | Release `v1.0.0-azure` marks the Azure version; the Azure deploy stays in `main`, guarded by `AZURE_DEPLOY_ENABLED` | D-399 |
| D-444 | Phase 5 environment torn down by the owner with `azure-teardown.md`; `rg-finguard-shared-cus` and the Entra tenant are kept | |
| D-445 | Phase 6 deploys FinGuard and VestAlign together on one VPS (ADR-0021); FinGuard stays offline until then | Planning chat |
| D-446 | `dev-session.ps1 -DevAuth` is the only supported way for agents to run dev-auth mode on a machine configured for Entra | #27 |

### Risks and flags
| ID | Risk | Notes |
| --- | --- | --- |
| R-67 | Model call not correlated with the upload trace in Azure; revisit with the Phase 6 telemetry setup | |
| R-68 | Stable `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` 17.0.1 and `CommunityToolkit.Aspire.OllamaSharp` 17.0.0 now exist (NuGet, 2026-12-04). Revisit the R-45 / R-51 pins in the next brief, checking the `Microsoft.Extensions.*` 11 dependency first | Owner adjustment |

### Decisions and approved deviations (execution)
| ID | Decision | Notes |
| --- | --- | --- |
| D-447 | CD guard: job `guard` (no environment, `contents: read` only) runs `scripts/check-deploy-enabled.sh`, which passes only on exactly `true` (case-sensitive, no whitespace); `deploy` needs it. Cases in `check-deploy-enabled.test.sh`, run by CI's `infra` job | D-443 |
| D-448 | `-DevAuth` keeps `runtime-config.local.json` aside while Aspire runs (`aspire start` is detached); a failed or interrupted start restores it at once (`finally`), otherwise `-Stop` restores it after stopping the AppHosts. A second `-DevAuth` start is refused while the file is aside; a restore never overwrites a file created meanwhile. Agent file records `devauth=True` | D-446 |
| D-449 | `-DevAuth` checks: `scripts/dev-session.test.ps1` (throwaway repo copy, fake `aspire`/`docker`/`dotnet`; local only, Windows-specific like the script) and `DevAuthSwitchTests` in `FinGuard.AppHost.Tests` (whitespace `Entra:TenantId` models no Entra parameters; a real tenant does) | Owner adjustment |
| D-450 | README: Phase 5 row "Done (archived)", Phase 6 row "Planned"; `finguard.marcosoria.dev` kept as plain text only. Brief file committed in `docs/briefs/` | Owner adjustment |

### Results
- Preflight: no open Dependabot PRs; stale `dependabot/*` remote branches left for the owner. NuGet as in R-68; nothing upgraded.
- Backend `dotnet test -c Release`: 821 / 821 (819 before: +2 `DevAuthSwitchTests`). `dotnet format --verify-no-changes` clean, Release build 0 warnings. Frontend: lint clean, 289 / 289, build ok.
- actionlint 1.7.12 (pinned image) clean; `check-deploy-enabled.test.sh` 10 / 10; `dev-session.test.ps1` 21 / 21 (forced `exit 1` and thrown failures restore the file and the session's `Entra__TenantId`).
- E2E (`pnpm e2e`) with `-StartAspire -DevAuth`: 18 / 18 twice; `runtime-config.local.json` restored by `-Stop`, user secrets unchanged.
- Nothing deployed; no CD, `az`, `gh release`, `gh variable`, DNS or Entra change.

### Next step
Owner: merge, then Appendix B of Brief #28 in order (release `v1.0.0-azure`, `AZURE_DEPLOY_ENABLED=false`, teardown with
`docs/runbooks/azure-teardown.md`, cost check after 48 hours, repository Website). Next brief: revisit R-68; the
Phase 6 brief when VestAlign reaches deployment readiness.

## Delta 2026-12-01 (session 46: Brief #27 recording readiness)

Branch `feat/recording-readiness` (after #49). ADR-0015 amended (prompt v3).

### Planning decisions (session 44: Brief #27 planning)
| ID | Decision | Notes |
| --- | --- | --- |
| D-432 | Demo portfolios live in `samples/demo/` with one verified expected result each; no database seeding for demos | |
| D-433 | AI context prompt v3: 2–3 sentences, at most 60 words; validator enforces word and sentence caps (`rejected_length`) | ADR-0015 |
| D-434 | Videos: product demo 75–90 s, technical deep dive 4–5 min, no teaser; recorded on a prepared demo organization, sign-in not shown | Replaces the earlier 3–4 / 10–12 min plan |
| D-435 | Video links: YouTube; README gets one line after upload (docs-only commit, no redeploy); marcosoria.dev embeds the product demo and links the technical video | D-420 |
| D-436 | Scripts that read booleans from `az` normalize case | Lesson from #49 |

### Decisions and approved deviations (execution)
| ID | Decision | Notes |
| --- | --- | --- |
| D-437 | Demo files (policy v1 limits read from the `ComplianceDbContext` seed). Utilization per class (cash, fixed income, shares, real estate): `01-compliant` 0.8125, 0.8333, 0.85, 0.85 on USD 4,000,000; `02-warning` 0.80, 0.8333, **0.92**, 0.80 on USD 4,000,000; `03-breached` 0.75, 0.80, **1.20**, 0.64 on USD 5,000,000 (proposal `Full`: Shares −437,500.00 to Real estate, Cash and Fixed income); `04-resubmission` 0.825, 0.8333, 0.84, 0.84 on USD 5,000,000. `DemoPortfolioTests` uploads each one over HTTP (template only), checks status, alerts, the `Full` proposal of 03, 04 as current for 03's cut-off date, tenant isolation, and fails when a file has no expected result | |
| D-438 | Owner adjustment: the prompt asks for **at most forty-five words** (in words: the instructions have no digits) while the validator caps stay at 60 words and 3 sentences, so a small overshoot still passes; a unit test keeps the prompt target below the cap. Prompt version `2026-12-01.3` | Amends the D-433 prompt wording |
| D-439 | Caps: words = whitespace-separated tokens; sentences = splits after `.`, `!` or `?` followed by whitespace (an abbreviation such as "e.g." counts as an end, accepted). Both reuse reason `Length` (outcome `rejected_length`, already in the meter), checked after the 150–700 character bounds, which stay. Shared test texts (`ValidContext`, the integration `Context`) shortened to 3 sentences and 48 words | |
| D-440 | Manual smoke: local step 13 (demo files, upload order) and Azure step A12 (upload `03-breached.csv` in the demo organization before recording; report a `rejected_length` outcome before recording). The brief's `docs/manual-smoke.md` is `docs/testing/manual-smoke.md` | Owner-approved |
| D-441 | No direct Azure model call from the agent: the owner's `az` user has no data-plane role on the Foundry account (only the Api's managed identity has one) and the owner chose not to change RBAC. gpt-5-mini with prompt v3 is checked after CD through the app (A12) | Owner decision |

### Results
- Preflight: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` newest stable 13.6.5 (17.x is `17.0.0-preview.1` only); `CommunityToolkit.Aspire.OllamaSharp` newest 17.0.0 (verified before, R-51). Both unchanged.
- Backend `dotnet test -c Release`: 819 / 819 (804 before: +8 demo integration, +7 unit). `dotnet format --verify-no-changes` clean, Release build 0 warnings. Frontend: lint clean, 289 / 289, build ok.
- E2E (`pnpm e2e`, local Aspire in development sign-in): 18 / 18 twice.
- Local `-WithAi` (llama3.2:3b, prompt v3), `03-breached.csv` uploaded twice: both `Accepted`, 2 sentences, 42 and 47 words. Ollama checks the shape and the caps, not the final Azure output.
- The owner's local setup runs in Entra mode (AppHost secrets and `public/runtime-config.local.json`). For this run only: `Entra__TenantId` set to whitespace for the agent's `aspire start` and the local runtime config renamed while Aspire ran, then restored; user secrets unchanged.
- Nothing deployed; no CD, no `az` change.

### Next step
Owner: merge, run CD (`min_replicas` `0`), do smoke A12 with `03-breached.csv`, then record the videos with the
planning chat's guide. Next brief: Brief #28 (README links, tag `v1.0.0-azure`, teardown) and a `-DevAuth` switch in
`dev-session.ps1` that runs Aspire in development sign-in temporarily, so agents stop needing a manual workaround.

## Delta 2026-12-01 (session 45: CD keyless check fix)

Branch `fix/cd-keyless-check` (after #48). CD failed in "Check the narrator model is keyless": `az --output tsv` prints
booleans as `True`, and the step compared with `true`, so a keyless account failed the check.

### Decisions (execution)
| ID | Decision | Notes |
| --- | --- | --- |
| D-431 | The keyless check moves to `scripts/check-model-keyless.sh` (stdin: the `az ... --output tsv` lines). It compares `disableLocalAuth` case-insensitively (`${keyless,,}`) and still fails on `False`, an empty value, `None`, any other text, or no account. `scripts/check-model-keyless.test.sh` (10 cases, plain bash) runs in CI's `infra` job | `jq` was the alternative; plain bash runs the same way locally and in CI |

### Results
- `bash scripts/check-model-keyless.test.sh`: 10 / 10 locally. `actionlint` 1.7.12 and `shellcheck` (stable image) clean.
- No .NET or frontend change. Nothing deployed; CD not run.

### Next step
Owner: run CD again (`min_replicas` `0`), then Brief #26 Appendix B steps 3 to 5.

## Delta 2026-12-01 (session 44: narrator model quota fix after the first Brief #26 CD run)

Branch `fix/narrator-model-quota` (after #47). The first CD run failed at the model deployment: on this subscription
`gpt-5.4-mini` has 0 Global Standard quota in Central US and `gpt-5-mini` has 500 (the owner's
`az cognitiveservices usage list --location centralus`).

### Decisions (execution)
| ID | Decision | Notes |
| --- | --- | --- |
| D-430 | Amends D-413: the narrator deployment is `gpt-5-mini` `2025-08-07` (GA, retires 2027-02-06), Global Standard, capacity 10, auto-upgrade off, because `gpt-5.4-mini` has no quota on this subscription. The six-month retirement rule does not apply: Phase 5 is torn down in Brief #27. The advisory label reads `gpt-5-mini`. Reasoning effort default `minimal` (gpt-5-mini supports it), still validated by options (`minimal`, `low`, `medium`, `high`). The Aspire resource stays `foundry-narrator`, so the Api still tells Foundry from the local Ollama `narrator` connection (D-422); the Azure deployment is named `narrator` | Owner decision. ADR-0020 and runbook step 12.1 (quota check command) updated |

### Results
- Backend `dotnet test -c Release`: 804 / 804 (800 plus four accepted reasoning efforts) on three runs; the first run had one failure that did not recur and was not captured by name (watch for a flaky test). `dotnet format --verify-no-changes` clean, build 0 warnings.
- No frontend change. Nothing deployed; no `az`, CD or `aspire deploy` run.

### Next step
Owner: run CD again (`min_replicas` `0`), then Brief #26 Appendix B steps 3 to 5.

## Delta 2026-12-01 (session 43: Brief #26 planned and executed, AI context from Azure AI Foundry, telemetry)

Branch `feat/foundry-narrator-and-telemetry` (after #46). ADR-0020.

### Planning decisions (session 43)
| ID | Decision | Notes |
| --- | --- | --- |
| D-412 | Azure model provisioned by Aspire's stable Azure OpenAI hosting integration (`Aspire.Hosting.Azure.CognitiveServices` 17.0.0) in publish mode: account `foundry` (keyless, `disableLocalAuth: true`), deployment `narrator`, role emitted in the same `aspire deploy`. Not hand-written Bicep, not `Aspire.Hosting.Foundry` while preview | Amended by the owner at plan approval (the brief said `infra/foundry.bicep`): the Api identity exists only after `aspire deploy` |
| D-413 | Model `gpt-5.4-mini` `2026-03-17`, Global Standard, capacity 10, pinned in the AppHost; GA, retires 2027-09-21 (Microsoft's model retirement schedule, updated 2026-11-24). Reasoning effort `low` (option). gpt-4.1-mini excluded (Deprecated); gpt-5-mini `2025-08-07` fails the six-month rule (2027-02-06 in the owner's reading of the table) | Owner choice |
| D-414 | The Api reaches the model with its managed identity (Cognitive Services OpenAI User, its only role on the account); exactly one narrator provider per environment; no API keys anywhere | ADR-0006 amended by ADR-0020 |
| D-415 | Model 429 is the outcome `rate_limited`, template kept, no retry; narrator timeout 30 s in Azure | |
| D-416 | Application Insights workbook `finguard-demo` deployed by CD; 100 % trace sampling during Phase 5 | |
| D-417 | CD `min_replicas` input (0/1) for recording | D-301 |
| D-418 | README screenshots captured from Azure by an owner-assisted script | D-336 |
| D-419 | Alice and Bob stay development-only (ADR-0008); production uses only Entra sign-up; reviewers sign up with an email one-time code or watch the videos | |
| D-420 | Videos: the product demo is embedded on marcosoria.dev's FinGuard section; the technical video is linked from there and from the README | |

### Decisions and approved deviations (execution)
| ID | Decision | Notes |
| --- | --- | --- |
| D-421 | Client: the `OpenAI` SDK 2.14.0 on the Azure OpenAI v1 endpoint (`<endpoint>/openai/v1/`, appended once) with `BearerTokenPolicy(DefaultAzureCredential, scope)`, adapted by `Microsoft.Extensions.AI.OpenAI` 10.11.0. `Azure.AI.OpenAI` is not used (R-65). Scope option `Advisory:Foundry:TokenScope` (default `https://cognitiveservices.azure.com/.default`; https and `/.default` required). `OPENAI001` suppressed in `FoundryChatClient.cs` only | Owner approval |
| D-422 | Connection names: `foundry-narrator` (Azure; the deployment is still named `narrator`, D-272) and `narrator` (local Ollama), so the Api tells the providers apart. Endpoint and deployment come from the connection string Aspire injects (`Endpoint=...;Deployment=narrator`). Options section `Advisory:Foundry`: `TokenScope`, `ReasoningEffort` (`low`, `medium`, `high`), `ModelName` (the label "Written by an AI model (...)"; the AppHost sets `gpt-5.4-mini`, because the SDK reports the deployment name) | |
| D-423 | gpt-5.x reasoning models take no temperature: the Foundry pipeline clears it and sends the reasoning effort; the agent's options stay the same for every provider. The SDK's retry policy is off (`maxRetries: 0`); the client does not use `IHttpClientFactory`, so no resilience handler applies (D-292). A 429 surfaces as `NarratorRateLimitedException` (port level), so the handler never sees SDK types | Unit test on the wire: v1 URL, bearer token, `reasoning_effort`, no `temperature`, no `api-key`, one request on 429 and on 500 |
| D-424 | The integration emits kind `OpenAI` (not `AIServices`), API `2025-09-01`, name `foundry-<uniqueString(rg)>`; the AppHost adds `versionUpgradeOption: NoAutoUpgrade` so the pinned version stays. Checked in `aspire publish` output: `disableLocalAuth: true`, one role assignment (Cognitive Services OpenAI User), `AZURE_CLIENT_ID` of the Api identity in the container | |
| D-425 | CD: `Deploy__MinReplicas` from the `min_replicas` input (the AppHost accepts only 0 or 1, else the publish fails); after the health smoke, "Deploy the demo workbook" (`infra/workbook.bicep`, stable name) and "Check the narrator model is keyless" (names and `disableLocalAuth` only). No Foundry Bicep step. CI builds `infra/workbook.bicep` | |
| D-426 | Correlation: one trace id from the HTTP request through `SubmissionAccepted`, `EvaluationCompleted`, `RefineNarrative` and `StoreRefinedNarrative` (integration test with an `ActivityListener`, no exporter package). Propagation already worked; no fix. ServiceDefaults now exports the `Experimental.Microsoft.Extensions.AI` source and meter (sensitive data off) and sets Azure Monitor to `SamplingRatio = 1` without a traces-per-second limit | The brief said an in-memory exporter; the listener sees the same spans |
| D-427 | `/me` for an unprovisioned identity: code, D-374, D-384, ADR-0018, the OpenAPI document and the tests already agree (`GET /api/v1/tenancy/me` answers 404 `Tenancy.NotProvisioned`; module endpoints answer 403 with the same code). No change. The brief's "the Api answers 403" was not reproduced in development; if Azure shows 403 on `/me`, it is the scope check (D-370), not provisioning | Flagged to the owner |
| D-428 | Manual smoke A9 is now the Application Insights check (one upload end to end, refinement outcome); the web app's headers and runtime config stay checked by the CD smoke step | Brief wording |
| D-429 | `e2e-azure/screenshots.azure.ts` (run by `scripts/capture-azure-screenshots.ps1`) writes the four images; `check-azure-signin.ps1` now runs only `signin.azure.ts`. README references `advisory-ai-light.png`, which lands with the owner's image commit | |

### Preflight facts (2026-12-01)
- `Aspire.Hosting.Foundry` 17.0.0-preview.1 and `Aspire.Azure.AI.OpenAI` 13.6.5-preview.1 are preview only.
  `Aspire.Hosting.Azure.CognitiveServices` 17.0.0 is stable: `Azure.Provisioning.CognitiveServices` 1.2.0,
  `Microsoft.Extensions.*` 10.0.15, no preview dependency.
- `Azure.AI.OpenAI` newest stable 2.1.0 (pins `OpenAI` 2.1.0); 2.9.0-beta.1 newest overall. `Microsoft.Extensions.AI.OpenAI`
  10.11.0 depends on `Microsoft.Extensions.AI.Abstractions` 10.11.0 and `OpenAI` 2.14.0 (11.0.x exists and is not used).
  `OpenAI` 2.14.0 depends on `System.ClientModel` only.
- Pinned packages unchanged: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` no stable 17.x;
  `CommunityToolkit.Aspire.OllamaSharp` 17.0.0 still needs Microsoft.Extensions.AI 11 (D-367).
- Bicep API versions: `Microsoft.Insights/workbooks@2023-06-01`; the account and deployment come from Aspire
  (`2025-09-01`).

### Results
- Backend `dotnet test -c Release`: 800 / 800 (baseline 761): provider selection and health checks, connection and
  options validation, the Foundry wire test, 429 and 500 without retry, `rate_limited`; AppHost (deployment, single
  role, environment, `foundry` absent in run mode, `min_replicas` 0/1 and rejected values); architecture (OpenAI types
  only in Advisory Infrastructure, no key credential type, no key setting); trace correlation.
  `dotnet format --verify-no-changes` clean, build 0 warnings.
- Vitest 289 / 289, `pnpm lint` and `pnpm build` clean. E2E 18 / 18 twice in dev mode (`Entra__TenantId` blank for the
  session, the owner's `runtime-config.local.json` set aside, then restored).
- `aspire publish` (placeholder identifiers) and `az bicep build` for `infra/workbook.bicep` clean; `actionlint` 1.7.12
  clean. Nothing deployed.

### Risks
- **R-65** Stable `Azure.AI.OpenAI` (2.1.0) is incompatible with `Microsoft.Extensions.AI.OpenAI` 10.x; the OpenAI SDK
  with the v1 endpoint is used until a stable `Azure.AI.OpenAI` catches up. `OPENAI001` APIs can change on upgrade.
  (The owner asked for R-52, which already names the AI context quality risk.)
- **R-52** open: the AI context's acceptance is re-measured with Foundry by the owner's Azure check (Appendix B).
- **R-66** First Azure run: role propagation can give `model_error` for a few minutes; a 401 from the model means the
  token scope (switch `Advisory__Foundry__TokenScope` to `https://ai.azure.com/.default`, runbook step 12); a quota
  error stops CD at the deployment (runbook step 12.1).

### Next step
Owner: Appendix B of Brief #26 (CD run, AI context check, workbook, screenshots). Then Brief #27: recording support,
release `v1.0.0-azure`, teardown of `rg-finguard-prod-cus`, Phase 6 handover.

## Delta 2026-12-01 (session 42: post-#25 fixes, Azure sign-in hardening)

Branch `fix/azure-signin-hardening` (after #45). The owner's end-to-end check in Azure passes (sign-up, onboarding,
upload, evaluation, advisory). The earlier failure: `ENTRA_API_CLIENT_ID` ended in CR+LF from copy-paste, so Entra
answered `AADSTS500011` for the scope `api://<id>\r\n/access_as_user`.

### Decisions and approved deviations (execution)
| ID | Decision | Notes |
| --- | --- | --- |
| D-408 | Deploy identifiers are trimmed and validated in CD and at startup. CD's variable check trims surrounding whitespace from `ENTRA_TENANT_ID`, `ENTRA_TENANT_SUBDOMAIN`, `ENTRA_API_CLIENT_ID`, `ENTRA_WEB_CLIENT_ID` and `SPA_ORIGINS`, warns (`::warning::`, name only) when a value changed, validates formats (GUID for the ids, `^[a-z0-9-]{1,63}$` for the subdomain, comma-separated `https` origins with no path, no trailing slash and no spaces) and exports the clean values through `GITHUB_ENV`, also as `Entra__*` and `Spa__Origins` for `aspire deploy`. Later steps no longer read `vars.*` for these. Messages name the variable, never the value (the old SPA_ORIGINS message printed it). The AppHost trims the Entra keys and `Spa:Origins` before its parameters read them. The Api fails at startup when `Authentication:Schemes:Bearer:Authority` or `Audience` contains whitespace or control characters; the SPA's runtime config rejects such `clientId`, `authority` and `apiScope` values (startup error page) instead of trimming them | Owner brief. Approved deviation: the Api checks are tested in `ProductionSurfaceTests` (startup through `WebApplicationFactory`, like the existing missing-authority and missing-audience tests), not in the unit test project, which does not reference the Api |
| D-409 | The provisioning state is resolved before protected routes render. `provisionedGuard` (`authGuard`, then `GET /api/v1/tenancy/me`) guards `''` and `submissions/:id`; `Tenancy.NotProvisioned` returns a UrlTree to `/onboarding`, any other error lets the page through to show its own error. `TenancyApi.currentTenant()` caches `/me` per session (keyed by the session object, so a sign-out, another account or a silent renewal fetches again); `NotProvisioned` is cached, other errors are not. The toolbar uses the same cache. Onboarding clears it before reloading (success and 409 `AlreadyOnboarded`). While a navigation resolves, an indeterminate Material progress bar ("Loading…", in an `aria-live="polite"` region overlaid on the top of the main area, so nothing shifts) replaces the empty main. `/onboarding` keeps `authGuard`; `guestGuard` and `safeReturnUrl` are unchanged (D-390) | Owner approval with two changes: cache invalidation on onboarding and sign-out, and the loading bar. The live region has no `role="status"`: an always-present status region made the upload form's `getByRole('status')` ambiguous. The E2E holds `/me` back with `page.route` to simulate the Azure cold start; without that, the flash does not reproduce locally and the test passed without the fix |
| D-410 | Owner-assisted Azure sign-in check: `scripts/check-azure-signin.ps1` runs `e2e-azure/signin.azure.ts` (own Playwright config, headed, no trace/screenshot/video, never in CI). It checks (a) `/runtime-config.json` values, (b) the authorize request's scope, (c) waits up to 5 minutes for the owner's email and one-time code without reading them, (d) prints the AADSTS code of a redirect error or checks the landing page and `/me`. `-ChecksOnly` runs (a) and (b) headless | (b) accepts `openid profile offline_access` next to exactly one `api://<guid>/access_as_user`: MSAL adds the OpenID Connect scopes to every sign-in. `/me` passes with `200` or `Tenancy.NotProvisioned` (the Api answers 403 for it, not 404) |
| D-411 | `runtime-config.local.json` is requested only by development builds (`isDevMode()`), so production never asks for it (no 404 in the console). CD keeps deleting the file from the build output | Vitest |

### Preflight facts (2026-12-01)
- Pinned packages unchanged: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` has no stable 17.x (17.0.0-preview.1
  only); `CommunityToolkit.Aspire.OllamaSharp` 17.0.0 still needs Microsoft.Extensions.AI 11.

### Results
- Backend `dotnet test`: 761 / 761 (baseline 755): five startup cases for the Api settings, one AppHost case (CR+LF
  trimmed in publish mode; it fails without the trim). `dotnet format --verify-no-changes` clean, build 0 warnings.
- Vitest 289 / 289 (baseline 272 plus the new cases): runtime config (control characters, production build skips the
  local file), routes (no history render for an unprovisioned user, one `/me` per session, a new `/me` after sign-out
  and after onboarding), onboarding cache clear before reload, loading bar. `pnpm lint` and `pnpm build` clean.
- E2E 18 / 18 twice in dev mode (the owner's local config set aside for the session, then restored). The Carol flow
  fails with the old `authGuard` and passes with `provisionedGuard`.
- `actionlint` 1.7.12 (pinned image) clean. The CD variable check was run locally with a CR+LF value (warning, clean
  export) and with bad formats (errors naming only the variable).
- `check-azure-signin.ps1 -ChecksOnly` against `https://finguard.marcosoria.dev`: (a) PASS, (b) PASS. Steps (c) and
  (d) need the owner (A11 in `docs/testing/manual-smoke.md`). Nothing deployed; no GitHub variable changed.

## Delta 2026-11-30 (session 41: Brief #25 planned and executed, the web app on Static Web Apps)

Branch `feat/spa-on-static-web-apps` (after #44). ADR-0019.

### Planning decisions (session 41)
| ID | Decision | Notes |
| --- | --- | --- |
| D-391 | Web app on Azure Static Web Apps Free (`swa-finguard-prod-cus`), provisioned by a small Bicep from CD unless Aspire models it | D-144, D-274. Aspire 17 does not model it (preflight) |
| D-392 | SWA deployment token read at run time after OIDC sign-in and masked; never stored as a secret | |
| D-393 | The Api keeps its default Container Apps hostname in Phase 5; only the web app gets `finguard.marcosoria.dev`. Amends D-273 | Fewer DNS steps; Phase 6 uses one origin |
| D-394 | Runtime config `apiBaseUrl`; the interceptor sends the token only to the API origin | |
| D-395 | CORS policy `Spa`: exact origins from configuration (`SPA_ORIGINS`), GET/POST, `Authorization` and `Content-Type`, exposes `Retry-After`, no credentials; fail fast without origins in Production | ADR-0016 note closed |
| D-396 | Security headers and SPA fallback in `staticwebapp.config.json`; CSP without `unsafe-eval`, `connect-src` limited to self, the Api origin and `*.ciamlogin.com` | |
| D-397 | Entra `redirectUri` = the page origin at run time; both the custom domain and the default SWA hostname are registered redirect URIs | |

### Decisions and approved deviations (execution)
| ID | Decision | Notes |
| --- | --- | --- |
| D-398 | `redirectUri` is optional in `runtime-config.json` and defaults to `window.location.origin`; CD does not write it | Owner approval. The brief's CD step (write `redirectUri`) contradicted D-397 |
| D-399 | The CSP adds `frame-src https://*.ciamlogin.com`: MSAL's `acquireTokenSilent` falls back to a hidden iframe after the refresh token expires. If third-party cookies are blocked, that call fails and the user signs in again; accepted | Owner approval; ADR-0019 |
| D-400 | The production build sets `optimization.styles.inlineCritical: false`: critical CSS inlining adds an `onload` handler that `script-src 'self'` blocks. Checked: `index.html` has no inline handler or script; bundles stay minified | Owner approval |
| D-401 | `style-src 'unsafe-inline'` stays: Angular and Material insert `<style>` elements at run time, and a static host cannot issue a per-request nonce | Owner approval; ADR-0019 |
| D-402 | Every action in `ci.yml` and `cd.yml` is pinned to a full commit SHA with a `# vX.Y.Z` comment (checkout 7.0.1, setup-dotnet 6.1.0, setup-node 7.1.0, pnpm/action-setup 6.1.1, azure/login 3.1.0, static-web-apps-deploy v1). `.github/dependabot.yml` already had `github-actions` (monthly, one group), so the pins get updates. CI job `infra`: `actionlint` 1.7.12 from a digest-pinned image, and `az bicep build` | Owner request at plan approval |
| D-403 | `API_BASE` becomes an injection token: `<apiBaseUrl>/api/v1`. `apiBaseUrl` is optional in both modes (empty = relative, so local Entra testing through the proxy still works); when set it must be exactly an `https://` origin (no path, no user info), else startup shows the configuration error | |
| D-404 | CORS fails fast outside Development (not only Production), like the authority (D-60), and also on an invalid origin (wildcard, path, `http` except loopback). Configuration key `Spa:Origins` (CD: `Spa__Origins`), AppHost parameter `spa-origins`, Api `Cors__AllowedOrigins` | Same pattern as D-386 |
| D-405 | A preflight never carries `Access-Control-Expose-Headers` (Fetch standard). The tests check it on the actual response (a 401) and on a 429 from an allowed origin, which also proves CORS runs before the rate limiter | The brief's test wording put it on the preflight |
| D-406 | CD checks the variables before the Azure sign-in, now including `ENTRA_WEB_CLIENT_ID` and `SPA_ORIGINS` (each origin must match `^https://[a-z0-9.-]+$`). The web app smoke test checks that `runtime-config.json` has exactly `apiBaseUrl`, `auth.mode`, `auth.clientId`, `auth.authority` and `auth.apiScope` | |
| D-407 | The Bicep template takes `name` and `location` from CD (`SWA_NAME` in `cd.yml`, `AZURE_LOCATION`); tags as the resource group with `managedBy=bicep`; staging environments disabled. Caching: `runtime-config.json` `no-store`, `index.html` `no-cache`, `*.js`/`*.css` one year `immutable` (hashed names) | |

### Preflight facts (2026-11-30)
- Aspire: no package deploys Static Web Apps. `CommunityToolkit.Aspire.Hosting.Azure.StaticWebApps` 9.5.0 is the local
  emulator only, with no 17.x.
- `Azure/static-web-apps-deploy`: `v1` = `4d27395796ac319302594769cfe812bd207490b1` (2024-09-11), still the newest.
- Static Web Apps Free: 2 custom domains per app, 100 GB bandwidth per month with no overage, 10 apps per
  subscription, 15,000 files.
- COOP `same-origin-allow-popups`: sign-in is `loginRedirect` (top-level navigation), so COOP does not apply; MSAL's
  COOP warnings concern popups and redirect-bridge pages, which FinGuard does not use. Azure confirmation: R-64.
- Pinned packages: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` still no stable 17.x (17.0.0-preview.1 only);
  `CommunityToolkit.Aspire.OllamaSharp` 17.0.0 unchanged (needs Microsoft.Extensions.AI 11, D-290, D-367). The
  dev-environment table now says so, so later preflights report "unchanged" unless a newer version appears.

### Results
- Backend `dotnet test -c Release`: 755 / 755 (baseline 739): `CorsTests` (allowed and unknown preflights, exposed
  `Retry-After`, 429 with CORS, `/health` without CORS, fail fast without or with invalid origins) and AppHost tests
  (`spa-origins` in publish mode, absent in run mode). `dotnet format --verify-no-changes` clean, build 0 warnings.
- Vitest 272 / 272 (baseline 245): `API_BASE`, interceptor origin checks (Api origin yes; Entra, lookalike host, http,
  relative no), runtime config `apiBaseUrl` and `redirectUri` default, `staticwebapp.config.json` checks.
  `pnpm lint` and `pnpm build` clean.
- E2E 18 / 18 twice in dev mode (`Entra__TenantId` blank for the session, the owner's local config set aside, then
  restored).
- `az bicep build` (Bicep 0.49.2) and `actionlint` 1.7.12 clean locally. Nothing deployed.

### Risks
- **R-62 closed**: the owner's real sign-in worked locally (tokens validated against the metadata issuer).
- **R-64 CSP and MSAL.** A too-strict CSP or COOP can break the redirect flow or Angular styles. The owner's Azure
  check (manual smoke A7 to A10) confirms it; the fix is a header change, not code.

### Next step
Owner: `docs/runbooks/azure-setup.md` step 11 (SPA_ORIGINS, two CD runs, Entra redirect URIs, Cloudflare DNS guide),
then Brief #26: Azure AI Foundry narrator through managed identity, telemetry views for the video, final screenshots.

## Delta 2026-11-30 (session 40: post-login navigation fix after the owner's local Entra check)

Branch `fix/entra-post-login-navigation` (after #43). The owner's local Entra check (runbook Part B) found:
- The first sign-up, onboarding, upload and evaluation work.
- A wrong API client id in the local runtime config gave tokens the Api rejected (401, back to `/login`). It was a
  configuration mistake, now fixed and listed in the runbook's troubleshooting.
- After a sign-out and a second sign-in, MSAL completed the session, but the app stayed on `/login` and rendered the
  sign-in page.

### Decisions (execution)
| ID | Decision | Notes |
| --- | --- | --- |
| D-390 | Post-login navigation is the router's job, never MSAL's. The rules: (1) `/login` never renders for a signed-in session: `guestGuard` sends it to `returnUrl`, or to `/`. (2) `authGuard` adds `returnUrl` (the requested path) when it sends a signed-out user to `/login`. (3) In Entra mode, `loginRedirect` carries the return path in MSAL's `state`, and `handleRedirectPromise({ navigateToLoginRequestUrl: false })` (msal-browser 5.x option) stops MSAL's own navigation. After a redirect result, the app replaces the `#code` address with the return path (`history.replaceState`) before the router's first navigation; after a failed redirect, with `/login`. (4) Every return URL goes through `safeReturnUrl`, which accepts only a same-app relative path: no absolute or protocol-relative URL, no backslash, no other origin, not `/login`. Anything else becomes `/`. The check runs again on the value that comes back from Entra | Owner-reported bug. Dev mode follows rules 1, 2 and 4: the login page navigates to the validated `returnUrl` |

### Results
- Vitest 245 / 245 (#43: 214): `safeReturnUrl` table, `guestGuard`, `authGuard` returnUrl, login returnUrl,
  `EntraAuthProvider` state, address replacement and the `navigateToLoginRequestUrl` option, and routes (a signed-in
  session on `/login` gets the submissions page). `pnpm lint` and `pnpm build` clean (initial 504.4 kB).
- E2E 18 / 18 twice (#43: 16; + `post-login.e2e.ts`: `/login` while signed in, and returnUrl after sign-in). Run in dev
  mode with `Entra__TenantId` set to a blank for that session and the owner's local config set aside, then restored.

### Lessons
- The first sign-in hid the bug: the not-provisioned path routed to `/onboarding` by itself. Test the second sign-in
  of the same user, not only the first.
- A functional guard must call `inject()` before its first `await`. The guard spec caught NG0203.

## Delta 2026-11-30 (session 39: Brief #24 planned and executed, Entra External ID and onboarding)

Branch `feat/entra-sign-in-and-onboarding`. The owner completed runbook B before execution:
- the external tenant in `rg-finguard-shared-cus`;
- the `FinGuard API` and `FinGuard Web` registrations;
- the user flow `SignUpSignIn`;
- the GitHub variables.

### Planning decisions (session 39)
| ID | Decision | Notes |
| --- | --- | --- |
| D-369 | Entra External ID user flow `SignUpSignIn`: email one-time passcode, self-service sign-up, no collected attributes | Privacy by default |
| D-370 | Api validates Entra v2 access tokens with JwtBearer (Authority on `ciamlogin.com`, audience = API client id, issuer from metadata) and requires scope `access_as_user` | No Microsoft.Identity.Web |
| D-371 | Entra identifiers are configuration, not secrets: GitHub environment variables, then AppHost parameters, then Api environment; nothing in Key Vault | D-354 unchanged |
| D-372 | `Authentication:AllowMissingAuthority` removed; fail-fast outside Development restored | Closes D-357 |
| D-373 | Self-service onboarding: `POST /api/v1/tenancy/onboarding` creates tenant + user for an unprovisioned identity; organization name validated, never logged or sent to a model; 409 on repeat; `Tenancy:MaxTenants` cap (200) | |
| D-374 | Unprovisioned identities get 403 `Tenancy.NotProvisioned` on module endpoints and 404 on the current-tenant endpoint; the SPA routes to onboarding | |
| D-375 | `tenancy.users` stores only issuer, subject and timestamps (no email, no name) | |
| D-376 | SPA: `EntraAuthProvider` on `@azure/msal-browser` behind `AuthProvider`; runtime `runtime-config.json` selects `dev` or `entra`; local override file gitignored | |
| D-377 | Web app fixed to port 4200 in run mode for a stable Entra redirect URI | |
| D-378 | The Entra external tenant lives in its own resource group `rg-finguard-shared-cus`, never in `rg-finguard-prod-cus`, so the Phase 5 teardown does not delete it (D-275) | |

### Decisions and approved deviations (execution)
| ID | Decision | Notes |
| --- | --- | --- |
| D-379 | `JwtBearer` binds `Authority` from `Authentication:Schemes:Bearer` but not `Audience` (only `ValidAudiences`). So `AuthenticationSetup` sets `options.Audience` from `Authentication:Schemes:Bearer:Audience` and throws at startup when it is missing | Found by the Entra-shaped tests (IDX10214). The #23 audience setting was never applied; no token was accepted then anyway |
| D-380 | With an `Authority` configured, Entra validation applies in every environment, Development included, and `/dev/token` is not mapped. Without one, Development uses the development issuer | Owner default 3 at plan approval; enables local Entra testing |
| D-381 | Onboarding runs without Wolverine. The endpoint calls the internal `OnboardOrganizationHandler`: one `SaveChangesAsync`, no events, `Result<T>` through the usual ProblemDetails mapping. An architecture allow-list with exactly one entry fails on any other direct handler call, and the test asserts it sees the allowed call. An onboarding event later moves the slice back onto Wolverine with an explicit tenant id | Owner decision during execution (conflict with `backend-vsa`); rule pair updated |
| D-382 | `ErrorType.Unavailable` maps to 503 "Service unavailable" (`Tenancy.CapacityReached`) | BuildingBlocks |
| D-383 | Organization name: NFC, trimmed, 2–100 characters, Unicode letters (`\p{L}`) and combining marks (`\p{M}`), digits, spaces and `.,&'()-`. The first character is a letter or digit, which rules out formula triggers and leading punctuation | Owner: Spanish and other accented names must pass |
| D-384 | The current-tenant route stays `GET /api/v1/tenancy/me` (the brief said `/current`); its unprovisioned answer is 404 `Tenancy.NotProvisioned`. The code `Tenancy.User.NotProvisioned` is renamed `Tenancy.NotProvisioned`. The tenancy group and the fallback policy use the new `ApiUser` policy (authenticated + scope) | Owner defaults 1 and 2 |
| D-385 | Development visitor `carol`: never seeded; every `/dev/token` call for her issues a new random subject. `Tenancy:MaxTenants` is 100000 in `appsettings.Development.json`, so repeated E2E runs never reach the cap; production keeps 200 | Owner default 4 + adjustment |
| D-386 | AppHost parameters `entra-tenant-id`, `entra-tenant-subdomain` and `entra-api-client-id` come from `Entra:*` through `AddParameterFromConfiguration`. They are required in publish mode, and wired in run mode only when `Entra:TenantId` is set (Aspire secret store). CD passes `Entra__*` from the `ENTRA_*` variables and checks they are set before deploying | |
| D-387 | `loadRuntimeConfig` treats a non-JSON answer as "file absent": the Angular dev server answers unknown paths with `index.html` and 200. The dev server reads `public/` at start, so `runtime-config.local.json` must exist before `-StartAspire` | |
| D-388 | Initial bundle warning budget 500 → 520 kB. The branch adds 9.2 kB to the initial bundle (494.7 → 503.9 kB) for the runtime config, startup page and async auth wiring. MSAL (300 kB raw) is a lazy chunk loaded only in Entra mode. Error budget 1 MB unchanged | |
| D-389 | `@azure/msal-angular` not used: 6.3.3 declares no Angular peer range, and its guard, interceptor and broadcast service would duplicate ours. `@azure/msal-browser` 5.30.0 pinned exactly | |

### Preflight facts (2026-11-30)
- `@azure/msal-browser` 5.30.0 (published 2026-11-18); `@azure/msal-angular` 6.3.3 with peers `rxjs` and
  `@azure/msal-browser` only.
- External tenant metadata: `https://<subdomain>.ciamlogin.com/<tenant-id>/v2.0/.well-known/openid-configuration`.
  Microsoft's samples show its issuer as `https://<tenant-id>.ciamlogin.com/<tenant-id>/v2.0`. A v2 access token's
  `aud` is the API client id (GUID), not `api://…`.
- `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL`: still no stable 17.x (13.6.5 newest).
  `CommunityToolkit.Aspire.OllamaSharp` 17.0.0 exists; it stays pinned (needs Microsoft.Extensions.AI 11, D-290,
  D-367, R-51).

### Results
- Backend `dotnet test -c Release`: 739 / 739 (baseline 694). Build 0 warnings,
  `dotnet format --verify-no-changes` clean. OpenAPI snapshot updated (onboarding endpoint, descriptions).
- Vitest 214 / 214 (baseline 172), `pnpm lint` and `pnpm build` clean.
- `-StartAspire`: web on `http://localhost:4200`; E2E 16 / 16 twice (baseline 15, + onboarding with Carol).

### Risks and flags
- **R-61 Public self-service sign-up.** Open as planned. The automated security review flagged the onboarding cap:
  count-then-insert, and no per-identity quota beyond one tenant. Kept as decided: one tenant per verified email
  identity, the per-IP global limit and `MaxTenants`. A dedicated per-IP onboarding policy is a cheap follow-up if
  abuse shows.
- **R-62 External tenant issuer format.** Open until the owner's first real sign-in (runbook Part B).
- **R-63** The `aspire deploy` output with the Entra parameters was not observed. Check that the CD log does not print
  their values: they are identifiers, not secrets, but they are kept out of logs on purpose.

### Next step
Owner: after the merge, run the CD workflow and Part B of `docs/runbooks/entra-setup.md`. Then Brief #25:
- the SPA on Static Web Apps;
- custom domains on Cloudflare;
- CORS and security headers;
- the production `runtime-config.json`;
- the registered SPA redirect URI.

## Delta 2026-11-30 (session 38: Phase 5 region moved to Central US)

Branch `fix/azure-region-central-us`. The first CD run failed at `provision-postgres` with `SkuNotAvailable`.

| ID | Decision | Notes |
| --- | --- | --- |
| D-368 | Phase 5 region is **Central US** (`centralus`) for every resource. East US 2 is rejected because `Standard_B1ms` is not available to this subscription there; `az postgres flexible-server list-skus --location centralus` lists it. Amends D-271 (region) and D-272 (name suffix `cus` instead of `eus2`): `rg-`, `cae-`, `psql-`, `kv-`, `log-`, `appi-finguard-prod-cus`, registry `crfinguardprodcus`. The suffix is one AppHost constant (`AzureNames.Region`); the location comes from `AZURE_LOCATION`. ADR-0017 amended | One region: no cross-region database traffic. Owner recreates the resource group and updates the GitHub variables |

### Lessons
- Check the SKU for the subscription before choosing a region: runbook step 0 runs
  `az postgres flexible-server list-skus --location <region>` and confirms `Standard_B1ms`.
- `StartupMigrationTests` counted advisory locks across the whole cluster and failed when another test class
  migrated its own database at the same moment. It now counts only its own database's locks.

## Delta 2026-11-30 (session 37: Phase 5 kickoff, Brief #23 planned and executed)

Branch `feat/azure-walking-skeleton`. The log ended at D-347, so the planning IDs D-348 to D-356 are kept and the
execution decisions start at D-357.

### Planning decisions (session 37)
| ID | Decision | Notes |
| --- | --- | --- |
| D-348 | Phase 5 plan: #23 walking skeleton, #24 identity, #25 SPA + domains + CORS + headers, #26 Foundry + telemetry + screenshots, #27 video support, teardown, Phase 6 handover | |
| D-349 | Deploy with `aspire deploy` from a manual GitHub Actions workflow (`production` environment with approval, OIDC); no deploy on push during Phase 5 | D-274 |
| D-350 | Azure PostgreSQL flexible server 18, `Standard_B1ms`, 32 GB, Entra authentication only; locally the same resource runs as a container on the existing volume | |
| D-351 | One shared `NpgsqlDataSource` (Azure Npgsql client) for EF, Dapper and Wolverine; module DbContexts never take a connection string | Enables Entra tokens |
| D-352 | Migrations at Api startup in every environment under a PostgreSQL advisory lock; `Database:MigrateOnStartup` switch; seed Development-only | Migration job or bundles revisited if needed |
| D-353 | `/health` and `/alive` in every environment, anonymous, rate-limit exempt, status-only bodies outside Development | |
| D-354 | Key Vault provisioned and wired as a configuration source but holds no secret (passwordless design) | |
| D-355 | ACR Basic for images in Phase 5; GHCR reconsidered in Phase 6 | |
| D-356 | Deploy identity: Entra app registration `finguard-github-deploy` with a GitHub OIDC federated credential for environment `production`, scoped to the resource group (Contributor + Role Based Access Control Administrator) unless preflight shows subscription scope is required | Runbook; see D-365 |

### Decisions and approved deviations
| ID | Decision | Notes |
| --- | --- | --- |
| D-357 | Temporary `Authentication:AllowMissingAuthority` (default false). Only the AppHost publish model sets it to true. When true and `Authority` is missing, the Api starts, rejects every bearer token (no signing key, fail closed) and logs one warning naming the setting, without configuration values. It is ignored when an `Authority` is set. Fail-fast without the switch stays the default (D-60, ADR-0008 amendment). **Brief #24 must remove the switch and its AppHost setting, and add a test proving the switch no longer exists** | Owner chose this option at plan approval. The fail-fast test the owner called existing did not exist; it was added |
| D-358 | Aspire sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` on container apps, so ASP.NET Core's forwarded-headers middleware runs before FinGuard's. With both on, the second pass consumed the client-written `X-Forwarded-For` entry left of the proxy's, so a spoofed address opened a new anonymous partition (reproduced by a test before the fix). FinGuard's `UseForwardedHeaders()` now steps aside when `ForwardedHeaders_Enabled` is true; both read the same options (`ForwardLimit = 1`) | Security fix found in the Bicep review; ADR-0016 amendment |
| D-359 | The registry is declared explicitly (`AddAzureContainerRegistry("acr")` + `WithAzureContainerRegistry`) so its name can be set. The environment's implicit registry is a separate module, which `ConfigureInfrastructure` on the environment cannot rename. The Container Apps Aspire dashboard component is off (`WithDashboard(false)`): Application Insights is the telemetry view, and the component uses a preview API | |
| D-360 | PostgreSQL version 18 is written as a Bicep string literal (`new BicepValue<PostgreSqlFlexibleServerVersion>(new StringLiteralExpression("18"))`): `Azure.Provisioning.PostgreSql` 1.1.1 (newest stable) stops at `Sixteen` | Replace with the enum member when one ships |
| D-361 | Health in the AppHost: run mode keeps `WithHttpHealthCheck("/health")`; publish mode uses `WithHttpProbe` liveness `/alive` and readiness `/health`, which registers the same check (both together throw a duplicate-key error). `ASPIREPROBES001` (experimental) is suppressed at the call | |
| D-362 | The CD installs the Aspire CLI as the .NET tool `Aspire.Cli` 17.0.0 (pinned, from NuGet) instead of piping `aspire.dev/install.sh` into bash | Same CLI, checksummed package |
| D-363 | Deploy settings as environment variables: `Azure__SubscriptionId`, `Azure__TenantId`, `Azure__Location`, `Azure__ResourceGroup`, `Azure__AllowResourceGroupCreation=false`, `Azure__CredentialSource=AzureCli`. `Azure__TenantId` follows Aspire's configuration convention, but the docs name only `Azure:TenantId`. The smoke step reads the FQDN with `az resource show` (core CLI, no extension) | aspire.dev "Deploy to Azure", "CI/CD" |
| D-364 | New test project `FinGuard.AppHost.Tests` (`Aspire.Hosting.Testing` 17.0.0) builds the AppHost in publish mode without starting anything. It checks: the references (Azure PostgreSQL database, Application Insights); Key Vault (`KeyVault__Uri`, `KeyVaultSecretsUser` only); `Production` and the temporary switch; min 0 / max 1 replicas; `web` and `ollama` not modelled | |
| D-365 | **R-57 confirmed** under the owner's rule: the generated `main.bicep` has `targetScope = 'subscription'` and declares the resource group. Before the first deploy, the runbook (step 7) adds the custom role `FinGuard Subscription Deployments` (`Microsoft.Resources/deployments/*`, `subscriptions/read`, `subscriptions/resourceGroups/read`) at subscription scope, assigned to `finguard-github-deploy`. `aspire deploy` may not need it: its code provisions each module through an ARM client into the resource group (`DefaultResourceGroupResource`), not through `main.bicep`. The runbook says how to test removing it after the first deploy | Owner action before the first deploy |
| D-366 | Startup migrations take a session-level `pg_advisory_lock(0x46474D4947524154)` on a dedicated connection from the shared data source and unlock in `finally` (not cancellable). Closing the session also frees the lock | D-352 |
| D-367 | `Aspire.Hosting.EntityFrameworkCore` (migration bundles) has no stable 17.x (17.0.0-preview.1 newest), and `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` still has none (R-45 unchanged). `Aspire.Azure.Npgsql` 17.0.0 is stable with 10.0.15 abstractions on net10.0 and replaces `Aspire.Npgsql`. `CommunityToolkit.Aspire.OllamaSharp` 17.0.0 still needs `Microsoft.Extensions.AI` 11.0.0 (R-51 unchanged) | Preflight |

### Generated resources (`aspire publish`, reviewed, not committed)
- `acr` `crfinguardprodeus2` (Basic)
- `cae` `cae-finguard-prod-eus2` (Consumption, logs to the workspace, no dashboard), with identity `cae_mi-<unique>`
- `logs` `log-finguard-prod-eus2` (`PerGB2018`)
- `appi` `appi-finguard-prod-eus2` (workspace-based)
- `kv` `kv-finguard-prod-eus2` (standard, RBAC)
- `postgres` `psql-finguard-prod-eus2`:
  - PostgreSQL 18, `Standard_B1ms` Burstable, 32 GB, HA disabled
  - `passwordAuth: Disabled`, Entra authentication on
  - availability zone 1, 7-day backups, no geo-redundancy
  - database `finguard`, firewall rule `AllowAllAzureIps` (0.0.0.0)
- `api_identity` `api_identity-<unique>`
- container app `api`:
  - external ingress, min 0 / max 1 replicas
  - probes `/alive` (liveness) and `/health` (readiness)
  - environment: `ConnectionStrings__finguard` (host and database only), `APPLICATIONINSIGHTS_CONNECTION_STRING`,
    `KeyVault__Uri`, `ASPNETCORE_ENVIRONMENT=Production`, `Authentication__AllowMissingAuthority=true`,
    `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, `AZURE_CLIENT_ID`, `AZURE_TOKEN_CREDENTIALS=ManagedIdentityCredential`
- Role assignments:
  - `AcrPull` for `cae_mi` on the registry
  - `Key Vault Secrets User` for `api_identity` on the vault
  - `api_identity` as Entra administrator of the PostgreSQL server (`flexibleServers/administrators`, not an RBAC role)

### Results
- Backend `dotnet test -c Release`: 694 / 694 (baseline 675; +19: shared data source 1, architecture 1, startup
  migrations 2, Production surface 8, forwarded headers 1, AppHost publish model 6). Build 0 warnings,
  `dotnet format --verify-no-changes` clean.
- Vitest 172 / 172, `pnpm lint`, `pnpm build` clean (no frontend change).
- `-StartAspire` mounted the existing volume `finguard.apphost-65b6306b58-postgres-data` with the stored
  `postgres-password`, and existing submissions were listed. E2E 15 / 15 twice.
- `actionlint` 1.7.12 (Docker image) clean on `ci.yml` and `cd.yml`.

### Risks and flags
- **R-57** confirmed (D-365); the owner adds the subscription-scope custom role before the first deploy.
- **R-58** unchanged (cold start plus migration check).
- **R-59** `/health` is public, unthrottled and checks the database on every call (D-353). Each anonymous call opens a
  connection, so a flood could load the B1ms server. Flagged by the automated security review; kept as decided.
  Mitigation candidate for the #25 hardening: output-cache `/health` for a few seconds, or expose only `/alive`
  publicly.
- **R-60** `OrderPlaced_ConsumerFailsTransientlyTwice_IsRetriedAndWritesOnce` failed once and passed on every rerun.
  An event attempt was recorded before the command's `ExecutionFinished`: a tracking-order issue, not a behaviour
  bug. Watch it in CI.
- Key Vault soft delete keeps the vault name after a teardown; the runbook says to purge it before redeploying.

### Next step
Owner: runbook step 7, merge, run CD, then the Azure smoke section. Then Brief #24 (Entra External ID; removes D-357).

## Delta 2026-11-30 (session 36: Brief #22 executed)

Branch `chore/brand-and-docs-polish`, the brief's four commits. The log ended at D-332, so the planning IDs D-333 to
D-340 are kept; D-335 is amended by D-341.

### Planning decisions (session 35)
| ID | Decision | Notes |
| --- | --- | --- |
| D-333 | Brand: the marcosoria.dev accent (Tailwind 4 indigo-700 light, indigo-400 dark) as `--fg-brand`; UI mark is a text "FG" monogram (system mono, 1rem, bold, tracking-wider) with hover colour and a keyboard focus ring; favicon copies the site's icon: zinc-950 rounded tile with indigo-400 bold "FG" paths | Owner description of the personal site's "MS" monogram |
| D-334 | Favicon set: SVG master, ICO (16/32/48), 180 px apple-touch-icon, `theme-color` light/dark; rasterised with Playwright and a dependency-free ICO writer | No new packages |
| D-335 | Toolbar monogram is a home link (`aria-label="FinGuard home"`) before the `FinGuard` heading; the product name stays text | Amended by D-341 |
| D-336 | README screenshots refreshed now (template only) and retaken from the deployed app at the end of Phase 5 | |
| D-337 | Docs consistency rule: behaviour docs are kept current; ADRs and `decisions.md` are history and only get a "Superseded in part by" line | |
| D-338 | No webhooks: there is no external system calling FinGuard, and outbound notifications are out of scope (same category as email and SMS). Possible extension after Phase 6: per-tenant outbound webhook on `EvaluationCompleted`, HMAC-signed, delivered through Wolverine with retries | Planning chat |
| D-339 | GitHub About and topics are set by the owner by hand (agents never change GitHub settings) | Planning chat |
| D-340 | Plan: #22 brand and docs polish; Phase 5 starts at #23 | Replaces D-305's "Phase 5 starts at #22" |

### Decisions and approved deviations
| ID | Decision | Notes |
| --- | --- | --- |
| D-341 | No monogram on the sign-in page: the owner removed it during execution. The mark shows only in the toolbar (and as the favicon); the brief was corrected to match | Amends D-335 |
| D-342 | Favicon glyphs: hand-built geometric paths on the 32 grid (owner-approved). F is rectangles; G is squared with small rounded corners, because a round G blurred its counter and opening at 16 px. Strokes 3 units, F-G gap 2 units on even edges, G opening 5 units (2 clear pixels at 16 px), letters 16 units tall and centred | Owner constraints: stroke >= 2, visible G opening, ~1.5 px gap |
| D-343 | `scripts/render-favicons.mjs` (owner: keep in the repo): plain `node scripts/render-favicons.mjs` from the repo root; resolves `@playwright/test` from the frontend with `createRequire` and fails with a clear message if it cannot. ICO embeds PNG images. The apple-touch-icon fills the whole square with zinc-950 (iOS rounds it). Documented in `docs/dev-environment.md` | D-334 |
| D-344 | Contrast measured in the running app (computed colours, WCAG formula): light `--fg-brand` `#432dd7` on toolbar and page `#faf9fd` 7.72:1, hover `#372aac` 9.59:1; dark `#7c86ff` on `#121316` 5.94:1, hover `#a3b3ff` 9.24:1. No shade change. `theme-color` uses those surfaces (`--mat-sys-surface`) | D-333 |
| D-345 | `history-light.png` seeds the three sample files over 27 consecutive cut-off dates through the API (sample data only, D-211; unique dates, so no duplicates) and filters to that window; `history.e2e.ts` keeps its own synthetic seeding | |
| D-346 | Keyboard E2E: focus the theme button, then Shift+Tab to the monogram. Tab from `body` after sign-in started from the removed login button's position and missed it | |
| D-347 | Docs sweep: README counts, diagram labels and screenshot table; `manual-smoke.md` step 1; `overview.md` model input "class names only" (was "numbers only", ADR-0015) and the Phase 5 SPA on Static Web Apps (D-144); AGENTS.md Azure list gains Static Web Apps; ADR-0014 gets "Superseded in part by D-302" (routes). `.claude/rules` and `.cursor/rules` pairs are in sync and current | D-337 |

### Results
- Backend `dotnet test -c Release`: 675 / 675 (no backend change), build 0 warnings.
- Vitest 172 / 172 (baseline 171; +1 toolbar monogram). `pnpm lint`, `pnpm build`, `prettier --check src e2e` clean.
- E2E 15 / 15 twice against `-StartAspire`, model off (baseline 13; +2 in `brand.e2e.ts`).
- Pinned packages: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` newest stable 13.6.5 (no 17.x);
  `CommunityToolkit.Aspire.OllamaSharp` newest 17.0.0 (R-51 unchanged). Both stay pinned.

### Risks and flags
- **R-56** `docs/dev-environment.md` switches the narrator model with `dotnet user-secrets set
  "Parameters:narrator-model"`, while Aspire 17 keeps AppHost parameters in its own secret store. The AppHost reads the
  value from `builder.Configuration`, so user secrets may still apply; not verified in this session, text left as is.
- The browser tab icon was checked through the served files and `<link>` tags (E2E); headless Chromium shows no tab.

## Delta 2026-11-27 (session 34: Brief #21 executed)

Branch `feat/rate-limiting-and-theme-toggle`, the brief's five commits. Planning IDs D-313 to D-321 and R-54 kept (the
log ended at D-312).

### Decisions and approved deviations
| ID | Decision | Notes |
| --- | --- | --- |
| D-322 | R-55 cause: test isolation, not the app. `duplicate.e2e.ts` read Alice's unfiltered history while `history.e2e.ts` seeds 27 Alice uploads in parallel, which pushed the first upload's row off page 1 (25 rows). Reproduced 6 of 6 when both specs run together (`element(s) not found` at line 44, as in the chore run). Fix: the spec filters its history to its own cut-off date; 20 / 20 afterwards. The reload already resets the list (`firstPage()` clears the items; Vitest "starts again from the first page after a reload"), so no app change and no new Vitest case | R-55 closed |
| D-323 | Development limits: `ReadsPerMinute` 1200, `AnonymousPerMinute` 300, `UploadsPerMinute` 120; production defaults 120 / 20 / 10 unchanged. Anonymous raised by the owner at plan approval (`/scalar` assets, dev sign-in, reloads). Reads raised with owner approval after the second back-to-back E2E run hit the 120 tenant window (35 rejections, all `global (tenant partition)`); three back-to-back runs then passed with 0 rejections | Deviation from D-314 (only Uploads was raised) |
| D-324 | Test limits: the shared `ApiFixture` sets every limit to 1,000,000 so existing tests are never throttled; rate-limit and forwarded-header tests boot their own host (`ApiFactory` with small limits), so each starts from zero counters | Deviation from the brief's "ApiFixture with small limits" |
| D-325 | Rate-limit unit tests (options validation, partition selection, `Retry-After` rounding) live in `FinGuard.Api.IntegrationTests/RateLimiting/` without a database: the types are in the Api, which `FinGuard.UnitTests` does not reference. `RateLimitingOptions`, `RequestPartition` and `RateLimitingSetup` are public for that reason | |
| D-326 | Rejection log names the limiter that rejected: each partitioner records `(policy, kind)` in `HttpContext.Items`; the endpoint policy only runs after the global limiter granted a permit, so the last writer is the rejecter. Message: "Request rejected by rate limit policy {Policy} ({PartitionKind} partition)" | D-315 |
| D-327 | 429 ProblemDetails `type` is RFC 6585 section 4 (ASP.NET Core's defaults have none for 429), `title` "Too many requests". `Retry-After` = whole seconds rounded up, at least 1. The SPA reads only delay-seconds; an HTTP-date counts as absent ("in a moment"). `Retry-After` is not a CORS-safelisted header: if the SPA moves to another origin in Phase 5, expose it (ADR-0016 check) | |
| D-328 | Forwarded headers: .NET 10 names verified on Microsoft Learn: `KnownNetworks` is obsolete (`ASPDEPR005`), replaced by `KnownIPNetworks` (`System.Net.IPNetwork`); `KnownProxies` unchanged; `ForwardLimit` default 1. Both lists cleared under the D-316 trust assumption, written in the code comment and ADR-0016. The automated security review flagged the clearing as spoofable; accepted for the stated reason, re-checked in Phase 5 | D-316 |
| D-329 | `xmin`: `Advisory.Version` (`uint`) with `IsRowVersion().HasColumnName("xmin").HasColumnType("xid")` (explicit, so snake_case naming cannot rename it). EF required a migration (`AddAdvisoryRowVersion`); its script holds only the history insert, Npgsql emits no DDL for the system column. `has-pending-model-changes` clean afterwards | D-317 |
| D-330 | Wolverine `OnException<DbUpdateConcurrencyException>().RetryWithCooldown(50 ms, 250 ms, 1 s).Then.MoveToErrorQueue()` is **global**, next to the transient Npgsql policy: only Advisory has a concurrency token, so scoping adds code for no gain. The concurrency test holds a `FOR UPDATE` row lock (leaves `xmin` alone) until both handlers block, then releases it; tracking shows three executions (two deliveries, one retry), state from exactly one message, dead letters 0. Wolverine tracking records the retried attempt but not its exception | D-317 |
| D-331 | Theme: `Theme` is now `light` / `dark`; `effective()` = stored choice or `matchMedia('(prefers-color-scheme: dark)')` with a change listener; `apply()` writes the stored value or `light dark`. Icons from google/material-design-icons `symbols/web/*/materialsymbolsoutlined/*_24px.svg`, fetched for this session. `screenshots.e2e.ts` now emulates a light OS and toggles to dark | D-319, D-320 |
| D-332 | OllamaSharp 17.0.0 (published since the last check) stays out: D-290 already found it pulls `Microsoft.Extensions.AI` 11 and .NET 11 abstractions; Dependabot #33 closed with ignore commands. `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` still has no stable 17.x (13.6.5 newest) | R-51 |

### Results
- Backend `dotnet test -c Release`: 675 / 675 (baseline 655; +20: rate-limit unit 12, rate-limit integration 5,
  forwarded headers 2, advisory concurrency 1). Build 0 warnings, `dotnet format --verify-no-changes` clean. OpenAPI
  snapshot regenerated (429 on upload and list).
- Vitest 171 / 171 (baseline 161; 429 mapping and message, upload form after a 429, theme service and toolbar button).
  `pnpm lint`, `pnpm build`, `prettier --check src e2e` clean.
- E2E 13 / 13 three times back-to-back against `-StartAspire` with the Development limits, 0 rate-limit rejections
  (baseline 13; `theme.e2e.ts` rewritten for the icon toggle).
- Manual burst with a temporarily lowered limit: skipped (owner may skip); covered by Vitest and the integration tests.

### Risks and flags
- **R-54** per-replica counters (Appendix A).
- The `OnRejected` path builds its logger per rejection (`ILoggerFactory.CreateLogger`); cheap, but only on 429s.
- Snapshot script builds Debug, which a running Aspire API locks; this session ran the same test with `-c Release`.

### Next step
Sync `decisions.md` to the Project (end of pre-cloud hardening). Then Phase 5 kickoff (Brief #22) with the Azure
runbook.

## Delta 2026-11-27 (session 33: Brief #21 planning)

| ID | Decision | Notes |
| --- | --- | --- |
| D-313 | Rate limiter placement and partitions: after tenancy, before authorization; tenant fixed window for reads, IP fixed window for anonymous calls, token-bucket `uploads` policy per tenant chained with the global limiter; health excluded | Details D-306; ADR-0016 |
| D-314 | Limits in a validated `RateLimiting` options section; Development raises the upload limit (E2E seeds 27 uploads); tests set small limits explicitly | |
| D-315 | 429 as ProblemDetails `RateLimit.Exceeded` with `Retry-After`; rejection logs carry partition kind and policy name only | |
| D-316 | Forwarded headers on outside Development, `ForwardLimit = 1`, known proxies cleared only because the Api is reachable solely through the platform proxy | Verify in Phase 5 (ACA) and Phase 6 (Traefik) |
| D-317 | `xmin` row version on advisories; Wolverine retries `DbUpdateConcurrencyException`; the handler no-ops when no longer `Pending` | D-298 |
| D-318 | SPA explains 429 with the retry delay; no automatic retry; the upload form keeps its file | |
| D-319 | Theme: one icon button (sun/moon) that follows the OS until the user chooses, then stores `light` or `dark`; legacy `system` = no choice; no reset control | Replaces the three-button selector of #15 |
| D-320 | Icons: inline SVGs from Material Symbols registered with `MatIconRegistry`; no Font Awesome, no external icon font; attribution in `THIRD-PARTY-NOTICES.md` | |
| D-321 | Dependabot PRs: merge when CI is green; on conflicts comment `@dependabot rebase`; close only with an ignore command and a reason; never delete the branch as a way to skip | Owner process, from the planning chat |

### Risks
- **R-54 Per-replica rate limits.** With N replicas the effective limit is N times the configured one. Accepted
  while Phase 5 runs one replica; revisit if scaling out.

### Next step
Sync `decisions.md` to the Project (end of pre-cloud hardening). Then Phase 5 kickoff: the owner prepares the Azure
budget, the Entra external tenant and the GitHub-to-Azure credential with the runbook delivered before Brief #22.

## Delta 2026-11-27 (session 32: Brief #20 executed)

Branch `feat/api-surface`. The brief's five commits plus one fix (Scalar third-party calls). Breaking change: every
route moved from `/api/<module>` to `/api/v1/<module>`; the SPA moved with it. `nextCursor` is additive to the D-100
list envelope.

### Owner answers to the plan
| ID | Decision | Notes |
| --- | --- | --- |
| D-306 | Rate limiting as planned in Appendix A of Brief #20 (numbered D-295 there) | Appendix A of Brief #20 reused D-295; renumbered to D-306. The repo assigns IDs; planning appendices must start after the newest ID in decisions.md. |
| D-307 | `Scalar.AspNetCore` pinned to exactly 3.3.0 (the brief named 2.x; 3.x is the current stable line, net10.0 target, no dependencies). `Microsoft.AspNetCore.OpenApi` 10.0.15 via `MicrosoftNet10Version`. The Bearer scheme from the document transformer shows a token field in Scalar's request client ("Selected Auth Type: Bearer", "Token") with only the documented 3.x call `AddPreferredSecuritySchemes("Bearer")`. Scalar 3.x enables telemetry, Agent Scalar (AI chat), MCP and web fonts by default and shows a developer toolbar: turned off with `DisableTelemetry`, `DisableAgent`, `DisableMcp`, `DisableDefaultFonts`, `HideDeveloperTools`. Browser check: no request leaves the API origin | Owner condition: no fallback to 2.x without asking |
| D-308 | History validation: one code per rule, the first failing rule answers 400, codes listed in the OpenAPI description and the README: `Portfolio.Submissions.InvalidLimit`, `.InvalidCursor`, `.InvalidStatus`, `.InvalidCutOffRange` (malformed date or from after to), `.InvalidCurrentOnly` (fifth code, so a bad `currentOnly` is not a framework binding error). Query values bind as strings and are validated in the slice (`SubmissionListFilter`). The cursor is strictly validated (exact length, base64url alphabet, canonical form, version byte, tick range) and not signed; a cross-tenant cursor test proves the tenant filter | Owner: no field-error map in BuildingBlocks |

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-309 | The history page reads pages with `HttpClient` (`PortfolioApi.listSubmissions`), subscribed in the component with `switchMap` (a new filter cancels a page in flight), `catchError` inside and `takeUntilDestroyed`: "Load more" appends pages, which `httpResource` cannot accumulate. Exception recorded in `frontend.md`/`.mdc`. Filters live in the URL with the API's parameter names; native date inputs keep `yyyy-MM-dd` strings | Deviation from D-102, approved in the plan |
| D-310 | Docs off outside Development: an unmapped `/openapi/v1.json` or `/scalar` answers 401 in Production (the fallback policy answers before routing, as for `/dev/token`), so that test is `OpenApi_DisabledOutsideDevelopment_IsNotServed` (401, no document in the body). `OpenApi_DocsDisabledInDevelopment_Returns404` covers the 404 with a valid token. `/openapi` and `/scalar` are `AllowAnonymous` when mapped | Brief test name adapted |
| D-311 | Snapshot details: the document transformer clears `servers` (it held the test host address); the test-only tenant probe calls `ExcludeFromDescription()`; the snapshot is indented JSON with LF endings and a final newline; `FINGUARD_UPDATE_OPENAPI_SNAPSHOT=1` (set by `scripts/update-openapi-snapshot.ps1`) makes the test write the file. Module groups add the tag and 401/403 to every operation | |
| D-312 | Index `ix_submissions_tenant_id_received_at_id` `(tenant_id, received_at DESC, id DESC)`, migration `AddSubmissionsReceivedAtIndex`; `has-pending-model-changes` clean. `EXPLAIN` on the development database (319 rows for Acme): the planner prefers a sequential scan at this size; with `enable_seqscan = off` the keyset predicate is an `Index Cond` on the new index: `Index Cond: ((tenant_id = '…'::uuid) AND (ROW(received_at, id) < ROW('2026-11-27 19:00:00+00'::timestamp with time zone, '00000000-…'::uuid)))`. A missing cursor compares against `('infinity', ffffffff-…)`, so the predicate always has the index's shape | R-53 |

### Results
- Backend `dotnet test -c Release`: 655 / 655 (unit 440, architecture 20, integration 195; baseline 592 measured at
  the start of this session, 5 more than the session 30 delta because of the D-295 tests). Build 0 warnings,
  `dotnet format --verify-no-changes` clean.
- Vitest 161 / 161 (baseline 146). `pnpm lint`, `pnpm build`, `prettier --check src e2e` clean.
- E2E 13 / 13 twice against `-StartAspire` (baseline 12; new `history.e2e.ts` seeds 27 uploads through the API with
  unique content and cut-off dates in a random past window, filters by that window, loads more, filters by status).

### Risks and flags
- **R-53 Plan at scale unverified.** The `isCurrent` CTE is joined before the sort and limit; on small data the
  planner sorts in memory. Re-check `EXPLAIN ANALYZE` with realistic volumes in Phase 5; an index-ordered scan with an
  early limit may need the join moved after the limit.
- Scalar ships often: on each upgrade re-check its defaults (D-307) with the browser foreign-request check.

### Next step
Brief #21: rate limiting (D-306), forwarded headers (D-296), `xmin` on advisories (D-298).

## Delta 2026-11-27 (session 31: pre-cloud hardening and Brief #20 planning)

### Phase 4 closed
Brief #19 merged as #30 ("feat: add a validated AI context paragraph to the advisory"). Phase 4 exit met: proposal
always present; narrative asynchronous; AI context optional and validated; the app works without a model.

### Pre-cloud hardening (agreed in the planning chat)
| ID | Decision | Notes |
| --- | --- | --- |
| D-306 | Rate limiting with the built-in ASP.NET Core middleware: per tenant (uploads 10/min token bucket, reads ~120/min), per IP for anonymous calls (~20/min), `/health` excluded; 429 ProblemDetails with `Retry-After`; in-memory counters per replica accepted | Brief #21. Numbered D-295 in the brief's appendix; renumbered in session 32 |
| D-296 | `ForwardedHeaders` so the client IP is real behind Azure ingress or Traefik | Brief #21; verified in Phase 5 |
| D-297 | No caching until telemetry shows a need | |
| D-298 | `xmin` row version on `advisory.advisories` (the only updated row); everything else is append-only with unique keys | Brief #21 |
| D-299 | Keyset paging on the submission history replaces the fixed cap of D-100 | Brief #20 |
| D-300 | Limits change as code: a new policy version with an effective date in a migration; no admin panel (an Entra app-role endpoint is a possible later extension) | README section in #20 |
| D-301 | Azure: Wolverine `Balanced` durability; scale to zero normally, minimum one replica while recording videos | Phase 5 |
| D-302 | API versioning by URL segment convention `/api/v1` from one constant; additive changes; `Asp.Versioning.Http` only when a v2 is needed | |
| D-303 | OpenAPI 3.1 from `Microsoft.AspNetCore.OpenApi`, rendered with Scalar at `/scalar`, behind `Api:Docs:Enabled` (on in Development); snapshot test pins the contract | |
| D-304 | History filters: status, cut-off range, current only; fixed sort by received time; no free-text search | |
| D-305 | Plan: #20 API surface, #21 protection, Phase 5 starts at #22 | Replaces "Phase 5 starts at #20" |

### Next step
Brief #20: API surface (v1 routes, OpenAPI with Scalar, history paging and filters).

## Delta 2026-11-27 (session 30: Brief #19 executed)

Branch `feat/model-narrator`. The brief's commits, one bug fix found in the live runs (D-292) and one owner redesign
after the live runs (D-293): the model no longer rewrites the narrative, it adds one context paragraph. ADR-0015
accepted in its D-293 form. Phase 4 complete.

### Owner answers to the plan and the live runs
| ID | Decision | Notes |
| --- | --- | --- |
| D-290 | `CommunityToolkit.Aspire.OllamaSharp` pinned to 13.6.1 (property `OllamaClientVersion` in `Directory.Packages.props`): 17.0.0 needs `Microsoft.Extensions.AI` ≥ 11.0.0, which pulls .NET 11 abstractions into net10.0. Hosting package `CommunityToolkit.Aspire.Hosting.Ollama` stays on 17.0.0. "Pinned packages" table in `docs/dev-environment.md`; every brief's plan reports a NuGet check (AGENTS.md, Stack) | R-51. Evidence below |
| D-293 | The model no longer rewrites the narrative. The template always writes it, every figure and status, and is never replaced (`narrator` stays `Template`). The model adds one paragraph, `ai_context` (text, nullable, migration `AddAiContext`; `AddNarrativeRefinement` kept as applied), on the reasoning behind the proposal. `AiContextValidator` replaces D-283: no digits; no `%`, currency symbol or currency/percent word; no status wording (breach, breached, exceeds, exceeded, above the limit, warning, near the limit, compliant, within the limit, limit used); plain text; one paragraph of 150 to 700 characters; no model disclaimer. Reasons `Digits`, `Symbols`, `StatusWording`, `Format`, `Length`. Prompt v2 (`2026-11-27.2`): input is class names, reduced and receiving classes and the target in words only. API adds `aiContext`; the panel shows a "Context" subsection ("Written by an AI model ({model}). It contains no figures or statuses; all figures above come from the evaluation.") and "Adding AI context…" while pending. API and UI fail closed for any narrator other than `Template`. AI off by default (`FinGuard:Ai:Enabled=false`); `dev-session.ps1 -WithAi` replaces `-NoAi`; `OLLAMA_KEEP_ALIVE=2m` | Supersedes D-283 and the overwrite part of D-281/D-288. Reason: accepted rewrites stated wrong class statuses and passed every rule (kept as regression tests) |

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-291 | Refinement code lives in `Features/Refinement` (a `RefineNarrative` folder clashed with the message type). `IAdvisoryNarrator` gains `ModelId` (null for the template). The Ollama client runs with its health check off. Without a model, `IAdvisoryNarrator` falls back to the template (`TryAdd`) only to satisfy the handler's dependency. Integration tests use `ModelNarratorHost`: a fake `IChatClient`, its own database per test class, so its Wolverine node never takes the shared host's messages. The third manual sample is a Warning portfolio (`invalid-mixed.csv` is rejected, so it has no advisory). The footer's "(opens in a new tab)" uses a local `.visually-hidden` class | |
| D-292 | ServiceDefaults' standard resilience handler (10 s per attempt, retries, 30 s total) also wrapped the Ollama client's `HttpClient` (`narrator_httpClient`): local model calls were cut at 10 s and sent again, so the narrator's own timeout never applied (Ollama logged 500 at 10.00 s; one run ended `ModelError` after about 31 s). That client now has no resilience handler and no `HttpClient` timeout (`RemoveAllResilienceHandlers`, EXTEXP0001 suppressed with a comment). A test inspects the handler chain of the client the integration really uses | Bug fix commit with a failing test first |
| D-295 | AI context is requested only when the proposal status is not `NotNeeded`: with no proposal there is nothing to explain. Otherwise the refinement stays `NotRequested`, no `RefineNarrative` is sent and the panel shows no Context subsection (`EvaluationCompletedHandler.RequestsContext`; unit and integration tests with the balanced sample) | Owner review of the close-out. Removes the balanced run 2 problem by construction |
| D-294 | Local data only: the six rows written by the first design (`narrator = 'Model'`) were deleted from the owner's development database with one approved `DELETE … WHERE narrator <> 'Template'` (6 rows). No migration, no volume removed | Owner approved |

### .NET 11 check (owner condition on D-290)
`dotnet list FinGuard.slnx package --include-transitive` after restore: no `Microsoft.Extensions.*` or
`Microsoft.Extensions.AI*` package at 11.x. Advisory resolves `CommunityToolkit.Aspire.OllamaSharp` 13.6.1,
`Microsoft.Agents.AI` 1.28.0, `Microsoft.Agents.AI.Abstractions` 1.28.0, `Microsoft.Extensions.AI` 10.11.0,
`Microsoft.Extensions.AI.Abstractions` 10.11.0, `Microsoft.Extensions.AI.Evaluation` 10.11.0, `OllamaSharp` 5.4.12.
`Microsoft.Agents.AI` 1.28.0's own net10.0 dependencies are all 10.x (`Microsoft.Extensions.AI` 10.11.0,
`Microsoft.Extensions.Compliance.Abstractions` 10.10.0, `DependencyInjection.Abstractions` 10.0.13,
`Logging.Abstractions` 10.0.13, `VectorData.Abstractions` 10.10.0). The only 11.x package anywhere is
`System.Diagnostics.DiagnosticSource` 11.0.0, which was already there through `OpenTelemetry.Api` 1.21.0 (also in the
untouched Tenancy project).

### Results
- Tests: backend 587 (unit 399, architecture 20, integration 168; baseline 502), Vitest 146 (baseline 135), E2E 12
  (11 plus the footer). E2E passed twice on the default (AI off) after the redesign, and four times with AI off before it.
- Live runs, final design (`-WithAi`, `llama3.2:3b`, CPU): 6/6 accepted (valid-balanced 2/2, valid-shares-heavy 2/2,
  Warning cash portfolio 2/2); Ollama call 4.1 to 9.4 s (first call includes loading the model), 4 to 12 s from upload
  to the stored outcome. Owner check: two texts are generic but plausible; balanced run 2 says Shares "have grown
  significantly" and moves Shares back although balanced has no proposal (no longer possible: D-295 requests no context
  without a proposal), and the Warning runs say reducing Cash brings it "closer to its maximum allocation" (wrong
  direction, kept under R-52). Neither has figures or status words. No further tuning.
- Live runs, first design, after the D-292 fix: 2/6 accepted (both Warning cash runs, both with wrong class statuses),
  4 `StatusMismatch` (balanced and shares-heavy). Before the fix: 2/6 accepted, 3 `StatusMismatch`, 1 `ModelError`.
- Ollama stopped mid-run: refinement `Rejected`/`ModelError` within about 2 s, template unchanged, no context, dead
  letters 0, Api `/health` 200 (first and final design).
- Cost while generating: about 3 GB of RAM and all 16 cores (owner observation, in `docs/dev-environment.md`).

### Risks and flags
- **R-51 Ollama client pinned to 13.6.1 until the move to .NET 11** (D-290). Move when a version needs only 10.x
  abstractions or the solution moves to .NET 11.
- **R-52 AI context may be generic; acceptance re-measured with Azure AI Foundry in Phase 5.** The validator blocks
  figures and statuses, not vague or slightly wrong reasoning (see the live runs above).
- R-50 measured: with the final design the local model is accepted 6/6 at 4 to 12 s; quality is R-52.
- `RemoveAllResilienceHandlers` is experimental (EXTEXP0001): re-check on each `Microsoft.Extensions.Http.Resilience`
  upgrade; `NarratorHttpClientTests` fails if the handler comes back.

### Next step
Owner: review and push `feat/model-narrator`, open the PR. Then sync `decisions.md` to the Project (D-226) and start
Phase 5 with Brief #20.

## Delta 2026-11-27 (session 29: Phase 5 outline and Brief #19 planning)

### Owner answers and plan agreed in the planning chat

| ID    | Decision                                                                                                                                                                                                                                    | Notes                                                  |
| ----- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------ |
| D-271 | Region East US 2 for every Azure resource; the Entra external tenant stores data in the United States (confirm on creation)                                                                                                                 | SWA backend regions and Foundry models available there |
| D-272 | Azure names follow CAF: `<abbr>-finguard-prod-eus2` (`rg`, `log`, `appi`, `kv`, `id`, `cae`, `ca`, `caj`, `cr`, `psql`, `swa`, `aif`/`proj`); model deployment named `narrator`; tags `workload`, `env`, `owner`, `managedBy`               | Exact list in the Phase 5 briefs                       |
| D-273 | Hostnames: `finguard.marcosoria.dev` (SPA) and `api.finguard.marcosoria.dev` (API), Cloudflare DNS-only records. The owner is new to DNS: the Phase 5 brief that needs them gives step-by-step instructions                                 | Domain bought 2026-11-27 on Cloudflare                 |
| D-274 | Azure infrastructure as code: Aspire-generated Bicep (`aspire publish` for review, deployment from GitHub Actions); a minimal hand-written Bicep or script only for what Aspire does not model. Terraform not used for Azure                |                                                        |
| D-275 | The Entra external tenant is created by hand with a runbook and kept when the resource group is destroyed (reused in Phase 6)                                                                                                               |                                                        |
| D-276 | No portfolio seed: self-service sign-up and downloadable sample CSVs                                                                                                                                                                        |                                                        |
| D-277 | Phase 6: Aspire Docker Compose publisher + Dokploy (Aspirate not used); confirmed in Phase 6                                                                                                                                                |                                                        |
| D-278 | `docs/testing/manual-smoke.md` is the manual checklist for local, Azure and VPS                                                                                                                                                             |                                                        |
| D-279 | Phase 5 plan: deploy with GitHub Actions, record one or two English technical videos (flow, Application Insights), export what is needed, then delete the resource group; Phase 6 keeps the project online on the VPS                       | Owner plan, confirmed                                  |
| D-280 | Azure account: pay-as-you-go since 2026-02, with about 10 months of 12-month free services left (until about 2027-02); Phase 5 must finish before then. Verify the PostgreSQL B1MS free meter in the portal's Free services view before #20 |                                                        |

### Brief #19 decisions

| ID    | Decision                                                                                                                                                                            | Notes                                 |
| ----- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------- |
| D-281 | Refinement is a separate step: `RefineNarrative` (no DbContext, model call with timeout) → `StoreRefinedNarrative` (short EF write, applies only when `Pending`)                    | Resolves the #18 note on transactions |
| D-282 | Expected model failures set `Rejected` with a reason code; no retry, no error queue                                                                                                 |                                       |
| D-283 | Validator rules for model text: numbers, status phrase, plain-text format, length; disclaimer appended by code                                                                      | ADR-0015                              |
| D-284 | Prompt input = facts' display texts only; fixed versioned instructions; no few-shot numbers                                                                                         |                                       |
| D-285 | One Agent Framework agent, no tools; types only in `Advisory/Infrastructure`                                                                                                        | ADR-0006                              |
| D-286 | Ollama in the AppHost with a model parameter (default `llama3.2:3b`, assumption), referenced without `WaitFor`; `FinGuard:Ai:Enabled` switch and `-NoAi`                            |                                       |
| D-287 | OpenTelemetry on the chat client with sensitive data off; metric `finguard.advisory.refinements` by outcome                                                                         |                                       |
| D-288 | API `model` and `refinement`; UI source line and pending text                                                                                                                       |                                       |
| D-289 | Footer: `© 2026[–year] Marco Soria · Designed and developed by Marco Soria · MIT License · Source on GitHub` + `Demo application. Not investment advice.`; `LICENSE` holder updated | No "All rights reserved" (MIT)        |

### Risks and flags

- **R-50 Local model quality and latency.** A 3B model on CPU may be slow or fail validation often. The template
  always remains; the manual runs measure the acceptance rate. Production uses Azure AI Foundry (Phase 5).
- R-35 also covers `StoreRefinedNarrative` (narrative text with amounts in envelope storage).

### Next step

Sync `decisions.md` to the Project (Phase 4 close, D-226). Then Phase 5 kickoff: Brief #20, the walking skeleton on
Azure Container Apps through GitHub Actions. One brief of notice before any Azure resource: the owner prepares the
subscription budget and the Entra external tenant with the runbook from #20.

## Delta 2026-11-26 (session 28: Brief #18 executed)

Branch `feat/advisory-template-narrative`. The brief's four commits, plus a test commit that reports the R-49
measurement and two commits from the owner's review (D-269, D-270). ADR-0014 accepted. `EvaluationCompleted` now has a
route (Advisory); R-40 closed without backfill (D-258).

### Owner answers to the execution summary
| ID | Decision | Notes |
| --- | --- | --- |
| D-269 | Advisory never recomputes values that Compliance owns. `ClassEvaluation` gains `decimal Share` (stored, unrounded `book value / total`), appended last (additive, ADR-0011) and filled in `ContractMapping`; `AdvisoryFactsBuilder` formats it. The contract-mapping test checks it against the evaluation | Replaces Advisory's own `book value / total` |
| D-270 | The receivers' closing sentence is "Each receiving class moves toward {TargetRatioText} of its limit." (one receiver: "The receiving class moves toward …"). Always true; the Full sentence carries the guarantee, backed by verification | Closes R-49. D-260, D-261 and D-268 accepted as recorded |

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-260 | `.claude/rules/backend-vsa.md` and its Cursor mirror said "change an event by adding a `...V2` type, never by editing the old one", which contradicted ADR-0011 ("additive changes only"). The rule now says: additive changes only (a new field appended last, ADR-0011); a breaking change is a new versioned type | Flagged in the plan; the owner approved the plan. D-242 and D-249 already relied on ADR-0011 |
| D-261 | `EvaluationCompletedHandler` takes `TemplateNarrator` directly, not `IAdvisoryNarrator`: the template is always written first (D-251), whatever narrator #19 adds. Only `TemplateNarrator` is registered (singleton). `TemplateNarrator.Name = "Template"` is the `narrator` column value | `IAdvisoryNarrator` exists as the port (ADR-0006); #19 registers the model narrator behind it |
| D-262 | `ClassFacts.Change` is signed (proposed − current); `ChangeText` is the absolute amount as money. The sentence says "reduces … by" or "(+…)" | No signed money text, so no `-$` vs `−$` question |
| D-263 | Grammar for several classes: "breaches the limits for A and B", "reduces A by … to … and B by … to …, each of which is 85.00 % of its limit", one receiver "The receiving class moves toward …" (D-270). Lists use "A, B and C" (no serial comma). The Warning headline lists the classes in alert in D-235 order; the Breached headline lists the breached classes only | The brief fixed the singular wording only |
| D-264 | Validator error `Advisory.Narrative.UnknownNumber` (validation type), fixed message without the number. Dates tokenize as their parts (`2026`, `06`, `30`), both in the text and in the facts | |
| D-265 | `AdvisoryFormat` uses invariant culture and `MidpointRounding.AwayFromZero` to match `toFixed`/`Intl` on positive values; `Ratio` uses the same 2-to-8-decimal loop as `formatRatio` | R-48 still applies to exact midpoints |
| D-266 | The #17 generator moved from `RebalanceEngineTests` to `PolicyTestData.RandomPortfolio` (same code, same seed 17) so both generated checks share it | |
| D-267 | SPA: the retry loop is `retryWhileNotFound(resource, notFoundCode)` in `shared/retry-while-not-found.ts` (`NOT_FOUND_RETRY_DELAYS_MS`, same delays as D-205). Advisory texts: pending "Writing the advisory…", timeout "The advisory is not ready yet." + Check again, none "No advisory is available for this evaluation.", ready paragraphs + "Written from a template." (shown for `narrator = Template` only) | |
| D-268 | The two existing E2E checks for `Policy version 1` use `exact: true`: the advisory headline also contains "policy version 1" | Test fix only |

### Risks and flags
- **R-49 closed by the wording (D-270):** the brief's "Each of these stays at or below 85.00 % of its limit" was not
  exact. In 9 of the 10,000 generated portfolios a receiver ends above `RebalanceTargetRatio x limit x total` by at most
  0.01 USD: the leftover cent of ADR-0013 (D-240); no fallback receiver was involved. The generated check keeps
  reporting the distance.
- R-48 unchanged (no midpoint difference found in the shared vectors or the generated run).

### Execution checks
- Generated check (#17 generator, seed 17, 10,000 portfolios): NotNeeded 1,449, Full 8,551, Partial 0; validator
  failures 0; receivers above target 9 (largest excess 0.01 USD).
- Shares-heavy narrative (cut-off 2026-06-30) as stored and returned: see `samples/portfolios/README.md`.
- Tests: backend 502 (baseline 463), Vitest 135 (baseline 111), E2E 11 (baseline 9), run twice against Aspire.
- Live run: old evaluations show the advisory timeout state; `wolverine.wolverine_dead_letters` 0 rows.

## Delta 2026-11-26 (session 27: Brief #18 planning)

### Owner answers to the Brief #17 execution delta
| ID | Decision | Notes |
| --- | --- | --- |
| D-247 | D-245 accepted: the Partial sentence does not name a class. Partial did not occur at totals of 1.00 USD or more (generated table), so an API change is not worth it | Owner-approved in planning |
| D-248 | R-47: the owner deletes the untracked `finguard.sln` by hand; agents keep building `FinGuard.slnx` explicitly until the next delta confirms it is gone | |

### Brief #18 decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-249 | `EvaluationCompleted` gains `AlertThreshold` and `RebalanceTargetRatio` (additive) | ADR-0011 |
| D-250 | Architecture test: `EvaluationCompleted` carries no `string` member (no free text can reach a narrator) | ADR-0002 guard |
| D-251 | One handler: event → `AdvisoryFacts` → `TemplateNarrator` → store, idempotent by `EventId`. #19 adds the model as a later optional step that replaces the text only after validation | |
| D-252 | `AdvisoryFacts` carry raw values and display texts formatted once by `AdvisoryFormat`, which mirrors `formatRatio`, `formatPercent` and `UsdPipe` with shared test vectors | R-39 consistency |
| D-253 | Narratives are plain-text paragraphs; the SPA renders them by interpolation only | |
| D-254 | `NarrativeValidator`: every numeric token must come from the facts' texts; built in #18, applied to the model in #19 | ADR-0002 |
| D-255 | `advisory.advisories` with unique `evaluation_id`, `submission_id`, `source_event_id`; `facts jsonb`; `narrator` column | ADR-0014 |
| D-256 | `GET /api/advisory/submissions/{submissionId}/advisory` returns paragraphs, not facts; 404 hides existence | D-197 pattern |
| D-257 | `AdvisoryPanel` component; the 404 retry loop is shared with the evaluation | |
| D-258 | No backfill of evaluations stored before Advisory subscribed; **R-40 closed** as accepted (dev data only; Phase 5 starts empty) | |
| D-259 | Advisory publishes no events until Audit exists | |

### Risks and flags
- **R-46 closed**: no `Partial` at realistic totals (#17 table) and the template has a `Partial` sentence.
- **R-48 Last-digit differences between the narrative and the table.** C# formats `decimal`; the SPA formats JSON
  numbers as doubles. On an exact rounding midpoint a percentage could differ in its last digit. The shared vectors
  cover the known cases; revisit if a real case appears.
- **Note for #19:** Wolverine's Eager EF transaction opens before the handler; a model call of several seconds must
  not run inside a database transaction. #19 decides how (for example a handler without the transaction middleware
  that calls the model, then a short write).

### Next step
Brief #19 (closes Phase 4): `AgentFrameworkNarrator` over an `IChatClient` on a local model through Ollama in Aspire,
validation with `NarrativeValidator`, timeout and fallback to the template text, prompt-injection safeguards. Verify
packages and Aspire 17 compatibility first.

## Delta 2026-11-25 (session 26: Brief #17 executed)

Branch `feat/rebalance-proposal`. Four commits, as planned in the brief. ADR-0013 accepted; the relax step of D-03 is
superseded (D-233, confirmed by the owner before execution).

### Owner answers to the execution plan
| ID | Decision | Notes |
| --- | --- | --- |
| D-239 | D-233 confirmed: no relax step; verification gives `NotNeeded` / `Full` / `Partial`. The feasibility proof is in ADR-0013 | Owner-approved |
| D-240 | Rounding edge case, which the brief did not define. Each receiver gets `floor_cents(min(S, H) x h / H)`. The leftover goes to the receiver with the largest headroom, ties by enum order (D-04). With no receiver, the leftover goes to the non-reducer with the largest headroom (`t - v`, may be 0 or negative), ties by enum order, and that class counts as a receiver | Owner-approved. A non-reducer always exists: all four in alert would need shares summing to at least `0.90 x sum(L) >= 0.90 / 0.85 > 1`. Bound: `S > H` leaves `S - H <= 3` cents; `S <= H` leaves rounding only (`<= 2` cents); every receiver ends `<= target + 0.03` (ADR-0013) |

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-241 | The status rule lives once in `ClassResult.For(utilization, alertThreshold)` (the Specifications). `Evaluation.Create` and the engine's verification both call it | Replaces the private `Evaluation.StatusOf`; "no second implementation of the status rule" |
| D-242 | `EvaluationCompleted.ProposalStatus` and `ClassEvaluation.ProposedBookValue` are non-nullable and appended as the last positional parameters | Additive (ADR-0011). No stored messages to break: the event still has no route (D-199) |
| D-243 | API `proposal.moves` leaves out classes with zero change. The order (D-235) is implemented once, in `Features/GetEvaluation/ProposalOrdering`. A stored status with a missing class amount throws (both columns are written in one transaction) | |
| D-244 | UI totals row: Current = `totalBookValue`; Proposed = `totalBookValue` + sum of the API's changes; Change = that sum (`$0.00 (no change)`). Signed change text: `+$x (increase)`, `−$x (decrease)` (U+2212), `$0.00 (no change)`. `data-proposal-status` is `None` for a legacy evaluation | Display arithmetic on API values only; no rule in the SPA |
| D-245 | **Deviation, needs the owner's OK:** the Partial sentence is `Partial: rounding leaves a class outside its target; review the amounts.`, without naming `{Class}` | The API does not say which class stays outside its target, and the SPA must not derive it. Option if wanted: add the class to the API's `proposal` block (additive) |
| D-246 | **Deviation from the brief's wording:** the `NotNeeded` boundary test uses three classes at 0.8999 and none at 0. A Compliant portfolio cannot contain a zero class under the seed policy: the other three cap at `0.8999 x 0.95 < 1` of the total. The zero-value class is covered as a receiver (`Propose_FractionalTargetsAndZeroClass_...`) and in the generated table | |

### Execution checks
- Shares-heavy (T = 3,000,000.00), engine output equals the hand calculation in `RebalanceEngineTests`:
  Shares 2,200,000.00 to 637,500.00 (−1,562,500.00); Cash 300,000.00 to 993,374.43 (+693,374.43, including the 0.01
  leftover); Real estate 100,000.00 to 617,623.26 (+517,623.26); Fixed income 400,000.00 to 751,502.31
  (+351,502.31). Status `Full`; total 3,000,000.00. DB rows, `EvaluationCompleted` and API agree (integration tests).
- Generated table (seed 17, 10,000 portfolios, totals 1.00 to 10^12, half with free weights, half near the limits):
  NotNeeded 1,449, Full 8,551, **Partial 0**; 2,124 cases with a middle class; no-receiver fallback 0 (reachable only
  below 1.00 with the seed policy; covered by the 0.01 unit test, which is `Partial`).
- `has-pending-model-changes`: no changes after `AddRebalanceProposal`.
- Running app (`-StartAspire`): shares-heavy shows `Full` with the amounts above, balanced shows "No rebalancing
  needed.", and a rejected file has no compliance section (no evaluation, D-204).

### Tests
- Backend `dotnet test -c Release`: 463 / 463 (baseline 442; +21).
- Vitest: 111 / 111 (baseline 103). `pnpm e2e` twice: 9 / 9 both times.

### Risks and flags
- **R-46** measured: no `Partial` at totals of 1.00 USD or more in the generated table. Keep it open until Advisory
  shows `Partial` text (#18).
- **R-47 Untracked `finguard.sln`.** An ignored `finguard.sln` (created 2026-11-25 08:15, not by this session) sits next
  to `FinGuard.slnx`. With it, a bare `dotnet build` fails with MSB1011. This session used `dotnet build FinGuard.slnx`.
  The owner decides whether to delete it.

### Next step
Brief #18: Advisory module with `TemplateNarrator` (consumes `EvaluationCompleted` with the proposal) and its UI.

## Delta 2026-11-25 (session 26: Phase 4 plan and Brief #17 planning)

### Session 25 closing decisions (agreed in the planning chat, recorded here)
| ID | Decision | Notes |
| --- | --- | --- |
| D-229 | Phase 4 runs locally at zero cost and needs no account: `TemplateNarrator` first, then a local model through Ollama in a container (Aspire Community Toolkit), verified at Brief #19. GitHub Models is not relied on (a November 2026 source reports it retired; unverified) | Open question 1 of the kickoff (local model) narrowed; final choice in Brief #19 |
| D-230 | A Phase 6 (VPS: Dokploy, Tailscale, Hetzner; personal domain) is planned after Phase 5, not designed yet. Phase 5 is designed to be portable: one standard image configured by environment variables, migrations as a job, OTLP exporter chosen by configuration, Entra External ID kept, SPA as a static build, AI provider behind `IAdvisoryNarrator` | |
| D-231 | The owner buys the personal domain before Phase 5; SWA Free supports custom domains with free certificates, so Phase 5 already uses it | |
| D-232 | The repository stays a monorepo for every phase | |

### Phase 4 plan
| Brief | Scope |
| --- | --- |
| #17 | Rebalance engine in Compliance, stored with the evaluation, in `EvaluationCompleted`, API and UI |
| #18 | Advisory module: consumes `EvaluationCompleted`, `TemplateNarrator`, stores the narrative, API, "Advisory" section with an asynchronous state; R-40 backfill decision |
| #19 | `AgentFrameworkNarrator` over an `IChatClient` on a local model (Ollama via Aspire), output validation (numbers must match), timeout and fallback to the template, prompt-injection safeguards; closes Phase 4 |
Phase 5 then starts at #20.

### Brief #17 decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-233 | The relax-to-alert-threshold step of D-03 is removed: under `R × ΣL ≥ 1` the plan at the target ratio is always feasible in exact arithmetic. A verification step re-evaluates the proposed allocation: `Full` if every class ends Compliant, `Partial` otherwise (rounding only); `NotNeeded` for Compliant evaluations | **Supersedes part of D-03; owner confirmation required.** ADR-0013 |
| D-234 | Reducers = Warning and Breached classes, reduced to `floor_cents(R × L × T)`; receivers = classes below their target, proportional to headroom, leftover cents to the largest headroom (D-04); middle classes untouched | |
| D-235 | Move order: Breached, Warning (utilization desc), then receivers (amount desc), ties by `AssetClass` order; presentation only | |
| D-236 | The proposal is part of `Evaluation` (computed in `Evaluation.Create`), stored in two nullable columns; no backfill | |
| D-237 | `EvaluationCompleted` gains `ProposalStatus` and `ClassEvaluation.ProposedBookValue` (additive) | |
| D-238 | API `proposal` block (null for legacy evaluations) and a "Rebalancing proposal" section with a totals row | |

### Risks and flags
- **R-46 Rounding `Partial` on tiny totals.** Only reachable through cent rounding; the generated table measures it.
  If it shows up for realistic totals, revisit the rounding rule.

### Next step
Brief #18: Advisory module with `TemplateNarrator` (consumes `EvaluationCompleted` with the proposal) and its UI.

## Delta 2026-11-24 (session 25: Brief #16 executed)

Branch `chore/aspire-17`. Three commits, as planned in the brief. Tooling only, no behaviour change. Closes R-08
(no literal SDK version left) and R-31.

### Resolved versions (NuGet, 2026-11-24)
| Package | Version | Notes |
| --- | --- | --- |
| `Aspire.Hosting.AppHost`, `Aspire.Hosting.Dotnet`, `Aspire.Hosting.PostgreSQL`, `Aspire.Hosting.JavaScript`, `Aspire.Npgsql` | 17.0.0 (`AspireVersion`) | Latest stable; no 17.0.x patch yet |
| `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` | 13.6.5 (`AspireNpgsqlEfVersion`) | Only `17.0.0-preview.1.26567.5` exists; D-227, R-45 |
| `Aspire.Cli` (.NET global tool) | 17.0.0 | Updated with the owner's approval (D-225) |
| PostgreSQL image | `postgres:18.6` | Aspire 17 default; Testcontainers aligned (D-223) |

Restore: no NU1605/NU1608. `dotnet list package --include-transitive`: one `Npgsql.EntityFrameworkCore.PostgreSQL`
(10.0.3). `Microsoft.Extensions.*` is not on one line: `FinGuard.UnitTests` resolves 10.0.14 for
`Configuration.Binder`, `Diagnostics.HealthChecks` and `Hosting.Abstractions` (through the 13.6.5 EF integration);
every other project resolves 10.0.15. The baseline already had such splits (33 packages split before, 25 after);
build and tests are green. Not pinned in this chore.

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-227 | `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` stays on 13.6.5 under its own CPM property `AspireNpgsqlEfVersion`; every other Aspire package is on 17.0.0 | Owner-approved deviation from D-222 ("Aspire 17.0.x everywhere"): stable packages only. 13.6.5 depends on no other Aspire package |
| D-228 | `dev-session.ps1` also records and reports `FinGuard.*.exe` processes started from the repo | Aspire 17 runs `AddDotnetProject` resources through their own apphost (`FinGuard.Api.exe`), not `dotnet.exe`. Interface unchanged (D-225) |

### Execution checks
- Build `-c Release` with warnings as errors: 0 warnings. No `Aspire.AppHost.Sdk`, `AddProject<`, `Projects.` or
  ASPIRE0xx/CS0618 suppression left (git grep, outside this log and the briefs). `WithReference`, `WaitFor` and
  `WithHttpHealthCheck` compile on `DotnetProjectResource` (R-44: no API gap).
- `UserSecretsId` kept (the 17 migration guide keeps it). `aspire secret path`:
  `%USERPROFILE%\.aspire\secrets\45a8c4f7-9fe1-40ae-b7b8-2bc5442f10d4\Development.json`.
- CLI: `aspire --version` = `17.0.0+2d325b13709752ba6d9a943635c5e2940a2530c0` in PowerShell 7 and in Git Bash. The
  tool still installs only an `aspire.cmd` shim, so D-135's `aspire.cmd` / alias note still applies. `aspire doctor`:
  6 passed, 1 warning (VS Code extension not installed), 0 failed. `dotnet tool update` also printed
  `Unhandled exception: Access to the path 'bundle' is denied.`: `%USERPROFILE%\.aspire\bundle` is a September symlink
  to a 13.5.3 bundle that the update could not replace. The tool update succeeded and the AppHost ran; left as is.
- Dev password (D-224, R-43): Aspire 17 imported the 13.x user secrets into its store by itself; the
  `Parameters:postgres-password` values in both stores match (compared by hash, never printed). No `aspire secret
  set`, no volume reset.
- Run time (via `-StartAspire`): `postgres` on `postgres:18.6` (server 18.6); existing data kept
  (`portfolio.submissions`: 54 rows); latest applied migration equals the latest in code for all four modules; `api`
  Healthy; `web` Running and Healthy; `web` still gets `API_HTTP` and `API_HTTPS` (and `services__api__http__0`,
  `services__api__https__0`), so `proxy.conf.js` is unchanged; `POST /dev/token` through the `web` URL works;
  `valid-balanced.csv` uploaded through the proxy returns 201 `Accepted` and its evaluation is `Compliant`.
- `aspire ps --format Json` keeps `appHostPath`, `appHostPid` and `cliPid` (new fields: `status`, `sdkVersion`,
  `dashboardUrl`, `logFilePath`); `aspire start --format Json` still gives what the script reads.

### `dev-session.ps1` proof (PIDs and tokens redacted)
```
-Snapshot     Nothing of this repo is running. Baseline: 16 entries
-StartAspire  AppHost PID <pid> recorded in .git\finguard-agent-processes.txt
-Report       agent  AppHost           src\backend\FinGuard.AppHost\FinGuard.AppHost.csproj
              new    Aspire CLI        ...\aspire.cli\17.0.0\...
              new    Aspire container  postgres-<suffix> postgres:18.6
              new    DCP (x8)          ...\aspire.cli\17.0.0\...
              new    Repo process      src\backend\FinGuard.Api\bin\Debug\net10.0\FinGuard.Api.exe
              new    Repo process      node ...\finguard-web\node_modules\... (ng serve)
-Stop         Stopped AppHost (PID <pid>); Stopped Repo process (PID <pid>); dotnet build-server shutdown done
              Nothing of this repo is running.
-Report       Nothing of this repo is running.
```
Before D-228, the first `-Report` did not list the Api process.

### Tests
- Backend `dotnet test -c Release` on `postgres:18.6`: 442 / 442 (baseline 442).
- Vitest: 103 / 103. `pnpm e2e` twice against the Aspire 17 run: 8 / 8 both times.

### Risks and flags
- **R-45 Aspire EF integration behind the 17 line.** `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` has no stable
  17.x. Dependabot ignores majors (D-48), so each phase's majors review checks NuGet by hand; when 17.x stable ships,
  move it to `AspireVersion` and drop `AspireNpgsqlEfVersion`.
- R-08 and R-31 closed. R-43 closed (not triggered). R-44 closed (no gap found).

### Next step
Unchanged from the planning delta below: Phase 4 planning.

## Delta 2026-11-24 (session 25: Brief #16 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-222 | Aspire 17.0.x everywhere; AppHost on `Microsoft.NET.Sdk` with explicit `Aspire.Hosting.AppHost` and `Aspire.Hosting.Dotnet`; Api registered with `AddDotnetProject`; no AppHost `ProjectReference` | Supersedes D-36 (AppHost SDK) and D-37 (implicit AppHost package). Closes R-08 and R-31 |
| D-223 | PostgreSQL 18.6 for both Aspire and Testcontainers | Minor upgrade within 18 |
| D-224 | The dev database volume is preserved across the upgrade by carrying the generated password into the Aspire 17 secret store; a reset needs the owner's approval | |
| D-225 | The Aspire CLI is updated as a .NET global tool only with the owner's approval; `dev-session.ps1` keeps its interface | |
| D-226 | Phase 4 starts after this chore; the decisions log copy in the Claude Project is synced at each phase close (session 25: synced after Phase 3) | Amends D-56's "every session" |

### Risks and flags
- **R-43 Generated password vs existing volume.** If Aspire 17 does not read the 13.x user secret, the new password
  will not match the volume and PostgreSQL rejects the login. Mitigation as in D-224.
- **R-44 `DotnetProjectResource` differences.** Build ownership moves to Aspire; health checks, environment variable
  names for references and launch-profile handling may differ. The run-time checks of task 2 cover them.

### Next step
Phase 4 planning: rebalance engine in Compliance (deterministic, target ratio, headroom allocation, D-03/D-04),
Advisory module with `IAdvisoryNarrator` (template narrator first), the R-40 backfill question, and the local model
choice (open question 1 of the kickoff).

## Delta 2026-11-23 (session 24: Brief #15 executed)

Branch `feat/evaluation-result-ui`. Five commits, as planned in the brief. The owner approved the answers to the
plan's open points (D-213, D-214, D-215) and accepted the `toFixed` risk under R-42.

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-213 | Alert sentences: Warning "{Class} is near its limit ({x} of the limit used).", Breached "{Class} is over its limit ({x} of the limit used).", `{x}` from `formatRatio` | Owner-approved; replaces the brief's "Shares is breached at 104.20 % of its limit.". Exactly 100 % reads "near its limit (100.00 % of the limit used)", which matches the rule |
| D-214 | The theme toggle shows on every page, `/login` included | Owner-approved: the theme is a browser preference, not an account setting |
| D-215 | Every E2E flow imports `test` from `e2e/support.ts`, whose automatic fixture records requests and fails the test when one leaves the `baseURL` origin (`data:` and `blob:` allowed), naming the URL | Owner-approved; makes "no request to a third-party host" a permanent check instead of a manual one |
| D-216 | `ComplianceApi.evaluation` takes `Signal<string \| undefined>`; `undefined` sends no request | The brief said `Signal<string>`. The detail page passes the submission id only when the status is `Accepted`, which is how a rejected submission never requests it (D-204) |
| D-217 | Polling lives in `SubmissionDetail` (one `setTimeout` at a time, an `effect` that schedules the next retry on each `Compliance.Evaluation.NotFound`, `DestroyRef` clears it); no `core/` utility | Used in one place only. "Check again" resets the counter and reloads |
| D-218 | `formatPercent` (2 decimals) sits next to `formatRatio` in `shared/format-ratio.ts` for shares and limits | The brief's "plain 2 decimals" |
| D-219 | The `--fg-status-*` tokens landed with the evaluation section (commit 2), not with the theme toggle (commit 3) | The pills use them; the commit would otherwise render with undefined variables |
| D-220 | Screenshots come from `e2e/screenshots.e2e.ts`, tagged `@screenshots`; `playwright.config.ts` excludes the tag unless `E2E_SCREENSHOTS` is set: `$env:E2E_SCREENSHOTS = '1'; pnpm e2e --grep '@screenshots'` | Viewport 1280×800, full page, Alice, `valid-shares-heavy.csv` with a random past cut-off date |
| D-221 | `randomPastDate()` and `sample()` moved to `e2e/support.ts`; the duplicate flow uses the shared helper | Same behaviour |

### Status token contrast (WCAG 2.x, text on pill background; values read back from the running app)
| Token pair | Light | Ratio | Dark | Ratio |
| --- | --- | --- | --- | --- |
| compliant fg / bg | `#0d5223` / `#d7f5dd` | 8.00:1 | `#a8f0b8` / `#0f3d1c` | 9.28:1 |
| warning fg / bg | `#6b4300` / `#ffe8b3` | 7.19:1 | `#ffd98a` / `#4a3000` | 9.07:1 |
| breached (`--mat-sys-on-error` / `--mat-sys-error`) | `#ffffff` / `#ba1a1a` | 6.46:1 | `#690005` / `#ffb4ab` | 7.72:1 |

### Tests added
- Integration: `GetEvaluation_Own_Returns200WithClassesAndAlerts` asserts `alertThreshold` 0.90.
- Vitest: `formatRatio` (the brief's cases, plus a threshold other than 0.9; the 8-decimal cap case is
  `0.89999999996` Compliant → `90.00000000 %`, documented in the test), `formatPercent`, `UsdPipe` (`$0.30` for
  0.1 + 0.2; the large value is 90,000,000,000,000.25 because .01 is not representable there, see R-42),
  `ThemeService` (default, set, stored value, unknown value, throwing storage), `SubmissionDetail` (request only for
  accepted, result, rows in order, alert sentences, no alerts, "Evaluating…" in a polite live region then success
  after a retry, timeout and "Check again", other error, no retry after destroy), `App` (toggle with accessible name
  on a signed-out page, toggle changes the theme). Two existing `App` tests now find the sign-out button by its text.
- E2E: `evaluation.e2e.ts` (balanced → Compliant, no alerts, policy version 1, $5,000,000.00; shares-heavy →
  Breached, Shares row breached, one alert "Shares is over its limit (293.33 % of the limit used)."), `theme.e2e.ts`
  (Dark persists across a reload; System under a dark OS gives the same background as Dark).

### Verification
- `dotnet build -c Release` (0 errors), `dotnet format --verify-no-changes`, `dotnet test -c Release` green. Backend
  442 (unit 280, integration 147, architecture 15), unchanged in count.
- Frontend: `pnpm install --frozen-lockfile`, `pnpm lint`, `pnpm test --watch=false` (103, was 73), `pnpm build`,
  `pnpm exec prettier --check src e2e` green.
- `-StartAspire`: `pnpm e2e` twice, 8 passed both times (the four existing flows, two evaluation, two theme). The
  same-origin fixture found no third-party request. `invalid-mixed.csv`: detail page `Rejected`, no Compliance
  section, no evaluation request. Screenshots written to `docs/images/`. Aspire stopped with `-Stop`.

### Risks and flags
- **R-39 closed** by D-207.
- **R-42** (amounts as JSON numbers) also covers display: `formatRatio` uses `Number.prototype.toFixed` on the
  IEEE double, so a ratio within about 1e-15 of a decimal boundary can round either way. Owner-accepted; the 8-decimal
  cap bounds it. String decimals are considered in Phase 5.
- `material-theme.scss` still sets `color-scheme: light dark` on `html`; it is the stylesheet default that the
  `ThemeService` inline style overrides.

### Next step
Unchanged from the planning delta: the Aspire 17 chore brief, then Phase 4 planning.

## Delta 2026-11-23 (session 24: Brief #15 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-204 | The compliance result shows on the submission detail page only, for accepted submissions | History column deferred |
| D-205 | Pending evaluation: 404 `Compliance.Evaluation.NotFound` → "Evaluating…" with retries at 1, 2, 4, 8 s, then "not available yet" + "Check again" | |
| D-206 | `EvaluationResponse` gains `alertThreshold` from the policy snapshot (additive) | |
| D-207 | `formatRatio` widens the decimals until the shown percentage agrees with the API status (max 8); it never derives a status | Resolves R-39 |
| D-208 | `UsdPipe` is the only money formatter (en-US, USD, 2 decimals) | |
| D-209 | Status = text + pill with `--fg-status-*` semantic tokens (`light-dark()`, WCAG AA) defined once in `styles.css` | Extends D-106 |
| D-210 | `ThemeService` with system / light / dark in `localStorage` (`finguard.theme`), applied through `color-scheme` at startup; no inline script | Closes the Phase 3 part of D-106 |
| D-211 | README carries Playwright screenshots made from sample data only | |
| D-212 | Phase 3 closes with Brief #15; next is the Aspire 17 chore brief (D-185), then Phase 4 | |

### Risks and flags
- **R-39** expected to close with D-207.
- **R-42 JSON numbers for money.** Amounts reach the SPA as JSON numbers (IEEE double). Cent-exact display holds up to
  about 9×10^13 USD, far above realistic portfolios, but the CSV allows up to 10^16. Revisit in Phase 5 (string
  decimals) if real data could approach it.

### Next step
Chore brief: Aspire 13.6 → 17 (AppHost SDK change, `AddProject` replacement, parameters, secrets path,
`dev-session.ps1`, `docs/dev-environment.md`), then Phase 4 planning (rebalance engine, Advisory, R-40 backfill).

## Delta 2026-11-21 (session 23: Brief #14 executed)

Branch `feat/compliance-evaluation`. Five commits, as planned in the brief. The owner approved the answers to the
plan's open points (D-198, D-199, R-40, R-41).

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-198 | `compliance.evaluations` has no `submission_received_at` column; its index is `(tenant_id, cut_off_date)` | Owner-approved deviation from the brief's table design. "Which evaluation is current for a cut-off date" is a read concern: `compliance.portfolio_snapshots` already holds `received_at` with the index `(tenant_id, cut_off_date, received_at)` in the same schema, so a read that needs it joins `evaluations` to `portfolio_snapshots` on `submission_id` (`tenant_id` filter on both tables). No domain change, no extra repository parameter |
| D-199 | `EvaluationCompleted` has no route until Advisory subscribes | Owner-approved. Observed on Wolverine 6.64.0 (tracked session of an upload): `ExecutionStarted EvaluatePortfolio`, `NoRoutes EvaluationCompleted`, `ExecutionFinished`, `MessageSucceeded`. No `Sent` record and no outbox row. `Upload_Valid_PublishesOneEvaluationCompleted` counts records of type `Sent` or `NoRoutes` matched by `SubmissionId` (D-165), so it keeps passing once a consumer subscribes. See R-40 |
| D-200 | `LimitPolicyRepository` and `EvaluationRepository` are `public sealed` | Found by the first integration run: `InvalidServiceLocationException ... Concrete type FinGuard.Compliance.Persistence.EvaluationRepository is not public, so requires service location` (same for `LimitPolicyRepository`); the message went to the error queue. Public types let Wolverine's generated code build them with the handler's own `ComplianceDbContext`, the same reason the DbContext is public (D-94). Entities and row models stay internal |
| D-201 | `SubmissionAcceptedHandler.Handle` returns `OutgoingMessages` (empty for a duplicate event), not a tuple | The brief said "tuple return, D-164". The tuple exists to answer `InvokeAsync<Result<T>>`; an event handler has no response, so the cascade alone is enough. Same mechanism |
| D-202 | Statuses and asset classes are stored (`varchar(16)`, EF `HasConversion<string>()`) and returned by the API as enum names (`Compliant`, `FixedIncome`) | Same convention as Portfolio's `status`; the Api has no `JsonStringEnumConverter`. The response also carries `evaluationId`, `submissionId` and `cutOffDate` |
| D-203 | The transport-check rule (`AGENTS.md`, `backend-vsa` rules, overview) lists the pre-2000 cut-off date | Follows D-190 |

### Tests added
- Unit: `ReceiveSubmissionHandlerTests` (1999-12-31 gives `CutOffDateTooEarly`, and `NotCsv` still wins first;
  `Validate_CutOffOnFirstPolicyDate_PassesTransportChecks`, so `Validate` is now `internal`),
  `EvaluationCompletedTests`, `ContractMappingTests` (every enum value, undefined values throw, event payload),
  `EvaluationRowTests`, `EvaluatePortfolioTests` (`ToString`).
- Integration: `EvaluatePortfolioTests` (the brief's flow tests, plus
  `EvaluatePortfolio_NoPolicyForCutOffDate_GoesToErrorQueueAndKeepsSnapshot` for D-191 and
  `Evaluation_ForBob_IsInvisibleToAlicesComplianceContext` for both new tables) and `GetEvaluationTests`. The brief's
  "the API returns `Warning`" part of the exactly-at-limit case is its own test,
  `GetEvaluation_ExactlyAtLimit_ReturnsWarningWithUtilizationOne`.

### Verification
- `dotnet build -c Release` (0 warnings), `dotnet format --verify-no-changes`, `dotnet test -c Release` green. Tests:
  backend 442 (unit 280, integration 147, architecture 15), was 413 (unit 268, integration 130, architecture 15).
  Frontend: `pnpm lint`, `pnpm test --watch=false` (73), `pnpm exec prettier --check src e2e` green.
- `has-pending-model-changes`: no changes after `AddEvaluations`.
- `-StartAspire`, as Alice with a fresh cut-off date: `valid-balanced.csv` gives one evaluation, `Compliant`, policy 1,
  4 classes, no alerts; `valid-shares-heavy.csv` gives one evaluation, `Breached`, policy 1, 4 classes, one alert
  (Shares, Breached). `GET .../evaluation` returned both. `wolverine.wolverine_dead_letters`: 0 rows.
- `pnpm e2e` twice against Aspire: 4 passed both times. Aspire stopped with `-Stop`.

### Risks and flags
- **R-38 closed** by D-190.
- **R-39** (display rounding vs status) carried to Brief #15.
- **R-40 Events before Advisory are dropped.** `EvaluationCompleted` published before Advisory subscribes has no
  route (D-199). Phase 4's first brief decides whether to backfill from `compliance.evaluations`.
- **R-41 Simultaneous duplicate `EvaluatePortfolio`.** Two deliveries running at the same moment both pass the
  existence check; the unique `submission_id` makes one fail, and it reaches the error queue. Replay is safe (it
  skips). Owner-accepted; no extra Wolverine policy.

### Next step
Brief #15 (closes Phase 3): evaluation result in the submission detail page (status, classes, alerts, policy version),
"evaluating…" state while the 404 lasts, three-state theme toggle (D-106), E2E for an accepted and a breached upload.
R-39 applies.

## Delta 2026-11-21 (session 23: Brief #14 planning)

### Session 22 closing decisions (agreed in the planning chat, recorded here with repo IDs)
| ID | Decision | Notes |
| --- | --- | --- |
| D-185 | Aspire 17 upgrade in its own chore brief after Brief #15 and before Phase 4 | Closes R-08 and R-31 when done; `dev-session.ps1` and `docs/dev-environment.md` in scope |
| D-186 | pnpm stays on 11 until GitHub's dependency graph reads two-document lockfiles (dependabot-core #15904); re-check at Phase 5 start | Confirms D-42 |
| D-187 | Node 26 arrives with the Phase 5 container images | |
| D-188 | EFCore.NamingConventions stays on 10.x with .NET 10 LTS | |
| D-189 | Minor and patch updates come only through Dependabot's monthly grouped PRs; no manual chore PR | D-48 |
| D-190 | Portfolio rejects cut-off dates before 2000-01-01 (`Portfolio.Submission.CutOffDateTooEarly`, 400, not stored); the constant points to D-175 | Resolves R-38 (option b) |

### Brief #14 decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-191 | A null effective policy in Compliance is a bug after D-190: the handler throws and the message goes to the error queue | |
| D-192 | The snapshot handler cascades an internal `EvaluatePortfolio` command; snapshot and evaluation commit separately | Replayable evaluation without losing the received fact |
| D-193 | One evaluation per submission (unique `submission_id`); re-evaluation post-MVP | |
| D-194 | `IEvaluationRepository` maps the aggregate to row models; no EF constructors in `Domain/` | Same style as `LimitPolicyRow` |
| D-195 | `share` and `utilization` stored as unconstrained `numeric` (exact unrounded values); alerts derived, not stored | |
| D-196 | `EvaluationCompleted` in `FinGuard.Compliance.Contracts.Events`; Compliance.Contracts defines its own `AssetClassCode` and `ComplianceStatusCode`; no contract-to-contract references | |
| D-197 | `GET /api/compliance/submissions/{submissionId}/evaluation`; 404 `Compliance.Evaluation.NotFound` for unknown, other tenant or not yet evaluated; exact decimals, no rounding in the API | |

### Risks and flags
- **R-38** resolved by D-190.
- **R-39 Display rounding vs status.** u = 0.89999996 is Compliant but rounds to 90.00 %. #15 must format so the
  shown number never contradicts the status (for example truncate to 2 decimals, or show the status next to a
  percentage with more precision near thresholds) and must never recompute a status.

### Next step
Brief #14 execution (see the delta above).

## Delta 2026-11-20 (session 22: Brief #13 executed)

Branch `feat/compliance-domain-and-policy`. Four commits, as planned in the brief. Phase 3 started.

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-179 | `ILimitPolicyRepository.GetEffectiveAsync` returns `LimitPolicy?`: null when the cut-off date is before the first version | Owner-approved. Reachable: Portfolio accepts cut-off dates before the 2000-01-01 seed, so **Brief #14 must handle null explicitly**. Integration test: 1999-12-31 returns null |
| D-180 | `compliance.limit_policies` has CHECK constraints mirroring the `LimitPolicy` invariants: each limit `> 0 AND <= 1`, `alert_threshold > 0 AND <= 1`, `rebalance_target_ratio > 0 AND < alert_threshold`, `rebalance_target_ratio * (cash + fixed_income + shares + real_estate) >= 1` (EF `HasCheckConstraint`, names `ck_limit_policies_*`) | Owner's adjustment to the plan. The repository still maps through `LimitPolicy.Create` and throws `InvalidOperationException` (version and error code only) as a second line of defence. `GetEffective_CorruptedRow_Throws` was replaced by `LimitPolicies_InvalidRow_IsRejectedByCheckConstraint` (SqlState 23514, one case per constraint) and a unit test of `LimitPolicyRow.ToDomain` |
| D-181 | Every `Compliance.Policy.*` error is `ErrorType.Validation` | Owner-approved |
| D-182 | The domain allow-list test evaluates an architecture that also loads Compliance's direct references (`LoadAssembliesIncludingDependencies`, not recursive) | The shared `Architecture` loads only `FinGuard.*` assemblies, so ArchUnitNET could not see a dependency on EF Core: the temporary probe (`DbContext` property in `Domain/`) passed the first version of the rule. The old `DependsOnNoInfrastructure` rule had the same blind spot. With the fix the probe failed on both `Microsoft.EntityFrameworkCore.DbContext` and `FinGuard.Portfolio.Contracts.AssetClassCode`; a probe using `Error` passed. Probe reverted |
| D-183 | One status enum `ComplianceStatus` (`Compliant`, `Warning`, `Breached`, ordered by precedence) for class and overall status; overall = max | The brief named the class status `ClassStatus`; one enum keeps one word set (D-173) |
| D-184 | The seed row has a fixed `created_at` of 2026-11-20T00:00Z (`HasData` needs a constant) | |

### Verification
- `dotnet build -c Release` (0 warnings), `dotnet format --verify-no-changes`, `dotnet test -c Release` green. Tests:
  backend 413 (unit 268, integration 130, architecture 15), was 332 (unit 201, integration 116, architecture 15).
- `has-pending-model-changes`: no changes after `AddLimitPolicies`.
- `-StartAspire`, then SQL on the dev database: `compliance.limit_policies` has one row (version 1, effective
  2000-01-01, 0.4000 / 0.3000 / 0.2500 / 0.2500, threshold 0.9000, target 0.8500) and the seven `ck_limit_policies_*`
  constraints. Aspire stopped with `-Stop`.

### Majors review (R-13, report only; checked 2026-11-20)
Sources: `dotnet list package --outdated`, `pnpm outdated`, NuGet registration API, aspire.dev and the Aspire 17.0
change log, the pnpm and dependabot-core issue trackers, nodejs.org.

| Component | Current | Latest major | Finding | Recommendation |
| --- | --- | --- | --- | --- |
| Aspire | 13.6.5 | 17.0.0 (2026-11-18) | Targets .NET 10 (no .NET 11 needed). Breaking: `Aspire.AppHost.Sdk` obsolete (ASPIRE012), `AddProject`/`AddCSharpApp` deprecated, parameters required by default, secrets move to `~/.aspire/secrets`. Sources: https://aspire.dev/whats-new/aspire-17/, https://github.com/microsoft/aspire/wiki/17.0-Change-log | Own chore brief after Phase 3 (after Brief #15), before Phase 4; must also update `dev-session.ps1` if the CLI changes |
| pnpm | 11.28.9 | 12.21.0 | Dependabot version updates read pnpm 12, but the dependency graph (alerts) still reads only the first lockfile document: dependabot-core #15904 and pnpm #13805 are open. R-11 unchanged. Sources: https://github.com/dependabot/dependabot-core/issues/15904, https://github.com/pnpm/pnpm/issues/13805 | Stay on 11 (D-42). Re-check at the start of Phase 5; upgrade only when the graph reads two-document lockfiles |
| Node | 24.x (`^24.15.0`) | 26 (active LTS since 2026-10) | Node 26 is the last release on the old schedule; Angular 22.3 accepts it. Source: https://nodejs.org/en/blog/announcements/evolving-the-nodejs-release-schedule | Upgrade before Phase 5, together with the Container Apps image (unchanged) |
| EFCore.NamingConventions | 10.0.1 | 11.0.0 (2026-11-20, new since the session 18 review) | Follows EF Core 11 / .NET 11 (STS) | Stay on 10 with .NET 10 LTS |
| `Microsoft.*` 11.x, .NET 11 | 10.x | 11.0.0 | Unchanged since session 18 | Stay on 10 LTS |
| Minor/patch | Dapper 2.1.89, Testcontainers 4.16.0, WolverineFx 6.64.0, Angular 22.2.x, ESLint family, Vitest 5.1.0 | 2.1.100, 4.17.0, 6.64.2, 22.3.0, minors, 5.1.1 | No new major | One chore PR when convenient |

### Risks and flags
- **R-37 Decimal division** (from planning): documented in ADR-0012; boundary tests assert exact utilizations.
- **R-38 Null policy.** See D-179: Brief #14 must decide what an evaluation for a cut-off date before 2000-01-01 does
  (for example skip with a logged reason, or reject upstream).
- The README status table had the event-flow paragraph in the middle of the table (rows 4 and 5 rendered as text);
  moved below the table while updating Phase 3.

### Boundary table as run (seed policy, total 1,000,000.00, class value = u x limit x total, exact)
| u | Cash value | Fixed income value | Shares value | Real estate value | Status |
| --- | --- | --- | --- | --- | --- |
| 0.8999 | 359,960.00 | 269,970.00 | 224,975.00 | 224,975.00 | Compliant |
| 0.90 | 360,000.00 | 270,000.00 | 225,000.00 | 225,000.00 | Warning |
| 0.9001 | 360,040.00 | 270,030.00 | 225,025.00 | 225,025.00 | Warning |
| 0.9999 | 399,960.00 | 299,970.00 | 249,975.00 | 249,975.00 | Warning |
| 1.00 | 400,000.00 | 300,000.00 | 250,000.00 | 250,000.00 | Warning |
| 1.0001 | 400,040.00 | 300,030.00 | 250,025.00 | 250,025.00 | Breached |
| 0 | 0.00 | 0.00 | 0.00 | 0.00 | Compliant |
Unrounded cases: shares 224,999.99 gives u = 0.89999996 (Compliant; 0.9000 when rounded to 4 decimals); shares
250,000.01 gives u = 1.00000004 (Breached; 1.0000 when rounded).

### Next step
Brief #14, as in the planning delta below, plus D-179 (null policy).

## Delta 2026-11-20 (session 22: Brief #13 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-169 | Compliance `Domain/` may depend only on `System.*`, itself and `FinGuard.BuildingBlocks.Results` (architecture allow-list) | Closes open question 1 of session 5 |
| D-170 | `LimitPolicy.Create` returns `Result`; `Evaluation.Create` guards throw on impossible inputs | Expected vs unexpected failures (locked decision) |
| D-171 | Compliance stays one project with `Domain/`, `Features/`, `Persistence/`; direction enforced by tests | |
| D-172 | Domain owns `AssetClass`; `AssetClassCode` (Portfolio.Contracts) is mapped in `Features/` | |
| D-173 | Class status Compliant / Warning (threshold ≤ u ≤ 1) / Breached (u > 1); an alert per Warning or Breached class | |
| D-174 | Minimal in-memory `Specification<T>` (`IsSatisfiedBy`, `And`, `Not`) with `IsInAlert` and `IsBreached` | |
| D-175 | Global immutable policy versions in `compliance.limit_policies` (four limit columns, threshold, target ratio, `effective_from` unique); seed v1 effective 2000-01-01 | Not tenant-owned |
| D-176 | An evaluation uses the policy in force at the cut-off date (highest `effective_from` ≤ cut-off) | |
| D-177 | `ILimitPolicyRepository` (EF, write side) maps rows through `LimitPolicy.Create` and throws on corrupted rows | |
| D-178 | ADR-0012: Compliance domain model | |

### Risks and flags
- **R-37 Decimal division.** `decimal` keeps 28-29 significant digits; utilizations are exact for the boundary inputs
  but repeating fractions are truncated. Comparisons stay correct at the boundaries because the inputs are cents and
  the thresholds have ≤ 4 decimals; document it in ADR-0012 and keep the boundary tests exact.

### Next step
Brief #14: evaluate on `SubmissionAccepted` (from the stored snapshot), persist `Evaluation` (repository), publish
`EvaluationCompleted` through the outbox, and a read API for the latest evaluation per submission.

## Delta 2026-11-20 (session 21: Brief #12 executed)

Branch `feat/submission-accepted-event`. Four commits, as planned in the brief.

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-161 | `ComplianceDbContext` is `public sealed`; `PortfolioSnapshot` stays `internal` | Approved deviation, same pattern as D-94: Wolverine generates code only for public handlers, and a public `Handle` cannot take an internal parameter type |
| D-162 | Logs and message `ToString()` carry identifiers, never dates, amounts, file names or hashes. `SubmissionAccepted.ToString()` prints the type name, `EventId` and `SubmissionId`; `AssetClassTotal.ToString()` prints the class; the snapshot log line carries the submission id only | Owner's rule, added to `backend-vsa` (`.md` and `.mdc`). Supersedes the brief's wording that put `CutOffDate` in `ToString()` |
| D-163 | `AssetClassTotal` lives in `FinGuard.Portfolio.Contracts` (next to `AssetClassCode`), not in `.Contracts.Events` | `MessagingRulesTests` treats every type in an Events namespace as an integration event; moving the record keeps the rule unchanged. The brief had it in `Events/SubmissionAccepted.cs` |
| D-164 | `ReceiveSubmissionHandler.Handle` returns `(Result<SubmissionReceivedResponse>, OutgoingMessages)`; `InvokeForCurrentTenantAsync<Result<T>>` receives the first item and Wolverine cascades the second. No fallback needed | Closes R-34. Proven by every existing upload test (response unchanged) and `Upload_ValidCsv_CascadesOneSubmissionAcceptedWithClassTotals`. The handler takes `ITenantContext` for the payload tenant |
| D-165 | Event tests run on the shared Api host in one xUnit collection (`SubmissionEvents`) and match their own `SubmissionId`/`EventId`, never a global count. The duplicate test asserts exactly one `SubmissionAccepted` for the original id across both uploads; the rejected test asserts zero for the rejected id | Approved with the owner's condition that negative assertions still prove something |
| D-166 | The consumer's defensive check also rejects repeated or unknown asset classes (exactly the four `AssetClassCode` values, each once) | Needed to map the totals to four columns without a silent overwrite |
| D-167 | No new architecture rule for "Compliance does not reference `FinGuard.Portfolio`" | `Modules_AnyAssembly_ReferenceOnlyBuildingBlocksAndContracts` already fails on any module-to-module reference |
| D-168 | Tests compare stored timestamps truncated to microseconds | PostgreSQL keeps microseconds, .NET ticks are 100 ns; the first full run failed once on this |

### Verification
- `dotnet build -c Release` (0 warnings), `dotnet format --verify-no-changes`, `dotnet test -c Release` green twice in a
  row. Tests: backend 332 (unit 201, integration 116, architecture 15), was 309.
- `-StartAspire`, Alice, cut-off date 2025-07-15: `valid-balanced.csv` gave `201` and exactly one
  `compliance.portfolio_snapshots` row with Acme's `tenant_id`; its totals equal the sums of its stored positions and
  match the sample README (total and rounded percentages), all compared in SQL; `invalid-mixed.csv` gave `201`
  (Rejected) and no row; the duplicate gave `200` with the original id and no new row; `wolverine_dead_letters` is empty
  (0 after the E2E run too).
- `pnpm e2e`: 4 flows green against the same instance. Aspire stopped with `-Stop`.

### Risks and flags
- **R-24 closed:** the end-to-end test runs through the real module registration and the durable local queue.
- **R-34 closed:** see D-164.
- **R-36 closed** (owner's request, same PR, commit `fix: keep dates out of message ToString overrides`):
  `ReceiveSubmission.ToString()` no longer prints `CutOffDate`; a unit test asserts a marker date and the file name are
  absent. Audit of every `ToString()` override in `src/backend` (type -> fields printed):
  - `ReceiveSubmission` -> type name, `SizeBytes` (was also `CutOffDate`: fixed)
  - `SubmissionReceivedResponse` -> type name, `SubmissionId`, `Status`, `RowCount`, `ErrorCount`, `Duplicate`
  - `GetSubmission` -> type name, `SubmissionId`
  - `ListSubmissions` -> type name only
  - `GetCurrentTenant` -> type name only
  - `SubmissionAccepted` -> type name, `EventId`, `SubmissionId`
  - `AssetClassTotal` -> type name, `AssetClass`
  Records without an override (synthesized `ToString()` prints every property; none is a Wolverine message, so
  `MessageTypes_Always_OverrideToString` does not cover them and nothing logs them today): query responses
  `SubmissionDetailsResponse`, `SubmissionErrorItem`, `SubmissionListResponse`, `SubmissionListItem`,
  `CurrentTenantResponse`; internal `CsvError`, `ParsedPosition`, `PortfolioCsvResult`, the Dapper `Row` records and
  `DevIdentity`. Never log them whole.

### Next step
Brief #13 (Phase 3 start), unchanged from the planning delta below.

## Delta 2026-11-20 (session 21: Brief #12 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-152 | Integration event `SubmissionAccepted` (Portfolio → Compliance), published once per new accepted submission; no event for rejected or duplicate uploads | Closes open question 2 of session 18 (naming). Supersedes `PortfolioSubmitted`/`PortfolioRejected` in `overview.md` |
| D-153 | Event-carried state: four `AssetClassTotal(AssetClassCode, decimal BookValue)` entries, zeros included, plus submission id, cut-off date and `ReceivedAt`; Compliance never calls back into Portfolio | Closes open question 2 of session 20 |
| D-154 | `AssetClassCode` enum lives in `FinGuard.Portfolio.Contracts`; Compliance maps it to its own domain type | |
| D-155 | Published by cascading from `ReceiveSubmissionHandler` inside the EF transaction (tuple with `OutgoingMessages`; fallback `IMessageContext.PublishAsync`) | Atomic with the submission rows |
| D-156 | Local queues: Wolverine default (one durable local queue per message type); no named per-module queues | Closes open question 1 of session 13 |
| D-157 | Compliance stores `portfolio_snapshots` (one row per accepted submission, four class columns, unique `source_event_id`), a persistence entity, not a domain aggregate | Phase 3 builds `Evaluation` from it |
| D-158 | No backfill for submissions accepted before this brief | Development data only |
| D-159 | ADR-0011: Portfolio → Compliance integration contract; additive changes only, breaking changes need a new event type | |
| D-160 | Phase 2 closes with Brief #12; Brief #13 opens Phase 3 with the dependency-majors review (R-13, R-31 Aspire 17) in its preflight | |

### Verified on 2026-11-20
| Area | Finding | Source |
| --- | --- | --- |
| Wolverine local queues | Default: an individual local queue per message type, named after the type | https://wolverine.netlify.app/guide/messaging/transports/local |
| Wolverine return values | Tuple returns: each item handled independently; `OutgoingMessages` cascades its items | https://wolverine.netlify.app/guide/handlers/return-values |

### Risks and flags
- **R-24** expected to close: the end-to-end test runs through the real module registration.
- **R-34 Tuple return with `InvokeAsync<T>`.** Likely supported, not yet proven in this codebase; the first commit with
  the change proves it or switches to the fallback.
- **R-35 Amounts in envelope storage.** Wolverine persists event bodies (with totals) in `wolverine` tables. That is
  storage, not logging, and stays inside the database; Phase 5 must keep database access and backups as protected as
  the module tables.

### Next step
Brief #13 (Phase 3 start): majors review, Compliance domain (`LimitPolicy` versioned with seed, `Evaluation`,
`Money`/`Ratio`/`AssetClass`, specifications), boundary tests, and the decision on `Result` in the Compliance domain
(open question 1 of session 5).

## Delta 2026-11-20 (session 20: Brief #11 executed)

Branch `feat/submission-idempotency-and-current-version`. Six commits, as planned in the brief.

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-145 | Handler tests that reach the duplicate pre-check run against real PostgreSQL in `FinGuard.Api.IntegrationTests` (`ReceiveSubmissionHandlerTests`, `FakeTimeProvider`, fresh tenant ids). The unit project keeps only the transport-check cases, which return before the query | Approved deviation: the unit tests used a placeholder Npgsql connection that cannot run a query. Rejected: EF InMemory/SQLite (new dependency, different filter and `char(64)` behaviour), an injectable lookup seam (abstraction only for tests) |
| D-146 | `ReceiveSubmissionHandler.Handle` is async (`Task<Result<T>>`, `CancellationToken`) for the pre-check; the duplicate path uses `AsNoTracking` reads only | No entity is added for a duplicate, so Wolverine's transaction has nothing to save |
| D-147 | `200 OK` for a duplicate sets `Location` through `HttpResponse.Headers` and returns `TypedResults.Ok` | ASP.NET Core has no typed "OK with Location" result |
| D-148 | List `isCurrent` uses a `DISTINCT ON (cut_off_date)` CTE over the tenant's accepted rows, LEFT JOINed to the page; details use `NOT EXISTS` on a newer accepted row with a row comparison `(received_at, id) >` | Same rule as the brief's `ROW_NUMBER` example, shorter SQL. Both sub-selects filter `tenant_id` |
| D-149 | `errorMessage` returns one line, `"{title}: {detail}"`, for 4xx with a detail; title alone without one; the generic text for 5xx, non-ProblemDetails and non-`ApiError` values. `ApiError` order is `(status, title, detail?, code?, traceId?)`. `Login` uses the helper too | Replaces `errorTitle`; no component reads `ApiError.title` directly any more |
| D-150 | E2E helpers live in `e2e/support.ts`; every upload has unique content. The duplicate flow uses a random past cut-off date, so the "current" rows of the parallel flows (today) never interfere; the future-date check sits in `submissions.e2e.ts` | Playwright runs files in parallel workers against one shared database |
| D-151 | The session 6 line edited in place by PR #18 ("(Session 19: still true; …)") stays as it is on `main` | Reverting it would itself change a line and fail the new guard; `git diff 57d5ad5 -- docs/decisions.md` therefore shows that one changed line besides the additions |

### Verification
- Restored deltas: lines 6-156 of `57d5ad5:docs/decisions.md` inserted below the session-hygiene delta.
  `git diff 57d5ad5 --numstat -- docs/decisions.md` before this delta: `75 1` (the session-hygiene delta plus the
  D-151 line).
- CI guard, proven locally with the job's script against `main`: the branch passes (0 deleted lines); a throwaway
  commit that edited an old line (line 600) failed with `docs/decisions.md is append-only: …` (exit 1, numstat
  `152 1`); the commit was dropped with `git reset --hard HEAD~1`. A first attempt edited line 200, which lies inside the
  restored block and so counts as an addition against `main`; correct behaviour, but no proof.
- `EXPLAIN (ANALYZE)` on the dev database (22 submissions, 1 tenant): both queries seq-scan, as expected at this size
  (list 0.09 ms, details 0.02 ms). With `enable_seqscan = off` the list query uses the `tenant_id` prefix of
  `ix_submissions_tenant_id_cut_off_date_sha256` and an incremental sort presorted on `cut_off_date`. No new index for
  `isCurrent`; revisit if a tenant reaches thousands of submissions.
- Tests: backend 309 (unit 187, integration 107, architecture 15), was 293; Vitest 73, was 64; E2E 4 flows, two
  runs in a row green against one `-StartAspire` instance. `dotnet format --verify-no-changes`, `pnpm lint`,
  `pnpm exec prettier --check src e2e`, `pnpm build` green.

### Next step
Brief #12 (closes Phase 2), unchanged from the planning delta below.

## Delta 2026-11-20 (session 20: Brief #11 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-137 | `docs/decisions.md` is append-only; corrections supersede through a new delta; CI `hygiene` fails PRs that delete or change existing lines | PR #18 silently dropped the Brief #10 deltas while resolving a conflict |
| D-138 | Two branches in parallel only if at most one adds a decisions delta | Root cause of the loss |
| D-139 | Duplicate = same tenant + cut-off date + SHA-256 of raw bytes; returns the earliest match whatever its status; `200 OK` + `duplicate: true` + `Location`; nothing stored | Implements D-11 |
| D-140 | Enforced by a pre-check and a non-unique index `(tenant_id, cut_off_date, sha256)`; a simultaneous identical upload may be stored twice (accepted race) | Unique constraint rejected: existing duplicate rows in dev/test data; one user per tenant |
| D-141 | `isCurrent` is derived at read time: latest accepted by `received_at` (tie: `id`) per tenant and cut-off date; rejected never current | Not stored |
| D-142 | SPA shows `title` + `detail` for 4xx through one helper; 5xx stays generic; codes only as `data-code` | Closes R-28; supersedes D-80's "only title" |
| D-143 | README is the reviewer's landing page and is updated when a phase or a visible feature changes (Definition of done) | |
| D-144 | Phase 5 hosting (planned, ADR in Phase 5): Angular SPA on **Azure Static Web Apps Free**, Api on **Azure Container Apps** (Consumption); SPA calls the Api cross-origin with bearer tokens; the Api gets a CORS policy for the SWA origin only; `staticwebapp.config.json` carries the SPA fallback and security headers (CSP, R-22) | Closes open question 1 of session 7. Rejected: second container app with nginx (cold start for static files, an image to maintain); SPA served by the Api container (couples deploys, blank page while the Api scales from zero); SWA Standard linked backend (~monthly fee; not zero-cost) |

### Verified on 2026-11-20
| Area | Finding | Source |
| --- | --- | --- |
| Static Web Apps | Free plan has no SLA; Standard is for production with SLA | https://azure.microsoft.com/pricing/details/app-service/static/ |
| Static Web Apps | Quotas: 100 GB bandwidth per month, 10 apps per subscription (Free), 250 MB per app | https://learn.microsoft.com/azure/static-web-apps/quotas |
| Static Web Apps | "Bring your own API" (linked Container Apps backend) needs the Standard plan; not supported on pull-request environments | https://learn.microsoft.com/azure/static-web-apps/apis-overview , https://learn.microsoft.com/azure/static-web-apps/apis-container-apps |
| Container Apps | Consumption: first 180,000 vCPU-s, 360,000 GiB-s and 2 million requests per subscription per month are free | https://learn.microsoft.com/azure/container-apps/billing |

### Risks and flags
- **R-32 Cross-origin in Phase 5.** SWA Free + ACA means CORS and two origins; Entra redirect URIs must list the SWA
  production URL (and each preview URL used for testing). Mitigation: one CORS origin from configuration, a CORS
  integration test, preview environments without real login unless registered.
- **R-33 Cold start.** The Api scales to zero; the first request after idle is slow. The SPA (static, always on) must
  show a "waking up" state instead of an error. Design in Phase 5.

### Open questions
1. Per-module local queues and event naming (`SubmissionAccepted` vs `PortfolioSubmitted`): Brief #12.
2. What Compliance receives (class totals in the event, or a Contracts query): Brief #12.

### Next step
Brief #12 (closes Phase 2): integration event from Portfolio to Compliance for the current accepted submission,
idempotent consumer stub in Compliance, local-queue and naming decisions.

## Delta 2026-11-19 (session 19: session hygiene)

Brief #10a, Part B. Branch `chore/agent-session-hygiene` from `origin/main`.

### Incident that motivated the rules
At the start of session 19 an `aspire run` was still running from the Brief #10 session (CLI PID 46896, AppHost
47896, DCP, Api, `ng serve`, container `postgres-dqcdbukq`). The agent had started it in session 18 and never stopped
it. The first baseline listed it, so it looked like the owner's; the owner corrected this. It was stopped with
`aspire stop --apphost src/backend/FinGuard.AppHost/FinGuard.AppHost.csproj` (graceful: DCP removed the container,
no manual removal needed; the data volume was kept and later reset with approval for the regenerated migration, D-130).

### Decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-132 | `scripts/dev-session.ps1` (PowerShell 7, no dependencies): `-Snapshot`, `-StartAspire`, `-Report` (default), `-Stop`, `-WhatIf`. Baseline in `.git/finguard-session-baseline.txt`, agent-started AppHosts in `.git/finguard-agent-processes.txt` (never committed) | Items keyed by PID + process start time (PID reuse) or container id |
| D-133 | Agents start Aspire only through `-StartAspire` (`aspire start` in the background). `-Stop` runs `aspire stop` for every recorded AppHost, including earlier sessions', waits up to 60 s, then stops the remaining new items: DCP (found by its `--monitor` chain from the AppHost), `dotnet`/`node` processes whose command line holds the repo path (editor helpers excluded), Playwright browsers, Testcontainers (`org.testcontainers=true`) and Aspire containers (`com.microsoft.developer.usvc-dev.*` labels); then `dotnet build-server shutdown`. Never volumes, never baseline items | In every proof run the Api `dotnet run` (and sometimes `ng serve`) outlived `aspire stop` by a few seconds; `-Stop` catches it |
| D-134 | An AppHost of this repo that is neither recorded nor in the previous baseline is "unknown owner": `-Snapshot` and `-Report` warn, the agent asks the owner once, and `-Stop` leaves it and (shortcut) every DCP/repo process/Aspire container alone while it runs | Children are not traced to their AppHost; trace parent PIDs if this blocks a real cleanup |
| D-135 | Aspire CLI: one install, the .NET global tool `aspire.cli` 13.6.5 (= `AspireVersion`). The session 6 note was right: `Aspire.Cli` is a RID-specific native tool (`Runner="executable"`, package `Aspire.Cli.win-x64`), so SDK 10.0.403 writes `%USERPROFILE%\.dotnet\tools\aspire.cmd`, not `aspire.exe`. Git Bash resolves `.exe` without the extension but not `.cmd`; `aspire.cmd --version` works there. Workaround: `aspire.cmd` or `alias aspire=aspire.cmd` | The brief assumed the tool installs `aspire.exe`; it does not. `docs/dev-environment.md` records it |
| D-136 | `AGENTS.md` gains "Closing a work session" (four rules) and a Commands link to `docs/dev-environment.md`; `CLAUDE.md` gains one line | Applies to Claude Code and Cursor |

### Aspire CLI diagnosis (report only; nothing changed outside the repo)
| Check | Result |
| --- | --- |
| PowerShell `Get-Command aspire -All` / `where.exe aspire` | `%USERPROFILE%\.dotnet\tools\aspire.cmd` only |
| `dotnet tool list -g` | `aspire.cli 13.6.5` |
| `aspire --version` (PowerShell) | `13.6.5+b33d222049f1ecc3bc7257ec07b622fe550b2580` |
| Git Bash `which -a aspire` / `type -a aspire` | not found; `aspire.cmd --version` → 13.6.5 |
| npm global shims (`%APPDATA%\npm\aspire*`) | none |
| Install script (`%USERPROFILE%\.aspire\bin`) | none |
| WinGet (`%LOCALAPPDATA%\Microsoft\WinGet\Links`, `Packages`) | none |
| Leftovers of the old npm install (13.5.3), not on PATH | `%USERPROFILE%\.aspire\npm\13.5.3` (144 MB, contains `aspire.exe`) and `%USERPROFILE%\.aspire\versions\13.5.3_b5f1…` (291 MB) |

Owner (optional, frees about 435 MB; keep the rest of `%USERPROFILE%\.aspire`, which the 13.6.5 CLI uses):
`Remove-Item -Recurse -Force "$env:USERPROFILE\.aspire\npm\13.5.3", "$env:USERPROFILE\.aspire\versions\13.5.3_*"`

### Proof (`-Snapshot`, `-StartAspire`, `-Report`, `-Stop`, `-Report`)
```text
PS> scripts/dev-session.ps1 -Snapshot
Nothing of this repo is running.
Baseline: 6 entries -> D:\dev\projects\finguard\.git\finguard-session-baseline.txt
PS> scripts/dev-session.ps1 -StartAspire
AppHost PID 680 recorded in D:\dev\projects\finguard\.git\finguard-agent-processes.txt
Dashboard: https://localhost:17182/login?t=<token>
PS> scripts/dev-session.ps1 -Report

Status Kind                       Id Started              Detail
------ ----                       -- -------              ------
agent  AppHost                   680 2026-11-19T21:26:00Z D:\dev\projects\finguard\src\backend\FinGuard.AppHost\FinGua
new    Aspire CLI              23760 2026-11-19T21:25:58Z "%USERPROFILE%\.dotnet\tools\.store\aspire.cli\13.6.5\aspir
new    Aspire container c34a95b91845                      postgres-kxnxhyrc postgres:18.3
new    DCP                     45608 2026-11-19T21:26:01Z %USERPROFILE%\.dotnet\tools\.store\aspire.cli\13.6.5\aspire
new    DCP                     45996 2026-11-19T21:26:01Z %USERPROFILE%\.dotnet\tools\.store\aspire.cli\13.6.5\aspire
new    DCP                     44392 2026-11-19T21:26:02Z %USERPROFILE%\.dotnet\tools\.store\aspire.cli\13.6.5\aspire
new    DCP                     46456 2026-11-19T21:26:02Z %USERPROFILE%\.dotnet\tools\.store\aspire.cli\13.6.5\aspire
new    DCP                     44776 2026-11-19T21:26:02Z %USERPROFILE%\.dotnet\tools\.store\aspire.cli\13.6.5\aspire
new    DCP                     40808 2026-11-19T21:26:03Z %USERPROFILE%\.dotnet\tools\.store\aspire.cli\13.6.5\aspire
new    DCP                     44464 2026-11-19T21:26:04Z %USERPROFILE%\.dotnet\tools\.store\aspire.cli\13.6.5\aspire
new    Repo process            47776 2026-11-19T21:26:04Z dotnet run --project D:\dev\projects\finguard\src\backend\Fi

PS> scripts/dev-session.ps1 -Stop
Stopped AppHost D:\dev\projects\finguard\src\backend\FinGuard.AppHost\FinGuard.AppHost.csproj (PID 680)
Stopped Repo process (PID 47776)
Stopped Repo process (PID 13492)
dotnet build-server shutdown done
Nothing of this repo is running.
PS> scripts/dev-session.ps1 -Report
Nothing of this repo is running.
```
Unknown owner (AppHost started with plain `aspire start`): `-Report` listed it as `unknown owner` with the warning;
`-Stop` printed "Unknown-owner AppHost running: its processes and containers were not stopped." and left the AppHost,
Api, `ng serve` and `postgres` container running. `-WhatIf` listed every planned stop and changed nothing. Two script
bugs found in the first runs were fixed before commit (`ForEach-Object <member>` is a ShouldProcess operation under
`-WhatIf`; strict mode rejects `.Key` on an empty array).

## Delta 2026-11-19 (session 19: Brief #10 amendments)

The owner changed the CSV contract before Brief #10 was pushed (Brief #10a, Part A). Same branch and PR as Brief #10.

### Decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-126 | Limits are evaluated on book value (ADR-0010). CSV column `book_value` (C# `BookValue`, DB `book_value numeric(18,2)`, JSON `bookValue`); codes `Portfolio.Csv.BookValue{Required,Invalid,Negative,TooPrecise,OutOfRange}` | **Supersedes D-06's column name** (`market_value_usd`). Other D-06 limits unchanged |
| D-127 | `description` optional, ≤ 150 characters, still not stored | **Supersedes D-114's description limit** (500). D-114's "0 allowed per row" and "total > 0" still hold |
| D-128 | Currency required, case-insensitive, normalised to `USD`; anything else → `Portfolio.Csv.CurrencyNotSupported`, "Only USD positions are supported in this version." | Replaces `CurrencyNotUsd`. Column kept for future multi-currency |
| D-129 | `position_id` and `description` are rejected when the raw cell's leading whitespace contains tab, CR or LF, or its first character after leading whitespace (the same set `Trim()` removes) is `=`, `+`, `-`, `@` or a full-width form (`＝＋－＠`): `Portfolio.Csv.PositionIdUnsafe`, `Portfolio.Csv.DescriptionUnsafe`. One pure helper, `FormulaGuard.StartsWithFormulaTrigger` | OWASP CSV Injection. Defence in depth: any future export still escapes cells. One error per cell: `PositionIdRequired`/`TooLong` and `DescriptionTooLong` win over `Unsafe`. A security review caught a first version that skipped only spaces (`" \t=x"`, NBSP + `=` passed the guard but were stored as `=x`) |
| D-130 | `AddCsvValidation` regenerated (new id `20261119211247`) instead of a rename migration; its hand-written D-117 SQL (Phase 1 rows → `Rejected` with `NotValidated`) was carried over unchanged | Branch was unpushed. The local dev volume had the old id applied, so it was reset with the owner's approval |
| D-131 | Samples: `valid-balanced.csv` gains a written-down row with book value 0 (9 positions); `invalid-mixed.csv` gains a formula description on row 11 (9 errors). `invalid-mixed.csv` row 9 now reports `CurrencyNotSupported` | Updates the D-118 outcomes ("8 positions", "8 errors") |

### Results
- Unit tests: 192 passed. Integration tests: 86 passed. Architecture tests: 15 passed. Vitest: 64 passed.
  `dotnet format --verify-no-changes` clean; `has-pending-model-changes` clean.
- E2E (`pnpm e2e`, Chromium) against a fresh `aspire` instance: 2 passed, twice. The rejected flow asserts the
  `DescriptionUnsafe` line on the detail page. `pnpm lint`, `pnpm build` clean.

## Delta 2026-11-19 (session 18: Brief #10 executed)

### Resolved versions
| Package | Version | Notes |
| --- | --- | --- |
| CsvHelper | 34.1.0 | Latest stable 34.x, published 2026-11-19 02:24 UTC (34.0.0 was 2026-10-28). Same license (MS-PL OR Apache-2.0). No fallback to 33.1.0 needed. Referenced by `FinGuard.Portfolio` only |

### APIs checked against the installed XML docs (`CsvHelper.xml` 34.1.0)
| Concern | Finding |
| --- | --- |
| Reader | 34.x is a new span-based API: `CsvReader.Create(ReadOnlyMemory<byte>, CsvReaderOptions)`, `Headers`, `Read()`, `GetString(int)`, `RawRecord` (UTF-8 bytes). The 33.x `CsvConfiguration`/`GetField` samples do not apply |
| Options used | `Separator = ','` (otherwise it is detected), `HasHeader`, `Mode = Rfc4180`, `AllowLineBreaksInQuotes`, `SkipEmptyLines`, `DetectSeparatorHint = false`, `TrimWhitespace = false` (FinGuard trims), `TrackLineNumbers`, `MalformedData = Throw`, `FieldCountMismatch = Throw`, `IncludeValuesInExceptions = false` |
| Errors | `CsvFormatException.LineNumber` (with `TrackLineNumbers`) gives the input line where the bad record starts; `RecordNumber` skips empty lines, so it is not used |
| Row numbers | `CsvReader.LineNumber` counts every line, including lines inside quoted fields. Spreadsheet row = `LineNumber` minus the extra lines that earlier multi-line records took |
| Encoding | A UTF-16/32 BOM makes CsvHelper transcode; FinGuard checks strict UTF-8 first (`UTF8Encoding(false, true)`), so such files are `InvalidEncoding`. The UTF-8 BOM is stripped before reading |

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-119 | CsvHelper 34.1.0 (see above) | Brief named 34.0.0; 34.1.0 is the latest stable 34.x on the day |
| D-120 | `row` is the spreadsheet row: header = 1, blank lines keep their number but are skipped, a quoted multi-line field is one row | Approved in the plan |
| D-121 | A file error after some rows (`MalformedRow`, `TooManyRows`) keeps the row errors found so far and adds the file error. `RowCount` is the data rows read (10,001 for `TooManyRows`). Positions are stored only when there is no error at all | Approved in the plan |
| D-122 | Header errors are file errors (`row` null). `ColumnMissing` and `ColumnDuplicated` set `column` to the canonical name; `ColumnUnknown` leaves `column` null because the name comes from the file (D-115) | |
| D-123 | Only completely empty lines are blank. A whitespace-only line is a one-field record, so it is `MalformedRow`. Position ids are unique per file with ordinal (case-sensitive) comparison after trimming | |
| D-124 | Each slice owns its error DTO: `CsvError` (upload response), `SubmissionErrorItem` (details). Same JSON shape `{ row, column, code, message }` | |
| D-125 | `SamplePortfoliosTests` (unit) reads the three sample files and checks the outcomes promised in `samples/portfolios/README.md` | Keeps the README true |

### Bugs found and fixed
- **`position_id` came out nullable in the first migration draft.** EF's `<Type>Id` key convention picked up
  `Position.PositionId`. Fixed with `.IsRequired()` and the migration regenerated before any commit.

### Deviations
- `AddCsvValidation.Down` also maps `NotValidated` rows back to `Received` before dropping the tables.
- Extra integration test `Upload_AsBob_PositionsAndErrorsAreInvisibleToAlicesContext` (EF query filter on the new
  tables). Extra unit tests: `SamplePortfoliosTests` (D-125) and ordering tests.
- `Migration_PhaseOneReceivedRows_BecomeRejectedWithNotValidated` runs the real migrations on a fresh database in the
  shared container (`IMigrator` up to `AddSubmissions`, SQL seed, then up to the latest). No SQL-only fallback needed.
- `SubmissionReceivedResponse` overrides `ToString()` (ids and counts) although it is a reply, not a handled message (D-77).
- The brief file itself is committed with the docs commit.

### Findings
- `dotnet format --verify-no-changes` crashed once with `0xC0000005` (segfault) and passed on the next two runs. Tool
  flake, not code; rerun if CI shows it.
- An `aspire run` left by an earlier session kept `FinGuard.Api` alive and locked `bin/Debug`; builds and tests ran in
  Release until it was stopped (with the user's approval) and restarted on this branch.
- Running `pnpm --dir src/frontend/finguard-web ...` from the repo root fails with `ERR_PNPM_BAD_PM_VERSION` (global
  pnpm 12.18.0 via Corepack vs the pinned 11.28.9). From inside the app folder pnpm switches versions and works.
- The live dev database shows the Phase 1 rows as `Rejected` with 1 error after the migration (D-117 verified live).

### Majors review (R-13, report only; checked 2026-11-19)
Sources: NuGet registration API (`api.nuget.org/v3/registration5-gz-semver2/<id>/index.json`), .NET
`releases-index.json` (dotnetcli.blob.core.windows.net), `nodejs.org/dist/index.json`, `pnpm view <pkg>`, GitHub
releases API (`gh api repos/<action>/releases/latest`).

| Component | Current pinned | Latest stable major | Release date | Support | Blocker / dependency | Recommendation |
| --- | --- | --- | --- | --- | --- | --- |
| .NET SDK / runtime | SDK 10.0.403 (`global.json`, `latestFeature`), runtime 10.0.x | 11.0.0 (SDK 11.0.100); 10.0.15 / SDK 10.0.404 latest 10.x | 2026-11-10 | 10 LTS (EOL 2028-11-14); 11 STS | Every `Microsoft.*` 11.x package follows; ADR-level change | Stay on 10 LTS; take 10.0.404 patch in a chore |
| `Microsoft.*` 10.x (EF Core, JwtBearer, Mvc.Testing) | 10.0.15 | 11.0.0 | 2026-11-10 | follows .NET | Targets .NET 11 | Stay |
| `Microsoft.Extensions.*` (Resilience, ServiceDiscovery, AI, Testing) | 10.11.0 | 11.0.0 | 2026-11-10 | follows .NET | 11.x pulls .NET 11 abstractions into net10.0 (already noted in CPM) | Stay |
| Aspire | 13.6.5 | 17.0.0 (targets net10.0) | 2026-11-18 | — | One day old; check its AppHost SDK and CLI changes | Plan a brief (before Phase 5) |
| WolverineFx | 6.64.0 | 6.64.2 (6.x) | 2026-11-16 | — | Patch only | Stay (patch in a chore) |
| Npgsql EF provider | 10.0.3 | 10.0.3 | 2026-07-10 | follows EF | 11.x not out yet | Stay |
| EFCore.NamingConventions | 10.0.1 | 10.0.1 | 2026-01-22 | community (R-10) | Must follow EF major | Stay |
| Dapper | 2.1.89 | 2.1.89 | 2026-09-23 | — | — | Stay |
| xUnit v3 | 4.0.3 | 4.0.3 | 2026-11-09 | — | — | Stay |
| Testcontainers | 4.16.0 | 4.17.0 (4.x) | 2026-11-16 | — | Minor only | Stay (minor in a chore) |
| ArchUnitNET | 0.13.5 | 0.13.5 | 2026-10-26 | 0.x | — | Stay |
| Angular (+ CLI) | core 22.2.6, CLI 22.2.7 | 22.3.0 | 2026-11-18 / 2026-11-19 | 22 active | Minor; Material 22.3.0 already in | Stay (minor in a chore) |
| Angular Material / CDK | 22.3.0 | 22.3.0 | 2026-11-18 | follows Angular | Follows Angular major | Stay |
| TypeScript | 6.0.3 | 7.0.2 | 2026-07-08 | — | **Blocked:** `@angular/compiler-cli@22.3.0` peer `typescript >=6.0 <6.1` | Stay until Angular supports 7 |
| Vitest | 5.1.0 | 5.1.1 | 2026-11-18 | — | — | Stay |
| ESLint / angular-eslint / typescript-eslint | 10.14.0 / 22.6.0 / 8.71.0 | 10.15.0 / 22.8.0 / 8.73.0 | 2026-11-13 / 11-18 / 11-16 | — | angular-eslint follows Angular | Stay (minors in a chore) |
| Playwright | 1.65.1 | 1.65.1 | 2026-11-13 | — | Browser build tied to version | Stay |
| pnpm | 11.28.9 (`packageManager`) | 12.21.0 (`latest` tag) | 2026 | — | Global Corepack pnpm is already 12.18.0; lockfile format check | Plan a brief |
| Node | 24.16.0 local, `^24.15.0` | 26.13.1 (LTS "Lithium"); 24.22.3 latest 24.x | 2026-11-10 | 24 maintenance LTS; 26 active LTS | Angular 22.3 engines accept `>=26.0.0` | Upgrade before Phase 5 (with Container Apps image) |
| GitHub Actions | checkout@v7, setup-dotnet@v6, setup-node@v7, pnpm/action-setup@v6 | v7.0.1, v6.1.0, v7.1.0, v6.1.1 | 2026-07-20 / 11-03 / 10-08 / 11-03 | — | Major tags already current | Stay |

### Test counts
Backend: unit 137 (was 54; +83), integration 84 (was 71; +13), architecture 15. Frontend (Vitest): 64 in 13 files
(was 60). E2E (Playwright): 2, passed twice in a row against the same database (2.8 s cold, 1.3 s warm).
R-30: `Upload_TenThousandRows_IsAccepted` took 2,062 ms through HTTP on a cold host (run alone), well under "a few
seconds"; no batching needed now.

### Manual check (`aspire run`, 2026-11-19)
Playwright script against the `web` resource (`http://localhost:52295`), light and dark (`colorScheme` emulation):
- `valid-balanced.csv` → "Accepted valid-balanced.csv: 8 positions."; `valid-shares-heavy.csv` → "Accepted …: 5
  positions."; `invalid-mixed.csv` → "Rejected invalid-mixed.csv: 8 errors." with the 8 rows listed in the README.
- History shows the Errors column (empty for accepted); the detail page lists the errors.
- Request hosts: `localhost:52295` only.

### Risks and flags
- **R-28 (narrowed).** Rejected content now explains itself (201 + errors). Transport 400s (future date, wrong
  extension) still show only the API title; Brief #11 handles the rest.
- **R-31 Aspire 17 is one day old.** Re-check its release notes before planning the upgrade brief.

## Delta 2026-11-19 (session 18: Brief #10 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-110 | Every brief ends with a "Pull request" section (exact title + body skeleton); Claude Code writes the filled body to `.git/finguard-pr-body.md`; `.github/pull_request_template.md` gains Changes, How it was tested, Deviations and risks, Screenshots and a longer checklist | PR #16 squash title differed from the brief's title |
| D-111 | CSV validation runs synchronously in `ReceiveSubmission`; one transaction stores submission, bytes and positions or errors | |
| D-112 | Transport failures → 400/413, not stored; content failures → stored `Rejected` submission, 201 with `status` and errors; valid → 201 `Accepted` | Supersedes the 422/202 sketch in `overview.md` |
| D-113 | CSV reader: CsvHelper (latest stable 34.x, fallback 33.1.0) as a field reader only; strict UTF-8, BOM allowed; header of exactly the five columns, case-insensitive, any order | Rejected: Sep (0.x), hand-written parser |
| D-114 | Value rules: trimmed fields; asset class and currency case-insensitive; amounts invariant, ≤ 2 decimals, no sign/thousands/exponent, 0 allowed per row, max `numeric(18,2)`; position id required, ≤ 64, unique per file; description optional ≤ 500 and not stored; total > 0 | Assumptions on top of AGENTS.md; reopen if a real file format disagrees |
| D-115 | Errors carry row (header = 1), column, code `Portfolio.Csv.*`, fixed message without cell values; first 100 stored and returned, `error_count` holds the total | |
| D-116 | Accepted rows stored in `portfolio.positions` (PK submission + row); errors in `portfolio.submission_errors`; both tenant-owned | Class totals designed with the Compliance input in Brief #12 |
| D-117 | `Received` status removed; Phase 1 rows migrated to `Rejected` with `Portfolio.Csv.NotValidated` | Dev data only |
| D-118 | Sample portfolios in `samples/portfolios/` (fictional data) for manual checks, demos and Phase 3 | |

### Verified on 2026-11-19
| Area | Finding | Source |
| --- | --- | --- |
| CsvHelper | 34.0.0 latest stable (2026-10-28), new major with a reworked reader; 33.1.0 previous stable | https://www.nuget.org/packages/CsvHelper |
| Sep | Latest is 0.x | https://www.nuget.org/packages/Sep |

### Risks and flags
- **R-29 CsvHelper 34 is a fresh major.** Few samples match its API. Mitigation: read the package XML docs, keep the
  reader behind `PortfolioCsvReader`, fall back to 33.1.0 if needed.
- **R-30 Validation latency.** 10,000 rows plus 10,000 EF inserts run inside the request. Measure in
  `Upload_TenThousandRows_IsAccepted` (report the time); if it exceeds a few seconds, consider batching or `COPY` in
  Phase 5.

### Open questions
1. Per-module local queues: decide with the Compliance event (Brief #12).
2. Event naming: `overview.md` says `PortfolioSubmitted`/`PortfolioRejected`, D-93 says `SubmissionAccepted`; settle in
   Brief #12.

### Next step
Brief #11: SHA-256 idempotency (D-11), current version per cut-off date (latest accepted), errors UI and R-28.

## Delta 2026-11-19 (session 17: Brief #9 executed)

### Resolved versions
| Package | Version | Notes |
| --- | --- | --- |
| `@angular/material`, `@angular/cdk` | 22.3.0 | Latest; pnpm's `minimumReleaseAge` did not hold it back. Angular core stays 22.2.6 |
| `@playwright/test` | 1.65.1 (pinned exact) | Browser builds are tied to the Playwright version; Chromium build 1255 installed with `pnpm exec playwright install chromium` |
| Dapper | 2.1.89 (now also referenced by `FinGuard.Portfolio`) | `DateOnly` maps natively, as verified in planning |

No new `allowBuilds` approvals. The `pnpm peers check` warning (`@emnapi/*` under `@napi-rs/wasm-runtime`) was there
before this brief.

### APIs checked against installed `.d.ts` / sources
| Concern | Finding |
| --- | --- |
| `matButton` | Selector `matButton` with `MatButtonAppearance = 'text' \| 'filled' \| 'elevated' \| 'outlined' \| 'tonal'` (`@angular/material/types/button.d.ts`) |
| `httpResource` | `@publicApi 22.0`; uses `HttpClient`, so interceptors apply. Needs an injection context |
| Resource errors | `resource` keeps an error only if it is error-like (`instanceof Error` or `name` + `message`); anything else becomes `ResourceWrappedError` with `cause` (`@angular/core` `_resource-chunk.mjs`). `ApiError` was a plain class, so `ApiError` now extends `Error` (one place). Existing `toEqual(new ApiError(...))` tests stay green |
| Dapper + `timestamptz` | Npgsql gives Dapper a UTC `DateTime`; a positional record with a `DateTimeOffset` parameter fails with "A parameterless default constructor or one matching signature ... is required". Handlers read into a private `Row` record and map to the response |

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-107 | `PortfolioApi.submissions()` / `submission(id)` are factories called in the component's injection context, not resources held by the root service | A root-held resource would keep the previous user's list after sign-out |
| D-108 | Read-slice integration tests that need an exact list provision their own tenant + user (SQL into `tenancy.tenants` / `tenancy.users`, token from the dev issuer with a new `DevIdentity`) | The test database is shared per assembly, so Alice's list is never empty. Isolation tests still use Alice and Bob |
| D-109 | Router uses `withComponentInputBinding()`; `submission-detail` reads `:id` as `input.required<string>()` | |

### Bugs found and fixed
- **`ng add` ran the schematic twice** (Angular CLI 22.2.7 + Material 22.3.0): `material-theme.scss` and the Google
  Fonts `<link>` block were written twice. The theme file was rewritten and the font links removed (they had to go anyway).
- **Field errors after a successful upload:** `form.reset()` left `FormGroupDirective.submitted` true, so Material showed
  "Enter the cut-off date." on the fresh form. Found in the manual screenshot; fixed with `resetForm()`, regression
  assertion in `UploadForm` spec (fails without the fix). Separate commit `fix: clear field errors after a successful upload`.

### Deviations
- `DevelopmentSeedTests.SeedDevelopmentTenants_RunTwice_KeepsTwoTenants` now counts only the seeded identities' tenants
  and users; provisioned test tenants broke its global count (D-108).
- `GetSubmission_OwnSubmission_Returns200WithFields` compares `receivedAt` within 1 µs: the upload response carries .NET
  ticks (100 ns), PostgreSQL stores microseconds (see R-27).
- `ReadSlices_Always_DoNotLogFileNames` has no positive log assertion: Wolverine does not log inline `InvokeAsync` of
  queries, so there is no read-slice record to anchor on. It asserts the reads returned the marker and no log contains it.
- Commit plan: six commits instead of five (the fix above).
- `@playwright/test` pinned exact (`1.65.1`) instead of a caret range.
- Lint covers `e2e/**/*.ts` and `playwright.config.ts` through `lintFilePatterns`. No tsconfig for `e2e/`: Playwright
  transpiles without type-checking; editors show `process`/`Buffer` as unknown without `@types/node` (not added).
- Time zone: `TZ=America/Lima pnpm test --watch=false` passes (60/60) and Node honors `TZ` on Windows; the spec itself
  asserts the exact API string. Not wired into a script.

### Test counts
Backend: unit 54, architecture 15, integration 71 (was 59; +12). Frontend (Vitest): 60 in 13 files (was 36 in 9).
E2E (Playwright): 1, passed twice in a row against the same database (4.9 s cold, 0.7 s warm).

### Manual check (`aspire run`, 2026-11-19)
Playwright script against the `web` resource (`http://localhost:53495`), light and dark (`colorScheme` emulation):
- Alice uploads; the new file is the top history row; the detail page opens from the row and from the `Location` id.
- Future cut-off date: alert "Validation failed" (API title). Unknown id: "Resource not found".
- Request hosts: `localhost:53495` only (no third-party hosts).
- Dark: body `rgb(18, 19, 22)` on `rgb(227, 226, 230)`; light: `rgb(250, 249, 253)` on `rgb(26, 27, 31)`.

### Risks and flags
- **R-27 `receivedAt` precision.** The upload response returns the in-memory `DateTimeOffset` (100 ns); reads return
  PostgreSQL microseconds. Harmless for display; truncate to microseconds in the handler if a client ever compares them.
- **R-28 Only the API title is shown.** An invalid upload shows "Validation failed" without the reason (D-80 shows only
  `title`). Revisit with rejected submissions (Phase 2), e.g. show `detail` for 400s.

## Delta 2026-11-19 (session 17: Brief #9 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-98 | UI library: Angular Material 22 + CDK, theme `azure-blue` via the `ng add` Sass theme file; system font stack; no third-party font or icon CDNs | Closes the open question of sessions 7 and 15. Rejected: PrimeNG, CDK only, Tailwind (accessible table, form fields and errors would be hand-built; the project's showcase is architecture and domain, not visual design); Material + Tailwind (two styling systems) |
| D-99 | E2E: Playwright Test (TypeScript) in `src/frontend/finguard-web/e2e`, Chromium, run locally against `aspire run` via `E2E_BASE_URL`; CI E2E decided in Phase 5 | Closes the E2E tool question. Rejected: Cypress, Playwright .NET + `Aspire.Hosting.Testing` |
| D-100 | `GET /api/portfolio/submissions`: newest 100 for the tenant, `received_at DESC, id DESC`, envelope `{ items }`, no paging yet | Read queries never select `submission_contents` |
| D-101 | `GET /api/portfolio/submissions/{id}`: unknown or other tenant's id → 404 `Portfolio.Submission.NotFound` | Existence is not revealed |
| D-102 | Angular reads use `httpResource` (stable since 22.0); writes use `HttpClient` | |
| D-103 | Calendar dates (`cutOffDate`) travel and render as `yyyy-MM-dd` strings, never through `Date`/`DatePipe`; timestamps (`receivedAt`) render in local time | Prevents the one-day shift west of UTC |
| D-104 | Client-side file checks (`.csv`, > 0, ≤ 5 MB) are UX only; the API is authoritative | |
| D-106 | Dark mode follows the operating system (`color-scheme: light dark`); component CSS uses `--mat-sys-*` tokens only; a three-state toggle (system/light/dark) arrives in Phase 3 with the status colors | Tailwind evaluated and rejected for this project (see D-98) |
| D-105 | Phase 1 ends with Brief #9; Brief #10 opens Phase 2 with the dependency-majors review (R-13) in its preflight | |

### Verified on 2026-11-19
| Area | Finding | Source |
| --- | --- | --- |
| Angular Material | 22.3.0 latest; `ng add` option `theme`; CSS projects get a generated `material-theme.scss` and Google Fonts links | npm registry; https://material.angular.dev/guide/getting-started |
| Angular | `httpResource` is `@publicApi 22.0` | `@angular/common` 22.2.6 `types/http.d.ts` |
| Playwright | `@playwright/test` 1.65.1, Node ≥ 20, browsers installed explicitly | npm registry; https://playwright.dev/docs/intro |
| Dapper / Npgsql | Dapper 2.1.86 re-enabled `DateOnly`; Npgsql 10 reads `date` as `DateOnly` | https://www.npgsql.org/doc/types/datetime.html |

### Risks and flags
- **R-25 E2E only local.** The browser flow is not in CI until Phase 5; regressions show up only when someone runs
  `pnpm e2e`. Mitigation: run it before every PR that touches the frontend or the Portfolio slices; Phase 5 adds a CI job.
- **R-26 Material ties to Angular majors.** Angular 23 must wait for Material 23 (Material already accepts core ^23 in
  peers). Covered by the R-13 majors review.

### Open questions
1. Per-module local queues: decide with `SubmissionAccepted` (Phase 2).
2. E2E in CI (Aspire in the runner, or against the deployed environment) and Entra test users for E2E: Phase 5.

### Next step
Brief #10 (Phase 2 start): dependency-majors review, CSV parsing and validation (D-06 columns, rows, encoding,
USD only, no negatives, total > 0), rejected submissions stored with their errors (D-10), and SHA-256 idempotency (D-11).

## Delta 2026-11-19 (session 16: Brief #8 executed)

### Resolved versions
`Microsoft.Extensions.TimeProvider.Testing` 10.11.0 added to CPM (unit tests, `FakeTimeProvider`); same release train
as `Microsoft.Extensions.Diagnostics.Testing` 10.11.0. No other package changes.

### APIs used (checked against the ASP.NET Core 10.0.14 shared framework and Mvc.Testing 10.0 XML docs)
| Concern | API | Notes |
| --- | --- | --- |
| Antiforgery opt-out | `RouteHandlerBuilder.DisableAntiforgery()` | JWT bearer only (D-92) |
| Request body limit | `.WithMetadata(new RequestSizeLimitAttribute(6 MB))` | `RequestSizeLimitAttribute` implements `IRequestSizeLimitMetadata`; `EndpointRoutingMiddleware` applies it. There is no `WithRequestSizeLimit` extension in .NET 10 |
| Form limit | `.WithFormOptions(multipartBodyLengthLimit: 6 MB)` | `IFormOptionsMetadata` |
| No `SaveChanges` in the handler | Wolverine's generated code for `ReceiveSubmission` calls `portfolioDbContext.SaveChangesAsync` ("Added by EF Core Transaction Middleware"), then commits | Read from the generated source in a temporary test |
| 413 test on Kestrel | `WebApplicationFactory<T>.UseKestrel(int port)` + `StartServer()` (new in .NET 10) | TestServer has no `IHttpMaxRequestBodySizeFeature` |

### Migration `AddSubmissions`
`portfolio.submissions` (`id` uuid PK, `tenant_id`, `cut_off_date` date, `file_name` varchar(255), `size_bytes` int,
`sha256` char(64), `status` varchar(20), `received_at` timestamptz; index
`ix_submissions_tenant_id_cut_off_date_received_at`) and `portfolio.submission_contents` (`submission_id` uuid PK and FK
to `portfolio.submissions(id)` ON DELETE CASCADE, `tenant_id`, `content` bytea). No cross-schema FK.

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-94 | A module DbContext may be `public` (must be `sealed`); its entities stay `internal` and are used through `Set<T>()` | Wolverine refused an internal constructor: "does not have a suitable, public constructor for Wolverine". Other modules still cannot reach it: modules reference only BuildingBlocks and Contracts (architecture test). `Modules_AnyAssembly_HaveOneInternalDbContextWithModuleSchema` became `..._HaveOneSealedDbContextWithModuleSchema` |
| D-95 | Wolverine resolves `ITenantContext` from the message scope: `opts.CodeGeneration.AlwaysUseServiceLocationFor<ITenantContext>()` | Bug found by this brief (see below) |
| D-96 | `GlobalExceptionHandler` keeps the status of `BadHttpRequestException` (e.g. 413) with the generic reason phrase as title, logged at Warning with status and trace id; everything else stays a generic 500 | In Development, Minimal APIs throw on bad requests (`ThrowOnBadRequest`); the handler turned the 413 into a 500 |
| D-97 | An unparsable or missing cut-off date and a missing file part are rejected by the endpoint (`CutOffDateInvalid`, `FileMissing`); the handler checks empty, size, extension and future date | The command carries a `DateOnly`, so an invalid date cannot reach the handler; parsing is binding |

### Bug found and fixed (D-95)
In the real Api, module DbContexts are registered through Aspire's `EnrichNpgsqlDbContext`, and Wolverine resolves them
from the message scope (generated code: "marked as requiring service location"). `TenantPropagationMiddleware` got an
inlined `new TenantContext()` instead, so it set the tenant on an object the DbContext never saw. The first save failed
with `No tenant is set for the current scope.` It failed closed (no leak). The messaging probes never showed it because
`MessagingHost` registers its DbContexts without `EnrichNpgsqlDbContext`, so their code is fully inlined. The upload
integration tests are the regression tests; after the fix the generated code reads
`var tenantContext = GetRequiredService<ITenantContext>(serviceScope.ServiceProvider)`.

### Deviations
- `PortfolioDbContext` is public (D-94); the slice template's "Wolverine discovers only public types" now also covers
  handler dependencies.
- `CutOffDateInvalid` comes from the endpoint, not the handler (D-97); the handler unit-test theory covers the other
  four codes plus accepted cases, and the integration tests cover all six codes through HTTP.
- `InternalsVisibleTo` from `FinGuard.Portfolio` to `FinGuard.UnitTests` and `FinGuard.Api.IntegrationTests` (entities,
  helpers and the isolation test's DbContext reads).
- 413 test: TestServer ignores `IRequestSizeLimitMetadata` (log: "This server does not support the
  IHttpMaxRequestBodySizeFeature") and the form limit then gives 400. The test boots a second Api on Kestrel
  (`ApiFixture.ApiFactory` is now internal) and sends `Expect: 100-continue`, as curl does for large bodies: Kestrel
  answers 413 from `Content-Length` without reading the body. Without it Kestrel closes the connection while the
  client is still writing.
- `Upload_HandlerFailsAfterChanges_WritesNoRows` skipped: no seam without a production hook. The generated code wraps
  `Handle` + `SaveChangesAsync` + commit in one transaction, and `OutboxAndTenantPropagationTests` already proves the
  rollback with `FailAfterSave`.
- Extra tests: `Upload_FileOverFiveMegabytes_Returns400WithCode` (between the 5 MB file limit and the 6 MB request limit).
- `FileNameSanitizer` splits on both `/` and `\` instead of `Path.GetFileName`, which only splits on `\` on Windows.
- Submission ids are `Guid.CreateVersion7(receivedAt)` (time-ordered, good for the index).
- Form files above 64 KB are buffered by ASP.NET Core to a temporary file (default `MemoryBufferThreshold`); allowed by
  the brief ("outside what ASP.NET Core buffers internally"). The slice itself never writes to disk.

### Manual check (`aspire run`, 2026-11-19)
- `curl.exe -F "file=@sample.csv;type=text/csv" -F "cutOffDate=2026-11-19"` with Alice's token: `201 Created`,
  `Location: /api/portfolio/submissions/01a1f4b3-...`, body `{"status":"Received",...}`.
- `portfolio.submissions` and `portfolio.submission_contents`: one row each, `tenant_id` = Acme
  (`6f1d2c3b-...-5e01`), 98 bytes.
- A 6 MB file: `413 Payload Too Large`, `application/problem+json`, title "Content Too Large", with `traceId`.
- Api log for the upload: `Received submission 01a1f4b3-... (98 bytes)`. EF command logs show parameters as `'?'`.

### Risks and flags
- **R-24 Probe hosts differ from module registration.** `MessagingHost` does not use `EnrichNpgsqlDbContext`, which hid
  the D-95 bug. Real module slices with integration tests now cover the real registration; consider aligning the probe
  registration when the first integration event lands.

## Delta 2026-11-19 (session 16: Brief #8 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-87 | Raw CSV stored as `bytea` in `portfolio.submission_contents` (1:1 with `portfolio.submissions`) | No blob storage; metadata queries never touch the bytes |
| D-88 | Upload limits: endpoint request limit 6 MB, file ≤ 5 MB and > 0 checked in the handler; over-limit requests answer 413 ProblemDetails | Row and encoding limits are Phase 2 |
| D-89 | Only the `.csv` extension is checked at upload; content type is not trusted; content checks in Phase 2 | |
| D-90 | Cut-off date: required `yyyy-MM-dd`, not later than today in UTC | Assumption: no business case for future cut-off dates; reopen if one appears |
| D-91 | Original file name stored sanitized for display only, never used as a path, never logged; SHA-256 computed and stored at upload, uniqueness deferred to Phase 2 (D-11) | |
| D-92 | Upload endpoint opts out of antiforgery: authentication is JWT bearer, no cookies | Revisit if cookie auth ever appears |
| D-93 | No `SubmissionReceived` integration event; the first integration event will be `SubmissionAccepted` (Portfolio → Compliance) | Phase 2 validation stays inside Portfolio |

### Verified on 2026-11-19
| Area | Finding | Source |
| --- | --- | --- |
| ASP.NET Core | `IFormFile` Minimal API endpoints require antiforgery since .NET 8; `.DisableAntiforgery()` opts out | https://learn.microsoft.com/dotnet/core/compatibility/aspnet-core/8.0/antiforgery-checks |
| ASP.NET Core | Request body limit (`IRequestSizeLimitMetadata`) and `FormOptions.MultipartBodyLengthLimit` are separate limits | https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.http.metadata.irequestsizelimitmetadata |

### Risks and flags
- **R-23 Database growth.** Raw files live in PostgreSQL; with 5 MB per file the demo database grows quickly. Phase 5
  sizes PostgreSQL Flexible Server storage and may add a retention rule.

### Open questions
1. Per-module local queues (session 13): still open, decide with `SubmissionAccepted`.

### Next step
Brief #9 (closes Phase 1): `GET /api/portfolio/submissions` and `GET /api/portfolio/submissions/{id}` with Dapper,
Angular upload form and submission history, UI library decision, browser E2E tool decision and the first E2E flow.

## Delta 2026-11-19 (session 15: Brief #7 executed)

### Resolved versions
No upgrades and no new frontend dependency. WolverineFx stays 6.64.0, Angular 22.2.x.

### Wolverine 6.64 API names checked (XML docs in the NuGet package)
`IPolicies.MessageSuccessLogLevel(LogLevel)` (default Information) and `IPolicies.MessageExecutionLogLevel(LogLevel)`
(default Debug) match the brief. The package also has `IPolicies.MessageFailureLogLevel(LogLevel)` (GH-5043, default
Error), so failure logging is configurable, not fixed. It stays at Error: hiding failures is not the fix (D-77).

### R-21 evidence
Before the overrides, `FailedMessage_WithFreeText_DoesNotLogPayload` failed with this Error record from Wolverine:
`Invocation of PlaceProbeOrder { OrderId = ..., Reference = secret-reference-..., FailAfterSave = True } failed!`.
After the overrides it passes, and it also asserts that a record names `PlaceProbeOrder`, so it cannot pass by logging
nothing. `MessageTypes_Always_OverrideToString` failed with a temporary `TempProbeMessage` record in Tenancy, passed
once that record had an override, and the record was then removed. **R-21 is closed.**

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-83 | The architecture test treats a record's synthesized `ToString()` as missing: it requires `DeclaringType == type` and no `[CompilerGenerated]` | The compiler declares a synthesized `ToString()` on every record, so `DeclaringType == type` alone passes for all records |
| D-84 | The dev proxy (`proxy.conf.js`) forwards `/dev` as well as `/api` | `POST /dev/token` stays same-origin; no CORS |
| D-85 | `AuthProvider` exposes `users` (the sign-in choices) and `AuthService.users` forwards it | The login page must not import a provider (D-78) |
| D-86 | Test classes that use `MessagingHost` share the xUnit collection `MessagingHost.Collection` | `TrackActivity` sees all host activity; parallel classes saw each other's messages and timed out |

### Deviations
- The architecture test only checks message types declared in FinGuard assemblies. Without that filter it flagged
  `RequestDelegate`, the first parameter of ASP.NET's `IAuthorizationMiddlewareResultHandler.HandleAsync` on
  `TenantAuthorizationResultHandler`.
- Probe messages live in the test assembly, which the architecture test does not scan. Their overrides were added by
  hand, as the brief asked.
- The `/api/tenancy` group had no `RequireAuthorization(TenantMember)` call (the other modules had one); it has now.
- The slice's query, response and handler are `public`, because Wolverine discovers only public handler and message
  types (same rule as the probe modules). The endpoint class is `internal`.
- `MessagingHost` now registers fake logging and exposes `Logs`, so the R-21 test can read the probe host's logs.
- `ApiError` is a class, so `authInterceptor` can match it with `instanceof`. Interceptor order: `authInterceptor` runs
  outermost, so on the way back it sees the `ApiError` mapped by `problemDetailsInterceptor` and signs out on status
  401.
- Non-ProblemDetails errors get the title `Something went wrong. Please try again.`; the brief asked for "status only",
  but the login page needs some title to show.
- `frontend.md` / `.mdc` said "One interceptor handles auth headers and maps ProblemDetails". They now describe the two
  interceptors of D-80.
- Specs use a shared test double, `core/auth/fake-auth-provider.ts`. The app does not register it, so the build tree-shakes it
  out of the bundle.
- `withFetch()` is removed from `provideHttpClient`: Angular 22 deprecates it ("`FetchBackend` is the default
  `HttpBackend`", `@angular/common/types/http.d.ts`), so requests still use fetch.
- Prettier: `index.html` and `main.ts`, unformatted on `main`, are now formatted; `prettier --check src` is clean.

### Manual check (`aspire run`, 2026-11-19)
- Opening `/` without a session redirected to `/login` ("Sign in (development)", buttons for Alice and Bob).
- Alice: header shows "Acme Pension Fund"; a reload keeps the session (sessionStorage).
- Sign out: back on `/login`. Bob: header shows "Globex Insurance".
- `aspire resource api restart`, then reload: `GET /api/tenancy/me` returned 401 and the app went to `/login` (R-18).
- Network list: `POST /dev/token` and `GET /api/tenancy/me` through the web origin; no URL contains a token. The
  browser tool redacts headers, so the bearer header was proven by behaviour: through the proxy, the same call returns
  200 with the token and 401 without it.

### Risks and flags
- **R-21** closed (see above).
- **R-22** unchanged (token in `sessionStorage`; Phase 5 review).

## Delta 2026-11-19 (session 15: Brief #7 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-77 | R-21 mitigation: every Wolverine message type in `src/backend` overrides `ToString()` with type name and identifiers only; enforced by an architecture test; success logging at Debug | Wolverine always logs failures at Error with the message; a category filter would hide real failures |
| D-78 | SPA authentication: `AuthService` over an abstract `AuthProvider`; `DevAuthProvider` now, MSAL provider for Entra External ID in Phase 5; components never import a provider | Closes open question 1 of session 11 |
| D-79 | Development session stored in `sessionStorage`, cleared on sign-out and on any 401 from `/api/` | R-18: dev tokens die on Api restart |
| D-80 | Interceptors: `authInterceptor` (bearer on same-origin `/api/` only, 401 → sign out) then `problemDetailsInterceptor` (typed `ApiError` from RFC 9457) | Only `title` reaches the user |
| D-81 | `GET /api/tenancy/me` is the reference slice layout: `Features/<UseCase>/` with query record, response record, Wolverine handler (Dapper, tenant from `ITenantContext`) and Minimal API endpoint using `InvokeForCurrentTenantAsync<Result<T>>` | Documented in `backend-vsa` rules |
| D-82 | UI library decision moves to Brief #9 (first table and form) | Login and header use plain semantic HTML |

### Verified on 2026-11-19
| Area | Finding | Source |
| --- | --- | --- |
| Wolverine logging | Execution/success log levels configurable; failures logged at Error with the exception | https://wolverine.netlify.app/guide/logging |
| Message logging pattern | Message loggers write `ToString()`; override it to control content | https://docs.particular.net/nservicebus/logging/message-contents |
| Angular HTTP | Functional interceptors via `provideHttpClient(withInterceptors([...]))` | https://angular.dev/api/common/http/withInterceptors |

### Risks and flags
- **R-21** expected to close with this brief.
- **R-22 Token in `sessionStorage`.** Readable by any script on the page (XSS). Acceptable for the development provider;
  Phase 5 reviews MSAL's cache location and the Content Security Policy.

### Open questions
1. Browser end-to-end test tool (Playwright or other): Brief #9.
2. UI library: Brief #9.

### Next step
Brief #8: minimal upload slice (`POST /api/portfolio/submissions` storing the raw CSV and cut-off date, size limit,
`SubmissionReceived` event), without validation rules yet.

## Delta 2026-11-15 (session 14: Brief #6 executed)

### Resolved versions
No upgrades. WolverineFx 6.64.0 is still the newest stable 6.x on NuGet (checked 2026-11-15). New references to pinned
packages: `WolverineFx` (BuildingBlocks, D-72) and `WolverineFx.EntityFrameworkCore` (Api).

### Spike verdict
| Row | Result | Evidence |
| --- | --- | --- |
| Envelope storage | Baseline kept: one main store in `wolverine`, shared through the DbContext connection and transaction | `PlaceOrder_ForTenant_WritesOrderAndLedgerEntry`, `PlaceOrder_HandlerThrowsAfterChanges_WritesNothingAndPublishesNothing`; `aspire run`: `wolverine` holds 9 tables, no module schema has a `wolverine*` table |
| Transaction mode | Baseline kept: Eager, Aspire EF retries off, Wolverine `RetryWithCooldown(50ms, 250ms, 1s).Then.MoveToErrorQueue()` on transient `NpgsqlException` | `OrderPlaced_ConsumerFailsTransientlyTwice_IsRetriedAndWritesOnce` (3 attempts, all after the command finished) |
| Tenant propagation | Baseline kept: envelope tenant id, `InvokeForCurrentTenantAsync`, `TenantPropagationMiddleware` | `PlaceOrder_ViaHttpWithAliceToken_StampsAcmeOnBothRows`, `PlaceOrder_AliceThenBob_EachLedgerSeesOnlyOwnEntries`, `OrderPlaced_WithoutTenant_FailsClosedAndWritesNothing`, `OrderPlaced_PayloadTenantDiffersFromEnvelope_IsRejected` |
| Idempotent consumers | Baseline kept: unique index on `SourceEventId`, duplicate ignored | `OrderPlaced_DeliveredTwiceWithSameEventId_WritesOneLedgerEntry` |
| Local delivery | Baseline kept: `UseDurableLocalQueues()` | Handled `ProbeOrderPlaced` rows in `wolverine_incoming_envelopes` (status `Handled`) |

R-02 and R-16 are closed.

### Decisions taken during execution
| ID | Decision | Notes |
| --- | --- | --- |
| D-73 | Test-only: the messaging probe host runs on its own database `finguard_messaging` in the shared Testcontainers PostgreSQL container | Two Wolverine hosts in Solo mode on one envelope store would both claim the durability agents and recover each other's envelopes. Approved by the owner before execution |
| D-74 | No service location (R-19): `ITenantContext` is the type-based registration (`AddScoped<ITenantContext, TenantContext>()`, `TenantContext` forwards to it); module `DbContextOptions` are singletons; `TenantStampingInterceptor` is a stateless singleton (`Instance`) that reads the tenant from the intercepted `TenantAwareDbContext` | Generated handler code creates one `TenantContext` per message and shares it with the middleware, the handler and every DbContext. `AlwaysUseServiceLocationFor` is not used |
| D-75 | `TenantPropagationMiddleware.Before(Envelope, ITenantContext)` takes the interface and requires the instance to be a `TenantContext` | Taking `TenantContext` (a forwarding factory) would have needed service location |
| D-76 | `DurabilityMode.Solo` is Development-only; multi-replica environments (Phase 5) need `Balanced` | Comment in `WolverineSetup.cs` and ADR-0009 |

### Deviations
- **R-19 restructure instead of an escape hatch.** At the first handler, code generation refused two opaque scoped
  factories: `ITenantContext` (Tenancy's lambda) and `DbContextOptions<T>` (EF's `CreateDbContextOptions`, whose lambda
  resolved the scoped interceptor). Error: `InvalidServiceLocationException : Found service locations while generating
  code for Message Handler for ...PlaceProbeOrder, but ServiceLocationPolicy.NotAllowed is in effect`. As the brief
  asked, I restructured first (D-74, D-75). Owner condition 2 is met without the hatch: the HTTP test proves the same
  instance end to end. With `SetTenant` turned into a no-op, 6 of 8 messaging tests failed, including
  `PlaceOrder_ViaHttpWithAliceToken_StampsAcmeOnBothRows`.
- The Brief #5 interceptor changed shape (no constructor, `Instance`). A tenant-owned entity saved through a plain
  `DbContext` now throws `Tenant-owned entities must be saved through a TenantAwareDbContext.` New unit test:
  `TenantStampingInterceptorTests`.
- Wolverine configuration moved to `src/backend/FinGuard.Api/Messaging/WolverineSetup.cs` (`AddFinGuardMessaging`).
- Test extension point: no production code. Wolverine's `services.ConfigureWolverine(...)` (6.64 XML docs:
  `HostBuilderExtensions.ConfigureWolverine(IServiceCollection, Action<WolverineOptions>)`) adds the test assembly to
  discovery from the probe `WebApplicationFactory`.
- `ApiFixture` starts the `MessagingHost` instead of a separate xUnit fixture; the brief's "second
  `WebApplicationFactory` subclass" is `MessagingHost.MessagingFactory`.
- `PlaceProbeOrderHandler` calls `SaveChangesAsync` before throwing, so the atomicity test proves a rollback of rows
  already sent to the database, not just a skipped save.
- The optional `Handler_WithTwoDbContexts_FailsAtStartupUnlessDesignated` was not written (a third host boot); the rule
  is documented in ADR-0009 and enforced by `ModuleHandlers_Always_DependOnAtMostOneDbContext`.
- Extra unit tests: `Before_PayloadTenantMatchesEnvelope_SetsTenant`, `Before_ContextIsNotTenantContext_Throws`.
- Rules: `backend-vsa` also documents the module DbContext registration pattern, and that `SetTenant` is allowed in the
  BuildingBlocks middleware.

### Wolverine 6.64 API names checked (XML docs in the NuGet package)
All names used match the brief: `UseEntityFrameworkCoreTransactions()`, `Policies.AutoApplyTransactions()`,
`Policies.UseDurableLocalQueues()`, `Policies.AddMiddleware(Type, ...)`, `OnException<T>(Func<T,bool>)`,
`RetryWithCooldown(params TimeSpan[])`, `IAdditionalActions.Then`, `MoveToErrorQueue()`,
`IMessageBus.InvokeForTenantAsync`, `Envelope.TenantId`, `IServiceProvider.TrackActivity()`,
`DoNotAssertOnExceptionsDetected()`, `ExecuteAndWaitAsync(Func<IMessageContext, Task>)`. Differences:
- `AlwaysUseServiceLocationFor<T>()` lives on JasperFx `GenerationRules` (`opts.CodeGeneration`); not used.
- `InvokeAsync` is declared on `ICommandBus`, not `IMessageBus`. The architecture rule bans any `Wolverine.*`
  `InvokeAsync` / `InvokeForTenantAsync` call.
- `ExecuteAndWaitAsync` has `Task` and `ValueTask` overloads; async lambdas need an explicit `Func<IMessageContext, Task>`.
- Inline retries show in tracked sessions as repeated `ExecutionStarted` records, not as `MessageFailed`.

### Findings
- Architecture probes (temporary, reverted): `TempBadEvent` record → `Integration events must follow ADR-0009:
  FinGuard.Portfolio.Contracts.Events.TempBadEvent is not a sealed record; ... lacks Guid TenantId; ... lacks
  DateTimeOffset OccurredAt`; a handler with two contexts → `A handler owns one DbContext; cross-module effects go
  through events: FinGuard.Portfolio.TempTwoContextsHandler -> PortfolioDbContext, TempOtherDbContext`; a direct call →
  `Send commands with InvokeForCurrentTenantAsync: FinGuard.Portfolio.TempDirectInvokeEndpoint calls
  Wolverine.ICommandBus.InvokeAsync(System.Object,System.Threading.CancellationToken,System.Nullable`1<System.TimeSpan>)`.
  Rule 3 uses ArchUnitNET's `GetCalledMethods()`; rules 1 and 2 use reflection (D-51 style).
- `aspire run`: `postgres`, `finguard`, `api`, `web` healthy; the api log has no `fail`/`crit` lines and no
  code-generation or service-location errors; module schemas hold only their own tables.
- Tests: 90 (unit 37, integration 39, architecture 14), all green; the 8 messaging tests take about 10 s including
  container and host boot.

### Risks and flags
- **R-02, R-16** closed (see Spike verdict).
- **R-19** closed without `AlwaysUseServiceLocationFor`. New modules must copy the registration pattern, or codegen fails
  at the first handler.
- **R-21 Wolverine logs message payloads.** On a failed invocation, Wolverine logs `Invocation of {message} failed!` at
  Error under the message-type category, and records print every property. This conflicts with "never log payloads".
  Until it is fixed, messages carry no amounts or free text. Options for Brief #7/#8: override `ToString` by
  convention (architecture test), a logging filter for message categories, or a Wolverine log-level setting.

## Delta 2026-11-15 (session 13: Brief #6 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-65 | Brief #6 is a spike with production output: Wolverine config, tenant middleware and conventions are real; the two DbContexts, the command and the event are test-only probes that stay as regression tests | No business tables before Brief #8 |
| D-66 | Baseline envelope storage: one main store in schema `wolverine`, shared by all module DbContexts through their connection and transaction; no `MapWolverineEnvelopeStorage` in module models | Fallback: ancillary store per DbContext |
| D-67 | Eager transactional middleware with `AutoApplyTransactions`; EF/Aspire retries disabled for module DbContexts; transient database faults retried by a Wolverine error policy around the whole handler | Eager + `EnableRetryOnFailure` fails at startup |
| D-68 | Tenant propagation through Wolverine's envelope tenant id: endpoints use `InvokeForCurrentTenantAsync`; cascaded messages inherit the tenant; a BuildingBlocks middleware sets `TenantContext` before every handler; no tenant means fail closed | Fallback: explicit `TenantId` on every message |
| D-69 | Integration events: sealed records in `FinGuard.<Module>.Contracts.Events` with `EventId`, `TenantId`, `OccurredAt`; payload tenant must match the envelope; consumers are idempotent by `EventId` (unique index) | `CorrelationId` leaves the payload; Wolverine and OpenTelemetry carry correlation |
| D-70 | One DbContext per handler; cross-module effects only through events | Wolverine refuses to guess between two DbContexts |
| D-71 | Durable local queues for all local messages | Events survive a crash between commit and handling |
| D-72 | BuildingBlocks may reference `WolverineFx` for messaging primitives | Compliance `Domain/` still cannot |

### Verified on 2026-11-15
| Area | Finding | Source |
| --- | --- | --- |
| Wolverine EF Core | `UseEntityFrameworkCoreTransactions()` for separately registered DbContexts; multiple DbContexts supported; ancillary store per DbContext available | https://wolverine.netlify.app/guide/durability/efcore/ |
| Wolverine EF Core | Several DbContexts in one handler fail at startup unless designated; `AutoApplyTransactions`; Eager vs Lightweight; Eager + `EnableRetryOnFailure` fails at startup | https://wolverine.netlify.app/guide/durability/efcore/transactional-middleware |
| Wolverine tenancy | `InvokeForTenantAsync`; cascaded messages keep the tenant id; `TenantId` injectable in handlers | https://wolverine.netlify.app/guide/handlers/multi-tenancy |

### Risks and flags
- **R-02 and R-16** are expected to close with this brief; the execution delta confirms or reopens them.
- **R-19 Wolverine service location.** Factory-lambda registrations (`ITenantContext`, DbContext options) may require
  `AlwaysUseServiceLocationFor`; keep that list short and documented.
- **R-20 Retry ownership.** With EF retries off, only Wolverine retries transient faults; Dapper queries (outside
  Wolverine transactions) get no automatic retry. Revisit if queries show transient failures.

### Open questions
1. Per-module local queues and parallelism: decide when the first real event exists (Brief #8 or #10).

### Next step
Brief #7: Angular login against the development issuer (`AuthService`, interceptor, ProblemDetails mapping) and the
first real slice `GET /api/tenancy/me` through Wolverine.

## Delta 2026-11-15 (session 12: Brief #5 executed)

### Resolved versions
No new package versions. New references to packages already pinned in `Directory.Packages.props`:
`Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 (Api) and `Dapper` 2.1.89 (Tenancy).

### Deviations
- Design-time factories pass `NoTenantContext.Instance` (new, BuildingBlocks) instead of `new TenantContext()`: the new
  architecture rule forbids depending on the concrete `TenantContext` outside BuildingBlocks and Tenancy. Approved by
  the owner before execution.
- `TenantContext`, `ITenantContext` and `TenantStampingInterceptor` are registered by `AddTenancyModule` from commit 1,
  so every commit boots. The `TenantMember` policy, its handler and the 403 result handler are registered by Tenancy;
  the Api registers authentication and the fallback policy (`DevAuth/AuthenticationSetup.cs`).
- Existing tests touched outside commit 4, so every commit stays green: `StartupTests` now checks that the first
  migration per schema is `InitialSchema` (Tenancy has two); `ErrorHandlingTests` send Alice's token (commit 3).
- Extra tests beyond the brief: `UnknownRoute_NoToken_Returns401` (confirms D-61) and
  `DevToken_SeededUser_ReturnsUsableToken` (the only test of the issuer's success path through HTTP).
- `TenantContext.SetTenant(Guid.Empty)` throws `ArgumentException`; the interceptor also refuses a `Modified` entry
  whose original tenant differs from the current one (defence in depth; not reachable through the filter).
- `DevTokenIssuer.CreateToken(identity, issuedAt)` is public so tests can issue expired and unprovisioned tokens; the
  endpoint always passes `TimeProvider.GetUtcNow()`. Unknown user error code: `DevAuth.User.Unknown`.
- `Health_NoToken_Returns200` calls `/alive`; the existing `Health_DatabaseUp_Returns200` keeps covering `/health`.

### Findings
- The filter must compare `(Guid?)e.TenantId == this.CurrentTenantId`. A first version used `CurrentTenantId.Value`;
  EF evaluates that member client-side as a parameter and threw `Nullable object must have a value` without a tenant.
  `QueryFilter_NoTenant_SeesNoRows` caught it. `QueryFilter_SequentialContextsWithDifferentTenants_DoNotLeak` proves
  the filter reads the context instance, not a value cached in the model.
- `has-pending-model-changes` reports no changes for Portfolio, Compliance and Advisory (filters are not part of
  migrations; no entities yet).
- With the fallback policy, unknown routes answer 401 without a token and 404 ProblemDetails with one. In `Production`,
  `POST /dev/token` answers 401 (no endpoint, fallback policy) and never returns a token.
- Test-only routes added by an `IStartupFilter` after `next(app)` get the Api's authentication and tenant resolution;
  adding `UseRouting` → `UseAuthorization` → `UseEndpoints` there applies endpoint policies (`TenantMember`, 403 handler).
- `aspire run`: `api` healthy; `/dev/token` issued Alice's token; `/api/portfolio` answered 401 without a token and 404
  ProblemDetails with Alice's token (the group has no endpoints yet); `tenancy.tenants` holds Acme Pension Fund and
  Globex Insurance; `web` reached ready.
- Architecture probes (temporary, reverted): Portfolio registering `TenantContext` →
  `FinGuard.Portfolio.PortfolioModule does depend on "FinGuard.BuildingBlocks.Tenancy.TenantContext"`; Advisory context
  on plain `DbContext` → `Module DbContexts must derive from TenantAwareDbContext: FinGuard.Advisory.Persistence.AdvisoryDbContext`;
  an `ITenantOwned` entity in Tenancy → `Tenant-owned entities must be mapped only by a TenantAwareDbContext:
  FinGuard.Tenancy.Persistence.ProbeOwned in FinGuard.Tenancy.Persistence.TenancyDbContext`.
- RS0030 probe: both overloads in Portfolio failed with `The symbol 'EntityFrameworkQueryableExtensions.IgnoreQueryFilters<TEntity>(...)'
  is banned in this project: Tenant filter must not be bypassed (ADR-0004)`.
- An IDE-generated `finguard.sln` next to `FinGuard.slnx` makes bare `dotnet build` fail with MSB1011; the owner
  deleted it; `*.sln` is now in `.gitignore`.
- Tests: 72 (unit 30, integration 31, architecture 11), all green.

### Risks and flags
- **R-17** mitigated as planned (Development-only mapping, Production test, fail-fast `Authority`).
- **R-18 Dev tokens die on restart.** The signing key is per process, so the SPA (Brief #7) must request a new token
  after a 401.

## Delta 2026-11-14 (session 11: roadmap, Entra timing and Brief #5 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-56 | The repository is the source of truth for `docs/decisions.md`, `AGENTS.md`, rules and briefs. The planning assistant reads the repo at the start of each session and syncs the Claude Project copies itself; the owner no longer re-uploads them | Project copies of decisions.md, AGENTS.md, testing.md and compliance-domain.md synced on 2026-11-14 |
| D-57 | Microsoft Entra External ID tenant is created in Phase 5 (planned Brief #21), linked to an Azure subscription at creation. No trial tenant now | A trial tenant without subscription lasts 30 days; one active trial per account |
| D-58 | Phase 0 ends with Brief #5. The former roadmap item 6 (CI) was delivered by Briefs #1, #3 and #4 | Tentative map: Phase 1 = #6-#9, Phase 2 = #10-#12, Phase 3 = #13-#15, Phase 4 = #16-#19, Phase 5 = #20-#24 |
| D-59 | Development identity: in-process token issuer in the Api (`POST /dev/token`), Development only, random signing key per process, issuer `finguard-dev`, audience `finguard-api` | ADR-0008. Rejected: `dotnet user-jwts` (no SPA flow), Keycloak (`Aspire.Hosting.Keycloak` preview only) |
| D-60 | Non-Development environments bind `Authentication:Schemes:Bearer` (`Authority`, `Audience`) and fail fast without `Authority` | Entra External ID becomes configuration in Phase 5 |
| D-61 | Authorization: fallback policy requires an authenticated user; module endpoint groups require `TenantMember`; health endpoints anonymous | Unknown routes now answer 401 without a token |
| D-62 | Tenant filter: EF Core 10 named filter `"Tenant"` in `TenantAwareDbContext`, reading the context instance's `CurrentTenantId`; fail closed without a tenant; stamping and guards in `TenantStampingInterceptor` | `IgnoreQueryFilters` banned in `src/backend` (RS0030) |
| D-63 | Tenant resolution: Tenancy maps (`iss`, `sub`) to a tenant through `tenancy.users`; that Dapper lookup is the only query without a `tenant_id` filter; unknown identities get 403 `Tenancy.User.NotProvisioned` | `User` is not `ITenantOwned` |
| D-64 | Two development tenants seeded in Development only: `alice` → Acme Pension Fund, `bob` → Globex Insurance | Real onboarding arrives with Entra in Phase 5 |

### Verified on 2026-11-14
| Area | Finding | Source |
| --- | --- | --- |
| Entra External ID | Core offer free for the first 50,000 MAU | https://learn.microsoft.com/entra/external-id/external-identities-pricing |
| Entra External ID | Trial external tenant without subscription lasts 30 days; one active trial per account | https://learn.microsoft.com/entra/external-id/customers/quickstart-trial-setup |
| EF Core 10 | Named query filters; `IgnoreQueryFilters` can disable filters by name | https://learn.microsoft.com/ef/core/querying/filters |
| ASP.NET Core | JWT bearer options bind from `Authentication:Schemes:Bearer` | https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/security |
| Aspire Keycloak | `Aspire.Hosting.Keycloak` is preview | https://aspire.dev/integrations/security/keycloak |

### Risks and flags
- **R-16 Wolverine scope and the tenant.** `IMessageBus.InvokeAsync` may resolve handler services in a new scope, so the
  HTTP request's `ITenantContext` might not reach handlers. Brief #6 proves propagation (tenant id carried by the message,
  set by Wolverine middleware) before any slice depends on it.
- **R-17 Dev issuer leaking to production.** Mitigated by mapping only in Development, a Production test, and fail-fast
  configuration outside Development.

### Open questions
1. Whether the SPA keeps a generic OIDC client for both the dev issuer and Entra, or uses MSAL only in Phase 5 (frontend
   rule says MSAL behind `AuthService`). Decide in Brief #7.

### Next step
Brief #6 (Phase 1): Wolverine outbox spike with two DbContexts and tenant propagation into handlers.

## Delta 2026-11-14 (session 10: Brief #4 executed)

### Resolved versions (2026-11-14, `scripts/Get-LatestNuGetVersion.ps1`, stable only)
| Package | Version | Notes |
| --- | --- | --- |
| xunit.v3 | 4.0.3 | MTP v2 (`xunit.v3.mtp-v2`) |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.15 | `$(MicrosoftNet10Version)`; 11.0.0 is the .NET 11 line |
| Microsoft.Extensions.Diagnostics.Testing | 10.11.0 | Same 10.x line as Http.Resilience; 11.0.0 skipped |
| Testcontainers.PostgreSql | 4.16.0 | Image `postgres:18.3` |
| TngTech.ArchUnitNET | 0.13.5 | Core only, no framework extension |
| Microsoft.CodeAnalysis.BannedApiAnalyzers | 5.6.0 | Not 3.3.4, see findings |

### Deviations
- BannedApiAnalyzers 5.6.0 instead of the 3.3.4 the brief named: the resolver returned 5.6.0 (stable 4.14.0, 5.0.0,
  5.3.0 and 5.6.0 exist). 5.6.0 needs Roslyn 5.6+; SDK 10.0.403 ships Roslyn 5.9. Approved by the owner before execution.
- `CloudSeamsStartupLogger` still receives two bools; `Extensions.cs` computes them once through `CloudSeams`, so the
  check runs once per seam and the log lines are byte-identical.
- The generic-repository and one-DbContext rules use reflection, not ArchUnitNET: they inspect generic type definitions
  and a `const` value, which reflection reads directly. ArchUnitNET is used where it adds value: type dependencies
  (Compliance `Domain/`).
- `tests/Directory.Build.props` also adds a global `using Xunit` (xunit.v3 does not add one).
- `.editorconfig` `[tests/**.cs]` relaxes only CA1707. CA2007 never fired, so it stays on.
- The integration fixture blanks `KeyVault:Uri` and `APPLICATIONINSIGHTS_CONNECTION_STRING` so local user-secrets or
  environment variables cannot switch a seam on during tests.

### Findings
- `dotnet test --no-build -c Release` works unchanged in MTP mode from the repo root; CI needs no edit.
- `UseSetting("ConnectionStrings:finguard", ...)` reaches the module registration that reads the connection string while
  the builder runs; no other hook was needed.
- EFCore.NamingConventions also snake-cases the migrations history columns (`migration_id`, `product_version`).
- With an `IExceptionHandler` that handles the exception, .NET 10 does not log the exception from the middleware;
  the only record is `GlobalExceptionHandler`'s (type + trace id). Proven by `UnhandledException_AnyRequest_DoesNotLogExceptionMessage`.
- The test-only throwing route is added after the Api pipeline (`next(app)` first in the `IStartupFilter`) so the Api's
  exception handler wraps it.
- RS0030 probe: a temporary `DateTime.UtcNow` in BuildingBlocks failed the build with
  `error RS0030: The symbol 'DateTime.UtcNow' is banned in this project: Use TimeProvider (AGENTS.md)`; a temporary
  `EnableSensitiveDataLogging()` in Compliance failed with `... Never log query parameters (D-35)`. Both removed.
- Architecture probes (temporary, reverted) failed all seven rules with messages naming the offender, identically in
  Debug and Release (R-14: no difference seen). Note that an unused `ProjectReference` is dropped by the compiler in both
  configurations, so assembly rules see only references that code actually uses.
- Tests: 43 (unit 25, integration 10, architecture 8), all green; `dotnet test` about 6 s locally with the image cached.

### Risks and flags
- **R-15 updated.** BannedApiAnalyzers has stable 5.x releases; the risk becomes "keep the analyzer at or below the
  SDK's Roslyn version", not "the analyzer is stuck at 3.3.4".

## Delta 2026-11-14 (session 9: Dependabot tuning and Brief #4 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-48 | Dependabot during Phases 0-4: `monthly` for nuget, npm and github-actions; one grouped minor/patch PR per ecosystem; `semver-major` version updates ignored for nuget and npm | Supersedes the schedule and ignore list of D-46. Security updates are unaffected. Majors (.NET 11, Aspire 14, Angular 23) arrive through dedicated briefs. Revisit before Phase 5 |
| D-49 | Backend tests use xUnit v3 4.x on Microsoft Testing Platform v2; `global.json` selects MTP for `dotnet test` | Closes open question 3 of the kickoff delta (with D-50 to D-52) |
| D-50 | Assertions: xUnit's built-in `Assert`; no FluentAssertions (commercial licence from v8) and no mocking library | Shouldly can be adopted later by ADR if tests become hard to read |
| D-51 | Architecture tests: ArchUnitNET core (no framework extension) for type rules, reflection for assembly rules; modules discovered by convention | Avoids coupling the arch library to the xUnit major |
| D-52 | Integration tests: `WebApplicationFactory<Program>` + Testcontainers PostgreSQL (`postgres:18.3`), one container per test assembly; `Aspire.Hosting.Testing` not used now and removed from CPM | AppHost-level tests reconsidered in Phase 5 |
| D-53 | Test projects now: `FinGuard.UnitTests`, `FinGuard.Api.IntegrationTests`, `FinGuard.ArchitectureTests`; module test projects arrive with each module's first slice | Compliance rule glob becomes `tests/**/*Compliance*/**` so it matches `tests/FinGuard.Compliance.Tests/` |
| D-54 | `Microsoft.CodeAnalysis.BannedApiAnalyzers` on `src/backend`: bans `DateTime/DateTimeOffset.Now/UtcNow` and `EnableSensitiveDataLogging` | Prose rule turned into a build error |
| D-55 | Cloud-seam checks live in `CloudSeams` (ServiceDefaults) and are unit tested; the enabled Key Vault path is only proven in Phase 5 | R-03 stays open |

### Verified on 2026-11-14
| Area | Finding | Source |
| --- | --- | --- |
| Dependabot | Adding or changing `dependabot.yml` triggers an immediate version-update check (explains the burst of PRs #5-#9) | https://docs.github.com/en/code-security/dependabot/working-with-dependabot/dependabot-options-reference |
| Dependabot | `ignore` with `update-types` applies to version updates, not security updates | https://pydevtools.com/handbook/how-to/how-to-ignore-a-dependency-in-dependabot-without-blocking-security-updates/ |
| .NET 10 testing | `dotnet test` uses MTP only with `"test": { "runner": "Microsoft.Testing.Platform" }` in `global.json` | https://learn.microsoft.com/dotnet/core/testing/migrating-vstest-microsoft-testing-platform |
| xUnit v3 | 4.0 defaults to MTP v2 and drops official MTP v1 support | https://xunit.net/releases/v3/4.0.0 |
| ArchUnitNET | Core API `HasNoViolations(architecture)` works without an extension; Debug builds recommended | https://archunitnet.readthedocs.io/en/stable/guide/ |
| Testcontainers | `Testcontainers.PostgreSql` 4.x current | https://www.nuget.org/packages/Testcontainers.PostgreSql |
| FluentAssertions | v8+ requires a paid licence for commercial use | https://www.infoq.com/news/2025/01/fluent-assertions-v8-license |

### Risks and flags
- **R-13 Majors pile up.** With majors ignored, .NET 11 / Aspire 14 / Angular 23 drift silently. Mitigation: a
  "dependency majors" review at the start of each phase, and before Phase 5 at the latest.
- **R-14 Release-mode architecture analysis.** ArchUnitNET reads binaries; CI tests a Release build. Watch for rules
  that pass in Release only because the compiler removed a dependency.
- **R-15 Old banned-API analyzer.** Latest stable BannedApiAnalyzers is 3.3.4; newer builds are prerelease only. Replace
  it if it ever breaks with a newer Roslyn.

### Open questions
1. Whether to add a single Aspire AppHost smoke test (`Aspire.Hosting.Testing`) in Phase 5, when images are built.

### Next step
Brief #5: `ITenantContext`, Tenancy mapping, `ITenantOwned` with EF global query filters and stamping interceptor,
development-only JWT issuer, and the first tenant-isolation tests.

## Delta 2026-11-14 (session 8: Brief #3 executed)

### Resolved versions (2026-11-14, `pnpm view`, stable only)
| Package | Version | Notes |
| --- | --- | --- |
| pnpm (`packageManager`) | 11.28.9 | `latest-11`; global pnpm 12.18.0 switches to it automatically |
| Node | 24.16.0 (local) | `engines.node` = `^24.15.0` |
| @angular/cli, @angular/build | 22.2.7 | |
| @angular/core and framework packages | 22.2.6 | Caret ranges from the CLI; 22.2.7 is newer than pnpm 11's `minimumReleaseAge` window |
| TypeScript | 6.0.3 | `~6.0.2`, inside Angular's `>=6.0.0 <6.1.0` |
| Vitest | 5.1.0 | jsdom 30.1.3 |
| angular-eslint, @angular-eslint/builder | 22.6.0 | |
| ESLint | 10.14.0 | Chosen by the schematic (`^10.12.0`); typescript-eslint 8.71.0, @eslint/js 10.0.1 |

### Build scripts
None approved. The Angular CLI writes `allowBuilds` with `@parcel/watcher`, `esbuild`, `lmdb` and `msgpackr-extract`
set to `false`; install, build, test and `ng serve` work with their prebuilt binaries, so the denials stay (with a
comment) in `pnpm-workspace.yaml`. pnpm reports no ignored build scripts.

### Deviations from the brief
- `ng new` ran with `--skip-install --interactive false --zoneless --test-runner vitest --ai-config none` so the first
  install used the pinned pnpm 11 (the CLI wrote `packageManager: pnpm@12.18.0` from the global pnpm).
- The generated `pnpm-workspace.yaml` had `packages: ['.']`; replaced by the brief's file (no `packages:` key) plus the
  CLI's `allowBuilds` denials. The generated `watch` and `ng` scripts are kept.
- `AppHost.cs` had no Api variable; `var api =` was added to the existing chain. The `web` resource matches the brief
  (the 13.6.5 API is unchanged).
- Dependabot `cooldown.default-days: 3`: Dependabot's own default is 3 days, stated explicitly (brief asks for at least 2).
- `.gitignore` entries from the CLI were merged into the root file; root-anchored ones are prefixed with
  `src/frontend/finguard-web/`. `index.html` title is `FinGuard`.

### Findings
- `pnpm start` outside Aspire: without `PORT`, the pnpm shell emulator stops at once with `Unbound variable "PORT"`.
  With `PORT` set, `ng serve` prints the proxy error (`API endpoint is not configured. Run the app through Aspire
  (aspire run).`), does not listen, but keeps its watch process alive until stopped. No silent fallback URL.
- Peer warning on install: `@napi-rs/wasm-runtime@1.2.7` wants `@emnapi/core`/`@emnapi/runtime` `^1.7.1`, gets
  `2.0.0-alpha.6` (transitive WASM fallback, unused on supported platforms).
- `aspire run` shows `web-installer` (the pnpm install step) as `Finished` next to `postgres`, `finguard`, `api`, `web`.
- Proxy check: `GET http://localhost:<web port>/api/does-not-exist` returned the Api's `404 application/problem+json`
  with `traceId`.
- `pnpm-lock.yaml` is a single document (`lockfileVersion: '9.0'`). Proxy config stays CommonJS (`proxy.conf.js`).

## Delta 2026-11-14 (session 7: Brief #3 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-42 | Frontend pins **pnpm 11.x** through the legacy `packageManager` field; `devEngines.packageManager` is not used | Pinning pnpm 12+ writes a two-document lockfile that Dependabot cannot read for alerts. Revisit when GitHub fixes it (R-11) |
| D-43 | Development uses the Angular dev-server proxy for `/api` (target from Aspire `API_HTTPS`/`API_HTTP`); the Api gets no CORS policy | Production serving is decided in Phase 5 |
| D-44 | `shellEmulator: true` in the app's `pnpm-workspace.yaml`; `start` = `ng serve --port $PORT --proxy-config proxy.conf.js` | Cross-platform scripts without extra packages |
| D-45 | Angular app: no SSR, no zone.js, Vitest, angular-eslint 22 (flat config), no UI library yet, no CLI AI configuration | UI library decided with the first real screen (Phase 1) |
| D-46 | Dependabot `npm` ecosystem for `src/frontend/finguard-web`: weekly, grouped minor/patch, majors of Angular/angular-eslint/TypeScript ignored, cooldown ≥ 2 days | Angular majors go through `ng update` briefs |
| D-47 | Aspire resource names: `api`, `web`, `postgres`, `finguard` | Env var prefixes derive from them (`API_HTTPS`) |

### Verified on 2026-11-14
| Area | Finding | Source |
| --- | --- | --- |
| Aspire JS | `WithPnpm(installArgs: [...])`, `runScriptName` default `dev`, Angular sample proxy reads `API_HTTPS`/`API_HTTP` | https://aspire.dev/integrations/frameworks/javascript |
| Aspire env vars | `WithReference(api)` injects `{RESOURCE}_{ENDPOINT}` variables such as `API_HTTPS` | https://aspire.dev/fundamentals/environment-variables |
| Angular testing | Vitest is the default runner for new projects | https://angular.dev/guide/testing/migrating-to-vitest |
| angular-eslint | 22.x: Angular 22 + TS 6, flat config only, Node 20 dropped | https://github.com/angular-eslint/angular-eslint/releases |
| pnpm lockfile | Two documents when `devEngines.packageManager` is set or `packageManager` pins pnpm 12+ | https://pnpm.io/lockfile |
| Dependabot | Supports pnpm 11 and 12; two-document lockfiles get no alerts or security updates yet | https://github.blog/changelog/2025-01-09-dependabot-now-supports-npm-12-pnpm-11-and-12-and-bun-1-4/ |
| pnpm scripts | `shellEmulator` runs scripts in a cross-platform bash-like shell | https://pnpm.io/cli/run |

### Risks and flags
- **R-11 pnpm 12 and Dependabot.** Staying on pnpm 11 until Dependabot reads two-document lockfiles; re-check each quarter.
- **R-12 `minimumReleaseAge` vs Dependabot.** pnpm 11 rejects lockfile entries younger than its release-age window; a
  Dependabot PR can fail CI until the window passes. Mitigated by the Dependabot cooldown; re-run CI if it still happens.

### Open questions
1. Production serving of the SPA (Phase 5): static files from the Api container, or a separate static container. Decide
   with the Container Apps design.
2. UI component library (Angular Material, none, other): decide at the first real screen.
3. Browser end-to-end test tool: decide in Phase 1.

### Next step
Brief #4: test stack and architecture tests (`tests/FinGuard.ArchitectureTests`), plus the tests named in Briefs #2 and #3.

## Delta 2026-11-14 (session 6: Brief #2 executed)

### Resolved versions (2026-11-14, `scripts/Get-LatestNuGetVersion.ps1`, stable only)
| Package | Version | Notes |
| --- | --- | --- |
| Aspire.* (`AspireVersion`), `Aspire.AppHost.Sdk` | 13.6.5 | Unchanged; Aspire CLI 13.6.5 (now a .NET global tool `Aspire.Cli`) |
| WolverineFx, .Postgresql, .EntityFrameworkCore, .RuntimeCompilation (`WolverineVersion`) | 6.64.0 | Unchanged; all four equal |
| EFCore.NamingConventions | 10.0.1 | |
| dotnet-ef (local tool) | 10.0.15 | 11.0.0 is latest but targets EF 11; matches `MicrosoftNet10Version` |
| Microsoft.Extensions.Http.Resilience / ServiceDiscovery | 10.11.0 | Template uses 10.10.0; 11.0.0 skipped (pulls .NET 11 abstractions, same reason as D-20) |
| Microsoft.EntityFrameworkCore.Relational (transitive pin) | 10.0.15 | New entry; otherwise 10.0.14 and 10.0.15 both resolve (MSB3277) |
| PostgreSQL container image (Aspire default) | `postgres:18.3` | |

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-37 | No `PackageVersion` for `Aspire.Hosting.AppHost`: the SDK references it implicitly and CPM fails restore with NU1009 | Version comes only from the `Aspire.AppHost.Sdk/13.6.5` literal (R-08) |
| D-38 | Modules register `AddScoped<DbContext>(sp => sp.GetRequiredService<XxxDbContext>())` so the Api applies migrations without seeing the internal DbContext types | Never inject the base `DbContext` elsewhere |
| D-39 | Connection name and the "fail fast when missing" lookup live in BuildingBlocks (`ModuleDbContextOptions.ConnectionName`, `GetRequiredFinGuardConnectionString`); design-time factories use the placeholder `DesignTimeConnection.Placeholder` (no credentials) | One place for the four modules |
| D-40 | `Npgsql.Command` logs at Warning in `appsettings.json` | Health checks otherwise log every `SELECT 1` at Information |
| D-41 | `Error` keeps its name; CA1716 suppressed on the type with a justification | Brief/D-35 name; C#-only codebase |

### Deviations from the brief
- Tool manifest: .NET 10 `dotnet new tool-manifest` writes `dotnet-tools.json` at the root; moved to `.config/dotnet-tools.json` as the brief asks (both locations are honored by `dotnet tool`).
- Wolverine runtime compilation: `WolverineFx.RuntimeCompilation` auto-registers when referenced (`RuntimeCompilationModule`); `opts.UseRuntimeCompilation()` is also called explicitly (idempotent) to make the opt-in visible.
- Wolverine storage auto-create: no setting needed. `AutoBuildMessageStorageOnStartup` defaults to `CreateOrDefault` (Wolverine 6.64 XML docs).
- Wolverine telemetry: tracing source `Wolverine`, meter wildcard `Wolverine*`; the meter is named `Wolverine:{ApplicationName}`, a bare `AddMeter("Wolverine")` matches nothing (https://wolverine.netlify.app/guide/logging.html).
- Aspire 13.6 AppHost template entry file is `AppHost.cs` (not `Program.cs`) and adds `<AspireUseCliBundle>true</AspireUseCliBundle>`; both kept.
- Migration logger uses its own category: `ILogger<WebApplication>` falls under `Microsoft.AspNetCore` (Warning) and was silent.
- Module libraries work as their own dotnet-ef startup project; the Api was not needed.

### Findings
- `__ef_migrations_history` columns are snake-cased by the naming convention: `migration_id`, `product_version`.
- On a fresh database EF logs one `fail` (`Microsoft.EntityFrameworkCore.Database.Command[20102]`) per module for the first `SELECT ... FROM <schema>.__ef_migrations_history`, then creates the table and applies the migration. It does not recur on later runs. Expected noise, not an error.
- `wolverine` schema tables created at startup: `wolverine_agent_restrictions`, `wolverine_control_queue`, `wolverine_dead_letter_history`, `wolverine_dead_letters`, `wolverine_incoming_envelopes`, `wolverine_node_assignments`, `wolverine_node_records`, `wolverine_nodes`, `wolverine_outgoing_envelopes`.
- Wolverine logs "found no handlers" as a warning; expected until the first slice.
- Probe: unhandled exception returns 500 `application/problem+json` with `title`, `status`, `traceId` only; the exception message did not appear in the response or the logs. Unknown route returns 404 ProblemDetails with `traceId`.
- Aspire CLI installed from npm cannot self-update and conflicts with the no-npm rule; replaced with the `Aspire.Cli` .NET global tool. In Git Bash the tool shim is `aspire.cmd`; use PowerShell. (Session 19: still true; cause and Git Bash workaround in D-135.)

### Next step
Brief #3: Angular 22 app with pnpm, added to the AppHost with `AddJavaScriptApp(...).WithPnpm()`.

## Delta 2026-11-14 (session 5: Brief #2 planning)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-28 | Every brief states its branch and exact PR title (Conventional Commits). Squash merge uses "Pull request title". Brief numbers and GitHub PR numbers differ (Brief #2 = PR #3); refer to work by brief number | PR #1 squash title "Chore/repo hygiene (#1)" stays; `main` is not rewritten |
| D-29 | Wolverine in Brief #2 = durable message storage only, schema `wolverine`, via `PersistMessagesWithPostgresqlUsingDataSourceFromContainer` on the Aspire `NpgsqlDataSource`; plus `WolverineFx.RuntimeCompilation` | EF transactional integration stays in the Phase 1 spike (R-02) |
| D-30 | Wolverine/Weasel-managed EF schema (`UseEntityFrameworkCoreWolverineManagedMigrations`) is not used; EF Core migrations own module schemas | ADR-0007; Wolverine docs say not to mix both |
| D-31 | One empty `InitialSchema` migration per module; history table `__ef_migrations_history` in the module schema; applied at Api startup in Development only | Production strategy decided in Phase 5 |
| D-32 | snake_case via `EFCore.NamingConventions` (10.x); Dapper `MatchNamesWithUnderscores = true` | Closes the choice left open in ADR-0007 |
| D-33 | DbContexts registered with `AddDbContext` + shared `UseModuleNpgsql` + `EnrichNpgsqlDbContext` (DbContext health checks off); the `NpgsqlDataSource` health check covers the database | Same options for runtime and design time |
| D-34 | Cloud seams (Key Vault source, Azure Monitor toggle) move into Brief #2 (ServiceDefaults); Brief #5 keeps `ITenantContext` and the dev JWT | Roadmap item 5 narrowed |
| D-35 | `ErrorType` to HTTP: Validation 400, NotFound 404, Conflict 409, BusinessRule 422; ProblemDetails carry `code` and `traceId`; unexpected exceptions are a generic 500 in every environment | Correlation id = W3C trace id |
| D-36 | Solution file is `FinGuard.slnx` at the repo root; AppHost uses `Aspire.AppHost.Sdk` as its only SDK | |

### Closed open questions
- `main` is unborn: closed. `main` has the initial commit and the PR #1 squash commit.

### Verified on 2026-11-14
| Area | Finding | Source |
| --- | --- | --- |
| Aspire | 13.6 released 2026-09-29; 13.6.5 is the latest patch on NuGet (`Aspire.Npgsql`) | https://devblogs.microsoft.com/aspire/whats-new-aspire-13-6 , https://nuget.org/packages/Aspire.Npgsql/13.6.5 |
| Aspire AppHost | Since 13.0 `Aspire.AppHost.Sdk` can be the sole SDK and implicitly references `Aspire.Hosting.AppHost` | https://learn.microsoft.com/dotnet/aspire/fundamentals/app-host-overview |
| Aspire EF | `EnrichNpgsqlDbContext<T>` adds retries, health check, logging, telemetry to a self-registered DbContext | https://aspire.dev/integrations/databases/efcore/postgres/postgresql-client |
| Wolverine 6 | Requires .NET 9/10; Roslyn moved to `WolverineFx.RuntimeCompilation`; `ServiceLocationPolicy` default `NotAllowed` | https://wolverine.netlify.app/guide/migration |
| Wolverine PG | `PersistMessagesWithPostgresqlUsingDataSourceFromContainer(schemaName:)` uses a DI-registered `NpgsqlDataSource` | https://wolverine.netlify.app/guide/durability/postgresql |
| Wolverine EF | Weasel-managed EF migrations are opt-in; docs advise choosing one approach | https://wolverine.netlify.app/guide/durability/efcore/migrations |
| EF naming | `EFCore.NamingConventions` 10.0.1 stable, community-maintained | https://www.nuget.org/packages/EFCore.NamingConventions/ |
| .slnx | .NET 10 `dotnet new sln` creates `.slnx` | https://learn.microsoft.com/dotnet/core/compatibility/sdk/10.0/dotnet-new-sln-slnx-default |

### Risks and flags
- **R-08 AppHost SDK version outside CPM.** The `Sdk` attribute holds a literal version; keep it equal to `AspireVersion`
  on every Aspire upgrade (Dependabot may not bump it).
- **R-09 Wolverine 6 cadence and defaults.** Very frequent 6.x releases; Roslyn opt-in and `ServiceLocationPolicy.NotAllowed`
  change behaviour from older samples. Pin, read the changelog, never copy 5.x snippets.
- **R-10 Community naming package.** `EFCore.NamingConventions` is not Microsoft-supported and may lag EF majors.

### Open questions
1. Compliance `Domain/` "depends on nothing", but `Result`/`Error` live in BuildingBlocks next to ASP.NET-specific
   mapping. Decide in Phase 3: allow BuildingBlocks `Results/` in the domain, or move HTTP mapping out.
2. Production migration strategy (migration bundle, job or startup with lock): Phase 5.

### Next step
Brief #3: Angular 22 app with pnpm, added to the AppHost with `AddJavaScriptApp(...).WithPnpm()`.

## Delta 2026-11-14 (session 4: AI rules guide)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-27 | Path-scoped AI rules policy documented in `docs/ai-rules.md`: no always-loaded rules, Claude and Cursor rule files mirrored and edited in the same commit | Cursor `compliance-domain.mdc` globs fixed to `src/backend/Modules/Compliance/**,tests/**/Compliance*/**` to match `.claude/rules/compliance-domain.md` |

## Delta 2026-11-13 (session 3: Brief #1 executed)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-19 | .NET 10 package line: EF Core, EF Core Design, JwtBearer pinned to latest 10.x (10.0.15) via `MicrosoftNet10Version`; 11.x skipped | 11.0.0 targets .NET 11 |
| D-20 | `Microsoft.Extensions.AI` pinned to 10.11.0 to match `Microsoft.Agents.AI` 1.28.0 | 11.0.0 pulls .NET 11 abstractions into net10.0 |
| D-21 | GitHub Actions majors: checkout@v7, pnpm/action-setup@v6, setup-dotnet@v6, setup-node@v7 | Resolved via gh api 2026-11-13 |
| D-22 | `ci-gate` is the single required status check | |
| D-23 | EF Core for commands, Dapper for queries (ADR-0007) | Dapper 2.1.89 and `Aspire.Npgsql` added to `Directory.Packages.props` |
| D-24 | Add `dotnet format --verify-no-changes` to the CI `backend` job in PR #2 | `dotnet build` does not report IDE0003 or using order |
| D-25 | PascalCase for private `const` / `static readonly` fields | Naming rule placed before the `_camelCase` rule in `.editorconfig` |
| D-26 | Repository visibility: public (portfolio; enables branch protection on GitHub Free). LICENSE: MIT | |

### Verified on 2026-11-13
| Area | Finding | Source |
| --- | --- | --- |
| Angular 22 | Node `^22.22.3 \|\| ^24.15.0 \|\| ^26.0.0`, TypeScript `>=6.0.0 <6.1.0`; no package-manager requirement | https://angular.dev/reference/versions |
| pnpm | 12.18.0 installed locally; engines `node >=18` | `pnpm view pnpm@12.18.0 engines` |
| Code style | `dotnet build` enforces IDE0161, IDE0065, IDE0011, IDE1006; IDE0003 and using order only via `dotnet format --verify-no-changes` | Probe in Brief #1 |

### Open questions
- `main` is unborn locally; create an initial commit before the first push.

### Next step
PR #2: .NET solution, AppHost, ServiceDefaults, Api, module projects.

## Delta 2026-11-13 (session 2: AI migration and Brief #1)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-15 | AI library is **Microsoft Agent Framework 1.x** (`Microsoft.Agents.AI`) over `Microsoft.Extensions.AI`, behind `IAdvisoryNarrator`. Supersedes D-08. | ADR-0006 rewritten. One agent, no tools. Stable packages only |
| D-16 | Frontend baseline is **Angular 22**, TypeScript 6, Node 24 LTS, pnpm | Angular 22 dropped Node 20 |
| D-17 | The six Phase 0 PRs are approved | Listed under Next step |
| D-18 | Brief #1 covers repo hygiene, folder skeleton, `.gitignore`, `.editorconfig`, `.gitattributes`, `global.json`, `Directory.Build.props`, `Directory.Packages.props` (Central Package Management) and a base CI/CD | `docs/briefs/brief-01-repo-hygiene.md` |

### Verified on 2026-11-13
| Area | Finding | Source |
| --- | --- | --- |
| Angular 22 | Released June 2026. Requires TypeScript 6. Sources disagree on the Node floor (22.12 versus 22.22.3 / 24.15.0 / 26), so pin Node 24 and read the official versions table. | https://angular.dev/reference/versions , https://blog.ninja-squad.com/2026/06/03/what-is-new-angular-22.0 |
| Agent Framework | Core package `Microsoft.Agents.AI` is on 1.x; sources quote different latest numbers (1.13 to 1.25), so resolve the latest stable from NuGet when adding it. Many satellite packages are still preview or rc. | https://www.nuget.org/packages/Microsoft.Agents.AI/ |
| pnpm | pnpm 11 is current (12 mentioned). `pnpm/action-setup@v6` reads `packageManager` and does not install Node. | https://git.bitcart.ai/pnpm/action-setup |
| .NET SDK pinning | `global.json` supports `rollForward` (for example `latestFeature`). | https://learn.microsoft.com/en-us/dotnet/core/tools/global-json |
| Central Package Management | Enabled with `ManagePackageVersionsCentrally` in `Directory.Packages.props`. | https://startdebugging.net/ja/2026/08/migrate-a-dotnet-solution-to-central-package-management-with-directory-packages-props/ |

### Risks and flags
- **R-05 Agent Framework cadence.** Frequent 1.x releases and mixed preview packages. Pin versions, stable only, review changelog per upgrade.
- **R-06 Node floor ambiguity for Angular 22.** CI and local machines must use Node 24 (or a version confirmed by the official table).
- **R-07 Unused CPM entries drift.** Dependabot updates them weekly; PR #2 to #6 remove entries nobody ended up using.

---

## Delta 2026-11-13 (session: Phase 0 kickoff)

### Closed decisions
| ID | Decision | Notes |
| --- | --- | --- |
| D-01 | Architecture approved: modular monolith, VSA, Clean + DDD + Specification in Compliance | ADR-0001 |
| D-02 | Evaluation and rebalance rules approved: utilization, 90% alert, 100% exact is warning, >100% breached | In `AGENTS.md` |
| D-03 | Rebalance target 85% of limit, configurable, relax to 90% and mark `Partial` | Invariant `ratio x sum(limits) >= 1` |
| D-04 | Rebalance allocation proportional to headroom, cent rounding preserves total | Remainder to largest headroom |
| D-05 | Cut-off date is an upload form field, not a CSV column | |
| D-06 | CSV per position: `position_id, asset_class, market_value_usd, currency, description`; max 5 MB, 10,000 rows, UTF-8 | |
| D-07 | Endpoints are Minimal APIs; Wolverine handles commands, queries and messaging | `Wolverine.HTTP` only if it respects Minimal API conventions |
| D-08 | ~~AI library is Semantic Kernel~~ | Superseded by D-15 |
| D-09 | UI, errors and LLM explanations are in English | |
| D-10 | Rejected submissions are stored with their errors | |
| D-11 | Idempotency by SHA-256 + cut-off date; return the existing submission | |
| D-12 | Limit policy is a versioned table with an initial seed; admin UI is post-MVP | |
| D-13 | Rules files strategy: `AGENTS.md` shared, `CLAUDE.md` imports it, `.claude/rules/` and `.cursor/rules/` scoped | |
| D-14 | No Whiteboard; module and phase tables plus Mermaid in `overview.md` are enough | |

### Roadmap change (zero-cost strategy, ADR-0005)
All Azure infrastructure moves to the final phase. Phases 0 to 4 run locally with Aspire.

| Phase | Scope | Exit criteria |
| --- | --- | --- |
| 0 Foundations | ADRs, `AGENTS.md`, `CLAUDE.md`, Claude and Cursor rules, solution skeleton (AppHost, ServiceDefaults, empty modules with Contracts), Angular with pnpm via Aspire, PostgreSQL container, CI (build, test, lint), architecture tests, `ITenantContext` plus dev JWT, cloud seams (Key Vault config source, Azure Monitor exporter toggle) | `aspire run` starts API, web and PostgreSQL; CI green; architecture tests green |
| 1 Walking skeleton (local) | Wolverine outbox spike with two DbContexts, Tenancy, dev auth, minimal upload, list submissions in Angular | End-to-end flow locally; tenant isolation test green |
| 2 Portfolio ingestion | Parsing, validation, versioning, rejected submissions, SHA-256 idempotency, upload and history UI | All validation cases tested; two submissions for one date coexist |
| 3 Compliance core | Rich domain, versioned policy, evaluation, alerts, specifications, `EvaluationCompleted`, result UI | Boundary tables green (0.8999 to 1.0001); result visible in UI |
| 4 Rebalance and advisory | Deterministic engine, `IAdvisoryNarrator` with `TemplateNarrator` and Agent Framework adapter on a local or free model, output validation, fallback | Proposal always present; narrative async and degrades gracefully |
| 5 Azure and hardening | IaC, Container Apps, registry, PostgreSQL Flexible Server, Key Vault, Application Insights, Azure AI Foundry, Entra External ID, OIDC CD, security review, E2E, audit log, runbook, teardown and budget alert | Public demo URL with real login; teardown script works |

### Verified on 2026-11-13 (sources are official or package feeds; re-verify before upgrading)
| Area | Finding | Source |
| --- | --- | --- |
| Aspire | 13.x line. `Aspire.Hosting.JavaScript` 13.6.4 published 2026-10-24. `AddJavaScriptApp(...).WithPnpm()` exists; publish uses `pnpm install --frozen-lockfile` when `pnpm-lock.yaml` exists and enables pnpm through corepack in Docker. | https://www.nuget.org/packages/aspire.hosting.javascript , https://devblogs.microsoft.com/aspire/aspire-for-javascript-developers |
| .NET | .NET 10 assumed as baseline (Aspire 13 community packages require it). Not independently checked against the .NET support page. | Community package metadata |
| Wolverine | 6.x line (`WolverineFx.Postgresql` 6.x, `WolverineFx.EntityFrameworkCore` 6.17.x in July 2026). EF Core integration lists transactional outbox and an optional conjoined multi-tenancy mode. Exact newest version not confirmed; take the latest stable at scaffold time. | https://www.nuget.org/packages/WolverineFx.EntityFrameworkCore , https://feed.nuget.org/packages/WolverineFx.Postgresql/6.3.2 |
| Semantic Kernel | Microsoft Agent Framework reached 1.0 GA on 2026-04-03 and is described as the successor to Semantic Kernel and AutoGen. Independent sources report Semantic Kernel in maintenance mode; Visual Studio Magazine says it remains active. | https://devblogs.microsoft.com/agent-framework/migrate-your-semantic-kernel-and-autogen-projects-to-microsoft-agent-framework-release-candidate/ , https://visualstudiomagazine.com/articles/2026/04/06/microsoft-ships-production-ready-agent-framework-1-0-for-net-and-python.aspx |
| Entra External ID | Angular SPA uses MSAL Angular with authority `https://<tenant-subdomain>.ciamlogin.com/`; custom domains are supported. The Microsoft tutorial pins old library versions (msal-browser 2.37, msal-angular 2.5.7), so do not copy them. | https://learn.microsoft.com/en-us/entra/external-id/customers/tutorial-single-page-app-angular-sign-in-configure-authentication |
| Claude Code | Does not read `AGENTS.md` directly; `CLAUDE.md` with `@AGENTS.md` imports it. Imports inside code blocks are ignored. `.claude/rules/*.md` support `paths:` frontmatter. Target under about 200 lines per file. | https://code.claude.com/docs/en/memory |
| Cursor | Project rules are `.cursor/rules/*.mdc` with `description`, `globs`, `alwaysApply`; keep under 500 lines. `AGENTS.md` is supported and Cursor also reads `CLAUDE.md`, so `CLAUDE.md` stays tiny. One doc version says plain `.md` rules are ignored, another says supported: we use `.mdc`. | https://cursor.com/docs/context/rules |
| Angular | Not verified. Use the current stable CLI at scaffold time and record the version here. | |

### Risks and flags
- ~~R-01 Semantic Kernel lifecycle~~ Closed: migrated to Agent Framework (D-15).
- **R-02 Wolverine with several DbContexts.** Outbox behaviour with one DbContext per module needs a spike in Phase 1.
- **R-03 Cloud surprises late.** Identity, secrets and containers are only proven in Phase 5. Run the Docker images
  locally in Phases 0 to 4 and keep the cloud seams tested.
- **R-04 Windows specifics.** Docker Desktop (or compatible) must run for PostgreSQL. Add `.gitattributes` with
  `* text=auto eol=lf` and an `.editorconfig` in Phase 0 to avoid line-ending noise.

### Open questions
1. Local model for Phase 4: Ollama (check its Aspire integration) or GitHub Models free tier. Decide at Phase 4 start.
2. Container registry in Phase 5: GitHub Container Registry or Azure Container Registry, after a price check.
3. Test stack details (xUnit, Testcontainers, NetArchTest vs ArchUnitNET): confirm during the Phase 0 scaffold.

### Next step
Start Phase 0 in Claude Code with the implementation briefs below, one per PR:
1. Repo hygiene: `.gitattributes`, `.editorconfig`, `Directory.Build.props`, `Directory.Packages.props`, copy rules files and ADRs.
2. Solution skeleton: AppHost, ServiceDefaults, Api, BuildingBlocks, four empty modules with Contracts, PostgreSQL container.
3. Angular app with pnpm and `packageManager`, added to the AppHost with `AddJavaScriptApp(...).WithPnpm()`.
4. Architecture tests for the rules in `AGENTS.md`.
5. `ITenantContext`, dev JWT issuer (Development only), cloud seams (Key Vault source, Azure Monitor toggle).
6. GitHub Actions CI: restore, build, test, `pnpm install --frozen-lockfile`, lint, test, build.
