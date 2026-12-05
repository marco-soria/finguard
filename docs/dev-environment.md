# Development environment

## Prerequisites (Windows)
- Docker Desktop, running (PostgreSQL for Aspire and for the integration tests).
- .NET SDK from `global.json` (10.0.403, `rollForward: latestFeature`).
- Node.js 24 LTS (`.node-version`).
- pnpm through Corepack (`corepack enable`); the version comes from `packageManager` in
  `src/frontend/finguard-web/package.json`. Never npm, yarn or npx.
- Aspire CLI as a .NET global tool, at the AppHost's Aspire version (`AspireVersion` in `Directory.Packages.props`,
  17.0.0 today). It must be the only Aspire CLI on the machine. Do not use `aspire update --self`: it is for the
  script and native installs, not for a .NET tool:
  ```powershell
  dotnet tool install -g Aspire.Cli --version 17.0.0   # first install
  dotnet tool update  -g Aspire.Cli --version <new>    # when AspireVersion changes
  aspire --version
  aspire doctor                                        # environment check
  ```

## Secrets
Since Aspire 17 the AppHost parameters (for example the generated `Parameters:postgres-password`, which the dev
database volume was initialised with) live in the Aspire secret store, not in .NET user secrets:
`%USERPROFILE%\.aspire\secrets\<UserSecretsId>\Development.json`. Aspire 17 imported the old user secrets the first
time it ran. Manage them with `aspire secret list|get|set|delete|path --apphost
src/backend/FinGuard.AppHost/FinGuard.AppHost.csproj`. Never print a value in a shared transcript.

## Shells
- **PowerShell 7 (recommended).** Every command in `AGENTS.md` is written for it.
- **Git Bash works**, with one difference: `Aspire.Cli` is a native tool (`Runner="executable"`), so the .NET SDK
  writes an `aspire.cmd` shim in `%USERPROFILE%\.dotnet\tools`, not an `aspire.exe`. Git Bash finds `.exe` files
  without the extension but not `.cmd`, so type `aspire.cmd`, or add `alias aspire=aspire.cmd` to `~/.bashrc`.
  Re-checked with Aspire CLI 17.0.0: still true. `scripts/dev-session.ps1` runs with `pwsh` from either shell.

## Run
```powershell
dotnet tool restore
aspire run          # owner; agents use: pwsh scripts/dev-session.ps1 -StartAspire
```
The dashboard URL (with login token) is printed on start; the `web` URL is in the dashboard. See `AGENTS.md`,
Commands, for tests, E2E and migrations.

The AppHost registers the Api with `AddDotnetProject` (Aspire 17), so Aspire builds it and runs it as
`FinGuard.Api.exe`. `aspire run --watch` does not support `AddDotnetProject` projects yet; we do not use it.

### Inspect the Azure deployment (ADR-0017)
`aspire run` is unchanged: PostgreSQL still runs as a container on the same data volume. To see what a deploy would
create, generate the Bicep into a folder outside the repo. This needs no Azure sign-in, and the output is never
committed:
```powershell
aspire publish --apphost src/backend/FinGuard.AppHost -o $env:TEMPinguard-publish
```
Agents may run `aspire publish`; only the owner deploys, through the CD workflow. Publish mode needs the three Entra
parameters (ADR-0018). For an inspection, placeholders are enough: set `$env:Entra__TenantId`,
`$env:Entra__TenantSubdomain` and `$env:Entra__ApiClientId` to dummy values in that shell first.

### Entra mode locally (ADR-0018)
`aspire run` uses the development sign-in unless the AppHost secret store (see Secrets) sets `Entra:TenantId`. With them set, the Api
validates Entra tokens (Development included) and `/dev/token` disappears, so E2E does not work in that mode. The web
app always listens on `http://localhost:4200`, the redirect URI registered in Entra. Full steps, including the
gitignored `public/runtime-config.local.json`: `docs/runbooks/entra-setup.md`. Create or change that file before
starting Aspire: the dev server reads `public/` at start. To return to dev mode, remove both:
```powershell
aspire secret delete Entra:TenantId --apphost src/backend/FinGuard.AppHost/FinGuard.AppHost.csproj
Remove-Item src/frontend/finguard-web/public/runtime-config.local.json
```
Agents keep both and use the dev-auth switch instead (D-446), for E2E or `/dev/token` on a machine set up for Entra:
```powershell
pwsh scripts/dev-session.ps1 -StartAspire -DevAuth   # development sign-in for this run only
pwsh scripts/dev-session.ps1 -Stop                   # prints "runtime-config.local.json restored: yes"
```
`-DevAuth` sets `Entra__TenantId` to a single space for `aspire start` only (an empty value is deleted on Windows; the
AppHost reads whitespace as no tenant, pinned by `DevAuthSwitchTests`) and moves `runtime-config.local.json` to
`runtime-config.local.json.devauth-bak` while Aspire runs. A failed start restores the file at once; otherwise `-Stop`
restores it. `-Snapshot` and `-Report` warn while the file is moved aside. User secrets are never touched. Checks:
`pwsh scripts/dev-session.test.ps1` (a throwaway copy of the script with fake `aspire`, `docker` and `dotnet`).

