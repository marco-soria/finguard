#!/usr/bin/env pwsh
#Requires -Version 7.0
<#
.SYNOPSIS
    Checks for check-vulnerable-packages.ps1 (D-515): pwsh scripts/check-vulnerable-packages.test.ps1 (exit 1 on a
    failure). Uses sample `dotnet list package --vulnerable --format json` outputs; never calls dotnet or NuGet.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script = Join-Path $PSScriptRoot 'check-vulnerable-packages.ps1'
$dir = Join-Path ([IO.Path]::GetTempPath()) "finguard-vuln-test-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $dir | Out-Null
$failed = 0

$high = 'https://github.com/advisories/GHSA-high-0000-0001'
$moderate = 'https://github.com/advisories/GHSA-mode-0000-0002'
$props = Join-Path $dir 'Directory.Build.props'
Set-Content -Path $props -Value "<Project><ItemGroup><NuGetAuditSuppress Include=`"$high`" /></ItemGroup></Project>"
$emptyProps = Join-Path $dir 'Empty.Build.props'
Set-Content -Path $emptyProps -Value '<Project><PropertyGroup><NuGetAudit>true</NuGetAudit></PropertyGroup></Project>'

function Report([object[]] $vulnerabilities) {
    $packages = @($vulnerabilities | ForEach-Object -Begin { $i = 0 } -Process {
        $i++; @{ id = "Pkg$i"; resolvedVersion = '1.0.0'; vulnerabilities = @(@{ severity = $_[0]; advisoryurl = $_[1] }) }
    })
    $project = if ($packages) {
        @{ path = '/repo/src/App/App.csproj'; frameworks = @(@{ framework = 'net10.0'; transitivePackages = $packages }) }
    } else { @{ path = '/repo/src/App/App.csproj' } }
    @{ version = 1; parameters = '--vulnerable --include-transitive'; projects = @($project) } | ConvertTo-Json -Depth 10
}

function Case([string] $label, [string] $json, [string] $buildProps, [int] $expected, [string] $mustContain) {
    $path = Join-Path $dir "$([guid]::NewGuid().ToString('N')).json"
    Set-Content -Path $path -Value $json
    $output = (& pwsh -NoProfile -File $script -JsonPath $path -BuildProps $buildProps 2>&1) -join "`n"
    $ok = $LASTEXITCODE -eq $expected -and $output.Contains($mustContain)
    if ($ok) { Write-Host "ok: $label" } else { Write-Host "FAIL: $label (exit $LASTEXITCODE)`n$output"; $script:failed = 1 }
}

try {
    $env:GITHUB_STEP_SUMMARY = $null
    Case 'one High fails' (Report @(, @('High', $high))) $emptyProps 1 "ERROR: Pkg1 1.0.0 (High, $high)"
    Case 'one Critical fails' (Report @(, @('Critical', $high))) $emptyProps 1 'ERROR: Pkg1'
    Case 'one Moderate passes with a warning' (Report @(, @('Moderate', $moderate))) $emptyProps 0 "warning: Pkg1 1.0.0 (Moderate, $moderate)"
    Case 'a suppressed High passes' (Report @(, @('High', $high))) $props 0 'suppressed (NuGetAuditSuppress): Pkg1'
    Case 'suppression is per advisory' (Report @(@('High', $high), @('High', "$high-other"))) $props 1 '1 High or Critical'
    Case 'no vulnerable packages passes' (Report @()) $emptyProps 0 'PASS: no High or Critical advisories.'
    Case 'output that is not JSON fails closed' 'error: Unable to load the service index for source' $emptyProps 1 'Failing closed'
    Case 'reported problems fail closed' '{"version":1,"problems":[{"text":"Unable to load vulnerability data","level":"error"}],"projects":[]}' $emptyProps 1 'Unable to load vulnerability data'
} finally {
    Remove-Item -Recurse -Force -Path $dir
}
exit $failed
