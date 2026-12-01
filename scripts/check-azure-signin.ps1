<#
.SYNOPSIS
    Owner-assisted check of the Entra sign-in on the deployed web app (D-410). Never run in CI.

.DESCRIPTION
    Runs src/frontend/finguard-web/e2e-azure/signin.azure.ts in a visible Chromium window:
      (a) /runtime-config.json has no auth value with whitespace or control characters;
      (b) the authorize request to *.ciamlogin.com asks for exactly api://<guid>/access_as_user;
      (c) waits up to 5 minutes while you type your email and the one-time code in the window;
      (d) prints the AADSTS code if the redirect carries an error, otherwise checks that the history or onboarding
          page loads and that GET /api/v1/tenancy/me answers 200 or Tenancy.NotProvisioned.
    The script never asks for, reads or stores the code and never prints tokens. It prints PASS or FAIL per step.

.PARAMETER ChecksOnly
    Runs (a) and (b) only, headless: no account and no code needed.

.PARAMETER Url
    The web app to check. Default: https://finguard.marcosoria.dev

.EXAMPLE
    pwsh scripts/check-azure-signin.ps1
    pwsh scripts/check-azure-signin.ps1 -ChecksOnly
#>
[CmdletBinding()]
param(
    [switch]$ChecksOnly,
    [string]$Url = 'https://finguard.marcosoria.dev'
)

$ErrorActionPreference = 'Stop'

if ($env:CI) {
    throw 'check-azure-signin.ps1 needs the owner at the keyboard; it never runs in CI.'
}

$web = Join-Path $PSScriptRoot '..\src\frontend\finguard-web'
$env:AZURE_SIGNIN_URL = $Url
$env:AZURE_SIGNIN_CHECKS_ONLY = if ($ChecksOnly) { '1' } else { '0' }
$env:AZURE_SIGNIN_HEADLESS = if ($ChecksOnly) { '1' } else { '0' }

Push-Location $web
try {
    # First time on this machine: pnpm exec playwright install chromium
    # Only the sign-in check: screenshots.azure.ts belongs to capture-azure-screenshots.ps1.
    pnpm exec playwright test --config e2e-azure/playwright.config.ts signin.azure.ts
    $exitCode = $LASTEXITCODE
}
finally {
    Pop-Location
    Remove-Item Env:AZURE_SIGNIN_URL, Env:AZURE_SIGNIN_CHECKS_ONLY, Env:AZURE_SIGNIN_HEADLESS -ErrorAction SilentlyContinue
}

if ($exitCode -eq 0) { Write-Host 'Azure sign-in check: PASS' -ForegroundColor Green }
else { Write-Host 'Azure sign-in check: FAIL (see the step above)' -ForegroundColor Red }
exit $exitCode
