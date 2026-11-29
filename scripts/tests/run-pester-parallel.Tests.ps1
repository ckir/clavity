<#
 Copyright (c) 2026 Costas Kirgoussios

 This software is licensed under the PolyForm Noncommercial License 1.0.0.
 You may obtain a copy of the License at:
 https://polyformproject.org/licenses/noncommercial/1.0.0/
#>

# run-pester-parallel.ps1 runs each suite file in its OWN pwsh process, N at a time, and must be at least as strict
# as one Invoke-Pester over the same files. The strictness rows are the point: a container that fails DISCOVERY
# contributes 0 to FailedCount (the CI sweep documents this), so a naive "sum the failures" runner turns a broken
# suite file into a green gate.
BeforeAll {
    . (Join-Path $PSScriptRoot 'TestTemp.ps1')
    $script:Runner = Join-Path (Split-Path -Parent $PSScriptRoot) 'run-pester-parallel.ps1'
    $script:Work = New-TestTempPath -Prefix 'rpp'
    New-Item -ItemType Directory -Path $script:Work -Force | Out-Null

    function New-Suite([string]$Name, [string]$Body) {
        $p = Join-Path $script:Work "$Name.Tests.ps1"
        Set-Content -LiteralPath $p -Value $Body
        $p
    }
    function Invoke-Runner {
        param([string[]]$ExtraArgs)
        $out = & pwsh -NoProfile -File $script:Runner @ExtraArgs 2>&1 | Out-String
        [pscustomobject]@{ Exit = $LASTEXITCODE; Out = $out }
    }

    $script:Pass1 = New-Suite 'pass-one' "Describe 'p1' { It 'a' { 1 | Should -Be 1 }; It 'b' { 2 | Should -Be 2 } }"
    $script:Pass2 = New-Suite 'pass-two' "Describe 'p2' { It 'c' { 3 | Should -Be 3 } }"
    $script:Fail1 = New-Suite 'fail-one' "Describe 'f1' { It 'this-row-fails' { 1 | Should -Be 2 } }"
    # Discovery failure: a syntax error BEFORE any It, so Pester reports the container as Failed with ZERO failed tests.
    $script:Broken = New-Suite 'broken' "Describe 'bad' { It 'x' { 1 | Should -Be 1 } "
}
AfterAll { Remove-TestPath $script:Work }

