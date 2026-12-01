# Brief #27 — Recording readiness: demo samples, a shorter AI context and README video slots

How to run it (Windows, PowerShell 7, from the repo root):
1. Start from an up-to-date `main` and save this file as `docs/briefs/brief-27-recording-readiness.md`.
2. Start Claude Code: `claude`
3. Prompt: `Read docs/briefs/brief-27-recording-readiness.md and execute it. Present your plan first and wait for my approval.`
4. After the merge: run CD (min_replicas `0`), then follow the planning chat's video guide.

| Item | Value |
| --- | --- |
| Branch | `feat/recording-readiness` |
| PR title (exact, becomes the squash commit) | `feat: add demo portfolios, shorten the AI context and prepare README video links` |
| Phase | Phase 5, fifth brief (#23–#26 done, **#27 recording readiness**, owner records the videos, #28 release tag `v1.0.0-azure`, teardown and Phase 6 handover) |

---

## Goal
Everything the owner needs to record the two videos is in the repo: four demo portfolios that produce a known
result each, an AI context paragraph that reads well on screen (two or three short sentences), and a README with a
ready place for the video links. Nothing else changes.

## Context
- Read first and treat as binding: `AGENTS.md`, `CLAUDE.md`, `.claude/rules/advisory.md`, `.claude/rules/testing.md`,
  `docs/decisions.md` (newest delta up to D-431), ADR-0015, ADR-0020, `samples/portfolios/README.md`.
- Sample format today: `position_id,asset_class,book_value,currency,description` (see
  `samples/portfolios/valid-shares-heavy.csv`). Descriptions are fictional and never reach the model.
- Azure context paragraph today (gpt-5-mini, prompt v2): valid, but one sentence of about 70 words; hard to read in
  a video.
- The demo organization already exists in Azure (created by the owner). No seeding in the database: the owner uploads
  the files through the app on recording day, so telemetry and history are real.

## Decisions taken for this brief (Appendix A has the full delta)
| Topic | Decision | Rejected |
| --- | --- | --- |
| Demo samples | New folder `samples/demo/` with four files and a short `README.md` (purpose, expected result, upload order). All amounts round and readable; fictional descriptions; total portfolio value around USD 3–5 million | Reusing existing samples (their results are not designed for a story); database seed |
| Expected results | `01-compliant.csv` → Compliant, no alerts. `02-warning.csv` → Warning: exactly one class between 90 % and 100 % of its limit, nothing above. `03-breached.csv` → Breached in one class with an alert, and the proposal moves money to at least two classes. `04-resubmission.csv` → same cut-off date as 03 in the recording plan, Compliant (the corrected file, showing versioning) | |
| Proof | An integration test (Testcontainers, the real pipeline from upload to evaluation, AI off) per file asserting the status, the alerted classes and, for 03, that the proposal is complete. A test also fails if a file in `samples/demo/` has no expected-result entry | Asserting only with unit tests on the policy |
| AI context v3 | Prompt asks for **2–3 short sentences, at most 60 words**, plain English, the same content rules (no digits, no status words, no advice). `AiContextValidator` adds a word cap (60) and a sentence cap (3); over the cap → outcome `rejected_length`, template kept. Prompt version label v3 | Truncating the model text; a larger model |
| README | A "Videos" line right under the live-demo line: `Product demo (90 s) · Technical deep dive (5 min)` with HTML comments marking where the owner pastes the YouTube links; no broken links: the line stays commented out until the links exist | Embedding video files (GitHub free plan: 10 MB video limit) |

## Environment rules
- AGENTS.md "Closing a work session" as usual. `-StartAspire` and `-WithAi` (local Ollama) for a manual look at v3.
- Never run CD, never sign in to Azure. `decisions.md` append-only; planning IDs start after D-431.
- No real company names, people or account numbers in the samples.

## Preflight
```powershell
git switch main; git pull --ff-only
git switch -c feat/recording-readiness
scripts/dev-session.ps1 -Snapshot
dotnet build FinGuard.slnx -c Release; dotnet test --no-build -c Release
```
Report: baseline counts, the policy limits you used to design 01–04 (from the code, not memory), and the class
utilizations each file will produce.

## Tasks
1. `samples/demo/` files and README with the upload order the owner follows: **before recording, upload 01 and 02
   with different cut-off dates; on camera, upload 03; then upload 04 with the same cut-off date as 03 (the
   correction that becomes the current version)**.
2. Integration tests for the four files.
3. Prompt v3 and validator caps; unit tests.
4. README video line (commented placeholders) and `samples/portfolios/README.md` pointing to `samples/demo/`.
5. Docs: ADR-0015 amendment note (v3, caps); `docs/manual-smoke.md` mentions the demo files.

## Tests that prove it
- Integration: one test per demo file (status, alerts, proposal completeness for 03, compliant after 04 for the same
  cut-off date and current-version flag on 04).
- Unit: validator rejects 61 words and 4 sentences; accepts 3 sentences under 60 words; existing digit/status rules
  unchanged; prompt contains the length instruction.
- Existing suites green; E2E twice.

## Acceptance criteria
- Gates green; E2E twice; Aspire stopped; Close-out with "Still running: none".
- Locally with `-WithAi`, uploading `03-breached.csv` shows a context of at most three sentences (or a recorded
  `rejected_*` outcome with the template intact).

## Out of scope
Recording; YouTube; README links themselves; release tag; teardown; marcosoria.dev.

## Commit plan
1. `feat: add demo portfolios with verified outcomes`
2. `feat: keep the AI context to three short sentences`
3. `docs: prepare README video links and document the demo files`

## Pull request
- **Title (exact):** `feat: add demo portfolios, shorten the AI context and prepare README video links`
- **Body:** `.git/finguard-pr-body.md`
- Close-out block with:
  `git push -u origin feat/recording-readiness` and
  `gh pr create --base main --head feat/recording-readiness --title "feat: add demo portfolios, shorten the AI context and prepare README video links" --body-file .git/finguard-pr-body.md`.

## Report back
Plan first; wait for approval. At the end: test counts, two E2E runs, the execution delta, the Close-out block.

---

## Appendix A — Decisions delta (session 44: Brief #27 planning)

| ID | Decision | Notes |
| --- | --- | --- |
| D-432 | Demo portfolios live in `samples/demo/` with one verified expected result each; no database seeding for demos | |
| D-433 | AI context prompt v3: 2–3 sentences, at most 60 words; validator enforces word and sentence caps (`rejected_length`) | ADR-0015 |
| D-434 | Videos: product demo 75–90 s, technical deep dive 4–5 min, no teaser; recorded on a prepared demo organization, sign-in not shown | Replaces the earlier 3–4 / 10–12 min plan |
| D-435 | Video links: YouTube; README gets one line after upload (docs-only commit, no redeploy); marcosoria.dev embeds the product demo and links the technical video | D-420 |
| D-436 | Scripts that read booleans from `az` normalize case | Lesson from #49 |

### Next step
Owner records the videos with the updated guide; then Brief #28: README links, tag `v1.0.0-azure` with a GitHub
Release, teardown of `rg-finguard-prod-cus` (keep `rg-finguard-shared-cus` and Entra), README "Phase 5 archived",
Phase 6 kickoff.
