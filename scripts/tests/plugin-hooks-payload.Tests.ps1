<#
 Copyright (c) 2026 Costas Kirgoussios

 This software is licensed under the PolyForm Noncommercial License 1.0.0.
 You may obtain a copy of the License at:
 https://polyformproject.org/licenses/noncommercial/1.0.0/
#>

# Repo-wide encoding + parity guard for the SHIPPED plugin hook payload (both drivers).
#
# WHY THIS EXISTS. Every other hook suite asserts `ships as pure ASCII` against only the one or two
# hooks that suite happens to drive, so coverage was per-instance and had two holes, both found by
# measurement on 2026-08-03:
#   * agy-consult-guard-lib.sh was EXCLUDED from agy-consult-guard.Tests.ps1's ASCII loop, which
#     covers only -pre.sh and -post.sh - yet -lib.sh is the file those two SOURCE, and it carried
#     four U+2014 em dashes.
#   * agy-drive-session-reset.sh (classic-only) has no suite at all, and carried a U+00A7.
# Patching those two files alone would leave the CLASS open. These assertions discover the payload by
# GLOB, so a hook added later is guarded without anyone remembering to touch this file.
#
# CONTROLS. Every glob is asserted non-empty PER DIRECTORY, not in aggregate. That distinction is not
# theoretical: the first version of this file globbed both driver dirs into one list and asserted the
# combined count, and a proof-run with the dotnet path deliberately broken still PASSED - classic's
# files alone satisfied the count while dotnet went entirely unchecked. An aggregate control cannot
# detect a half-broken glob, which is the exact partial-coverage failure this suite exists to close.

BeforeAll {
    $script:RepoRoot     = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    $script:DotnetHooks  = Join-Path $script:RepoRoot 'clavity-dotnet/plugin/hooks'
    $script:ClassicHooks = Join-Path $script:RepoRoot 'clavity-classic/plugin/hooks'
    # The agy-autotrain plugin ships hooks too, and this sweep did not reach them: MEASURED at f29cd42,
    # two of its three (agy-curate-nudge.sh, agy-learn-reminder.sh) had NO ASCII assertion anywhere,
    # which is exactly the per-instance hole this file's header says it exists to close.
    # ONLY the ASCII assertion takes this directory. The byte-identical-pair test is about the two
    # DRIVERS specifically - agy-autotrain hooks have no mirror and must not be required to have one -
    # and the UNC-walk assertion is about the repo-root walk those driver hooks share.
    $script:AutotrainHooks = Join-Path $script:RepoRoot 'agy-autotrain/hooks'
    # A redirect to or from a QUOTED target followed by `2>/dev/null`: the broken order, for output (`>`, `>>`) AND input
    # (`<`). `(?<!<)` keeps a here-document (`<<"EOF"`) out of it. Shared by the sweep and its distractor control, so the
    # control tests the pattern the sweep really uses.
    $script:BrokenRedirectOrder = '(?:>>?|(?<!<)<)\s*"[^"]*"\s+2>/dev/null'

    function Get-HookSet { param([string]$Dir)
        # -ErrorAction Stop: a missing directory must blow up, not yield an empty set that reads as "clean".
        @(Get-ChildItem -LiteralPath $Dir -Filter *.sh -File -ErrorAction Stop)
    }
}

