#Requires -Version 7.0
<#
.SYNOPSIS
    Checks for dev-session.ps1 -DevAuth (D-446), run locally: pwsh scripts/dev-session.test.ps1 (exit 1 on a failure).

.DESCRIPTION
    Copies dev-session.ps1 into a throwaway git repository under the temp folder, so the real
    runtime-config.local.json is never moved. `aspire`, `docker` and `dotnet` are replaced by functions for the run,
    so nothing starts and nothing is stopped. Windows only, like the script (it reads processes through CIM).
    The AppHost side of the mechanism (a whitespace Entra:TenantId selects dev auth) is pinned by DevAuthSwitchTests.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Join-Path ([IO.Path]::GetTempPath()) "finguard-devauth-test-$([guid]::NewGuid().ToString('N'))"
$public = Join-Path $root 'src/frontend/finguard-web/public'
$config = Join-Path $public 'runtime-config.local.json'
$aside = "$config.devauth-bak"
$script = Join-Path $root 'scripts/dev-session.ps1'
$content = '{ "auth": { "mode": "entra" } }'
$failed = 0
$sleeper = $null

function Check([bool] $condition, [string] $label) {
    if ($condition) { Write-Host "ok: $label" } else { Write-Host "FAIL: $label"; $script:failed = 1 }
}

function Reset-Config {
    Remove-Item $aside -ErrorAction SilentlyContinue
    Set-Content -LiteralPath $config -Value $content -NoNewline
}

function Invoke-Session([hashtable] $arguments) {
    try { & $script @arguments *> $null; $true } catch { Write-Host "  ($($arguments.Keys -join ' '): $_)"; $false }
}

# Fakes: global functions win over aspire.exe, docker.exe and dotnet.exe inside the copied script.
function global:aspire {
    $global:FakeSeenTenantId = $env:Entra__TenantId
    $global:LASTEXITCODE = 0
    switch ($args[0]) {
        'start' {
            switch ($global:FakeAspireMode) {
                'exit' { $global:LASTEXITCODE = 1; 'aspire failed' }
                'throw' { throw 'forced failure' }
                default { @{ appHostPid = $global:FakeAppHostPid; dashboardUrl = 'http://fake'; appHostPath = 'fake' } | ConvertTo-Json }
            }
        }
        'ps' { '[]' }
    }
}
function global:docker { $global:LASTEXITCODE = 0 }
function global:dotnet { $global:LASTEXITCODE = 0 }

$previousTenantId = $env:Entra__TenantId
try {
    New-Item -ItemType Directory -Path $public, (Split-Path $script) -Force | Out-Null
    Copy-Item (Join-Path $PSScriptRoot 'dev-session.ps1') $script
    git -C $root init --quiet
    Invoke-Session @{ Snapshot = $true } | Out-Null

    foreach ($mode in 'exit', 'throw') {
        Reset-Config
        $env:Entra__TenantId = 'owner-value'
        $global:FakeAspireMode = $mode
        $global:FakeSeenTenantId = $null
        $ok = Invoke-Session @{ StartAspire = $true; DevAuth = $true }
        Check (-not $ok) "forced failure ($mode): -StartAspire -DevAuth fails"
        Check ($global:FakeSeenTenantId -eq ' ') "forced failure ($mode): aspire start saw Entra__TenantId = ' ' (saw '$global:FakeSeenTenantId')"
        Check ((Test-Path $config) -and -not (Test-Path $aside)) "forced failure ($mode): runtime-config.local.json restored"
        Check ((Get-Content -LiteralPath $config -Raw) -eq $content) "forced failure ($mode): content unchanged"
        Check ($env:Entra__TenantId -eq 'owner-value') "forced failure ($mode): the session's Entra__TenantId is back"
    }

    # Success: the file stays aside while the (fake) AppHost runs; -Stop puts it back.
    Reset-Config
    Remove-Item Env:Entra__TenantId -ErrorAction SilentlyContinue
    $sleeper = Start-Process pwsh -ArgumentList '-NoProfile', '-Command', 'Start-Sleep 120' -PassThru -WindowStyle Hidden
    $global:FakeAppHostPid = $sleeper.Id
    $global:FakeAspireMode = 'ok'
    $ok = Invoke-Session @{ StartAspire = $true; DevAuth = $true }
    Check $ok 'start: -StartAspire -DevAuth succeeds'
    Check ((Test-Path $aside) -and -not (Test-Path $config)) 'start: runtime-config.local.json moved aside'
    Check ($null -eq $env:Entra__TenantId) 'start: Entra__TenantId not left in the session'
    $agentFile = Join-Path $root '.git/finguard-agent-processes.txt'
    Check ((Get-Content $agentFile -Raw) -match 'devauth=True') 'start: agent file records devauth=True'

    $ok = Invoke-Session @{ StartAspire = $true; DevAuth = $true }
    Check (-not $ok) 'second start: refused while a -DevAuth run is recorded'
    Check ((Test-Path $aside) -and -not (Test-Path $config)) 'second start: leaves the moved file alone'

    Stop-Process -Id $sleeper.Id -Force   # the fake AppHost exits, as after `aspire stop`
    $ok = Invoke-Session @{ Stop = $true }
    Check $ok 'stop: -Stop succeeds'
    Check ((Test-Path $config) -and -not (Test-Path $aside)) 'stop: runtime-config.local.json restored'
    Check ((Get-Content -LiteralPath $config -Raw) -eq $content) 'stop: content unchanged'

    # A machine without a local Entra config: -DevAuth moves nothing.
    Remove-Item $config
    $sleeper = Start-Process pwsh -ArgumentList '-NoProfile', '-Command', 'Start-Sleep 120' -PassThru -WindowStyle Hidden
    $global:FakeAppHostPid = $sleeper.Id
    $ok = Invoke-Session @{ StartAspire = $true; DevAuth = $true }
    Check ($ok -and -not (Test-Path $aside) -and -not (Test-Path $config)) 'no local config: nothing moved'
}
finally {
    if ($sleeper) { Stop-Process -Id $sleeper.Id -Force -ErrorAction SilentlyContinue }
    if ($null -eq $previousTenantId) { Remove-Item Env:Entra__TenantId -ErrorAction SilentlyContinue }
    else { $env:Entra__TenantId = $previousTenantId }
    Remove-Item Function:\aspire, Function:\docker, Function:\dotnet -ErrorAction SilentlyContinue
    Remove-Variable FakeAspireMode, FakeSeenTenantId, FakeAppHostPid -Scope Global -ErrorAction SilentlyContinue
    Remove-Item $root -Recurse -Force -ErrorAction SilentlyContinue
}
exit $failed
