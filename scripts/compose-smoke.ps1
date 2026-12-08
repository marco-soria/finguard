#!/usr/bin/env pwsh
# Compose smoke test (ADR-0022): builds both images, starts deploy/compose/docker-compose.yaml with compose.local.yml
# (PostgreSQL 18 in tmpfs) and checks the entry container from the host. Always ends with `docker compose down`, without
# -v: the stack creates no volume. Runs on Windows and on Linux CI runners. Placeholder Entra ids only.
# images.yml passes -ApiImage, -WebImage and -Sha: it smoke-tests the exact images it then publishes (D-482).
[CmdletBinding()]
param(
    # Reuse finguard-api:smoke and finguard-web:smoke from an earlier run.
    [switch] $SkipBuild,
    [int] $WebPort = 18080,
    # The commit SHA baked into the images and expected from both version endpoints (D-481); "dev" for local builds.
    [ValidatePattern('^([0-9a-f]{40}|dev)$')]
    [string] $Sha = 'dev',
    # Existing local images to test instead of building (both or neither).
    [string] $ApiImage,
    [string] $WebImage
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Split-Path -Parent $PSScriptRoot
$compose = Join-Path $root 'deploy/compose'
$project = 'finguard-smoke'
$base = "http://localhost:$WebPort"
$webClientId = '00000000-0000-4000-8000-0000000000b1'
$failures = [System.Collections.Generic.List[string]]::new()

function Invoke-Native([string] $what, [scriptblock] $command) {
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what failed with exit code $LASTEXITCODE." }
}

function Check([string] $name, [bool] $passed, [string] $detail = '') {
    if ($passed) { Write-Host "PASS $name" } else { Write-Host "FAIL $name $detail"; $failures.Add($name) }
}

# One request; never throws on 4xx/5xx. The status, headers and body as text.
function Get-Url([string] $path, [hashtable] $headers = @{}) {
    $response = Invoke-WebRequest -Uri "$base$path" -Headers $headers -SkipHttpErrorCheck -TimeoutSec 15
    return $response
}

if ([bool]$ApiImage -ne [bool]$WebImage) { throw 'Pass both -ApiImage and -WebImage, or neither.' }
$given = [bool]$ApiImage
if (-not $given) {
    $ApiImage = 'finguard-api:smoke'
    $WebImage = 'finguard-web:smoke'
}
if (-not $given -and -not $SkipBuild) {
    Invoke-Native 'web image build' {
        docker build --build-arg "FINGUARD_SHA=$Sha" --tag $WebImage (Join-Path $root 'src/frontend/finguard-web')
    }
    Invoke-Native 'api image build' {
        dotnet publish (Join-Path $root 'src/backend/FinGuard.Api/FinGuard.Api.csproj') -c Release -t:PublishContainer `
            -p:ContainerRuntimeIdentifier=linux-x64 -p:ContainerImageTags=smoke "-p:FinGuardSha=$Sha"
    }
}

# Smoke-only override: three anonymous requests per minute (the version check uses one), so the fourth shows which
# client address the api saw.
$override = Join-Path ([System.IO.Path]::GetTempPath()) "finguard-smoke-$([guid]::NewGuid().ToString('N')).yml"
Set-Content -Path $override -Value @"
services:
  api:
    environment:
      RateLimiting__AnonymousPerMinute: "3"
"@

$password = [guid]::NewGuid().ToString('N')
$variables = @{
    API_IMAGE                     = $ApiImage
    WEB_IMAGE                     = $WebImage
    WEB_PORT                      = "$WebPort"
    LOCAL_POSTGRES_PASSWORD       = $password
    FINGUARD_DB_CONNECTION_STRING = "Host=postgres;Database=finguard;Username=finguard;Password=$password"
    ENTRA_TENANT_ID               = '00000000-0000-4000-8000-0000000000e1'
    ENTRA_TENANT_SUBDOMAIN        = 'example'
    ENTRA_API_CLIENT_ID           = '00000000-0000-4000-8000-0000000000a1'
    ENTRA_WEB_CLIENT_ID           = $webClientId
    TRUSTED_PROXY_CIDR            = ''
}
$saved = @{}
foreach ($key in $variables.Keys) {
    $saved[$key] = [Environment]::GetEnvironmentVariable($key)
    [Environment]::SetEnvironmentVariable($key, $variables[$key])
}

$files = @('-f', (Join-Path $compose 'docker-compose.yaml'), '-f', (Join-Path $compose 'compose.local.yml'), '-f', $override)
$stackDown = $false
try {
    Invoke-Native 'docker compose up' { docker compose --project-name $project @files up --detach }

    # The api applies its migrations at start; /health through the entry container answers once it is ready.
    $health = $null
    foreach ($attempt in 1..60) {
        try { $health = Get-Url '/health' } catch { $health = $null }
        if ($health -and $health.StatusCode -eq 200) { break }
        Start-Sleep -Seconds 2
    }
    Check 'GET /health through web is 200' ($health -and $health.StatusCode -eq 200)

    $index = Get-Url '/'
    $csp = [string]$index.Headers['Content-Security-Policy']
    Check 'GET / serves the SPA' ($index.StatusCode -eq 200 -and $index.Content -match '<app-root')
    Check 'GET / has the CSP header' ($csp -match "frame-ancestors 'none'" -and $csp -match "connect-src 'self' https://\*\.ciamlogin\.com;")

    # Release verification (D-481): both version endpoints and both image labels carry the build's SHA.
    $webVersion = Get-Url '/version.json'
    Check "GET /version.json is $Sha, no-store" (
        $webVersion.StatusCode -eq 200 -and ($webVersion.Content | ConvertFrom-Json).sha -ceq $Sha -and
        [string]$webVersion.Headers['Cache-Control'] -eq 'no-store') "($($webVersion.StatusCode))"
    $apiVersion = Get-Url '/api/v1/version'
    Check "GET /api/v1/version is $Sha, no-store" (
        $apiVersion.StatusCode -eq 200 -and ($apiVersion.Content | ConvertFrom-Json).sha -ceq $Sha -and
        [string]$apiVersion.Headers['Cache-Control'] -eq 'no-store') "($($apiVersion.StatusCode))"
    foreach ($image in $ApiImage, $WebImage) {
        $revision = docker image inspect --format '{{ index .Config.Labels "org.opencontainers.image.revision" }}' $image
        Check "$image has revision label $Sha" ($LASTEXITCODE -eq 0 -and $revision -ceq $Sha) "($revision)"
    }

    $route = Get-Url '/submissions/some-client-route'
    Check 'A client-side route falls back to index.html' ($route.StatusCode -eq 200 -and $route.Content -match '<app-root')

    $config = (Get-Url '/runtime-config.json').Content | ConvertFrom-Json
    Check 'runtime-config.json reflects the environment' (
        $config.apiBaseUrl -eq '' -and $config.auth.mode -eq 'entra' -and $config.auth.clientId -eq $webClientId -and
        $config.auth.authority -eq 'https://example.ciamlogin.com/00000000-0000-4000-8000-0000000000e1' -and
        $config.auth.apiScope -eq 'api://00000000-0000-4000-8000-0000000000a1/access_as_user')

    # Anonymous limit 3 per minute, one already used by /api/v1/version. With TRUSTED_PROXY_CIDR empty the entry
    # container replaces X-Forwarded-For with the TCP peer, so different spoofed values still share one partition: the
    # third request here is 429 (R-69).
    $first = Get-Url '/api/v1/tenancy/me'
    Check 'Anonymous protected endpoint is 401' ($first.StatusCode -eq 401) "($($first.StatusCode))"
    $second = Get-Url '/api/v1/tenancy/me' @{ 'X-Forwarded-For' = '203.0.113.10' }
    $third = Get-Url '/api/v1/tenancy/me' @{ 'X-Forwarded-For' = '203.0.113.20' }
    Check 'A spoofed X-Forwarded-For does not change the client address' (
        $second.StatusCode -eq 401 -and $third.StatusCode -eq 429) "($($second.StatusCode), $($third.StatusCode))"

    # Precomputed AI context (ADR-0023): the smoke cannot sign in (Entra), so it checks the provider the api started
    # with: the embedded catalog, complete and with nothing dropped. No model runs in Compose.
    $apiLogs = (docker compose --project-name $project @files logs --no-color api) -join "`n"
    Check 'The api serves AI context from the complete catalog' (
        $apiLogs -match 'Advisory context provider catalog: version \S+, 50 entries, 0 dropped')

    # Memory budget of the contract's row 12: informational, no threshold yet.
    $apiContainer = docker compose --project-name $project @files ps --quiet api
    docker stats --no-stream --format 'table {{.Name}}\t{{.MemUsage}}\t{{.CPUPerc}}' $apiContainer
}
finally {
    if ($failures.Count -gt 0 -or $LASTEXITCODE -ne 0) {
        docker compose --project-name $project @files logs --no-color --tail 80
    }

    docker compose --project-name $project @files down --remove-orphans
    $stackDown = $LASTEXITCODE -eq 0
    Write-Host "compose stack down: $(if ($stackDown) { 'yes' } else { 'NO' })"
    Remove-Item -Force $override -ErrorAction SilentlyContinue
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key]) }
}

if ($failures.Count -gt 0) { throw "Compose smoke failed: $($failures -join '; ')." }
if (-not $stackDown) { throw 'docker compose down failed.' }
Write-Host 'Compose smoke passed.'