Describe 'shipped plugin hook payload' {

    It 'ships every hook as pure ASCII (project mojibake discipline)' {
        $dotnet    = Get-HookSet $script:DotnetHooks
        $classic   = Get-HookSet $script:ClassicHooks
        $autotrain = Get-HookSet $script:AutotrainHooks
        # Per-directory controls: an aggregate count would hide a half-broken glob (see header). The
        # third one is not decoration - without it a typo in the agy-autotrain path would yield an
        # empty set that reads as "clean", the precise failure the header describes.
        $dotnet.Count    | Should -BeGreaterThan 0
        $classic.Count   | Should -BeGreaterThan 0
        $autotrain.Count | Should -BeGreaterThan 0

        $offenders = foreach ($h in ($dotnet + $classic + $autotrain)) {
            $n = ([IO.File]::ReadAllBytes($h.FullName) | Where-Object { $_ -gt 127 }).Count
            # Repo-relative path: the three directories sit at different depths, so the old
            # Parent.Parent label named the repo root itself for the agy-autotrain set.
            if ($n -gt 0) { "$($h.FullName.Substring($script:RepoRoot.Length + 1) -replace '\\','/') has $n" }
        }
        # Joined so a failure names WHICH file and HOW MANY bytes, not merely that something failed.
        ($offenders -join '; ') | Should -BeNullOrEmpty
    }

    It 'ships every dual-driver hook byte-identically across drivers' {
        # A NAMED EXCEPTION, NOT A LOOP DIRECTION. This checked one way only - every dotnet hook must exist
        # in classic and match - and justified that with the one real asymmetry, a classic-only
        # agy-drive-session-reset.sh. But encoding an exception as "which way the loop runs" forgives every
        # FUTURE accident of the same shape: a new dual-driver hook committed to classic alone was invisible
        # here and the suite reported green. The exception is now spelled out, which makes it reviewable and
        # makes anything else red.
        $classicOnly = @('agy-drive-session-reset.sh')
        # Inno-retirement (2026-09-14): clavity-dotnet gained two DOTNET-ONLY hooks — fetch-clavity-ls.sh
        # (fetches the .NET clavity-ls binary on first run) and clavity-dotnet-setup.sh (the preserved
        # golden-header/agy-register/classic-exclusion extras). classic has no equivalent (it ships its own
        # binary via Inno), so these are a permitted asymmetry in the DOTNET direction, named here exactly as
        # agy-drive-session-reset.sh is named for the classic direction.
        $dotnetOnly = @('fetch-clavity-ls.sh', 'clavity-dotnet-setup.sh', 'clavity-ls-launcher-lib.sh')

        $dotnet  = Get-HookSet $script:DotnetHooks
        $classic = Get-HookSet $script:ClassicHooks
        $classic.Count | Should -BeGreaterThan 0
        $dotnet.Count  | Should -BeGreaterThan 0

        # AND THE EXCEPTION LISTS MUST NOT GO STALE. A named file that no longer exists is drift of its own:
        # it silently stops excusing anything while still reading as a deliberate decision.
        foreach ($name in $classicOnly) {
            Test-Path -LiteralPath (Join-Path $script:ClassicHooks $name) | Should -BeTrue -Because "the classic-only exception list names '$name', so it must still be there - an exception for a file that is gone is a decision nobody has revisited"
            Test-Path -LiteralPath (Join-Path $script:DotnetHooks  $name) | Should -BeFalse -Because "'$name' is listed as classic-ONLY, so a dotnet copy appearing means the asymmetry ended and this list is now wrong"
        }
        foreach ($name in $dotnetOnly) {
            Test-Path -LiteralPath (Join-Path $script:DotnetHooks  $name) | Should -BeTrue -Because "the dotnet-only exception list names '$name', so it must still be there - an exception for a file that is gone is a decision nobody has revisited"
            Test-Path -LiteralPath (Join-Path $script:ClassicHooks $name) | Should -BeFalse -Because "'$name' is listed as dotnet-ONLY, so a classic copy appearing means the asymmetry ended and this list is now wrong"
        }

        $drift = @(
            foreach ($h in $dotnet) {
                if ($h.Name -in $dotnetOnly) { continue }
                $mirror = Join-Path $script:ClassicHooks $h.Name
                if (-not (Test-Path -LiteralPath $mirror)) { "$($h.Name) missing in classic" }
                elseif ((Get-FileHash $h.FullName).Hash -ne (Get-FileHash $mirror).Hash) { "$($h.Name) differs" }
            }
            # The direction that was missing entirely.
            foreach ($h in $classic) {
                if ($h.Name -in $classicOnly) { continue }
                if (-not (Test-Path -LiteralPath (Join-Path $script:DotnetHooks $h.Name))) { "$($h.Name) missing in dotnet" }
            }
        )
        ($drift -join '; ') | Should -BeNullOrEmpty -Because 'a hook shipped by one driver and not the other is drift in EITHER direction - the only permitted asymmetries are the ones named above'
    }

    It 'gates every repo-root walk on one stat, and stops at the UNC volume root' {
        # MEASURED 2026-08-06: an unreachable //server/share/a/b/c cost 20314ms because EVERY level of
        # the walk pays its own SMB timeout, against 3882ms for the single stat the walk replaced. The
        # `[ -d "$cwd_path" ]` gate cuts that to ~9400ms by spending one stat before walking at all; the
        # residual is the two .no-agy stats the design requires and no walk change can remove.
        #
        # This is asserted STRUCTURALLY rather than behaviourally on purpose: reproducing it needs a
        # network path that times out, which no hermetic test can provide. Structure is what a future
        # edit would drop, and an ungated walk is INVISIBLE on a developer's local disk - it costs 11ms
        # there. The defect only appears on the machine of a user we would never hear from.
        #
        # Discovered by glob like every other assertion here, so a hook added later is covered.
        foreach ($dir in @($script:DotnetHooks, $script:ClassicHooks)) {
            $hooks = Get-HookSet $dir
            $hooks.Count | Should -BeGreaterThan 0 -Because "an empty glob for $dir would make this vacuous"

            $walks = 0
            $bad = foreach ($h in $hooks) {
                $t = Get-Content -Raw -LiteralPath $h.FullName
                $w = ([regex]::Matches($t, [regex]::Escape('while [ -n "$_d" ]'))).Count
                if ($w -eq 0) { continue }
                $walks += $w
                $g = ([regex]::Matches($t, [regex]::Escape('if [ -d "$cwd_path" ]; then'))).Count
                $u = ([regex]::Matches($t, [regex]::Escape('case "$_d" in //*/*/*) ;; //*) break ;; esac'))).Count
                if ($g -ne $w) { "$($h.Name): $w walk(s) but $g stat-gate(s)" }
                if ($u -ne $w) { "$($h.Name): $w walk(s) but $u UNC-root stop(s)" }
            }
            ($bad -join '; ') | Should -BeNullOrEmpty
            $walks | Should -BeGreaterThan 10 -Because "$dir should carry the walk in most hooks; a near-zero count means the pattern moved and this test went blind"
        }
    }

    It 'redirects stderr BEFORE the target, so a failed OPEN cannot leak a raw OS diagnostic' {
        # ROADMAP section 22. `CMD > "$f" 2>/dev/null` does NOT suppress a failure to OPEN $f: the shell
        # applies redirections left to right, so at the moment the open fails stderr is still the
        # terminal. `CMD 2>/dev/null > "$f"` is silent. RE-MEASURED 2026-09-08 with a full paired control
        # against a target whose parent is a regular file:
        #   > "$f" 2>/dev/null  unopenable -> rc 1, `bash: line 1: blocker/child: Not a directory`
        #   2>/dev/null > "$f"  unopenable -> rc 1, nothing
        #   both forms          writable   -> rc 0, nothing        <- the control: the ORDER is the cause
        # The `>>` append form behaves identically, so it is not a separate case.
        #
        # THIS GUARD EXISTS BECAUSE THE ONE-TIME FIX DEMONSTRABLY DOES NOT HOLD. Section 22 catalogued 8
        # sites per driver on 2026-08-30; sweeping on 2026-09-08 found TEN, and the two extra were added
        # AFTER the section was written - one by section 24 (`ff05520`) and one by section 27
        # (`5d25825`), the latter written by the same driver that then executed this section. The
        # reachability argument is the `2>/dev/null` itself: an author writes it precisely because they
        # expect the open to fail, and the suppression they reach for is the one that does not work.
        # A catalogue of line numbers cannot stop that; a glob-discovered assertion can.
        #
        # COMMENT LINES ARE EXCLUDED, and that is not a convenience: agy-shield-lib.sh documents this
        # exact rule by quoting the broken form, so a guard that read comments would fail on the file
        # that explains it.
        foreach ($dir in @($script:DotnetHooks, $script:ClassicHooks, $script:AutotrainHooks)) {
            $hooks = Get-HookSet $dir
            $hooks.Count | Should -BeGreaterThan 0 -Because "an empty glob for $dir would make this vacuous"

            $bad = foreach ($h in $hooks) {
                $n = 0
                foreach ($line in (Get-Content -LiteralPath $h.FullName)) {
                    $n++
                    if ($line -match '^\s*#') { continue }
                    if ($line -match $script:BrokenRedirectOrder) { "$($h.Name):${n}" }
                }
            }
            ($bad -join '; ') | Should -BeNullOrEmpty -Because 'the stderr redirect must come FIRST, or a failed open prints a raw OS error over the hook that handled it correctly'
        }
    }

    It 'the redirect-order guard REJECTS the broken form (distractor control)' {
        # Without this row the assertion above passes against a regex that matches nothing at all - which
        # is exactly how it would fail after a future edit moves the pattern. Feed it both orders and
        # require it to tell them apart.
        $unsafe = 'printf ''x'' > "$f" 2>/dev/null'
        $safe   = 'printf ''x'' 2>/dev/null > "$f"'
        $rx     = $script:BrokenRedirectOrder
        $unsafe | Should -Match $rx -Because 'the guard must SEE the broken form, or it certifies nothing'
        $safe   | Should -Not -Match $rx -Because 'and it must not condemn the correct one, or every hook fails forever'
        # The same open-failure leak exists for an INPUT redirect: `read x < "$f" 2>/dev/null` prints `No such file` when the
        # open fails (measured on the fetch hook's record read, audit of the issue #156 review folds, item D1).
        'IFS= read -r x < "$f" 2>/dev/null'  | Should -Match $rx -Because 'the guard must SEE the broken input form'
        'IFS= read -r x 2>/dev/null < "$f"'  | Should -Not -Match $rx -Because 'the stderr-first input form is the correct one'
        'cat <<"EOF" 2>/dev/null'            | Should -Not -Match $rx -Because 'a quoted here-document delimiter is not a redirect from a file'
        '    # : > "$f" 2>/dev/null   <- a comment quoting the broken form' -match '^\s*#' | Should -BeTrue -Because 'the comment skip is what lets agy-shield-lib.sh document this rule'
    }
}