Describe 'run-pester-parallel' {
    It 'exits 0 and reports the summed totals when every file passes' {
        $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Pass2", '-ThrottleLimit', '2')
        $r.Exit | Should -Be 0 -Because $r.Out
        $r.Out | Should -Match 'passed=3 failed=0'
    }

    # CI runs 46160149311 / 46166786925 / 46214478423: on a fresh Windows profile the first children raced to create HKCU\Software\Pester
    # (Pester's own check-then-create) and the loser's whole file failed. The parent now creates the root key before any child starts.
    # A scratch key stands in for the real one (-PesterRegistryRoot), so the row never touches Pester's own key.
    It 'pre-creates the Pester registry root before any child starts, and tolerates it already existing' {
        $key = 'Microsoft.PowerShell.Core\Registry::HKEY_CURRENT_USER\Software\ClavityRppTest-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
        try {
            # Off Windows there is no registry provider: the parameter must still be accepted and ignored (this half has no skip, so
            # no per-OS skip-inventory row). On Windows the key must NOT exist before the run and MUST exist after it.
            if ($IsWindows) { Test-Path -Path $key | Should -BeFalse }
            $r = Invoke-Runner -ExtraArgs @('-Files', $script:Pass1, '-PesterRegistryRoot', $key)
            $r.Exit | Should -Be 0 -Because $r.Out
            if ($IsWindows) { Test-Path -Path $key -PathType Container | Should -BeTrue -Because 'the parent must create the root before spawning children' }
            $again = Invoke-Runner -ExtraArgs @('-Files', $script:Pass1, '-PesterRegistryRoot', $key)
            $again.Exit | Should -Be 0 -Because $again.Out
        }
        finally { if ($IsWindows) { Remove-Item -Path $key -Recurse -Force -ErrorAction SilentlyContinue } }
    }

    It 'exits 1 and names the failing test when one file has a failing row' {
        $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Fail1", '-ThrottleLimit', '2')
        $r.Exit | Should -Be 1 -Because $r.Out
        $r.Out | Should -Match 'this-row-fails'
        $r.Out | Should -Match 'passed=2 failed=1'
    }

    It 'exits 1 for a container that fails DISCOVERY even though it counts zero failed tests' {
        $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Broken", '-ThrottleLimit', '2')
        $r.Exit | Should -Be 1 -Because $r.Out
        $r.Out | Should -Match 'broken\.Tests\.ps1'
    }

    It 'exits 1 for a file that does not exist rather than silently shrinking the gate' {
        $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$(Join-Path $script:Work 'nope.Tests.ps1')", '-ThrottleLimit', '2')
        $r.Exit | Should -Be 1 -Because $r.Out
        $r.Out | Should -Match 'nope\.Tests\.ps1'
    }

    It 'exits 1 when handed no files at all (an empty gate is not a green gate)' {
        $jf = Join-Path $script:Work 'empty-justfile'
        Set-Content -LiteralPath $jf -Value "test-x:`n    pwsh -c `"echo nothing`"`n"
        $r = Invoke-Runner -ExtraArgs @('-Recipe', 'test-x', '-Justfile', $jf)
        $r.Exit | Should -Be 1 -Because $r.Out
    }

    It 'does not change test semantics: a NON-terminating error inside a row must not fail it (plain Invoke-Pester agrees)' {
        # Measured 2026-10-12: agy-anomaly-reminder's ".git is a FILE" row runs `(Get-Item <missing>).PSIsContainer | Should -BeFalse`.
        # Under a plain Invoke-Pester the missing item is a non-terminating error and $null passes BeFalse. The runner set
        # $ErrorActionPreference = 'Stop' for its OWN logic and that leaked into the child's Pester run, turning the same row red -
        # a gate that is stricter than the one it replaces fails suites for a reason the real gate never would.
        $ne = New-Suite 'non-terminating' "Describe 'nt' { It 'tolerates a non-terminating error' { (Get-Item (Join-Path `$TestDrive 'missing')).PSIsContainer | Should -BeFalse } }"
        $plain = & pwsh -NoProfile -c "Import-Module Pester -MinimumVersion 6.0.0 -MaximumVersion 6.99.99 -Force; `$r = Invoke-Pester -Path '$ne' -Output None -PassThru; `$r.FailedCount" 2>&1 | Select-Object -Last 1
        [string]$plain | Should -Be '0' -Because 'the premise: plain Invoke-Pester passes this row'
        $r = Invoke-Runner -ExtraArgs @('-Files', $ne)
        $r.Exit | Should -Be 0 -Because $r.Out
    }

    Context '-ShowMessages (why a row failed, not just which)' {
        It 'prints the failing row''s message under its FAILED name when asked' {
            $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Fail1", '-ShowMessages', '-ThrottleLimit', '2')
            $r.Exit | Should -Be 1 -Because $r.Out
            $r.Out | Should -Match 'FAILED f1\.this-row-fails'
            $r.Out | Should -Match 'Expected 2, but got 1'
        }

        It 'does NOT print messages unless asked (the default output stays as terse as before)' {
            $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Fail1", '-ThrottleLimit', '2')
            $r.Exit | Should -Be 1 -Because $r.Out
            $r.Out | Should -Match 'FAILED f1\.this-row-fails'
            $r.Out | Should -Not -Match 'Expected 2'
        }

        It 'collapses a multi-line message to one line and truncates a long one' {
            $long = New-Suite 'long-msg' "Describe 'lm' { It 'multi' { throw ('first-line' + [Environment]::NewLine + 'second-line' + [Environment]::NewLine + ('x' * 2000)) } }"
            $r = Invoke-Runner -ExtraArgs @('-Files', $long, '-ShowMessages')
            $r.Exit | Should -Be 1 -Because $r.Out
            $r.Out | Should -Match 'first-line second-line'
            $r.Out | Should -Not -Match 'x{400}'
        }

        # ROADMAP 93 item 10. A throwing BeforeAll fails every row with an EMPTY ErrorRecord; the cause lives only on the container.
        It 'prints a throwing BeforeAll''s message as a CONTAINER ERROR line when asked (the rows carry none)' {
            $ba = New-Suite 'beforeall-throws' "BeforeAll { throw 'setup-boom-marker' }`nDescribe 'ba' { It 'r1' { 1 | Should -Be 1 }; It 'r2' { 1 | Should -Be 1 } }"
            $r = Invoke-Runner -ExtraArgs @('-Files', $ba, '-ShowMessages')
            $r.Exit | Should -Be 1 -Because $r.Out
            $r.Out | Should -Match 'FAILED ba\.r1'
            $r.Out | Should -Match 'CONTAINER ERROR: .*setup-boom-marker'
        }

        It 'prints a discovery error as a CONTAINER ERROR line when asked' {
            $dx = New-Suite 'discovery-throws' "throw 'discovery-boom-marker'`nDescribe 'dx' { It 'r' { 1 | Should -Be 1 } }"
            $r = Invoke-Runner -ExtraArgs @('-Files', $dx, '-ShowMessages')
            $r.Exit | Should -Be 1 -Because $r.Out
            $r.Out | Should -Match 'CONTAINER ERROR: .*discovery-boom-marker'
        }

        It 'does NOT print a container error unless asked, and prints none for a clean suite' {
            $ba = New-Suite 'beforeall-throws-quiet' "BeforeAll { throw 'quiet-boom-marker' }`nDescribe 'bq' { It 'r' { 1 | Should -Be 1 } }"
            $r = Invoke-Runner -ExtraArgs @('-Files', $ba)
            $r.Exit | Should -Be 1 -Because $r.Out
            $r.Out | Should -Not -Match 'quiet-boom-marker|CONTAINER ERROR'
            $c = Invoke-Runner -ExtraArgs @('-Files', $script:Pass1, '-ShowMessages')
            $c.Exit | Should -Be 0 -Because $c.Out
            $c.Out | Should -Not -Match 'CONTAINER ERROR'
        }
    }

    Context '-MinTests and -RequireSuite (a lane that lost suites must not stay green)' {
    # ROADMAP 93 item 4: the Linux CI lane has no coverage floor, so a DELETED suite went unnoticed, and so did the loss of
    # the registration oracle itself. Counts and names are checked after the run, over what actually reported.
    It 'exits 1 and says how few tests ran when the total is under the floor' {
        $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Pass2", '-ThrottleLimit', '2', '-MinTests', '4')
        $r.Exit | Should -Be 1 -Because $r.Out
        $r.Out | Should -Match 'MIN-TESTS: only 3 tests ran, expected at least 4'
    }
    It 'exits 0 when the total is exactly the floor (the boundary)' {
        $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Pass2", '-ThrottleLimit', '2', '-MinTests', '3')
        $r.Exit | Should -Be 0 -Because $r.Out
    }
    It 'exits 1 and names a required suite that did not report' {
        $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Pass2", '-ThrottleLimit', '2', '-RequireSuite', 'pass-one,gone-suite')
        $r.Exit | Should -Be 1 -Because $r.Out
        $r.Out | Should -Match 'REQUIRED-SUITE: gone-suite did not report'
        $r.Out | Should -Not -Match 'REQUIRED-SUITE: pass-one'
    }
    It 'matches a required suite by whole base name, not by substring' {
        $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Pass2", '-ThrottleLimit', '2', '-RequireSuite', 'pass')
        $r.Exit | Should -Be 1 -Because $r.Out
        $r.Out | Should -Match 'REQUIRED-SUITE: pass did not report'
    }
    It 'exits 0 when every required suite reported' {
        $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Pass2", '-ThrottleLimit', '2', '-RequireSuite', 'pass-one,pass-two')
        $r.Exit | Should -Be 0 -Because $r.Out
    }
}

Context '-Exclude (suites a lane deliberately does not run)' {
        It 'drops the named suite from the list by base name and keeps the others' {
            $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Pass2,$script:Fail1", '-Exclude', 'fail-one', '-ListOnly')
            $r.Exit | Should -Be 0 -Because $r.Out
            $lines = @($r.Out -split "`r?`n" | Where-Object { $_ -match '\.Tests\.ps1$' })
            $lines | Should -Be @($script:Pass1, $script:Pass2)
        }

        It 'does not run an excluded failing suite, and says loudly that it was excluded' {
            $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Fail1", '-Exclude', 'fail-one', '-ThrottleLimit', '2')
            $r.Exit | Should -Be 0 -Because $r.Out
            $r.Out | Should -Match 'EXCLUDED \(not run\): fail-one'
            $r.Out | Should -Match 'excluded=1'
            $r.Out | Should -Not -Match 'this-row-fails'
        }

        It 'exits 1 when an exclusion matches nothing, so a typo cannot silently exclude nothing' {
            $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$script:Pass2", '-Exclude', 'fail-on', '-ThrottleLimit', '2')
            $r.Exit | Should -Be 1 -Because $r.Out
            $r.Out | Should -Match 'fail-on'
        }

        It 'exits 1 when excluding leaves nothing to run' {
            $r = Invoke-Runner -ExtraArgs @('-Files', $script:Pass1, '-Exclude', 'pass-one')
            $r.Exit | Should -Be 1 -Because $r.Out
        }

        It 'matches a whole base name, not a substring (pass-one must not exclude pass-one-b)' {
            $near = New-Suite 'pass-one-b' "Describe 'pb' { It 'z' { 1 | Should -Be 1 } }"
            $r = Invoke-Runner -ExtraArgs @('-Files', "$script:Pass1,$near", '-Exclude', 'pass-one', '-ListOnly')
            $r.Exit | Should -Be 0 -Because $r.Out
            @($r.Out -split "`r?`n" | Where-Object { $_ -match '\.Tests\.ps1$' }) | Should -Be @($near)
        }
    }

    Context 'recipe parsing (-ListOnly)' {
        It 'lists suites from the named recipe and ignores commented-out entries and the other recipes' {
            $jf = Join-Path $script:Work 'justfile'
            Set-Content -LiteralPath $jf -Value @"
test-x:
    pwsh -NoProfile -c "Invoke-Pester @('a/dir/one.Tests.ps1', 'a/dir/two.Tests.ps1') -CI" # trailing note about three.Tests.ps1
    # four.Tests.ps1 was retired
test-y:
    pwsh -c "Invoke-Pester @('a/dir/five.Tests.ps1')"
"@
            $r = Invoke-Runner -ExtraArgs @('-Recipe', 'test-x', '-Justfile', $jf, '-ListOnly')
            $r.Exit | Should -Be 0 -Because $r.Out
            $lines = @($r.Out -split "`r?`n" | Where-Object { $_ -match '\.Tests\.ps1$' })
            $lines | Should -Be @('a/dir/one.Tests.ps1', 'a/dir/two.Tests.ps1')
        }

        It 'the real slow recipe lists hook-spawn-budget, and -Exclude hook-spawn-budget removes exactly that one suite' {
            $all = Invoke-Runner -ExtraArgs @('-Recipe', 'test-scripts-slow', '-ListOnly')
            $cut = Invoke-Runner -ExtraArgs @('-Recipe', 'test-scripts-slow', '-Exclude', 'hook-spawn-budget', '-ListOnly')
            $a = @($all.Out -split "`r?`n" | Where-Object { $_ -match '\.Tests\.ps1$' })
            $c = @($cut.Out -split "`r?`n" | Where-Object { $_ -match '\.Tests\.ps1$' })
            @($a | Where-Object { $_ -like '*/hook-spawn-budget.Tests.ps1' }).Count | Should -Be 1 -Because 'the exclusion must have something to exclude, or it is a no-op that looks like a lane'
            $c.Count | Should -Be ($a.Count - 1)
            @($c | Where-Object { $_ -like '*hook-spawn-budget*' }) | Should -BeNullOrEmpty
        }

        It 'the parallel slow lane runs the whole slow recipe: no -Exclude, so hook-spawn-budget is in it (ROADMAP section 82)' {
            $root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
            $lines = @(Get-Content -LiteralPath (Join-Path $root 'justfile'))
            $head = @(0..($lines.Count - 1) | Where-Object { $lines[$_] -match '^test-scripts-slow-parallel\b' })
            $head.Count | Should -Be 1 -Because 'the recipe must exist exactly once'
            $body = @()
            for ($i = $head[0] + 1; $i -lt $lines.Count -and $lines[$i] -match '^\s+\S'; $i++) { $body += $lines[$i] }
            $body.Count | Should -BeGreaterThan 0
            ($body -join ' ') | Should -Match '-Recipe test-scripts-slow(\s|$)'
            ($body -join ' ') | Should -Not -Match '-Exclude' -Because 'dropping the exclusion was the section 82 ruling; re-adding it silently shrinks the lane'
        }

        It 'parses the real test-scripts-fast recipe to files that all exist' {
            $r = Invoke-Runner -ExtraArgs @('-Recipe', 'test-scripts-fast', '-ListOnly')
            $r.Exit | Should -Be 0 -Because $r.Out
            $lines = @($r.Out -split "`r?`n" | Where-Object { $_ -match '\.Tests\.ps1$' })
            $lines.Count | Should -BeGreaterThan 5
            $repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
            @($lines | Where-Object { -not (Test-Path -LiteralPath (Join-Path $repo $_)) }) | Should -BeNullOrEmpty
        }
    }

    It 'the ci-scripts.yml Linux job runs the runner with the committed inventory' {
        $repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
        $wf = Get-Content -LiteralPath (Join-Path $repo '.github/workflows/ci-scripts.yml') -Raw
        $job = [regex]::Match($wf, '(?ms)^  dev-scripts-linux:\r?\n.*?(?=^  [A-Za-z0-9_-]+:\r?\n|\z)')
        $job.Success | Should -BeTrue -Because 'ci-scripts.yml must define the dev-scripts-linux job'
        $job.Value | Should -Match 'runs-on: ubuntu-latest'
        $job.Value | Should -Match ([regex]::Escape('run-pester-parallel.ps1 -Directory scripts/tests -SkipInventory scripts/tests/_skip-inventory.md'))
    }

Context '-Directory, the skip-approval gate and the generated skip inventory' {
    BeforeAll {
        $script:Os      = if ($IsWindows) { 'windows' } elseif ($IsMacOS) { 'macos' } else { 'linux' }
        $script:Native  = if ($IsWindows) { 'WindowsOnly' } else { 'LinuxOnly' }   # skips only where it is NOT native...
        $script:Foreign = if ($IsWindows) { 'LinuxOnly' } else { 'WindowsOnly' }   # ...so THIS one must skip on this OS
        function New-Dir([string]$Name, [string]$Body) {
            $d = Join-Path $script:Work $Name; New-Item -ItemType Directory -Path $d -Force | Out-Null
            Set-Content -LiteralPath (Join-Path $d 'fx.Tests.ps1') -Value $Body
            $d
        }
        $script:Good = @"
Describe 'd' {
    It 'static ok' -Skip -Tag '$($script:Foreign)' { 1 | Should -Be 2 }
    It 'probe ok' { Set-ItResult -Skipped -Because 'APPROVED:NotAsRoot: fixture' }
    It 'needs tool' -Skip -Tag 'NeedsTool:ISCC' { 1 | Should -Be 2 }
    It 'runs' { 1 | Should -Be 1 }
}
"@
        function Write-Inv([string]$Dir, [string]$Inv) { Invoke-Runner -ExtraArgs @('-Directory', $Dir, '-SkipInventory', $Inv, '-WriteSkipInventory') }
    }
    It 'globs only *.Tests.ps1 under -Directory and counts the skipped rows' {
        $d = New-Dir 'glob' $script:Good; Set-Content -LiteralPath (Join-Path $d 'not-a-suite.ps1') -Value "throw 'must not be globbed'"
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d)
        $r.Exit | Should -Be 0 -Because $r.Out
        $r.Out | Should -Match 'passed=1 failed=0 skipped=3'
    }
    It 'exits 1 when -Directory does not exist' {
        $r = Invoke-Runner -ExtraArgs @('-Directory', (Join-Path $script:Work 'nope'))
        $r.Exit | Should -Be 1
        $r.Out | Should -Match "-Directory '.*nope' does not exist"   # an unknown PARAMETER also exits 1 today, so the exit code alone would pass vacuously at Step 2
    }
    It '-WriteSkipInventory requires -Directory and -SkipInventory' {
        $r = Invoke-Runner -ExtraArgs @('-Files', $script:Pass1, '-WriteSkipInventory')
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'requires -Directory'
    }
    It 'writes an inventory with static and conditional tables, and the check then passes' {
        $d = New-Dir 'w1' $script:Good; $inv = Join-Path $script:Work 'w1.md'
        (Write-Inv $d $inv).Exit | Should -Be 0
        $t = Get-Content -LiteralPath $inv -Raw
        $t | Should -Match "(?m)^## $($script:Os)\r?$"
        $t | Should -Match "(?s)### static.*\| fx\.Tests\.ps1 \| d\.static ok \| $($script:Foreign) \| - \|.*### conditional"
        $t | Should -Match '\| fx\.Tests\.ps1 \| d\.probe ok \| NotAsRoot \| fixture \|'
        $t | Should -Match '\| fx\.Tests\.ps1 \| d\.needs tool \| NeedsTool:ISCC \| - \|'
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d, '-SkipInventory', $inv)
        $r.Exit | Should -Be 0 -Because $r.Out
    }
    It 'fails UNAPPROVED for an untagged discovery-time skip, and says why' {
        $d = New-Dir 'u1' "Describe 'd' { It 'bare' -Skip { 1 | Should -Be 2 } }"
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d)
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'UNAPPROVED SKIP fx\.Tests\.ps1 :: d\.bare'
        $r.Out | Should -Match 'discovery-time -Skip carries no reason text'
    }
    It 'rejects a tag or an APPROVED: reason outside the closed vocabulary' {
        $d = New-Dir 'u2' "Describe 'd' { It 'tagged' -Skip -Tag 'Flaky' { 1 | Should -Be 2 }; It 'reasoned' { Set-ItResult -Skipped -Because 'APPROVED:Flaky: no' } }"
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d)
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'UNAPPROVED SKIP fx\.Tests\.ps1 :: d\.tagged'
        $r.Out | Should -Match 'UNAPPROVED SKIP fx\.Tests\.ps1 :: d\.reasoned'
    }
    It 'accepts a tag inherited from the enclosing Context' {
        $d = New-Dir 'u3' "Describe 'd' { Context 'c' -Tag 'NeedsTool:yq' { It 'inherits' -Skip { 1 | Should -Be 2 } } }"
        (Invoke-Runner -ExtraArgs @('-Directory', $d)).Exit | Should -Be 0
    }
    It 'fails OS-TAG MISMATCH when a row tagged for another OS RAN here' {
        $d = New-Dir 'm1' "Describe 'd' { It 'ran' -Tag '$($script:Foreign)' { 1 | Should -Be 1 } }"
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d)
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'OS-TAG MISMATCH fx\.Tests\.ps1 :: d\.ran'
    }
    It 'fails OS-TAG MISMATCH when a row tagged for THIS OS skipped without an APPROVED reason, and accepts one that says why' {
        $bad = New-Dir 'm2' "Describe 'd' { It 'native skip' -Skip -Tag '$($script:Native)' { 1 | Should -Be 2 } }"
        $r = Invoke-Runner -ExtraArgs @('-Directory', $bad)
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'OS-TAG MISMATCH fx\.Tests\.ps1 :: d\.native skip'
        $ok = New-Dir 'm3' "Describe 'd' { It 'native probe' -Tag '$($script:Native)' { Set-ItResult -Skipped -Because 'APPROVED:NeedsTool:ISCC: not installed' } }"
        (Invoke-Runner -ExtraArgs @('-Directory', $ok)).Exit | Should -Be 0
    }
    It 'fails SKIP-INVENTORY STALE when a static skip is added after the inventory was written' {
        $d = New-Dir 's1' $script:Good; $inv = Join-Path $script:Work 's1.md'; (Write-Inv $d $inv) | Out-Null
        Set-Content -LiteralPath (Join-Path $d 'fx.Tests.ps1') -Value ($script:Good -replace "It 'runs'", "It 'late static' -Skip -Tag '$($script:Foreign)' { 1 | Should -Be 2 }; It 'runs'")
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d, '-SkipInventory', $inv)
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'SKIP-INVENTORY STALE: regenerate with -WriteSkipInventory'
        $r.Out | Should -Match 'late static'
    }
    It 'fails SKIP-INVENTORY STALE when a static row was un-skipped (a listed static row no longer skips)' {
        $d = New-Dir 's2' $script:Good; $inv = Join-Path $script:Work 's2.md'; (Write-Inv $d $inv) | Out-Null
        $was = [regex]::Escape("It 'static ok' -Skip -Tag '$($script:Foreign)' { 1 | Should -Be 2 }")
        Set-Content -LiteralPath (Join-Path $d 'fx.Tests.ps1') -Value ($script:Good -replace $was, "It 'static ok' -Tag 'Plain' { 1 | Should -Be 1 }")   # a PASSING row, so exit 1 can only come from the inventory
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d, '-SkipInventory', $inv)
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'SKIP-INVENTORY STALE'
    }
    It 'fails when a conditional skip is not listed, but passes when a listed conditional row did not skip' {
        $d = New-Dir 'c1' $script:Good; $inv = Join-Path $script:Work 'c1.md'; (Write-Inv $d $inv) | Out-Null
        $keep = Get-Content -LiteralPath $inv | Where-Object { $_ -notmatch 'd\.needs tool' }
        Set-Content -LiteralPath $inv -Value $keep
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d, '-SkipInventory', $inv)
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'needs tool'
        Set-Content -LiteralPath $inv -Value ($keep + '| fx.Tests.ps1 | d.never skipped here | NotAsRoot | host-dependent |')
        # re-add the row we removed so only the extra, non-skipping row differs
        Set-Content -LiteralPath $inv -Value (Get-Content -LiteralPath $inv | ForEach-Object { $_; if ($_ -match 'd\.probe ok') { '| fx.Tests.ps1 | d.needs tool | NeedsTool:ISCC | - |' } })
        (Invoke-Runner -ExtraArgs @('-Directory', $d, '-SkipInventory', $inv)).Exit | Should -Be 0
    }
    It 'fails CLOSED when the inventory has no section for this OS' {
        $d = New-Dir 'f1' $script:Good; $inv = Join-Path $script:Work 'f1.md'
        Set-Content -LiteralPath $inv -Value @('# inventory', '## plan9', '### static', '| Suite | Row | Tag | Reason |', '| --- | --- | --- | --- |')
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d, '-SkipInventory', $inv)
        $r.Exit | Should -Be 1
        $r.Out | Should -Match "SKIP-INVENTORY: no `"## $($script:Os)`" section"
        $r.Out | Should -Match 'WriteSkipInventory'
    }
    It 'checks only the suites this run covered (a subset run does not report other suites as vanished)' {
        $d = New-Dir 'p1' $script:Good; $inv = Join-Path $script:Work 'p1.md'; (Write-Inv $d $inv) | Out-Null
        # The foreign row goes UNDER ### static (the two-way table); at end of file it would land in the one-way conditional table.
        $ls = @(Get-Content -LiteralPath $inv); $ci = [array]::IndexOf($ls, '### conditional'); $at = $ci - 1; while ($ls[$at] -eq '') { $at-- }
        Set-Content -LiteralPath $inv -Value (@($ls[0..$at]) + '| other.Tests.ps1 | o.elsewhere | WindowsOnly | - |' + @($ls[($at + 1)..($ls.Count - 1)]))
        (Invoke-Runner -ExtraArgs @('-Directory', $d, '-SkipInventory', $inv)).Exit | Should -Be 0
    }
    It '-Files takes precedence over -Directory' {
        $d = New-Dir 'pr1' $script:Good
        $r = Invoke-Runner -ExtraArgs @('-Files', $script:Pass1, '-Directory', $d)
        $r.Exit | Should -Be 0 -Because $r.Out
        $r.Out | Should -Match 'passed=2 failed=0 skipped=0'
    }
    It 'escapes a pipe in a row name when writing, and the check then still passes' {
        $d = New-Dir 'e1' "Describe 'd' { It 'a | b' -Skip -Tag '$($script:Foreign)' { 1 | Should -Be 2 } }"; $inv = Join-Path $script:Work 'e1.md'
        (Write-Inv $d $inv).Exit | Should -Be 0
        (Get-Content -LiteralPath $inv -Raw) | Should -Match ([regex]::Escape('| fx.Tests.ps1 | d.a \| b |'))
        (Invoke-Runner -ExtraArgs @('-Directory', $d, '-SkipInventory', $inv)).Exit | Should -Be 0
    }
    It 'writing keeps an existing conditional row that did not skip in this run (the table only accumulates)' {
        $d = New-Dir 'k2' $script:Good; $inv = Join-Path $script:Work 'k2.md'; (Write-Inv $d $inv) | Out-Null
        Set-Content -LiteralPath $inv -Value (Get-Content -LiteralPath $inv | ForEach-Object { $_; if ($_ -match 'd\.probe ok') { '| fx.Tests.ps1 | d.host dependent | NotAsRoot | seen once as root |' } })
        (Write-Inv $d $inv).Exit | Should -Be 0
        (Get-Content -LiteralPath $inv -Raw) | Should -Match ([regex]::Escape('| fx.Tests.ps1 | d.host dependent | NotAsRoot | seen once as root |'))
    }
    It 'accepts a tag inherited from a Describe two levels up (the .Parent walk)' {
        $d = New-Dir 'u4' "Describe 'd' -Tag 'NeedsTool:yq' { Context 'c' { It 'deep' -Skip { 1 | Should -Be 2 } } }"
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d)
        $r.Exit | Should -Be 0 -Because $r.Out
    }
    It 'classifies a native-OS-tagged probe skip by its APPROVED reason: conditional, never static' {
        $d = New-Dir 'cl1' "Describe 'd' { It 'native probe' -Tag '$($script:Native)' { Set-ItResult -Skipped -Because 'APPROVED:NeedsTool:ISCC: not installed' } }"; $inv = Join-Path $script:Work 'cl1.md'
        (Write-Inv $d $inv).Exit | Should -Be 0
        $t = Get-Content -LiteralPath $inv -Raw
        $t | Should -Match '(?s)### conditional.*\| fx\.Tests\.ps1 \| d\.native probe \| NeedsTool:ISCC \| not installed \|'
        $t | Should -Not -Match '(?s)### static.*d\.native probe.*### conditional'
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d, '-SkipInventory', $inv)
        $r.Exit | Should -Be 0 -Because $r.Out
    }
    It 'refuses -WriteSkipInventory on a red run and leaves the file untouched' {
        $d = New-Dir 'rf1' "Describe 'd' { It 'boom' { 1 | Should -Be 2 }; It 'st' -Skip -Tag '$($script:Foreign)' { 1 | Should -Be 2 } }"; $inv = Join-Path $script:Work 'rf1.md'
        $known = "# known`n## $($script:Os)`n### static`n| Suite | Row | Tag | Reason |`n| --- | --- | --- | --- |`n| fx.Tests.ps1 | d.st | $($script:Foreign) | - |`n"
        [IO.File]::WriteAllText($inv, $known)
        $r = Write-Inv $d $inv
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'SKIP-INVENTORY: refusing to write: the run had failing tests, bad containers or missing results'
        [IO.File]::ReadAllText($inv) | Should -BeExactly $known
    }
    It 'refuses -WriteSkipInventory when the run passes but a skip is UNAPPROVED, and leaves the file untouched' {
        $d = New-Dir 'rf2' "Describe 'd' { It 'bare' -Skip { 1 | Should -Be 2 }; It 'st' -Skip -Tag '$($script:Foreign)' { 1 | Should -Be 2 } }"; $inv = Join-Path $script:Work 'rf2.md'
        $known = "# known`n## $($script:Os)`n### static`n| Suite | Row | Tag | Reason |`n| --- | --- | --- | --- |`n| fx.Tests.ps1 | d.other | $($script:Foreign) | - |`n"
        [IO.File]::WriteAllText($inv, $known)
        $r = Write-Inv $d $inv
        $r.Exit | Should -Be 1 -Because $r.Out
        $r.Out | Should -Match 'UNAPPROVED SKIP fx\.Tests\.ps1 :: d\.bare'
        $r.Out | Should -Match 'SKIP-INVENTORY not written: fix the skip-approval / OS-tag failures above first'
        [IO.File]::ReadAllText($inv) | Should -BeExactly $known
    }
    It 'refuses -WriteSkipInventory when the run passes but an OS tag lies (OS-TAG MISMATCH), and leaves the file untouched' {
        $d = New-Dir 'rf3' "Describe 'd' { It 'ran' -Tag '$($script:Foreign)' { 1 | Should -Be 1 }; It 'st' -Skip -Tag '$($script:Foreign)' { 1 | Should -Be 2 } }"; $inv = Join-Path $script:Work 'rf3.md'
        $known = "# known`n## $($script:Os)`n### static`n| Suite | Row | Tag | Reason |`n| --- | --- | --- | --- |`n| fx.Tests.ps1 | d.other | $($script:Foreign) | - |`n"
        [IO.File]::WriteAllText($inv, $known)
        $r = Write-Inv $d $inv
        $r.Exit | Should -Be 1 -Because $r.Out
        $r.Out | Should -Match 'OS-TAG MISMATCH fx\.Tests\.ps1 :: d\.ran'
        $r.Out | Should -Match 'SKIP-INVENTORY not written: fix the skip-approval / OS-tag failures above first'
        [IO.File]::ReadAllText($inv) | Should -BeExactly $known
    }
    It 'is case-exact: a lower-case tag or APPROVED: reason is UNAPPROVED' {
        $d = New-Dir 'cx1' "Describe 'd' { It 'lowtag' -Skip -Tag 'windowsonly' { 1 | Should -Be 2 }; It 'lowreason' { Set-ItResult -Skipped -Because 'approved:NotAsRoot: x' } }"
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d)
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'UNAPPROVED SKIP fx\.Tests\.ps1 :: d\.lowtag'
        $r.Out | Should -Match 'UNAPPROVED SKIP fx\.Tests\.ps1 :: d\.lowreason'
    }
    It 'fails closed when the -SkipInventory file does not exist (check mode)' {
        $d = New-Dir 'nf1' $script:Good
        $r = Invoke-Runner -ExtraArgs @('-Directory', $d, '-SkipInventory', (Join-Path $script:Work 'no-such-inventory.md'))
        $r.Exit | Should -Be 1
        $r.Out | Should -Match 'SKIP-INVENTORY: file not found: .*no-such-inventory\.md'
    }
    It 'writing twice produces a byte-identical file (idempotent)' {
        $d = New-Dir 'id1' $script:Good; $inv = Join-Path $script:Work 'id1.md'
        (Write-Inv $d $inv).Exit | Should -Be 0
        $one = [IO.File]::ReadAllBytes($inv)
        (Write-Inv $d $inv).Exit | Should -Be 0
        $two = [IO.File]::ReadAllBytes($inv)
        [Convert]::ToBase64String($two) | Should -BeExactly ([Convert]::ToBase64String($one))
    }
    It 'writes LF line endings and no BOM' {
        $d = New-Dir 'lf1' $script:Good; $inv = Join-Path $script:Work 'lf1.md'; (Write-Inv $d $inv) | Out-Null
        $b = [IO.File]::ReadAllBytes($inv)
        ($b -contains 13) | Should -BeFalse -Because 'no CR byte: the repo pins eol=lf'
        ($b.Length -ge 3 -and $b[0] -eq 0xEF -and $b[1] -eq 0xBB -and $b[2] -eq 0xBF) | Should -BeFalse -Because 'no UTF-8 BOM'
    }
    It 'writing preserves another OS section byte-for-byte' {
        $d = New-Dir 'k1' $script:Good; $inv = Join-Path $script:Work 'k1.md'
        Set-Content -LiteralPath $inv -Value @('# inventory', '## plan9', '### static', '| Suite | Row | Tag | Reason |', '| --- | --- | --- | --- |', '| x.Tests.ps1 | a.b | WindowsOnly | - |')
        (Write-Inv $d $inv).Exit | Should -Be 0
        (Get-Content -LiteralPath $inv -Raw) | Should -Match '(?s)## plan9\r?\n### static\r?\n\| Suite \| Row \| Tag \| Reason \|\r?\n\| --- \| --- \| --- \| --- \|\r?\n\| x\.Tests\.ps1 \| a\.b \| WindowsOnly \| - \|'
    }
}

