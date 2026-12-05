# Brief #28 — Video links, release `v1.0.0-azure` and Azure teardown

How to run it (Windows, PowerShell 7, from the repo root):
1. Merge or close the open Dependabot PRs first (see the planning chat), then `git switch main; git pull --ff-only`.
2. Save this file as `docs/briefs/brief-28-release-and-teardown.md`.
3. Start Claude Code: `claude`
4. Prompt: `Read docs/briefs/brief-28-release-and-teardown.md and execute it. Present your plan first and wait for my approval.`
5. After the merge, follow Appendix B (release, then teardown) in that order.

| Item | Value |
| --- | --- |
| Branch | `chore/release-and-teardown` |
| PR title (exact, becomes the squash commit) | `chore: link the videos, guard the Azure deploy and document the Phase 5 teardown` |
| Phase | Phase 5 close. Phase 6 (joint VPS deployment with VestAlign) starts when VestAlign is ready |

---

## Goal
The repository tells the whole Phase 5 story without a running Azure environment: the README links both videos and
states that the live demo is offline until Phase 6; a release `v1.0.0-azure` marks the Azure version; the CD cannot
recreate Azure by accident; the teardown is a written, repeatable owner runbook. Nothing in Azure is changed by the
agent.

## Context
- Read first: `AGENTS.md`, `CLAUDE.md`, `docs/decisions.md` (newest delta up to D-441), ADR-0019, ADR-0020,
  `docs/runbooks/azure-setup.md`, `docs/runbooks/entra-setup.md`, `.github/workflows/cd.yml`, `README.md`.
- Videos (published by the owner):
  - Product demo: `https://youtu.be/Cl98ECnwa0U`
  - Technical deep dive: `https://youtu.be/IaAAjGTLA6k`
- Azure resources live in `rg-finguard-prod-cus`. `rg-finguard-shared-cus` holds the Entra External ID tenant and
  stays (Phase 6 reuses the sign-in). The CD is manual (`workflow_dispatch`).
- Phase 6 plan (planning chat, see ADR-0021 below): FinGuard and a second project, VestAlign, are deployed together
  on one VPS. FinGuard waits for VestAlign (about a month). Nothing of Phase 6 is built in this brief.

