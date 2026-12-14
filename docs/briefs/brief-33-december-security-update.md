# Brief #33 — December 2026 security update and vulnerable-package guard

## Goal
Remove CVE-2026-128145 (GHSA-jhxf-6qff-p2jg) from FinGuard by moving everything .NET to the December 8, 2026
servicing release (runtime 10.0.16), make High/Critical NuGet advisories fail the build, and add a CI guard that
does not depend on the NuGetAudit database being up to date. The fix reaches production through the normal CI
deploy to `ms-prod-1`.

## Context
- The December 8, 2026 servicing update ships .NET 10.0.16 and fixes CVE-2026-128145 (".NET Denial of Service")
  among 26 CVEs. It also fixes CVE-2026-136567, a NuGet client RCE that affects the **.NET 10 SDK only**.
- Three packages outside the shared framework need a package update and a rebuild, not just a new base image:
  `Microsoft.AspNetCore.Grpc.JsonTranscoding`, `System.Security.Cryptography.Cose`, `System.Net.Http.WinHttpHandler`
  (fixed in 10.0.16). FinGuard is not expected to reference them; the guard proves it.
- FinGuard today: transitive `Microsoft.Bcl.Cryptography` 10.0.2; `ContainerBaseImage` pinned by digest to runtime
  10.0.15 (`34effe1d…`); `NU1903`/`NU1904` listed in `WarningsNotAsErrors`, so High/Critical audit findings only warn.
- In the earlier planning pass, NuGetAudit's vulnerability data lagged behind the package metadata, so the build
  stayed green while the advisory was public. `dotnet list package --vulnerable` queries the sources directly.
