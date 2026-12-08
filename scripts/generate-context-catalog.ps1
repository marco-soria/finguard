#!/usr/bin/env pwsh
# Generates a DRAFT of the precomputed AI context catalog (ADR-0023, docs/runbooks/context-catalog.md). Developer machine
# only; CI never runs it. Calls any OpenAI-compatible chat endpoint:
#   CONTEXT_CATALOG_ENDPOINT  base URL ending in /v1 (default http://localhost:11434/v1, local Ollama)
#   CONTEXT_CATALOG_MODEL     model name (default llama3.2:3b; a larger model writes better paragraphs)
#   CONTEXT_CATALOG_API_KEY   optional bearer key for a hosted endpoint; read from the environment only, never written
# -KeepExisting keeps the entries already in the file and generates only the missing keys.
[CmdletBinding()]
param([switch]$KeepExisting)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Split-Path -Parent $PSScriptRoot
$catalog = Join-Path $root 'src/backend/Modules/Advisory/FinGuard.Advisory/Features/Refinement/context-catalog.json'
$arguments = @($catalog)
if ($KeepExisting) { $arguments += '--keep-existing' }

dotnet run --file (Join-Path $PSScriptRoot 'context-catalog/generate.cs') -- @arguments
if ($LASTEXITCODE -ne 0) { throw "Catalog generation failed with exit code $LASTEXITCODE." }
Write-Host 'Draft written. Review every paragraph, set reviewedOn, then run the tests (runbook).'