## Decisions taken for this brief (Appendix A has the full delta)
| Topic | Decision | Rejected |
| --- | --- | --- |
| README | Uncomment the Videos line with both links (no durations). Replace both "Live demo" lines with: "Live demo: offline since December 2026 (Phase 5 on Azure is archived; see the videos). It returns with Phase 6." Keep the Azure screenshots | Deleting the Azure section (it is the project's history) |
| Release | Tag `v1.0.0-azure` on the merge commit of this PR, GitHub Release created by the owner from `.github/release-notes/v1.0.0-azure.md` (what it is, videos, architecture, how to redeploy with the runbook, known gaps) | A long-lived branch (D-399) |
| CD guard | New repository variable `AZURE_DEPLOY_ENABLED`; the CD's first job fails with a clear message unless it is exactly `true`. The owner sets it to `false` before the teardown | Deleting `cd.yml` (it documents the Azure deploy and keeps it reproducible) |
| Teardown | Owner runbook `docs/runbooks/azure-teardown.md`: Cloudflare CNAME removal first (no dangling record), resource-group deletion, purge of soft-deleted Key Vault and Azure OpenAI account, removal of the deploy identity and its subscription-level role, SPA redirect URI cleanup in Entra, cost check after 48 h. `azure-setup.md` gets an "Archived; reproducible" banner | Agent-run teardown |
| Phase 6 | ADR-0021 "Phase 6: joint VPS deployment with VestAlign" records the direction (one VPS, Docker Compose, reverse proxy, shared PostgreSQL server with one database per app, Entra kept, images on GHCR) and that tooling choices are made in Phase 6 with current docs | Deciding Dokploy, VPS size or AI provider now |
| Dev auth switch | `scripts/dev-session.ps1 -DevAuth`: starts Aspire in dev-auth mode for that run only (empty `Entra__TenantId` for the process, `runtime-config.local.json` moved aside and restored in every exit path) and reports both in its output | Agents improvising the workaround (#27) |
| Known gap recorded | In Azure, the model call did not appear in the upload's end-to-end trace (the workbook showed it). Recorded as R-67 for Phase 6, no fix now | Investigating against an environment that is being deleted |

## Environment rules
- AGENTS.md "Closing a work session" as usual.
- Never run CD, `az`, `gh release`, `gh variable` or any Azure/DNS/Entra change. The agent writes files only.
- No identifiers (tenant, client, subscription ids) in any committed file; runbooks use placeholders.
- `decisions.md` append-only; planning IDs start after D-441 / R-66.

## Preflight
```powershell
git switch main; git pull --ff-only
git switch -c chore/release-and-teardown
scripts/dev-session.ps1 -Snapshot
dotnet build FinGuard.slnx -c Release; dotnet test --no-build -c Release
```
Report baseline counts and confirm there are no open Dependabot branches left behind on `main` work.

## Tasks
1. README changes as decided (top lines and the deployment section).
2. CD guard job (+ actionlint) and a short "Re-enabling the Azure deploy" section in `azure-setup.md`.
3. `docs/runbooks/azure-teardown.md` (steps, expected outputs, rollback note: "redeploy = azure-setup.md").
4. `.github/release-notes/v1.0.0-azure.md`.
5. ADR-0021 (+ index) and the Phase 6 handover note `docs/phase-6-handover.md` (what is ready, what is open: AI
   provider without Azure, R-67, Aspire Docker Compose publisher version alignment with Aspire 17).
6. `scripts/dev-session.ps1 -DevAuth` and its note in `docs/dev-environment.md`; AGENTS.md line telling agents to use
   it instead of manual workarounds.

## Tests that prove it
- CI: actionlint; a workflow test (or documented dry run) showing the guard fails when the variable is missing or not
  `true`.
- Script: Pester test or a scripted check that `-DevAuth` restores `runtime-config.local.json` after a forced failure.
- Existing suites green; E2E twice using `-DevAuth`.

## Acceptance criteria
- Gates green; E2E twice; Aspire stopped; Close-out with "Still running: none" and
  "runtime-config.local.json restored: yes".
- README renders both video links; no "finguard.marcosoria.dev" link presented as live.

## Out of scope
Phase 6 implementation (Compose publishing, VPS, proxy, AI provider); any Azure, DNS or Entra change.

## Commit plan
1. `docs: link the product and technical videos and mark the live demo offline`
2. `ci: require an explicit switch before deploying to Azure`
3. `docs: add the Azure teardown runbook, release notes and the Phase 6 handover`
4. `chore: add a dev-auth switch to the dev session script`

## Pull request
- **Title (exact):** `chore: link the videos, guard the Azure deploy and document the Phase 5 teardown`
- **Body:** `.git/finguard-pr-body.md`, with the owner's Appendix B steps in order.
- Close-out block with:
  `git push -u origin chore/release-and-teardown` and
  `gh pr create --base main --head chore/release-and-teardown --title "chore: link the videos, guard the Azure deploy and document the Phase 5 teardown" --body-file .git/finguard-pr-body.md`.

## Report back
Plan first; wait for approval. At the end: test counts, two E2E runs, the execution delta, the Close-out block.

---

## Appendix A — Decisions delta (session 45: Phase 5 close)

| ID | Decision | Notes |
| --- | --- | --- |
| D-442 | Videos published on YouTube and linked from the README and marcosoria.dev | D-435 |
| D-443 | Release `v1.0.0-azure` marks the Azure version; the Azure deploy stays in `main`, guarded by `AZURE_DEPLOY_ENABLED` | D-399 |
| D-444 | Phase 5 environment torn down by the owner with `azure-teardown.md`; `rg-finguard-shared-cus` and the Entra tenant are kept | |
| D-445 | Phase 6 deploys FinGuard and VestAlign together on one VPS (ADR-0021); FinGuard stays offline until then | Planning chat |
| D-446 | `dev-session.ps1 -DevAuth` is the only supported way for agents to run dev-auth mode on a machine configured for Entra | #27 |
| R-67 | Model call not correlated with the upload trace in Azure; revisit with the Phase 6 telemetry setup | |

### Next step
Owner: release, teardown (Appendix B). Phase 6 brief when VestAlign reaches deployment readiness.

---

## Appendix B — Owner steps after merge (in this order)

1. **Release** (before anything is deleted):
   ```powershell
   git switch main; git pull --ff-only
   git tag -a v1.0.0-azure -m "FinGuard on Azure (Phase 5)"
   git push origin v1.0.0-azure
   gh release create v1.0.0-azure --title "v1.0.0-azure — FinGuard on Azure" --notes-file .github/release-notes/v1.0.0-azure.md
   ```
2. **Guard the CD:** `gh variable set AZURE_DEPLOY_ENABLED --body false`
3. **Teardown:** follow `docs/runbooks/azure-teardown.md` step by step (DNS first, then Azure).
4. **48 hours later:** Azure portal → Cost Management → Cost analysis: daily cost at zero for FinGuard resources.
5. GitHub repository → About: set Website to `https://marcosoria.dev` (or the product demo video).
6. Tell the planning chat "repo actualizado".