# ROADMAP 93 item 7: the child hands its result to the parent as ONE stdout line, so a row name crosses the process boundary
# in the console code page. Under code page 437 an em dash arrived as '-' and CJK as '??' (measured 2026-10-29 on Windows), which
# made the SKIP-INVENTORY gate compare a UTF-8 file against a mangled name. This file is kept ASCII, so every non-ASCII character
# is built from its code point.
Context 'non-ASCII row names cross the process boundary intact' {
    BeforeAll {
        $script:Em    = [string][char]0x2014
        $script:Alpha = [string][char]0x03B1
        $script:Cjk   = -join ([char]0x6F22, [char]0x5B57)
        $script:Rocket = [char]::ConvertFromUtf32(0x1F680)   # outside the BMP: a surrogate PAIR, two \uXXXX escapes on the wire
        $script:UniNames = @("em${script:Em}dash", "alpha${script:Alpha}", "cjk${script:Cjk}", "rocket${script:Rocket}")
        $uniBody = "Describe 'u' {`n" + (($script:UniNames | ForEach-Object { "    It '$_' { 1 | Should -Be 2 }" }) -join "`n") + "`n}`n"
        $script:UniSuite = Join-Path $script:Work 'unicode.Tests.ps1'
        [IO.File]::WriteAllText($script:UniSuite, $uniBody, [Text.UTF8Encoding]::new($false))
        # The child's RAW stdout bytes. Decoding them first would hide the defect: under 437 the em dash is already ASCII ('-') by then.
        function Read-ChildWire {
            $psi = [Diagnostics.ProcessStartInfo]::new((Get-Process -Id $PID).Path)
            foreach ($a in '-NoProfile', '-File', $script:Runner, '-Child', $script:UniSuite) { $psi.ArgumentList.Add($a) }
            $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true; $psi.UseShellExecute = $false
            $p = [Diagnostics.Process]::Start($psi)
            $err = $p.StandardError.ReadToEndAsync()
            $ms = [IO.MemoryStream]::new(); $p.StandardOutput.BaseStream.CopyTo($ms); $p.WaitForExit()
            [pscustomobject]@{ Bytes = $ms.ToArray(); Exit = $p.ExitCode; Err = $err.Result }
        }
        # Runs the runner inside a THROWAWAY pwsh whose console output code page is 437, so no console state leaks into this process.
        # If the code page cannot be set there (no console) the run proceeds under the ambient one: the row then holds on a UTF-8
        # console too, and the byte-level rows above are what stay red regardless of the console.
        $script:Cp437Wrapper = Join-Path $script:Work 'cp437-run.ps1'
        Set-Content -LiteralPath $script:Cp437Wrapper -Value @(
            'param($Runner, $Dir, $Inv)'
            'try { [Console]::OutputEncoding = [Text.Encoding]::GetEncoding(437) } catch { }'
            '& (Get-Process -Id $PID).Path -NoProfile -File $Runner -Directory $Dir -SkipInventory $Inv -WriteSkipInventory'
            'exit $LASTEXITCODE'
        )
    }
    It 'the child writes a PESTER-RESULT line made only of ASCII bytes' {
        $w = Read-ChildWire
        $w.Exit | Should -Be 0 -Because $w.Err
        $text = [Text.Encoding]::ASCII.GetString($w.Bytes)
        $text | Should -Match 'PESTER-RESULT \{' -Because 'the child must have produced its result line at all'
        $firstHigh = [Array]::FindIndex($w.Bytes, [Predicate[byte]] { param($b) $b -gt 127 })
        $firstHigh | Should -Be -1 -Because "byte $firstHigh of the child's stdout is not ASCII, so its decoding depends on the console code page"
    }
    It 'every non-ASCII failed-row name decodes to exactly the name the suite declared' {
        $w = Read-ChildWire
        $line = ([Text.Encoding]::ASCII.GetString($w.Bytes) -split "`r?`n" | Where-Object { $_ -like 'PESTER-RESULT *' } | Select-Object -Last 1)
        $s = $line.Substring('PESTER-RESULT '.Length) | ConvertFrom-Json
        foreach ($n in $script:UniNames) {
            (@($s.failedNames) -ccontains "u.$n") | Should -BeTrue -Because "failed names were: $(@($s.failedNames) -join ' | ')"
        }
        # the near-miss the defect produced: an em dash that arrived as a hyphen must NOT be what we got
        (@($s.failedNames) -ccontains 'u.em-dash') | Should -BeFalse
    }
    It 'a skipped row with an em dash reaches the written skip inventory as an em dash (console code page 437)' {
        $d = Join-Path $script:Work 'uni-inv'; New-Item -ItemType Directory -Path $d -Force | Out-Null
        $foreign = if ($IsWindows) { 'LinuxOnly' } else { 'WindowsOnly' }   # a skip tag that is foreign to this OS, as the other Context does
        [IO.File]::WriteAllText((Join-Path $d 'fx.Tests.ps1'), "Describe 'd' {`n    It 'skip em${script:Em}dash' -Skip -Tag '$foreign' { 1 | Should -Be 2 }`n}`n", [Text.UTF8Encoding]::new($false))
        $inv = Join-Path $script:Work 'uni-inv.md'
        $out = & pwsh -NoProfile -File $script:Cp437Wrapper $script:Runner $d $inv 2>&1 | Out-String
        $LASTEXITCODE | Should -Be 0 -Because $out
        $t = [IO.File]::ReadAllText($inv, [Text.UTF8Encoding]::new($false))
        $t.Contains("d.skip em${script:Em}dash") | Should -BeTrue -Because "the inventory said: $t"
    }
}
}
