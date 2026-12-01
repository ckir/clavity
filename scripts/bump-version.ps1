#!/usr/bin/env pwsh
<#
 Copyright (c) 2026 Costas Kirgoussios

 This software is licensed under the PolyForm Noncommercial License 1.0.0.
 You may obtain a copy of the License at:
 https://polyformproject.org/licenses/noncommercial/1.0.0/
#>

<#
.SYNOPSIS
  Write every version source for one clavity member to <Version>, then self-verify with
  check-versions.ps1. Idempotent: re-running with the same version is a no-op.

.PARAMETER Member
  dotnet | classic | agy-autotrain | commonmemory | review-relay

.PARAMETER Version
  Target semver, e.g. 0.1.3

.NOTES
  The -Channel parameter (ghidrust binary|plugin) was removed 2026-09-14 when ghidrust was fully retired
  from this monorepo — no remaining member is multi-channel.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)]
    [ValidateSet('dotnet', 'classic', 'agy-autotrain', 'commonmemory', 'review-relay')]
    [string]$Member,

    [Parameter(Mandatory, Position = 1)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

function Die([string]$m) { Write-Host "bump-version: $m" -ForegroundColor Red; exit 1 }

function Set-IssVersion([string]$relPath) {
    $p = Join-Path $RepoRoot $relPath
    $c = Get-Content -Raw $p
    # -cnotmatch (case-sensitive) mirrors the case-sensitive [regex]::Replace below, so the guard fires
    # exactly when the replace would no-op — closing the silent-no-op + false-success-line gap.
    if ($c -cnotmatch '#define AppVersion "[^"]+"') { Die "no '#define AppVersion' line in $relPath" }
    $new = [regex]::Replace($c, '(#define AppVersion ")[^"]+(")', "`${1}$Version`${2}")
    if ($new -ne $c) { Set-Content -LiteralPath $p -Value $new -NoNewline }
    Write-Host "  iss  $relPath -> $Version"
}

function Set-JsonVersion([string]$relPath) {
    $p = Join-Path $RepoRoot $relPath
    # RAW first-match replace preserves EOL + trailing-newline byte-for-byte. The version files are LF
    # with core.autocrlf=true; a Get-Content/Set-Content line-rejoin would flip them to CRLF on every
    # bump (churn + CRLF-parity test breakage). Targets the first (top-level) "version" in the file.
    $c = Get-Content -Raw $p
    $rx = [regex]'(?m)^(\s*"version"\s*:\s*")[^"]+(")'
    if (-not $rx.IsMatch($c)) { Die "no top-level 'version' line in $relPath" }
    $new = $rx.Replace($c, "`${1}$Version`${2}", 1)
    if ($new -ne $c) { Set-Content -LiteralPath $p -Value $new -NoNewline }
    Write-Host "  json $relPath -> $Version"
}

function Set-McpJsonVersion([string]$relPath) {
    # Issue #156: the plugin's MCP server runs from an immutable per-version directory, so .mcp.json names the version in its
    # command (${CLAUDE_PLUGIN_DATA}/versions/<VER>/clavity-ls.exe). RAW replace of that one path segment, byte-preserving.
    $p = Join-Path $RepoRoot $relPath
    $c = Get-Content -Raw $p
    $rx = [regex]'(/versions/)\d+\.\d+\.\d+(/clavity-ls\.exe)'
    if (-not $rx.IsMatch($c)) { Die "no '/versions/<x.y.z>/clavity-ls.exe' command in $relPath" }
    # Exactly one: a second occurrence (another member naming a version) would otherwise be silently left behind.
    if ($rx.Matches($c).Count -ne 1) { Die "$relPath names a /versions/<x.y.z>/clavity-ls.exe path $($rx.Matches($c).Count) times; expected exactly one" }
    $new = $rx.Replace($c, "`${1}$Version`${2}", 1)
    if ($new -ne $c) { Set-Content -LiteralPath $p -Value $new -NoNewline }
    Write-Host "  mcp  $relPath -> $Version"
}

function Set-PyprojectVersion([string]$relPath) {
    $p = Join-Path $RepoRoot $relPath
    # RAW first-match replace preserves EOL (see Set-JsonVersion). [project] is the first table and its
    # version is the first line-anchored `version = "..."`; the writer self-verifies via check-versions
    # (which section-scopes the read), so a wrong-line write would fail the post-bump gate.
    $c = Get-Content -Raw $p
    $rx = [regex]'(?m)^(version\s*=\s*")[^"]+(")'
    if (-not $rx.IsMatch($c)) { Die "no [project] version line in $relPath" }
    $new = $rx.Replace($c, "`${1}$Version`${2}", 1)
    if ($new -ne $c) { Set-Content -LiteralPath $p -Value $new -NoNewline }
    Write-Host "  toml $relPath [project] -> $Version"
}

function Invoke-CargoSetVersion([string]$crateDirRel) {
    if (-not (Get-Command cargo -ErrorAction SilentlyContinue)) { Die "cargo not found on PATH" }
    if (-not (cargo set-version --help 2>$null)) { Die "cargo-edit not installed (cargo install cargo-edit --locked)" }
    Push-Location (Join-Path $RepoRoot $crateDirRel)
    try {
        # A single-package manifest (clavity-classic) has a current package, so no --workspace is needed.
        & cargo set-version $Version
        if ($LASTEXITCODE -ne 0) { Die "cargo set-version failed in $crateDirRel" }
    } finally { Pop-Location }
    Write-Host "  cargo set-version $Version ($crateDirRel) [Cargo.toml + Cargo.lock]"
}

function Invoke-UvLock([string]$bridgeDirRel) {
    if (-not (Get-Command uv -ErrorAction SilentlyContinue)) { Die "uv not found on PATH" }
    Push-Location (Join-Path $RepoRoot $bridgeDirRel)
    try { & uv lock; if ($LASTEXITCODE -ne 0) { Die "uv lock failed in $bridgeDirRel" } }
    finally { Pop-Location }
    Write-Host "  uv lock ($bridgeDirRel) [uv.lock]"
}

Write-Host "bump-version: $Member -> $Version"

switch ($Member) {
    'dotnet' {
        # Inno-retired (2026-09-14): version truth is plugin.json only (no .iss).
        Set-JsonVersion 'clavity-dotnet/plugin/plugin.json'
        Set-JsonVersion 'clavity-dotnet/plugin/.claude-plugin/plugin.json'
        Set-McpJsonVersion 'clavity-dotnet/plugin/.mcp.json'
    }
    'classic' {
        Invoke-CargoSetVersion 'clavity-classic'
        Set-PyprojectVersion   'clavity-classic/agy-mcp-bridge/pyproject.toml'
        Invoke-UvLock          'clavity-classic/agy-mcp-bridge'
        Set-IssVersion  'clavity-classic/installer/clavity-classic.iss'
        Set-JsonVersion 'clavity-classic/plugin/plugin.json'
        Set-JsonVersion 'clavity-classic/plugin/.claude-plugin/plugin.json'
    }
    'agy-autotrain' {
        # Inno-retired (2026-09-14): version truth is plugin.json only (no .iss).
        Set-JsonVersion 'agy-autotrain/plugin.json'
        Set-JsonVersion 'agy-autotrain/.claude-plugin/plugin.json'
    }
    'commonmemory' {
        # Inno-retired (2026-09-14): version truth is plugin.json only (no .iss).
        Set-JsonVersion 'commonmemory/plugin.json'
        Set-JsonVersion 'commonmemory/.claude-plugin/plugin.json'
    }
    'review-relay' {
        Set-JsonVersion 'review-relay/plugin.json'
        Set-JsonVersion 'review-relay/.claude-plugin/plugin.json'
        Set-JsonVersion 'review-relay/extension/aisavedev/manifest.json'
    }
    # ghidrust fully retired 2026-09-14 (superseded by re-ghidra-mcp-cc in ckir/aiplugins) — case removed.
}

Write-Host "bump-version: self-verifying with check-versions.ps1 ..."
& (Join-Path $PSScriptRoot 'check-versions.ps1') $Member
if ($LASTEXITCODE -ne 0) { Die "post-bump check-versions FAILED — sources not consistent" }
Write-Host "bump-version: done ($Member -> $Version)" -ForegroundColor Green
