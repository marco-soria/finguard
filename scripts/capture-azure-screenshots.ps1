<#
.SYNOPSIS
    Owner-assisted README screenshots from the deployed web app (D-418). Never run in CI.

.DESCRIPTION
    Runs src/frontend/finguard-web/e2e-azure/screenshots.azure.ts in a visible Chromium window:
      1. opens /login and waits up to 5 minutes while you sign in in the window (email and one-time code);
      2. uploads samples/portfolios/valid-shares-heavy.csv with a random past cut-off date;
      3. waits for the advisory's AI context (the "Context" subsection);
      4. saves docs/images/evaluation-light.png, evaluation-dark.png, advisory-ai-light.png and history-light.png.
    Set up your organization in the app before running it (recommended name: "Andes Capital Partners"). The images
    show the organization name, never an email. The script never asks for, reads or stores the code. Commit the images
    yourself (or send them to the planning chat).

.PARAMETER Url
    The web app. Default: https://finguard.marcosoria.dev

.EXAMPLE
    pwsh scripts/capture-azure-screenshots.ps1
#>
[CmdletBinding()]
param(
    [string]$Url = 'https://finguard.marcosoria.dev'
)

$ErrorActionPreference = 'Stop'

if ($env:CI) {
    throw 'capture-azure-screenshots.ps1 needs the owner at the keyboard; it never runs in CI.'
}

$web = Join-Path $PSScriptRoot '..\src\frontend\finguard-web'
$env:AZURE_SIGNIN_URL = $Url
$env:AZURE_SIGNIN_HEADLESS = '0'

Push-Location $web
try {
    # First time on this machine: pnpm exec playwright install chromium
    pnpm exec playwright test --config e2e-azure/playwright.config.ts screenshots.azure.ts
    $exitCode = $LASTEXITCODE
}
finally {
    Pop-Location
    Remove-Item Env:AZURE_SIGNIN_URL, Env:AZURE_SIGNIN_HEADLESS -ErrorAction SilentlyContinue
}

if ($exitCode -eq 0) { Write-Host 'Done: docs/images updated. Review and commit them.' -ForegroundColor Green }
else { Write-Host 'Screenshots: FAIL (see the step above); no image was committed.' -ForegroundColor Red }
exit $exitCode