### Local model (ADR-0015)
The model is off by default (D-293). Opt in and the AppHost also starts an `ollama` container with the model
`narrator` (`llama3.2:3b`). The first start downloads the `ollama/ollama` image (about 1.5 to 3 GB) and the model (about
2.0 GB); both are cached, the model in the `ollama` data volume (never remove it to "clean up"). The Api does not wait
for the model: advisories are written from the template at once, and the model only adds a context paragraph when it
passes validation.

Cost on this machine: while it generates, the model uses about 3 GB of RAM and all 16 cores; one paragraph takes
about 6 to 12 seconds. `OLLAMA_KEEP_ALIVE=2m` (set by the AppHost) unloads it after two idle minutes instead of
Ollama's default five.
```powershell
pwsh scripts/dev-session.ps1 -StartAspire -WithAi   # agents: with the Ollama container and the AI context
$env:FinGuard__Ai__Enabled = 'true'; aspire run     # owner: the same switch by hand
dotnet user-secrets set "Parameters:narrator-model" "qwen2.5:3b" --project src/backend/FinGuard.AppHost  # another model
```
CI, the tests, the E2E run and a plain `-StartAspire` run without the model; nothing else changes.

## Pinned packages
Packages held below the line the rest of the solution uses. Each brief's preflight checks whether the condition to
move is met (`AGENTS.md`, Stack) and reports it; nobody upgrades them without approval.

| Package | Pinned | Reason | Move when |
| --- | --- | --- | --- |
| `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` | 17.0.1 | The only stable 17.x (17.0.0 was preview only); net10.0 dependencies stay on 10.0.x and it has no `Aspire.Hosting` dependency, so it runs beside `AspireVersion` 17.0.0 (R-68) | Moves to `AspireVersion` when the rest of Aspire moves to 17.0.1 or later |
| `Azure.AI.OpenAI` | not used | Newest stable 2.1.0 pins `OpenAI` 2.1.0; `Microsoft.Extensions.AI.OpenAI` 10.11.0 needs `OpenAI` >= 2.14.0. The Foundry client uses `OpenAI` 2.14.0 on the v1 endpoint instead (R-65, ADR-0020) | A stable `Azure.AI.OpenAI` built on `OpenAI` >= 2.14.0 |
| `Aspire.Hosting.Foundry`, `Aspire.Azure.AI.OpenAI` | not used | Preview only (17.0.0-preview.1). `Aspire.Hosting.Azure.CognitiveServices` 17.0.0 (stable) models the account instead (D-412) | Stable 17.x without 11.x abstractions |
| `Microsoft.Extensions.AI.OpenAI` | 10.11.0 | Same line as `Microsoft.Extensions.AI`; 11.x pulls .NET 11 abstractions (R-51) | With the move to .NET 11 |
| `Aspire.Hosting.EntityFrameworkCore` | not used | Migration bundles are preview only; the Api migrates at startup instead (D-352) | A stable 17.x exists and the four-context setup fits |
| `CommunityToolkit.Aspire.OllamaSharp` | 13.6.1 | 17.0.0 is verified (D-290, D-367): it needs `Microsoft.Extensions.AI` 11.x, which pulls .NET 11 abstractions into net10.0 (R-51). Preflights report "unchanged" without re-checking 17.0.0 | A version newer than 17.0.0 needs only 10.x abstractions, or the solution moves to .NET 11 |

## Regenerate the favicon set
`src/frontend/finguard-web/public/favicon.svg` is the master of the FG mark (D-333). After changing it, rebuild the ICO
(16, 32 and 48 px) and the 180 px `apple-touch-icon.png` from the repo root (needs `pnpm install` and Playwright's
Chromium in the frontend, no other package):
```powershell
node scripts/render-favicons.mjs                          # writes public/favicon.ico and public/apple-touch-icon.png
node scripts/render-favicons.mjs --preview <dir>          # also writes 16, 32 and 180 px PNGs to <dir> for review
```
Check the 16 px render before committing: the F-G gap and the G's opening must stay visible.

## Close a session
```powershell
pwsh scripts/dev-session.ps1 -Report   # what this repo has running: baseline / agent / new / unknown owner
pwsh scripts/dev-session.ps1 -Stop     # stops agent and new items; add -WhatIf to preview
```
`-Stop` never removes Docker volumes, never stops baseline items and leaves an "unknown owner" AppHost alone. Rules
for agents: `AGENTS.md`, "Closing a work session".

## Reset the dev database (only when asked)
The AppHost keeps PostgreSQL data in a named volume, `finguard.apphost-<hash>-postgres-data`. Reset it only when the
owner asks (for example after a regenerated, unreleased migration):
```powershell
pwsh scripts/dev-session.ps1 -Stop          # or stop your own `aspire run` with Ctrl+C
docker volume ls --filter name=finguard.apphost
docker volume rm <the finguard.apphost-...-postgres-data volume>
```
The next `aspire run` creates an empty database and the Api applies the migrations. Never remove other volumes.
