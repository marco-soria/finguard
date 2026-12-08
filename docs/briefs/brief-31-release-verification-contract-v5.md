# Brief #31 — Release verification readiness and joint contract v5

How to run it (Windows, PowerShell 7, from the repo root; Docker Desktop running):
1. `git switch main; git pull --ff-only` and save this file as `docs/briefs/brief-31-release-verification-contract-v5.md`.
2. Start Claude Code: `claude`
3. Prompt: `Read docs/briefs/brief-31-release-verification-contract-v5.md and execute it. Present your plan first and wait for my approval.`

| Item | Value |
| --- | --- |
| Branch | `feat/release-verification` |
| PR title (exact, becomes the squash commit) | `feat: expose the release version, smoke-test the exact images before publishing and move the contract to v5` |
| Phase | Phase 6 preparation (FinGuard side). Small; last code change before the joint V1–V3 |

---

## Goal
After a deploy, anyone can prove which commit is live, and CI publishes only the exact images it smoke-tested. This
follows the release practice of the reference self-hosting setup (build once, smoke the image, publish it, verify the
live SHA), and the contract moves to v5 so VestAlign builds the same.

## Context
- Read first: `AGENTS.md`, `CLAUDE.md`, `docs/decisions.md` (newest delta up to D-480 / R-70),
  `docs/vps-joint-deploy-contract.md` (v4), `.github/workflows/images.yml`, `scripts/compose-smoke.ps1`,
  `docs/phase-6-handover.md`.
- Today `images.yml` rebuilds the images after CI; the compose smoke in CI tests images built separately. So the
  published images are not the ones that were smoke-tested.
- No version endpoint exists. V3's deploy verification needs one.

## Decisions taken for this brief (Appendix A has the full delta)
| Topic | Decision | Rejected |
| --- | --- | --- |
| Version | Both images receive the full 40-character commit SHA at build time (build argument / container label `org.opencontainers.image.revision`). `web` serves `/version.json` → `{ "sha": "<40 chars>" }`; the api serves `GET /api/v1/version` → `{ "sha": "<40 chars>" }`. Anonymous, no other data, `Cache-Control: no-store`. Local builds report `"dev"` | Showing versions in the UI (optional later) |
| Build once | `images.yml` builds each image once, runs `scripts/compose-smoke.ps1` against those exact local images (no rebuild), checks both version endpoints return the expected SHA, then pushes the same images with the immutable full-SHA tag and the moving `main` tag, and writes both digests to the job summary | Pushing before the smoke; rebuilding after the smoke |
| Existing tag | If the full-SHA tag already exists in GHCR, the job reuses it (no overwrite); a registry error fails the job (never assumed "missing") | |
| Contract v5 | Add rows 15–16 (below), the platform memory note, and update "FinGuard status"; fix the stale "owner review pending" line in `phase-6-handover.md` (the catalog was reviewed in #60) | |

### Contract v5 wording
- Row 15 — **Version endpoint**: "The full commit SHA is baked into every image at build time. The entry container
  serves `/version.json` and the api serves a version endpoint (FinGuard: `/api/v1/version`), both anonymous, returning
  only `{ "sha": "<40 chars>" }`. The deploy verification compares both with the expected SHA."
- Row 16 — **Build once, smoke, publish**: "CI builds each image once, smoke-tests that exact image (health, entry,
  version), then publishes it with an immutable full-SHA tag (never overwritten) and a moving tag, and records the
  digest. Nothing is built on the VPS."
- Memory note under "Shape of the deployment": "Dokploy's control plane (panel, its database, Traefik) can use about
  1.5 GB of RAM at rest (reference course measurement); the 8 GB VPS keeps headroom. Measure in V1."

## Environment rules
- AGENTS.md "Closing a work session". Never push images, run workflows or change GitHub settings.
- `decisions.md` append-only; planning IDs after D-480 / R-70.

## Tasks
1. Build argument plumbing for both images (Dockerfile for `web`, SDK container properties for the api); `dev`
   default locally.
2. `/version.json` in the `web` entrypoint/config; `/api/v1/version` endpoint (anonymous, rate-limited like other
   anonymous endpoints, in the OpenAPI document and its snapshot).
3. `images.yml`: build once → smoke (existing script, pointed at the built images) → version check → push → summary.
4. Compose smoke: assert both version endpoints.
5. Contract v5, handover fix, decisions delta.

## Tests that prove it
- Unit/API: `/api/v1/version` returns exactly `{ sha }`, anonymous, `no-store`; OpenAPI snapshot updated.
- Compose smoke: both version endpoints return the build's SHA (CI) or `dev` (local).
- CI: actionlint; the images workflow fails if the smoke or the version check fails (documented dry run if a test is
  impractical).
- Existing suites green; E2E twice.

## Acceptance criteria
- Gates and compose smoke green; E2E twice; Close-out with "Still running: none" and "compose stack down: yes".
- Contract v5 committed; "FinGuard status" rows 15–16 answered.

## Out of scope
VPS, Dokploy, deploy step, UI version footer.

## Commit plan
1. `feat: bake the commit sha into the images and expose version endpoints`
2. `ci: smoke-test the exact images before publishing them to GHCR`
3. `docs: move the joint contract to v5`

## Pull request
- **Title (exact):** `feat: expose the release version, smoke-test the exact images before publishing and move the contract to v5`
- **Body:** `.git/finguard-pr-body.md`
- Close-out block with:
  `git push -u origin feat/release-verification` and
  `gh pr create --base main --head feat/release-verification --title "feat: expose the release version, smoke-test the exact images before publishing and move the contract to v5" --body-file .git/finguard-pr-body.md`.

## Report back
Plan first; wait for approval. At the end: counts, two E2E runs, compose smoke, the execution delta, the Close-out.

---

## Appendix A — Decisions delta (session 51: course notes review)

| ID | Decision | Notes |
| --- | --- | --- |
| D-481 | Release verification: full SHA baked into images; `/version.json` (entry) and `/api/v1/version` (api); deploy verified by SHA + readiness | Contract row 15 |
| D-482 | Build once: the published images are exactly the smoke-tested ones; immutable full-SHA tags, digests recorded | Contract row 16 |
| D-483 | The owner's course notes (`notasvps/`, Project only) are the reference for V1–V3; the FinGuard planning project adapts them; VestAlign receives only the contract | |
| D-484 | Dokploy domains through its Domains tab (it injects the Traefik labels and `dokploy-network`), auto-deploy off; deploys triggered by CI through Dokploy's private API over Tailscale (`tag:ci` limited to port 3000) | Notes 06–10 |
| D-485 | Shared PostgreSQL runs as a Dokploy Compose service so Dokploy's built-in backups to R2 cover each database; plus Dokploy Web Server backups with the encryption key | Notes 11–12; closes an open item |
| R-71 | The reference setup relies on a provider firewall because Docker-published ports can bypass UFW; confirm in V1 that netcup offers one, otherwise block port 3000 and others before Dokploy starts | V1 preflight |
| R-72 | Dokploy idle memory: ~1.5 GB per the course versus ~0.4 GB in VestAlign's estimate; measure in V1 | |
