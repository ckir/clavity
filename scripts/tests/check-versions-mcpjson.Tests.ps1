<#
 Copyright (c) 2026 Costas Kirgoussios

 This software is licensed under the PolyForm Noncommercial License 1.0.0.
 You may obtain a copy of the License at:
 https://polyformproject.org/licenses/noncommercial/1.0.0/
#>

# scripts/tests/check-versions-mcpjson.Tests.ps1
#
# Issue #156: clavity-dotnet/plugin/.mcp.json names the plugin version in its command
# (${CLAUDE_PLUGIN_DATA}/versions/<VER>/clavity-ls.exe) so a running MCP server is never started from a file a later install rewrites.
# If that version drifts from plugin.json the session starts a binary the hook did not install. These rows run the REAL
# check-versions.ps1 and bump-version.ps1 against a throwaway copy of the files they read, and assert exit codes: a gate pinned by what
# its source says is a gate nobody has run.
BeforeAll {
    . (Join-Path $PSScriptRoot 'TestTemp.ps1')
    $script:Scripts = Join-Path (Split-Path -Parent $PSScriptRoot) '.'

    function New-Tree {
        $root = New-TestTempPath 'cvm'
        New-Item -ItemType Directory -Force -Path (Join-Path $root 'scripts'), (Join-Path $root 'clavity-dotnet/plugin/.claude-plugin') | Out-Null
        foreach ($f in 'check-versions.ps1', 'bump-version.ps1') { Copy-Item -LiteralPath (Join-Path $script:Scripts $f) -Destination (Join-Path $root 'scripts') }
        $pj = "{`n  `"name`": `"clavity`",`n  `"version`": `"0.21.0`"`n}`n"
        [IO.File]::WriteAllText((Join-Path $root 'clavity-dotnet/plugin/plugin.json'), $pj)
        [IO.File]::WriteAllText((Join-Path $root 'clavity-dotnet/plugin/.claude-plugin/plugin.json'), $pj)
        Set-Mcp $root '${CLAUDE_PLUGIN_DATA}/versions/0.21.0/clavity-ls.exe'
        return $root
    }
    function Set-Mcp([string]$Root, [string]$Command) {
        $json = [ordered]@{ mcpServers = [ordered]@{ 'clavity-ls' = [ordered]@{ command = $Command; args = @('--mcp'); env = [ordered]@{ CLAUDE_PLUGIN_ROOT = '${CLAUDE_PLUGIN_ROOT}' } } } } | ConvertTo-Json -Depth 6
        [IO.File]::WriteAllText((Join-Path $Root 'clavity-dotnet/plugin/.mcp.json'), $json + "`n")
    }
    function Invoke-Script([string]$Root, [string]$Name, [string[]]$Arguments) {
        $out = & pwsh -NoProfile -File (Join-Path $Root "scripts/$Name") @Arguments 2>&1 | Out-String
        return [pscustomobject]@{ Exit = $LASTEXITCODE; Out = $out }
    }
}

