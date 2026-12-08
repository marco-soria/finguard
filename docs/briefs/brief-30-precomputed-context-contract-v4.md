# Brief #30 — Precomputed AI context and the joint deployment contract v4

How to run it (Windows, PowerShell 7, from the repo root; Docker Desktop running):
1. `git switch main; git pull --ff-only` and save this file as `docs/briefs/brief-30-precomputed-context-contract-v4.md`.
2. Start Claude Code: `claude`
3. Prompt: `Read docs/briefs/brief-30-precomputed-context-contract-v4.md and execute it. Present your plan first and wait for my approval.`
4. After the merge: Appendix B (generate and review the catalog). Then FinGuard waits for V1.

| Item | Value |
| --- | --- |
| Branch | `feat/precomputed-context` |
| PR title (exact, becomes the squash commit) | `feat: serve a reviewed, precomputed AI context outside Azure and update the joint contract to v4` |
| Phase | Phase 6 preparation (FinGuard side), last brief before V1 |

---

## Goal
Outside Azure, the advisory still shows an AI-written context paragraph, with no model and no key on the server: the
paragraphs are generated offline on the developer machine, checked by the existing validator, reviewed by the owner
and shipped as data. The joint contract moves to v4 with VestAlign's accepted amendments and the agreed networking
with Dokploy's Traefik.

## Context
- Read first: `AGENTS.md`, `CLAUDE.md`, `docs/decisions.md` (newest delta up to D-468 / R-69), ADR-0014, ADR-0015,
  ADR-0020, ADR-0022, `docs/vps-joint-deploy-contract.md` (v3), `.claude/rules/advisory.md`.
- Why precomputing works for FinGuard (checked in `NarratorPrompt.Input`): the model's input is **only class names**:
  the asset classes, which classes the proposal reduces and which receive money, and the target in words. No amounts,
  no statuses, no tenant data, no free text. So every possible input is known in advance.
- Input space: each of the 4 classes is reduced, receiving or unchanged. Reduced and receiving sets are either both
  empty (no proposal) or both non-empty: 3^4 − 2^4 − 2^4 + 1 = 50 combinations with a proposal, plus 1 without:
  **51 keys**. **Executed: 50 keys** (owner, D-470: the "no proposal" key is never requested, D-295). Verify this against the rebalance engine and report if any combination is impossible or missing.
- A model does not fit the VPS budget (VestAlign handoff, 2026-12-07), and ADR-0020 forbids keys in the app.

## Decisions taken for this brief (Appendix A has the full delta)
| Topic | Decision | Rejected |
| --- | --- | --- |
| Provider | New narrator provider **catalog**: a versioned JSON catalog embedded in `FinGuard.Advisory` maps the normalized key (sorted reduced classes, sorted receiving classes) to one paragraph. It is one more option under the "exactly one provider" rule (D-414). The compose target enables it by default; the azure target and local runs are unchanged | Runtime model on the VPS; hosted API with a key (ADR-0020) |
| Catalog entry | `{ reduced, receiving, text, model, promptVersion, generatedOn }`; catalog-level `version` and `reviewedOn`. A missing key or invalid entry → template only, outcome `catalog_missing` (metric), never a crash | |
| Validation | Every entry must pass `AiContextValidator` at build time (unit test over the embedded file) and the catalog must contain all 50 keys | Trusting generation output |
| Generation | `scripts/generate-context-catalog.ps1` runs only on the developer machine: it enumerates the 50 inputs, calls any OpenAI-compatible endpoint given by environment variables (default: local Ollama from `-WithAi`), retries an entry up to 3 times until the validator accepts it, and writes a **draft** file for review. No key is ever committed or read by the app | Generating at runtime |
| Label | The advisory shows: "Written offline by an AI model (<model>) and reviewed. It contains no figures or statuses; all figures above come from the evaluation." | Hiding that it is precomputed |
| Contract v4 | Apply VestAlign's VA-AR-001, VA-AR-003, VA-AR-004 (wording below) and add the networking section below; update "FinGuard status" row 12 ("no model container") and the AI note | |

### Contract v4 wording (paste into `docs/vps-joint-deploy-contract.md`)
- Shape of the deployment, PostgreSQL bullet: "One PostgreSQL 18 server from the `pgvector/pgvector:pg18` image
  (a superset of `postgres:18`), pinned by digest (VA-AR-001), with one database and one login role per app; no
  cross-database access. The V2 bootstrap creates, as a superuser and before VestAlign's api starts,
  `CREATE EXTENSION IF NOT EXISTS vector SCHEMA public` in the `vestalign` database (VA-AR-003). App roles are never
  superusers."
