# Security updates (monthly .NET servicing routine)

FinGuard is in maintenance mode: once a month, after Microsoft's "patch Tuesday" .NET servicing release, move the SDK,
the runtime packages and the api base image to that release, then let the normal CI deploy roll it out (D-519).
Also run this routine out of cycle whenever CI's vulnerable-package guard or NuGetAudit fails on `main`.

The routine is one branch and one PR, for example `fix/<month>-<year>-security-update`. Agents do every step up to
"Deploy"; the owner pushes, merges and verifies.

## 1. Read the release
- Take the official channel metadata: `https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json`.
  The first entry of `releases` is the newest release: note its `release-version` (runtime), its `sdks` and its
  `cve-list`.
- Note any package the release notes say needs its own update (packages outside the shared framework). Check each with
  `dotnet nuget why FinGuard.slnx <package>`; a package FinGuard does not reference needs nothing.

## 2. SDK
- Set `global.json` `sdk.version` to the new SDK **in the same feature band** (today 4xx, for example 10.0.405). Do not
  jump bands in a security PR. CI reads the version only from `global.json` (`global-json-file`).

## 3. Runtime packages
- Raise `MicrosoftNet10Version` in `Directory.Packages.props` to the new runtime version (EF Core, OpenApi, JwtBearer,
  Mvc.Testing follow it).

## 4. Pinned packages
- Transitive pinning is on (`CentralPackageTransitivePinningEnabled`), so a fixed version of a transitive package is a
  `PackageVersion` entry in the "Security pins" group, with a comment naming the advisory and the decision.
- After every bump, try each pin: remove it, run `dotnet restore`, then
  `dotnet nuget why FinGuard.slnx <package>`. Drop the pin only if every project resolves the fixed version or later
  without it, and record that in `docs/decisions.md`. Otherwise restore the pin and keep its comment current.

## 5. Base image
- Move `ContainerBaseImage` to the new patch tag and its verified digest: steps in
  [VPS deploy, Base image digest and vulnerable packages](vps-deploy.md#base-image-digest-and-vulnerable-packages).

## 6. Run the guards and tests
```powershell
dotnet restore
pwsh scripts/check-vulnerable-packages.ps1        # must end with RESULT: PASS
Invoke-Pester scripts/check-vulnerable-packages.Tests.ps1
dotnet build; dotnet test                         # Docker running
pwsh scripts/compose-smoke.ps1                    # builds the api image on the new base
```
Confirm the runtime inside the built api image (chiseled, no shell):
`docker run --rm --entrypoint /usr/share/dotnet/dotnet <api image> --list-runtimes` must list the new version.

If a High or Critical advisory has no fix yet, the only escape hatch is a `NuGetAuditSuppress` entry with a dated
decision (D-516); never put NU1903 or NU1904 back into `WarningsNotAsErrors`.

## 7. Deploy and verify (owner)
- Push, open the PR and wait for CI: the `backend` job's guard step must show `RESULT: PASS`.
- Merge. The images workflow runs only after CI succeeded, then the deploy job rolls out and runs `verify-release`
  ([VPS deploy, How a deploy runs](vps-deploy.md#how-a-deploy-runs)). Check the eight checks pass for the merge SHA.
- Record the release, the SDK, the CVE IDs and any pin added or dropped in a `docs/decisions.md` delta.