Describe 'check-versions.ps1 reads the version out of .mcp.json (issue #156)' {
    It 'passes when .mcp.json, plugin.json and .claude-plugin/plugin.json agree' {
        $r = New-Tree
        try { $res = Invoke-Script $r 'check-versions.ps1' @('dotnet'); $res.Exit | Should -Be 0 -Because $res.Out; $res.Out | Should -Match '0\.21\.0' }
        finally { Remove-TestPath $r }
    }
    It 'FAILS, naming .mcp.json, when its version differs from plugin.json' {
        $r = New-Tree
        try {
            Set-Mcp $r '${CLAUDE_PLUGIN_DATA}/versions/0.20.1/clavity-ls.exe'
            $res = Invoke-Script $r 'check-versions.ps1' @('dotnet')
            $res.Exit | Should -Not -Be 0
            $res.Out | Should -Match '\.mcp\.json'
        } finally { Remove-TestPath $r }
    }
    It 'FAILS on a .mcp.json that is not valid JSON, even when it still contains a matching path' {
        $r = New-Tree
        try {
            [IO.File]::WriteAllText((Join-Path $r 'clavity-dotnet/plugin/.mcp.json'), '{ BROKEN "command": "${CLAUDE_PLUGIN_DATA}/versions/0.21.0/clavity-ls.exe"')
            $res = Invoke-Script $r 'check-versions.ps1' @('dotnet')
            $res.Exit | Should -Not -Be 0
            $res.Out | Should -Match 'malformed JSON'
        } finally { Remove-TestPath $r }
    }
    It 'FAILS when the command does not start with ${CLAUDE_PLUGIN_DATA} (the hook installs under the data directory, not the plugin root)' {
        $r = New-Tree
        try {
            Set-Mcp $r '${CLAUDE_PLUGIN_ROOT}/versions/0.21.0/clavity-ls.exe'
            $res = Invoke-Script $r 'check-versions.ps1' @('dotnet')
            $res.Exit | Should -Not -Be 0
            # The exit code alone passed while the failure message itself threw ("The variable '$CLAUDE_PLUGIN_DATA' cannot be retrieved"): assert the message.
            $res.Out | Should -Match 'must be \$\{CLAUDE_PLUGIN_DATA\}/versions/<x\.y\.z>/clavity-ls\.exe'
            $res.Out | Should -Not -Match 'cannot be retrieved'
        } finally { Remove-TestPath $r }
    }
    It 'FAILS when the version path is in another member and the command names none' {
        $r = New-Tree
        try {
            Set-Mcp $r '${CLAUDE_PLUGIN_DATA}/bin/clavity-ls.exe'
            $p = Join-Path $r 'clavity-dotnet/plugin/.mcp.json'
            [IO.File]::WriteAllText($p, ((Get-Content -Raw $p) -replace '"CLAUDE_PLUGIN_ROOT"', '"NOTE": "/versions/0.21.0/clavity-ls.exe", "CLAUDE_PLUGIN_ROOT"'))
            $res = Invoke-Script $r 'check-versions.ps1' @('dotnet')
            $res.Exit | Should -Not -Be 0
            $res.Out | Should -Match 'must be'
            $res.Out | Should -Not -Match 'cannot be retrieved'
        } finally { Remove-TestPath $r }
    }
    It 'FAILS on a command that carries text before or after an otherwise valid versioned path (the match is anchored at both ends)' {
        # The valid shape is the only thing the other rows feed it. A prefix ("env ...") or a suffix ("... --mcp", flags that belong
        # in args) around the SAME valid path is the near-miss an unanchored pattern would accept.
        foreach ($cmd in 'env ${CLAUDE_PLUGIN_DATA}/versions/0.21.0/clavity-ls.exe', '${CLAUDE_PLUGIN_DATA}/versions/0.21.0/clavity-ls.exe --mcp') {
            $r = New-Tree
            try {
                Set-Mcp $r $cmd
                $res = Invoke-Script $r 'check-versions.ps1' @('dotnet')
                $res.Exit | Should -Not -Be 0 -Because "a command of '$cmd' is not a path the hook installed"
                $res.Out | Should -Match 'must be'
            } finally { Remove-TestPath $r }
        }
    }
    It '-Coverage flags a tracked .mcp.json that names a versioned clavity-ls path but is not registered, and ignores one that names none' {
        # Line-186's candidate test is what makes a SECOND version-bearing .mcp.json a failure instead of silent drift at the next
        # release. Deleting it made every .mcp.json a non-candidate, and the real tree (all registered) still passed -Coverage.
        $r = New-Tree
        try {
            & git -C $r init -q 2>&1 | Out-Null
            $extra = Join-Path $r 'clavity-dotnet/extra'
            New-Item -ItemType Directory -Force -Path $extra | Out-Null
            $extraMcp = Join-Path $extra '.mcp.json'
            [IO.File]::WriteAllText($extraMcp, '{ "mcpServers": { "x": { "command": "${CLAUDE_PLUGIN_DATA}/versions/0.21.0/clavity-ls.exe" } } }' + "`n")
            & git -C $r add -A 2>&1 | Out-Null
            $res = Invoke-Script $r 'check-versions.ps1' @('dotnet', '-Coverage')
            $res.Exit | Should -Not -Be 0 -Because $res.Out
            $res.Out | Should -Match 'clavity-dotnet/extra/\.mcp\.json'
            # The distractor: the same file name, naming no versioned path, is not a version-bearing file.
            [IO.File]::WriteAllText($extraMcp, '{ "mcpServers": { "x": { "command": "${CLAUDE_PLUGIN_DATA}/bin/clavity-ls.exe" } } }' + "`n")
            $res = Invoke-Script $r 'check-versions.ps1' @('dotnet', '-Coverage')
            $res.Exit | Should -Be 0 -Because $res.Out
        } finally { Remove-TestPath $r }
    }
}

Describe 'bump-version.ps1 stamps .mcp.json (issue #156)' {
    It 'moves plugin.json, .claude-plugin/plugin.json and the .mcp.json command to the new version together, changing nothing else' {
        $r = New-Tree
        try {
            $p = Join-Path $r 'clavity-dotnet/plugin/.mcp.json'
            $before = Get-Content -Raw $p
            $res = Invoke-Script $r 'bump-version.ps1' @('dotnet', '0.22.0')
            $res.Exit | Should -Be 0 -Because $res.Out
            (Get-Content -Raw $p) | Should -BeExactly ($before -replace '/versions/0\.21\.0/', '/versions/0.22.0/')
            (Invoke-Script $r 'check-versions.ps1' @('dotnet')).Exit | Should -Be 0
        } finally { Remove-TestPath $r }
    }
    It 'refuses a .mcp.json that names a versioned path more than once rather than leaving a second one behind' {
        $r = New-Tree
        try {
            $p = Join-Path $r 'clavity-dotnet/plugin/.mcp.json'
            [IO.File]::WriteAllText($p, ((Get-Content -Raw $p) -replace '"CLAUDE_PLUGIN_ROOT"', '"NOTE": "${CLAUDE_PLUGIN_DATA}/versions/0.21.0/clavity-ls.exe", "CLAUDE_PLUGIN_ROOT"'))
            $res = Invoke-Script $r 'bump-version.ps1' @('dotnet', '0.22.0')
            $res.Exit | Should -Not -Be 0
            $res.Out | Should -Match 'exactly one'
        } finally { Remove-TestPath $r }
    }
    It 'refuses a .mcp.json that names no versioned path' {
        $r = New-Tree
        try {
            Set-Mcp $r '${CLAUDE_PLUGIN_DATA}/bin/clavity-ls.exe'
            (Invoke-Script $r 'bump-version.ps1' @('dotnet', '0.22.0')).Exit | Should -Not -Be 0
        } finally { Remove-TestPath $r }
    }
}