- Row 12 addition: "No model container runs on the VPS (VA-AR-004)."
- Open for Phase 6, AI bullet replaced by: "AI options per app: **off** (template only), **precomputed offline**
  (generated on the developer machine with any model, validated, reviewed, shipped as data), or **a hosted API**
  (requires the app's own ADR change for credentials). FinGuard uses precomputed offline (ADR-0023)."
- New section "Networking with the shared proxy (Dokploy Traefik)":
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

## Environment rules
- AGENTS.md "Closing a work session"; `-StartAspire -DevAuth` for local runs; `-WithAi` only to try the generator.
- The generator is never run by CI; Claude Code may run it against local Ollama to produce a draft but never commits
  a catalog the owner has not reviewed (the committed file in this PR may be a clearly marked draft, see Appendix B).
- No keys, endpoints with credentials or ids in committed files. `decisions.md` append-only; IDs after D-468 / R-69.

## Preflight
Baselines as usual (`dotnet test --solution FinGuard.slnx`). Report: the verified key count from the engine; where the
provider seam lives today; how the compose target will select `catalog`.

## Tasks
1. Catalog model, loader (embedded resource), key normalization, `CatalogNarrator` behind the existing seam; outcome
   metric values `catalog_hit` / `catalog_missing`.
2. Provider selection: `catalog` joins the single-provider rule; compose target sets it; azure and local unchanged.
3. Generator script + `docs/runbooks/context-catalog.md` (generate, review checklist, commit).
4. Frontend label for the catalog provider.
5. Contract v4 edits as worded above; ADR-0023 "Precomputed AI context for non-Azure hosts" (+ index; amends the
   provider list of ADR-0006/ADR-0015; ADR-0020 unchanged); `phase-6-handover.md` AI row closed.

## Tests that prove it
- Unit: key normalization (order-insensitive); 50 keys enumerated and all present; every entry passes
  `AiContextValidator`; missing key → template, `catalog_missing`; provider selection with `catalog` (alone ok, with
  another provider → startup error).
- Integration: compose-like configuration writes an advisory whose context comes from the catalog for
  `samples/demo/03-breached.csv`.
- Frontend: label text for the catalog provider.
- Compose smoke: advisory endpoint for a seeded upload returns a context paragraph (or assert the provider at startup
  if the smoke cannot sign in).
- Existing suites green; E2E twice.

## Acceptance criteria
- Gates green; E2E twice; compose smoke green; Close-out with "Still running: none" and "compose stack down: yes".
- No runtime code path calls a model in the compose target.

## Out of scope
VPS, Dokploy, Traefik, PostgreSQL bootstrap, backups (V1–V3); changing the template; the Azure path.

## Commit plan
1. `feat: add a precomputed AI context catalog provider`
2. `feat: add the offline context catalog generator and runbook`
3. `feat: label precomputed AI context in the advisory`
4. `docs: update the joint contract to v4 and add ADR-0023`

## Pull request
- **Title (exact):** `feat: serve a reviewed, precomputed AI context outside Azure and update the joint contract to v4`
- **Body:** `.git/finguard-pr-body.md`
- Close-out block with:
  `git push -u origin feat/precomputed-context` and
  `gh pr create --base main --head feat/precomputed-context --title "feat: serve a reviewed, precomputed AI context outside Azure and update the joint contract to v4" --body-file .git/finguard-pr-body.md`.

## Report back
Plan first; wait for approval. At the end: counts, two E2E runs, compose smoke, the execution delta, the Close-out.

---

## Appendix A — Decisions delta (session 49: joint deployment planning)

| ID | Decision | Notes |
| --- | --- | --- |
| D-469 | Accept VA-AR-001 (pgvector PG18 image by digest), VA-AR-003 (V2 bootstrap creates `vector` as superuser), VA-AR-004 (no model container on the VPS; AI options off / precomputed / hosted API) | Contract v4 |
| D-470 | FinGuard's AI context outside Azure is **precomputed offline**: 50-key catalog, validated and owner-reviewed, served by a `catalog` provider; D-456 resolved; ADR-0020 unchanged | ADR-0023 |
| D-471 | Reference stack for Phase 6: Ubuntu LTS VPS, Dokploy (Traefik), Tailscale for SSH/panel/CI, GHCR, Cloudflare R2 backups with restore tests, UptimeRobot | Milan Jovanović's setup, adapted |
| D-472 | Networking: `web` on its app network + `dokploy-network`; `api` on app network + its own DB network; Isolated Deployments off; `TRUSTED_PROXY_CIDR` = `dokploy-network` subnet | Row 7 |
| D-473 | GHCR packages public; images `linux/amd64` | V1 applies |
| D-474 | VPS: 8 GB x86. First choice netcup VPS 1000 G12.5; alternative A Hostinger KVM 2 (São Paulo); alternative B Vultr hourly. Bought by the owner in V1 after re-checking price and terms | Planning chat |
| R-70 | netcup first order requires identity verification (Stripe) or prepayment; prices changed in 2026 (G12 → G12.5): re-check at checkout | |
| Open | Location (Manassas vs Nuremberg); Dokploy Domains tab vs labels in the compose file; PostgreSQL as a Dokploy database service vs a plain compose project; backup job design | V1/V2 |

### Next step
Owner: Appendix B. VestAlign: finish rows 1–14 with contract v4. Then V1 (VPS bootstrap) from this project.

---

## Appendix B — Owner steps after merge

1. `scripts/dev-session.ps1 -StartAspire -DevAuth -WithAi` (local Ollama), then run
   `pwsh scripts/generate-context-catalog.ps1` as the runbook says. It writes a draft with 50 paragraphs.
2. Review the draft (about 2,200 words): each paragraph reads well, names only the right classes, gives no advice.
   Edit or regenerate any entry you dislike. Set `reviewedOn`.
3. Ask Claude Code to commit the reviewed catalog in a small `chore:` PR (tests must stay green).
4. Tell the planning chat "repo actualizado".