- VestAlign already has the equivalent guard (its Brief #21); this brings FinGuard to parity. Reference only, do
  not copy VestAlign decisions.

## Decisions (with rejected options)
| # | Decision | Rejected |
| --- | --- | --- |
| 1 | Pin `Microsoft.Bcl.Cryptography` to **10.0.16** in Central Package Management. If transitive pinning (`CentralPackageTransitivePinningEnabled`) is already on, a `PackageVersion` entry is enough; if not, add a direct `PackageReference` only in the project(s) that bring it in (find them with `dotnet nuget why`), with an XML comment pointing to the decision ID | Turning on transitive pinning for the whole solution (changes how every transitive package resolves; too much for a security patch); waiting for the parent package to update (no date) |
| 2 | Base image to the **10.0.16** `aspnet` `noble-chiseled-extra` image, pinned by digest. Expected digest `sha256:ec3eec864c197dc642d95cb0c5439cf4c8b8b2d12a1de3d93438580f3dace63e`; **verify it** with `docker buildx imagetools inspect mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled-extra` and use the verified value (linux/amd64 manifest or index, matching how the current digest is pinned). If it differs, use the verified one and say so in the report | Floating tag `10.0-noble-chiseled-extra` (breaks reproducible builds, rule 16) |
| 3 | `global.json` SDK to the December 2026 SDK **in the same feature band** FinGuard uses today, taken from the official `releases.json` of the 10.0 channel; CI uses `global-json-file`, so no other place should hold the version (check) | Jumping feature band (unrelated changes); leaving the SDK (CVE-2026-136567 affects the SDK) |
| 4 | Remove `NU1903` and `NU1904` from `WarningsNotAsErrors`. `NU1901`/`NU1902` (low/moderate) stay as warnings | Treating every severity as an error (noise on low/moderate with no fix available) |
| 5 | New `scripts/check-vulnerable-packages.ps1`, run in CI after restore: `dotnet list <solution> package --vulnerable --include-transitive --format json`; fail on **High** or **Critical**; report Low/Moderate as warnings; honour `NuGetAuditSuppress` items (advisory URL) found in MSBuild files; **fail closed** (non-zero `dotnet` exit, empty output, unparsable JSON, or a `problems` entry → fail) | Fail on any severity (VestAlign's choice; fine there, too noisy here); relying on NuGetAudit only (proved to lag) |
| 6 | Escape hatch: a `NuGetAuditSuppress` entry is allowed only with a dated decision in `docs/decisions.md` (advisory, reason, review date). The script prints every suppression it honoured | Suppressions without a record |
| 7 | Short runbook `docs/runbooks/security-updates.md`: the monthly "patch Tuesday" routine (SDK, base image digest, pinned packages, remove a pin once the parent package brings the fixed version, run the guard, deploy, verify) | Leaving it as tribal knowledge |

## Environment rules
- Never push, never open PRs, never change GitHub settings or variables, never run deploys or CD, never call
  Tailscale, Dokploy, the VPS or R2, never sign in to Azure.
- pnpm only for the frontend (never npm, yarn or npx; `pnpm dlx` banned). No frontend changes are expected.
- No secrets, identifiers, IPs, financial values or personal data in code, logs, docs or the report.
- `docs/decisions.md` is append-only; assign the next free D-IDs after the newest one in the repo.
- End your final message with "Still running: none".

## Preflight (report each result)
1. `git switch main; git pull --ff-only`; clean tree; branch `fix/december-2026-security-update`.
2. `dotnet --version` locally and the current `global.json` SDK and feature band.
3. `dotnet nuget why <solution> Microsoft.Bcl.Cryptography`: which projects bring it in and through which packages.
4. Whether `CentralPackageTransitivePinningEnabled` is on.
5. Current `ContainerBaseImage` value and where it is set.
6. Current `WarningsNotAsErrors` and any existing `NuGetAuditSuppress`.
7. `dotnet list <solution> package --vulnerable --include-transitive` **before** the change (keep the output for
   the report: package names and advisory IDs only).
8. Whether any of the three out-of-band packages (Grpc.JsonTranscoding, Cryptography.Cose, WinHttpHandler) is
   referenced, directly or transitively.
Present the plan after the preflight and wait for my approval.

## Tasks
1. `global.json`: December 2026 SDK in the same feature band (decision 3).
2. `Directory.Packages.props` (and project file only if decision 1 requires it): `Microsoft.Bcl.Cryptography` 10.0.16;
   any other package flagged by preflight step 7 that has a fixed 10.0.16 version gets the same treatment.
3. `ContainerBaseImage` to the verified 10.0.16 digest (decision 2), keeping the comment style used today (tag and
   runtime version next to the digest).
4. `Directory.Build.props`: remove `NU1903;NU1904` from `WarningsNotAsErrors`.
5. `scripts/check-vulnerable-packages.ps1` (decision 5) with clear output: one line per finding (package, resolved
   version, severity, advisory URL), a summary line `RESULT: PASS|FAIL (<high+critical> blocking, <n> warnings,
   <n> suppressed)`, exit code 0/1.
6. CI (`.github/workflows/ci.yml` backend job, after restore): run the script with `pwsh`. Make sure the images
   workflow cannot publish an image if CI's guard failed (it should already depend on CI; confirm, don't redesign).
7. `docs/runbooks/security-updates.md` (decision 7) and a link from the README's operations section if one exists.
8. `docs/decisions.md`: append decisions 1–6 with new D-IDs; mention this brief.

## Tests
- Pester for the script, with JSON fixtures (no network): clean output → PASS; one High → FAIL; one Critical in a
  transitive package → FAIL; Low/Moderate only → PASS with warnings; a High covered by `NuGetAuditSuppress` → PASS
  and listed as suppressed; empty output, invalid JSON, non-zero exit, `problems` array → FAIL.
- `dotnet build` and `dotnet test` green (report the totals).
- Real run of the script against the solution after the change → `RESULT: PASS`.
- Prove fail-closed on the real tool once: temporarily point the script at a nonexistent solution → FAIL (don't commit).
- Container: build the API image locally the same way CI does and confirm the runtime inside is 10.0.16, e.g.
  `docker run --rm --entrypoint /usr/share/dotnet/dotnet <image> --list-runtimes` (chiseled has no shell; if the
  host path differs, find it and say how you checked).
- `verify-release`-style checks are for the owner after deploy; don't call the production URL.

## Acceptance
- `dotnet list … --vulnerable --include-transitive` shows no High/Critical; `Microsoft.Bcl.Cryptography` resolves 10.0.16.
- Build fails on NU1903/NU1904 (show it once with a throwaway test, then revert).
- API image runs on runtime 10.0.16 with the base pinned by a verified digest.
- CI runs the guard; Pester, build and tests green.
- No frontend changes; no secrets or identifiers anywhere.

## Out of scope
- `pnpm audit` in FinGuard's CI (possible follow-up; could fail on existing advisories).
- Upgrading other packages beyond what the advisories require, and any .NET 11 work.
- Changes to the deploy job, Dokploy, or `marcosoria-infra`.

## Commit plan
1. `build: move to the December 2026 .NET servicing release (10.0.16)` — global.json, packages, base image digest.
2. `build: fail the build on high and critical NuGet advisories` — WarningsNotAsErrors.
3. `ci: add a vulnerable-package guard that fails closed` — script, Pester tests, CI step.
4. `docs: add the security update routine and record the decisions` — runbook, README link, decisions.md.

## PR
Title: `fix: apply the December 2026 .NET security update and guard against vulnerable packages`
Write the body to `.git/finguard-pr-body.md` (summary, CVEs addressed by ID, before/after vulnerable list by package
and advisory ID, test totals, how the runtime version was checked, decisions added). Then give me:
```powershell
git push -u origin fix/december-2026-security-update
gh pr create --base main --head fix/december-2026-security-update --title "fix: apply the December 2026 .NET security update and guard against vulnerable packages" --body-file .git/finguard-pr-body.md
```

## Report back
Preflight results; the verified digest (and whether it matched the expected one); SDK version chosen and its source;
before/after vulnerable lists; test totals; runtime check output; D-IDs assigned; anything you could not verify.
End with "Still running: none".

---

## Appendix A — Decisions delta (FinGuard planning, session 58)
| ID | Decision |
| --- | --- |
| D-522 | Brief #33: move FinGuard to the December 2026 servicing release (runtime 10.0.16, December SDK in the same band), pin `Microsoft.Bcl.Cryptography` 10.0.16, base image by verified digest |
| D-523 | High/Critical NuGet advisories fail the build; Low/Moderate stay warnings |
| D-524 | CI vulnerable-package guard based on `dotnet list package --vulnerable`, fail-closed, honours dated `NuGetAuditSuppress` only |
| D-525 | Monthly security-update routine documented (`docs/runbooks/security-updates.md`) for maintenance mode |
| Open | `pnpm audit --audit-level high` for FinGuard's frontend (follow-up) |

## Appendix B — Owner runbook
1. Run Claude Code with this brief; review the preflight and the plan (check: SDK in the same band, digest verified,
   pin method matches decision 1). Approve.
2. Review the report: no High/Critical after the change, runtime 10.0.16, tests green.
3. Push and create the PR with the commands above. Wait for CI green (the guard step must show `RESULT: PASS`).
4. Merge. The images workflow builds and the deploy job deploys to the VPS (DEPLOY_ENABLED=true).
5. When the deploy job finishes (it already runs `verify-release`), confirm from your PC with the new merge SHA:
   ```powershell
   $sha = git rev-parse origin/main
   pwsh ../marcosoria-infra/scripts/verify-release.ps1 -Url https://finguard.marcosoria.dev -Sha $sha
   ```
   Gate: 8/8. Then a quick functional check (sign in, open the history).
6. If something goes wrong: rollback by full SHA as in `docs/runbooks` (DEPLOY_ENABLED=false during rollback).
7. Bring me: the report summary, CI result, and the 8/8.
