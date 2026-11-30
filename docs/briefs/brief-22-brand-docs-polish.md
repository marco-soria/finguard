# Brief #22 — Brand mark, documentation consistency and fresh screenshots

How to run it (Windows, PowerShell 7, from the repo root):
1. Start from an up-to-date `main` and save this file as `docs/briefs/brief-22-brand-docs-polish.md`.
2. Start Claude Code: `claude`
3. Prompt: `Read docs/briefs/brief-22-brand-docs-polish.md and execute it. Present your plan first and wait for my approval.`

| Item | Value |
| --- | --- |
| Branch | `chore/brand-and-docs-polish` |
| PR title (exact, becomes the squash commit) | `feat: add the FG brand mark, refresh the screenshots and align the docs with the current app` |
| Phase | Last item before Phase 5. Phase 5 (Azure) starts at #23 |

---

## Goal
FinGuard gets its own brand mark: an indigo "FG" monogram, matching the owner's personal site (marcosoria.dev), used
as the favicon set and next to the product name in the toolbar. The README diagram stops
clipping its labels, the screenshots show the current app, and every document that describes behaviour matches the
code as it is after #21.

## Context
- Read first and treat as binding: `AGENTS.md`, `CLAUDE.md`, `.claude/rules/frontend.md`, `.claude/rules/testing.md`,
  `docs/decisions.md` (newest delta: session 34, Brief #21 executed).
- Favicon today: Angular's default `public/favicon.ico`, `<link rel="icon" type="image/x-icon" href="favicon.ico">`
  in `index.html`; no SVG icon, no `apple-touch-icon`, no `theme-color`.
- Toolbar: `<h1>FinGuard</h1>` in `app.html`; the sign-in page has its own heading.
- Screenshots: `docs/images/evaluation-light.png` and `evaluation-dark.png`, last generated in #15 (PR #26). They
  predate the proposal, the advisory, the footer, `/api/v1`, the history filters and the icon theme toggle.
  `e2e/screenshots.e2e.ts` exists and already uses the icon toggle (D-331).
- Known stale text: `docs/testing/manual-smoke.md` step 1 says "Switch the theme to System, Light and Dark".
- README Mermaid diagram: the labels `"Api (Minimal APIs) "` and `("Wolverine outbox ")` are clipped on GitHub (the
  trailing spaces were an earlier workaround).

## Decisions taken for this brief (Appendix A has the full delta)
| Topic | Decision | Rejected |
| --- | --- | --- |
| Brand colour | Same tokens as marcosoria.dev (Tailwind 4 `accent`): indigo-700 `oklch(45.7% 0.24 277.023)` in light, indigo-400 `oklch(67.3% 0.182 276.935)` in dark. One token `--fg-brand: light-dark(<indigo-700>, <indigo-400>)` next to the existing `--fg-*` tokens (D-210), plus `--fg-brand-hover` (indigo-800 `oklch(39.8% 0.195 277.366)` / indigo-300 `oklch(78.5% 0.115 274.713)`). Contrast of `--fg-brand` against the toolbar and page surfaces must be at least 4.5:1 in both themes (16 px text); compute and report it; if a pair fails, step one shade darker (light) or lighter (dark) and say so | Matching Angular Material's primary palette (the mark is a brand, not a theme token) |
| Mark (UI) | A **text** monogram, like the "MS" on marcosoria.dev: "FG" in `--fg-brand`, system monospace stack (`ui-monospace, SFMono-Regular, Menlo, Consolas, monospace`; no web font, no external request), `font-size: 1rem` (Tailwind `text-base`), weight 700, `letter-spacing: 0.05em` (Tailwind `tracking-wider`). In the toolbar it is a link to the history page (`/`) with `aria-label="FinGuard home"`, placed before the `FinGuard` heading (heading text unchanged). Hover: colour `--fg-brand-hover`, no layout shift. Keyboard: `:focus-visible` ring 2 px solid `--fg-brand` with 2 px offset and small radius; no ring on mouse click. The sign-in page shows no mark | An image logo in the toolbar; a web font for one glyph pair |
| Mark (favicon) | Same recipe as marcosoria.dev's `icon.tsx` (owner-provided): 32 × 32 rounded square (radius 6, about 19 % of the side) filled with zinc-950 `#09090b`, "FG" in indigo-400 `#818cf8`, bold sans (the site's icon sets no font family, so it is not monospace), about half the square's height, centred. Letters drawn as **paths** in the SVG master (favicons cannot rely on installed fonts). Legible at 16 × 16 (check by rendering). The same dark tile in both themes, as on the site | A different colour scheme from the site; text-based SVG |
| Files | `public/favicon.svg` (master), `public/favicon.ico` (16, 32, 48), `public/apple-touch-icon.png` (180 × 180, square, no transparency). `index.html`: `<link rel="icon" href="favicon.ico" sizes="32x32">`, `<link rel="icon" href="favicon.svg" type="image/svg+xml">`, `<link rel="apple-touch-icon" href="apple-touch-icon.png">`, and `theme-color` metas for light and dark (`media="(prefers-color-scheme: …)"`) using the toolbar surface colours | A web manifest (not an installable app) |
| Rasterising without new dependencies | Render the SVG to PNG with Playwright (already a dev dependency) from a throwaway script outside the repo or under `scripts/` (owner's choice in the plan), and write the ICO container with a few lines of Node (ICO can embed PNG images). Commit the binaries and the script if kept. No new npm or NuGet package; no `npx`/`pnpm dlx` | Online generators (unreviewable); adding `sharp` or ImageMagick |
| Diagram | Use line breaks inside labels (`"Api<br/>Minimal APIs"`, `("Wolverine<br/>outbox")`), no trailing spaces; same fix in `docs/architecture/overview.md` if it has the same labels. Check the rendering on GitHub after the push (owner) | Converting the diagram to an image |
| Screenshots | Regenerate with `screenshots.e2e.ts` from `valid-shares-heavy.csv`, AI **off** (template only, deterministic): `evaluation-light.png`, `evaluation-dark.png` (full page: status, classes, alerts, proposal with totals, advisory, footer) and a new `history-light.png` (history with a filter applied and "Load more" visible). Toolbar shows the icon toggle and the new mark. README table updated with the third image. Retaken from the deployed app (real sign-in, AI context) at the end of Phase 5 | Waiting until Phase 5 (the README misdescribes the app until then) |
| Docs consistency | Sweep every behaviour-describing document against the code: `README.md`, `docs/testing/manual-smoke.md`, `docs/dev-environment.md`, `docs/architecture/overview.md`, `AGENTS.md`, `CLAUDE.md`, `.claude/rules/*` and `.cursor/rules/*` (in pairs), `samples/portfolios/README.md`. Fix stale statements (theme states, routes without `/api/v1`, limits, commands, test counts if stated). **ADRs and `decisions.md` are history: never rewrite them**; if an accepted ADR is now partly superseded, add one "Superseded in part by D-xxx" line under its status and nothing else | Editing old ADR bodies |

## Environment rules
- AGENTS.md "Closing a work session": `scripts/dev-session.ps1 -Snapshot` first, Aspire only through `-StartAspire`
  (default, AI off), `-Stop` before the final message, Close-out block with "Still running: none".
- pnpm only, from inside `src/frontend/finguard-web`; Git Bash uses `aspire.cmd` (D-135). Build `FinGuard.slnx`.
- Pinned-package check in the plan (R-45, R-51), report only.
- Never push, never open PRs, never change GitHub settings (topics and the About box are the owner's, see the
  planning notes). Stop after local commits.
- `docs/decisions.md` is append-only (D-137). Planning IDs in Appendix A start after D-332; renumber if the log moved.

## Preflight
```powershell
git switch main; git pull --ff-only
git switch -c chore/brand-and-docs-polish
scripts/dev-session.ps1 -Snapshot
dotnet build FinGuard.slnx -c Release; dotnet test --no-build -c Release      # baseline 675
```
Frontend baselines: Vitest 171, E2E 13.

## Tasks
1. **Mark and favicon set**: SVG master, rasterising script, ICO and PNG, `index.html` links and `theme-color`. Render
   the mark at 16, 32 and 180 px and include the three renders in the report.
2. **Mark in the UI**: brand tokens and toolbar link as decided; check hover and keyboard focus in light and dark; report the contrast ratios.
3. **Diagram**: label fixes in README (and overview if needed).
4. **Docs consistency sweep**: produce a short table in the report (file, stale statement, fix); apply the fixes;
   `manual-smoke.md` step 1 becomes "Use the theme button to switch between light and dark; with no choice stored the
   app follows the operating system".
5. **Screenshots**: regenerate the two images, add `history-light.png`, update the README table and alt texts.

## Tests that prove it
- Vitest: the toolbar monogram is a link to `/` with `aria-label="FinGuard home"` and comes before the heading;
  `index.html` assertions are not needed in Vitest.
- E2E (`footer.e2e.ts` or a new `brand.e2e.ts`): `/favicon.svg`, `/favicon.ico` and `/apple-touch-icon.png` answer
  200 with the right content type; the toolbar monogram is visible after sign-in and reachable with Tab (focus ring visible).
- Existing suites unchanged and green. Run E2E twice.

## Acceptance criteria
- `dotnet build FinGuard.slnx -c Release` (0 warnings), `dotnet test -c Release` green (no backend change expected).
- Frontend: `pnpm lint`, `pnpm test --watch=false`, `pnpm build`, `pnpm exec prettier --check src e2e` green.
- `-StartAspire`: the browser tab shows the FG mark; `pnpm e2e` green twice; Aspire stopped; Close-out with
  "Still running: none".

## Out of scope
Web manifest and PWA; a logo for the README header (optional later); changing the Material theme colours; GitHub
topics and About (owner, manually); Phase 5 screenshots.

## Commit plan
1. `feat: add the FG brand mark and favicon set`
2. `feat: show the brand mark in the toolbar`
3. `docs: fix the diagram labels and align the docs with the current app`
4. `docs: refresh the README screenshots`

## Pull request
- **Title (exact):** `feat: add the FG brand mark, refresh the screenshots and align the docs with the current app`
- **Body:** `.git/finguard-pr-body.md` from the template; include the consistency table and the three renders.
- Close-out block with:
  `git push -u origin chore/brand-and-docs-polish` and
  `gh pr create --base main --head chore/brand-and-docs-polish --title "feat: add the FG brand mark, refresh the screenshots and align the docs with the current app" --body-file .git/finguard-pr-body.md`.

## Report back
Plan first (with the rasterising approach); wait for approval. At the end: the favicon renders at 16,
32 and 180 px, the contrast ratios in both themes, the consistency table, screenshots of the toolbar in light and dark, test counts,
two E2E runs, the execution delta and the Close-out block.

---

## Appendix A — Decisions delta (session 35: Brief #22 planning)

| ID | Decision | Notes |
| --- | --- | --- |
| D-333 | Brand: the marcosoria.dev accent (Tailwind 4 indigo-700 light, indigo-400 dark) as `--fg-brand`; UI mark is a text "FG" monogram (system mono, 1rem, bold, tracking-wider) with hover colour and a keyboard focus ring; favicon copies the site's icon: zinc-950 rounded tile with indigo-400 bold "FG" paths | Owner description of the personal site's "MS" monogram |
| D-334 | Favicon set: SVG master, ICO (16/32/48), 180 px apple-touch-icon, `theme-color` light/dark; rasterised with Playwright and a dependency-free ICO writer | No new packages |
| D-335 | Toolbar monogram is a home link (`aria-label="FinGuard home"`) before the `FinGuard` heading; the sign-in page shows no mark; the product name stays text | |
| D-336 | README screenshots refreshed now (template only) and retaken from the deployed app at the end of Phase 5 | |
| D-337 | Docs consistency rule: behaviour docs are kept current; ADRs and `decisions.md` are history and only get a "Superseded in part by" line | |
| D-338 | No webhooks: there is no external system calling FinGuard, and outbound notifications are out of scope (same category as email and SMS). Possible extension after Phase 6: per-tenant outbound webhook on `EvaluationCompleted`, HMAC-signed, delivered through Wolverine with retries | Planning chat |
| D-339 | GitHub About and topics are set by the owner by hand (agents never change GitHub settings) | Planning chat |
| D-340 | Plan: #22 brand and docs polish; Phase 5 starts at #23 | Replaces D-305's "Phase 5 starts at #22" |

### Next step
Phase 5 kickoff: the owner prepares the Azure budget, the Entra external tenant and the GitHub-to-Azure credential
with the runbook delivered with Brief #23.
