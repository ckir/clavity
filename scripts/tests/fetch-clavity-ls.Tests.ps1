<#
 Copyright (c) 2026 Costas Kirgoussios

 This software is licensed under the PolyForm Noncommercial License 1.0.0.
 You may obtain a copy of the License at:
 https://polyformproject.org/licenses/noncommercial/1.0.0/
#>

# ROADMAP section 61. A SessionStart hook's STDERR is not shown to the user at startup, so a failed fetch used to
# surface later as a bare ENOENT from /mcp. Every outcome the user must act on is now ALSO printed on STDOUT as hook
# JSON. curl and uname are faked on PATH; tar and sha256sum are real.
# BRANCH 21: the hook now reads $OSTYPE/$HOSTTYPE (bash builtins) and only falls back to uname for a platform bash does
# not name, so every row pins OSTYPE/HOSTTYPE (bash honours both from the environment - measured) and the fake uname
# is exercised only by the rows that pick an unnamed OSTYPE on purpose.
AfterAll {
    if (-not $IsWindows -and $script:NoJqPath) { Remove-TestPath $script:NoJqPath }
}
BeforeAll {
    . (Join-Path $PSScriptRoot 'BashHookHelpers.ps1')
    $script:NoJqPath = New-NoJqPath
    $script:Hook = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'clavity-dotnet/plugin/hooks/fetch-clavity-ls.sh'
    $script:Bash = Get-GitBashOrThrow
    $script:Asset = 'clavity-ls-linux-x64-9.9.9.tar.gz'

    function New-Fx {
        $root = New-TestTempPath 'fcl'
        $fx = [pscustomobject]@{
            Root = $root; Data = (Join-Path $root 'data'); PluginRoot = (Join-Path $root 'plugin')
            Shim = (Join-Path $root 'shim'); Srv = (Join-Path $root 'srv'); Home = (Join-Path $root 'home')
        }
        # The fixture HOME, with ~/.local/bin already in it. The hook keeps a clavity-ls launcher at $HOME/.local/bin on the
        # stamp-current path and after a fetch, so a row that inherited the host HOME would link into the developer's own
        # ~/.local/bin. Invoke-Fetch hands EVERY row this HOME.
        $fx | Add-Member -NotePropertyName Link -NotePropertyValue (Join-Path $fx.Home '.local/bin/clavity-ls')
        New-Item -ItemType Directory -Path $fx.Data, $fx.PluginRoot, $fx.Shim, $fx.Srv, (Join-Path $fx.Home '.local/bin') | Out-Null
        # Windows HOST: the lib's once-per-version OPT-OUT stamp (.optout-note, its own; not .path-note, the not-on-PATH
        # stamp) that makes Invoke-Fetch's launcher opt-out SILENT (see there). A row that needs the opt-out note on Windows
        # deletes it.
        if ($IsWindows) {
            New-Item -ItemType Directory -Path (Join-Path $fx.Data 'bin') | Out-Null
            [IO.File]::WriteAllText((Join-Path $fx.Data 'bin/.optout-note.9.9.9'), '')
        }
        [IO.File]::WriteAllText((Join-Path $fx.PluginRoot 'plugin.json'), "{ `"name`": `"clavity`", `"version`": `"9.9.9`" }`n")
        # The served archive (a stand-in binary named as the linux-x64 RID ships it) and its checksum.
        $p = $fx.Srv -replace '\\', '/'
        & $script:Bash -c "cd '$p' && printf 'BIN' > clavity-ls && tar -czf $($script:Asset) clavity-ls && rm clavity-ls && sha256sum $($script:Asset) > $($script:Asset).sha256"
        # Fake uname: Linux x86_64. Fake curl: modes via FAKE_CURL (fail | noasset | ok).
        [IO.File]::WriteAllText((Join-Path $fx.Shim 'uname'), "#!/usr/bin/env bash`ncase `"`$1`" in -s) echo `"`${FAKE_UNAME_S:-Linux}`";; -m) echo x86_64;; esac`n")
        $curl = @'
#!/usr/bin/env bash
out=""; url=""; all="$*"
while [ $# -gt 0 ]; do case "$1" in -o) out="$2"; shift 2;; -H) shift 2;; -*) shift;; *) url="$1"; shift;; esac; done
[ -n "${FAKE_LOG:-}" ] && [ -n "$url" ] && printf '%s\n' "$url" >> "$FAKE_LOG"
[ -n "${FAKE_ARGS:-}" ] && printf '%s\n' "$all" >> "$FAKE_ARGS"
case "${FAKE_CURL:-ok}" in fail) exit 22;; esac
if [ -n "$out" ]; then
  [ -n "${FAKE_RACE_FILE:-}" ] && { mkdir -p "${FAKE_RACE_FILE%/*}"; printf RACER > "$FAKE_RACE_FILE"; chmod +x "$FAKE_RACE_FILE"; }
  [ -n "${FAKE_ON_DOWNLOAD:-}" ] && eval "$FAKE_ON_DOWNLOAD"
  cp "$FAKE_SRV/${url##*/}" "$out" || exit 22; exit 0
fi
case "${FAKE_CURL:-ok}" in
  noasset) printf '[{"assets":[]}]';;
  shafirst) bad=${FAKE_ASSET//./x}; printf '[{"assets":[{"name":"%s","browser_download_url":"https://x/bad/%s"},{"name":"%s.sha256","browser_download_url":"https://x/s/%s.sha256"},{"name":"%s","browser_download_url":"https://x/d/%s"}]}]' "$bad" "$bad" "$FAKE_ASSET" "$FAKE_ASSET" "$FAKE_ASSET" "$FAKE_ASSET";;
  ok) printf '[{"assets":[{"name":"%s","browser_download_url":"https://x/d/%s"},{"name":"%s.sha256","browser_download_url":"https://x/d/%s.sha256"}]}]' "$FAKE_ASSET" "$FAKE_ASSET" "$FAKE_ASSET" "$FAKE_ASSET";;
esac
'@
        [IO.File]::WriteAllText((Join-Path $fx.Shim 'curl'), $curl)
        Set-ShimExecutable -Path (Join-Path $fx.Shim 'uname'), (Join-Path $fx.Shim 'curl')
        # FIXTURE SANITY: Git Bash must resolve the extension-less shims ahead of its own uname/curl, or every row
        # below fails for a reason that has nothing to do with the hook.
        (& $script:Bash -c ((Get-BashCygpathPrelude) + '; ' + 'PATH="$p:$PATH"; uname -s; type -P curl') _ $fx.Shim | Out-String) | Should -Match '(?s)^Linux\s+\S*/shim/curl'
        return $fx
    }
    function Invoke-Fetch($Fx, [string]$Mode, [string]$Data = $Fx.Data, [switch]$NoPluginContext, [switch]$NoJq, [switch]$HomeOffPath, [switch]$Launcher, [string]$OsType = 'linux-gnu', [string]$HostType = 'x86_64', [hashtable]$Extra = @{}) {
        # NOT Invoke-BashHook: Git's bin/bash.exe launcher puts its own dirs ahead of a PATH handed in from Windows,
        # so the fake uname/curl were ignored and the hook queried the REAL GitHub API (measured). The shim dir is
        # prepended INSIDE bash, the same way the fixture-sanity line in New-Fx proves it resolves.
        # HOME is the fixture's for EVERY row (see New-Fx), and its .local/bin goes on the PATH the hook sees unless
        # -HomeOffPath: the launcher's "already on PATH" test then holds, so the rows that do not concern the launcher stay
        # as silent as before it existed. The entry is spelled "$HOME/.local/bin" INSIDE bash, the exact string the lib
        # looks for, so it matches whatever form MSYS gives HOME.
        $vars = @{
            FAKE_CURL = $Mode; FAKE_SRV = ($Fx.Srv -replace '\\', '/'); FAKE_ASSET = $script:Asset
            CLAUDE_PLUGIN_ROOT = $Fx.PluginRoot; CLAUDE_PLUGIN_DATA = $(if ($NoPluginContext) { '' } else { $Data })
            OSTYPE = $OsType; HOSTTYPE = $HostType; HOME = $Fx.Home
        }
        # Windows HOST: every row opts OUT of the launcher unless -Launcher. The rows pin OSTYPE=linux-gnu, so the lib takes
        # its Unix branch, and Git Bash's `ln -s` makes a COPY unless MSYS=winsymlinks:native* is set: the next hook run in
        # the same fixture would meet that copy and say "is not a clavity link". New-Fx pre-creates the once-per-version
        # stamp, so the opt-out is silent. The production Windows path (the lib's msys branch) is pinned elsewhere: the
        # windows rows of clavity-ls-launcher-lib.Tests.ps1 and the steady-state row of hook-spawn-budget.Rows.ps1.
        if ($IsWindows -and -not $Launcher) { $vars.CLAVITY_SKIP_PATH = '1' }
        foreach ($k in $Extra.Keys) { $vars[$k] = $Extra[$k] }
        $homePath = if ($HomeOffPath) { '' } else { '$HOME/.local/bin:' }
        $errFile = [IO.Path]::GetTempFileName()
        # HOME is set in THIS process for the child to inherit, so the host value is put back afterwards, not removed:
        # pwsh, git and every later row would otherwise run without a HOME.
        $saved = @{}
        foreach ($k in $vars.Keys) { $saved[$k] = [Environment]::GetEnvironmentVariable($k) }
        try {
            foreach ($k in $vars.Keys) { Set-Item -Path "Env:$k" -Value $vars[$k] }
            # -NoJq drops every PATH directory holding a jq, so the hook takes its grep fallback. MEASURED: this box's
            # Git Bash finds jq in the portable-tools dir, so without it the fallback never runs here.
            $cmd = if ($NoJq) {
                (Get-BashCygpathPrelude) + '; ' + 'PATH="' + $homePath + '$p:$3"; command -v jq >/dev/null && { echo "fixture: jq still on PATH" >&2; exit 99; }
                 bash "$2" </dev/null'
            } else { (Get-BashCygpathPrelude) + '; ' + 'PATH="' + $homePath + '$p:$PATH" bash "$2" </dev/null' }
            $out = & $script:Bash -c $cmd _ $Fx.Shim ($script:Hook -replace '\\', '/') @(if ($NoJq) { $script:NoJqPath }) 2>$errFile | Out-String
            $code = $LASTEXITCODE
            return [pscustomobject]@{ StdOut = $out.Trim(); StdErr = "$(Get-Content -Raw -LiteralPath $errFile)".Trim(); ExitCode = $code }
        } finally {
            foreach ($k in $vars.Keys) {
                if ($null -eq $saved[$k]) { Remove-Item -Path "Env:$k" -ErrorAction SilentlyContinue } else { Set-Item -Path "Env:$k" -Value $saved[$k] }
            }
            Remove-Item -LiteralPath $errFile -ErrorAction SilentlyContinue
        }
    }
    function Set-Installed($Fx) {
        # The stamp-current state without a fetch (a fetch would itself place the launcher): the binary, executable, and
        # the version stamp, as a previous session left them.
        $bin = Join-Path $Fx.Data 'bin'
        New-Item -ItemType Directory -Force -Path $bin | Out-Null
        [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe'), 'BIN'); [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.9')
        Set-ShimExecutable -Path (Join-Path $bin 'clavity-ls.exe')
        # Issue #156: the plugin's MCP server runs from the immutable versioned copy, so "installed" includes it.
        $ver = Join-Path $Fx.Data 'versions/9.9.9'
        New-Item -ItemType Directory -Force -Path $ver | Out-Null
        [IO.File]::WriteAllText((Join-Path $ver 'clavity-ls.exe'), 'BIN')
        Set-ShimExecutable -Path (Join-Path $ver 'clavity-ls.exe')
    }
    function Test-LauncherLink($Fx) {
        # A symlink, AND the same file as the fixture binary ([ -ef ] follows the link and compares inodes).
        & $script:Bash -c '[ -L "$1" ] && [ "$1" -ef "$2" ]' _ ($Fx.Link -replace '\\', '/') ((Join-Path $Fx.Data 'bin/clavity-ls.exe') -replace '\\', '/')
        return ($LASTEXITCODE -eq 0)
    }
    function Set-Archive($Fx, [string]$Member) {
        # Re-pack the served archive so its ONLY member is $Member (and refresh the .sha256 the hook verifies). New-Fx packs the
        # linux-x64 shape, a member literally named clavity-ls; the win-x64 RID ships clavity-ls.exe (test-audit B21 R3, pp-1).
        $p = $Fx.Srv -replace '\\', '/'
        & $script:Bash -c "cd '$p' && rm -rf w $($script:Asset) $($script:Asset).sha256 && mkdir w && printf 'BIN' > 'w/$Member' && tar -C w -czf $($script:Asset) '$Member' && rm -rf w && sha256sum $($script:Asset) > $($script:Asset).sha256"
        $LASTEXITCODE | Should -Be 0 -Because 'the fixture archive must have been re-packed'
    }
    function Get-Message($Res) {
        # stdout must be exactly ONE JSON object Claude Code can parse.
        $j = $Res.StdOut | ConvertFrom-Json
        $j.hookSpecificOutput.hookEventName | Should -BeExactly 'SessionStart'
        $j.hookSpecificOutput.additionalContext | Should -BeExactly $j.systemMessage
        return $j.systemMessage
    }
}

Describe 'fetch-clavity-ls.sh tells the user what happened' {
    It 'says nothing outside a plugin context' {
        $fx = New-Fx
        try {
            $res = Invoke-Fetch $fx 'ok' -NoPluginContext
            $res.ExitCode | Should -Be 0
            $res.StdOut | Should -BeNullOrEmpty
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'reports a FAILED release lookup on stdout, naming where the binary belongs, and places nothing' {
        $fx = New-Fx
        try {
            $res = Invoke-Fetch $fx 'fail'
            $res.ExitCode | Should -Be 0
            $msg = Get-Message $res
            $msg | Should -Match 'release lookup failed'
            $msg | Should -Match 'versions/9\.9\.9/clavity-ls\.exe'
            $res.StdErr | Should -Match 'release lookup failed'
            Test-Path (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'reports a release with NO matching asset on stdout, naming the asset it looked for' {
        $fx = New-Fx
        try {
            $msg = Get-Message (Invoke-Fetch $fx 'noasset')
            $msg | Should -Match ([regex]::Escape("no release asset named $($script:Asset)"))
            Test-Path (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'reports a sha256 MISMATCH on stdout and places nothing' {
        $fx = New-Fx
        try {
            Set-Content -LiteralPath (Join-Path $fx.Srv "$($script:Asset).sha256") -Value ('0' * 64 + "  $($script:Asset)") -NoNewline
            $msg = Get-Message (Invoke-Fetch $fx 'ok')
            $msg | Should -Match 'sha256 mismatch'
            Test-Path (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'on success places the binary, writes the stamp, and tells the user to reconnect /mcp' {
        $fx = New-Fx
        try {
            $res = Invoke-Fetch $fx 'ok'
            $msg = Get-Message $res
            $msg | Should -Match ([regex]::Escape("fetched $($script:Asset)"))
            $msg | Should -Match '/mcp'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeExactly 'BIN'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # Test-audit B21 R3 (pp-1). The hook accepts the archive member under its NATIVE name (win-x64 ships clavity-ls.exe, every other RID
    # clavity-ls) and falls back to a clavity-ls* glob. The suite only ever packed a member named exactly clavity-ls, so deleting BOTH
    # the .exe line and the glob left it green - while breaking every Windows install. Each row asserts the binary was PLACED, by content.
    It 'places the binary when the archive ships the WIN-X64 native name clavity-ls.exe' {
        $fx = New-Fx
        try {
            Set-Archive $fx 'clavity-ls.exe'
            $msg = Get-Message (Invoke-Fetch $fx 'ok')
            $msg | Should -Match ([regex]::Escape("fetched $($script:Asset)"))
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeExactly 'BIN'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'falls back to the clavity-ls* GLOB when the member carries a RID suffix' {
        $fx = New-Fx
        try {
            Set-Archive $fx 'clavity-ls-linux-x64'
            $msg = Get-Message (Invoke-Fetch $fx 'ok')
            $msg | Should -Match ([regex]::Escape("fetched $($script:Asset)"))
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeExactly 'BIN'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # The distractor: a member that matches neither name nor the glob must be REFUSED, not placed.
    It 'refuses an archive whose only member is not a clavity-ls binary, and places nothing' {
        $fx = New-Fx
        try {
            Set-Archive $fx 'readme.txt'
            $msg = Get-Message (Invoke-Fetch $fx 'ok')
            $msg | Should -Match 'contained no clavity-ls binary'
            Test-Path (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'says NOTHING when the right version is already in place' {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $again = Invoke-Fetch $fx 'fail'
            $again.ExitCode | Should -Be 0
            $again.StdOut | Should -BeNullOrEmpty -Because 'the idempotent path must not nag on every session start'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'keeps stdout valid JSON when the data path carries backslashes and a double quote' {
        $fx = New-Fx
        try {
            $odd = 'C:\Users\o"neil\data'
            $res = Invoke-Fetch $fx 'fail' -Data $odd
            $msg = Get-Message $res
            $msg | Should -Match ([regex]::Escape('C:\Users\o"neil\data/versions/9.9.9/clavity-ls.exe'))
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'keeps stdout ONE valid JSON line when the data path carries a newline and a tab' {
        $fx = New-Fx
        try {
            $res = Invoke-Fetch $fx 'fail' -Data "C:\a`nb`tc\data"
            @($res.StdOut -split "`n").Count | Should -Be 1 -Because "a raw newline inside a JSON string splits the hook output: $($res.StdOut)"
            $msg = Get-Message $res
            $msg | Should -Match ([regex]::Escape('C:\abc\data/versions/9.9.9/clavity-ls.exe'))
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'without jq, the grep fallback finds BOTH the asset and its checksum (a bad checksum is caught)' {
        $fx = New-Fx
        try {
            Set-Content -LiteralPath (Join-Path $fx.Srv "$($script:Asset).sha256") -Value ('0' * 64 + "  $($script:Asset)") -NoNewline
            $res = Invoke-Fetch $fx 'ok' -NoJq
            $res.ExitCode | Should -Be 0 -Because $res.StdErr
            # A lost asset URL says "no release asset"; a lost checksum URL skips verification and says "fetched".
            Get-Message $res | Should -Match 'sha256 mismatch'
            Test-Path (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'fetches again when the stamp is current but the binary is gone' {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            Remove-Item -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe'), (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe') -Force
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match ([regex]::Escape("fetched $($script:Asset)"))
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeExactly 'BIN'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe') | Should -BeExactly 'BIN'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # --- BRANCH 21 (Task 8) ---------------------------------------------------------------------------------------------

    # ROADMAP section 64. mktemp can fail (a full or read-only TMPDIR); the hook must say so and place NOTHING. Without the
    # handler the script carries on with an EMPTY _tmp and the failure surfaces one step later as "download failed", naming a
    # URL, which sends the user looking at the network for a disk problem.
    It 'notes "mktemp failed" and places NOTHING when mktemp exits non-zero (ROADMAP section 64)' {
        $fx = New-Fx
        try {
            [IO.File]::WriteAllText((Join-Path $fx.Shim 'mktemp'), "#!/usr/bin/env bash`nexit 1`n")
            Set-ShimExecutable -Path (Join-Path $fx.Shim 'mktemp')
            $res = Invoke-Fetch $fx 'ok'
            $res.ExitCode | Should -Be 0
            Get-Message $res | Should -Match 'mktemp failed'
            Test-Path (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # The no-jq path used to take `grep -o "https://[^\"]*/$ASSET" | head -1`, which matches the PREFIX of the .sha256 URL too, so a
    # release listing the checksum FIRST (in a different directory) made the hook download the wrong place. The log is what
    # shows it: the fake curl records every URL it is asked for.
    It 'on the no-jq path requests the plain asset URL and the .sha256 URL, even when a decoy and the checksum are listed first' {
        $fx = New-Fx
        try {
            $log = Join-Path $fx.Root 'curl.log'
            $res = Invoke-Fetch $fx 'shafirst' -NoJq -Extra @{ FAKE_LOG = ($log -replace '\\', '/') }
            Get-Message $res | Should -Match 'fetched' -Because $res.StdErr
            $asked = @(Get-Content -LiteralPath $log)
            $asked | Should -Contain "https://x/d/$($script:Asset)" -Because 'the asset must come from its own browser_download_url field'
            $asked | Should -Contain "https://x/s/$($script:Asset).sha256"
            $asked | Should -Not -Contain "https://x/s/$($script:Asset)" -Because 'that is the prefix of the checksum URL, not an asset'
            # A DECOY listed first whose name differs from the asset only where the asset has dots (9x9x9xtarxgz): an
            # unescaped dot is a wildcard and would take it.
            @($asked | Where-Object { $_ -like 'https://x/bad/*' }).Count | Should -Be 0 -Because 'the dots in the asset name are literal dots'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # Platform -> RID. A table, not one case: each arm is a different line, and noasset mode puts the RID the hook chose into
    # the note, so the row reads the DECISION back instead of inferring it. The 'solaris2' row is the fallback arm: bash names
    # no such platform, so the fake uname (Linux) decides.
    It 'maps OSTYPE <os> / HOSTTYPE <arch> to <rid>' -ForEach @(
        @{ os = 'linux-gnu';  arch = 'x86_64';  rid = 'linux-x64' }
        @{ os = 'darwin23.0'; arch = 'arm64';   rid = 'osx-arm64' }
        @{ os = 'darwin22';   arch = 'aarch64'; rid = 'osx-arm64' }
        @{ os = 'darwin22';   arch = 'x86_64';  rid = 'osx-x64' }
        @{ os = 'msys';       arch = 'x86_64';  rid = 'win-x64' }
        @{ os = 'cygwin';     arch = 'x86_64';  rid = 'win-x64' }
        @{ os = 'solaris2';   arch = 'sparc';   rid = 'linux-x64' }
    ) {
        $fx = New-Fx
        try {
            $msg = Get-Message (Invoke-Fetch $fx 'noasset' -OsType $os -HostType $arch)
            $msg | Should -Match ([regex]::Escape("no release asset named clavity-ls-$rid-9.9.9.tar.gz"))
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'refuses a platform neither bash nor uname names, saying what it saw' {
        $fx = New-Fx
        try {
            $msg = Get-Message (Invoke-Fetch $fx 'noasset' -OsType 'plan9' -HostType 'mips' -Extra @{ FAKE_UNAME_S = 'Plan9' })
            $msg | Should -Match ([regex]::Escape("unsupported platform 'Plan9/x86_64'"))
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'reads the version from a PRETTY-PRINTED manifest, and refuses a manifest with none' {
        $fx = New-Fx
        try {
            [IO.File]::WriteAllText((Join-Path $fx.PluginRoot 'plugin.json'), "{`n  `"name`": `"clavity`",`n  `"version`": `"9.9.9`"`n}`n")
            (Get-Message (Invoke-Fetch $fx 'noasset')) | Should -Match ([regex]::Escape("clavity-ls-linux-x64-9.9.9.tar.gz"))
            [IO.File]::WriteAllText((Join-Path $fx.PluginRoot 'plugin.json'), "{`n  `"name`": `"clavity`"`n}`n")
            (Get-Message (Invoke-Fetch $fx 'noasset')) | Should -Match 'could not read plugin version'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # Capstone R4 (mutant: drop the `break` after the first "version" match, so the LAST version-bearing line wins). The manifest
    # version is the top-level one, which the old sed took from the FIRST such line; a nested "version" later must not override it.
    It 'takes the version from the FIRST line that carries one, not a later nested one' {
        $fx = New-Fx
        try {
            [IO.File]::WriteAllText((Join-Path $fx.PluginRoot 'plugin.json'), "{`n  `"name`": `"clavity`",`n  `"version`": `"9.9.9`",`n  `"engines`": {`n    `"host`": { `"version`": `"1.0.0`" }`n  }`n}`n")
            (Get-Message (Invoke-Fetch $fx 'noasset')) | Should -Match ([regex]::Escape("clavity-ls-linux-x64-9.9.9.tar.gz"))
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # The version becomes a path component (versions/<VER>/), a symlink target and the asset name. A manifest value that is
    # not a plain version token is refused before any of those is built, so it can never name a directory outside versions/.
    It 'refuses a manifest version that is not a plain version token: <Bad>' -ForEach @(
        @{ Bad = '../../evil' }, @{ Bad = '1.0/2' }, @{ Bad = '..' }, @{ Bad = '.hidden' }, @{ Bad = '1.0 0' }, @{ Bad = '1.0;x' }, @{ Bad = '1..0' }, @{ Bad = '-1.0' }, @{ Bad = '_1.0' }, @{ Bad = '+1.0' }, @{ Bad = ' 1.0' }, @{ Bad = '1.0 ' }
    ) {
        $fx = New-Fx
        try {
            [IO.File]::WriteAllText((Join-Path $fx.PluginRoot 'plugin.json'), "{ `"name`": `"clavity`", `"version`": `"$Bad`" }`n")
            $log = Join-Path $fx.Root 'curl.log'
            $msg = Get-Message (Invoke-Fetch $fx 'noasset' -Extra @{ FAKE_LOG = $log })
            $msg | Should -Match 'plugin manifest names an invalid version'
            # Refused before the network and before any directory is made for it.
            Test-Path -LiteralPath $log | Should -BeFalse
            Test-Path -LiteralPath (Join-Path $fx.Data 'versions') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # The distractor for the row above: a prerelease and build suffix is a valid version and must still be looked up.
    # Every release so far has a zero in its version, and a version may carry upper case and an underscore: a check that refused any
    # of them would refuse to install the plugin at all. (The rows above use 9.9.9 and 1.2.3-rc.1+build5, which have none.)
    It 'accepts a version token with a zero, upper case or an underscore: <V>' -ForEach @(
        @{ V = '0.21.0' }, @{ V = '1.0.0-RC.1+SHA_5' }, @{ V = 'V1.0.0' }
    ) {
        $fx = New-Fx
        try {
            [IO.File]::WriteAllText((Join-Path $fx.PluginRoot 'plugin.json'), "{ `"name`": `"clavity`", `"version`": `"$V`" }`n")
            (Get-Message (Invoke-Fetch $fx 'noasset')) | Should -Match ([regex]::Escape("clavity-ls-linux-x64-$V.tar.gz"))
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # The same rule in a locale that collates a-acute inside a-z (glibc en_US.UTF-8 with globasciiranges off, which BASH_ENV
    # arranges): without LC_ALL=C in the check, such a version would pass. Where the locale is not installed this cannot fail.
    It 'refuses a version with a letter outside ASCII, whatever the locale' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            [IO.File]::WriteAllText((Join-Path $fx.PluginRoot 'plugin.json'), "{ `"name`": `"clavity`", `"version`": `"1.0.0-$([char]0xE1)`" }`n")
            $rc = Join-Path $fx.Root 'bashenv'; [IO.File]::WriteAllText($rc, "shopt -u globasciiranges 2>/dev/null`n")
            (Get-Message (Invoke-Fetch $fx 'noasset' -Extra @{ BASH_ENV = $rc; LC_ALL = 'en_US.UTF-8' })) | Should -Match 'plugin manifest names an invalid version'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'accepts a version with a prerelease and a build suffix' {
        $fx = New-Fx
        try {
            [IO.File]::WriteAllText((Join-Path $fx.PluginRoot 'plugin.json'), "{ `"name`": `"clavity`", `"version`": `"1.2.3-rc.1+build5`" }`n")
            (Get-Message (Invoke-Fetch $fx 'noasset')) | Should -Match ([regex]::Escape('clavity-ls-linux-x64-1.2.3-rc.1+build5.tar.gz'))
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'fetches again when the stamp names a DIFFERENT version, and stays quiet when the stamp has a trailing newline' {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version'
            [IO.File]::WriteAllText($stamp, '9.9.8')
            # Issue #156: a stamp for another version is an UPGRADE only when this version's own directory is not installed yet
            # (with it installed the hook resumes without a download: see the resume row in the #156 block).
            Remove-Item -LiteralPath (Join-Path $fx.Data 'versions') -Recurse -Force
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched' -Because 'a stamp for another version means a plugin upgrade: re-fetch'
            [IO.File]::WriteAllText($stamp, "9.9.9`n")
            (Invoke-Fetch $fx 'fail').StdOut | Should -BeNullOrEmpty -Because 'a hand-edited stamp ending in a newline is still the right version'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'strips EVERY control character from the escaped message but keeps a space and DEL' {
        $fx = New-Fx
        try {
            $odd = 'C:\a' + [char]1 + 'b' + [char]27 + 'c' + [char]31 + 'd e' + [char]127 + 'f\data'
            $msg = Get-Message (Invoke-Fetch $fx 'fail' -Data $odd)
            $msg | Should -Match ([regex]::Escape('C:\abcd e' + [char]127 + 'f\data/versions/9.9.9/clavity-ls.exe')) -Because 'C0 (0x01-0x1f) is deleted, 0x20 and 0x7f are not'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # --- the PATH launcher (clavity-ls-launcher-lib.sh) ----------------------------------------------------------------------
    # The hook keeps ~/.local/bin/clavity-ls on the stamp-current path and after a successful fetch, never on a failure path.
    # Every row runs with OSTYPE=linux-gnu, so the lib takes its Unix branch; the rows that assert a symlink are LinuxOnly
    # because Git for Windows' `ln -s` makes a COPY unless MSYS=winsymlinks:native* is set (clavity-ls-launcher-lib.Tests.ps1).

    It 'on the stamp-current path, creates the launcher and stays silent when ~/.local/bin is on PATH' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Set-Installed $fx
            # 'fail': a run that left the stamp-current path would say "release lookup failed".
            $res = Invoke-Fetch $fx 'fail' -Launcher
            $res.ExitCode | Should -Be 0
            $res.StdOut | Should -BeNullOrEmpty -Because 'the steady state must not nag on every session start'
            Test-LauncherLink $fx | Should -BeTrue -Because "$($fx.Link) must be a symlink to the fixture binary"
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # LinuxOnly: on Windows the second run would meet the COPY Git Bash's `ln -s` left (see Invoke-Fetch).
    It 'on the stamp-current path, says NOT on PATH once when ~/.local/bin is off PATH' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Set-Installed $fx
            $res = Invoke-Fetch $fx 'fail' -HomeOffPath -Launcher
            $res.ExitCode | Should -Be 0
            Get-Message $res | Should -Match ([regex]::Escape('export PATH'))
            $again = Invoke-Fetch $fx 'fail' -HomeOffPath -Launcher
            $again.ExitCode | Should -Be 0
            $again.StdOut | Should -BeNullOrEmpty -Because 'the NOT-on-PATH note is given once per version, not on every session start'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'after a successful fetch, the launcher exists' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok' -Launcher) | Should -Match ([regex]::Escape("fetched $($script:Asset)"))
            Test-LauncherLink $fx | Should -BeTrue -Because "$($fx.Link) must be a symlink to the fetched binary"
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # Claude Code reads the hook's stdout as ONE JSON object: the launcher's note is folded into the success message, not
    # printed as a second object. Both OSes: the Unix branch places the link (a copy on Windows) and then, in the same first
    # run, says NOT on PATH.
    It 'after a successful fetch with ~/.local/bin off PATH, stdout is ONE JSON object naming both the asset and export PATH' {
        $fx = New-Fx
        try {
            Remove-Item -LiteralPath (Join-Path $fx.Data 'bin/.path-note.9.9.9') -ErrorAction SilentlyContinue
            $res = Invoke-Fetch $fx 'ok' -HomeOffPath -Launcher
            $res.ExitCode | Should -Be 0
            $msg = Get-Message $res
            $msg | Should -Match ([regex]::Escape("fetched $($script:Asset)"))
            $msg | Should -Match ([regex]::Escape('export PATH'))
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'on a failed lookup, no launcher is created' {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'fail' -Launcher) | Should -Match 'release lookup failed'
            # Get-ChildItem -Force lists a dangling link too, which Test-Path would not.
            @(Get-ChildItem -Force -LiteralPath (Join-Path $fx.Home '.local/bin')).Count | Should -Be 0 -Because 'a failure path must not touch ~/.local/bin'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'CLAVITY_SKIP_PATH=1 creates no launcher on the stamp-current path' {
        $fx = New-Fx
        try {
            Set-Installed $fx
            Remove-Item -LiteralPath (Join-Path $fx.Data 'bin/.optout-note.9.9.9') -ErrorAction SilentlyContinue
            $res = Invoke-Fetch $fx 'fail' -Launcher -Extra @{ CLAVITY_SKIP_PATH = '1' }
            $res.ExitCode | Should -Be 0
            # The lib's skip note is what proves the hook REACHED the launcher step on the stamp-current path (a hook that never
            # called it would also leave ~/.local/bin empty).
            Get-Message $res | Should -Match 'PATH launcher skipped \(CLAVITY_SKIP_PATH=1\)'
            @(Get-ChildItem -Force -LiteralPath (Join-Path $fx.Home '.local/bin')).Count | Should -Be 0 -Because 'CLAVITY_SKIP_PATH=1 opts out of the launcher'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

Describe 'fetch-clavity-ls.sh bounds the network and refuses what it cannot verify' {
    It 'passes connect and total timeouts to the lookup, the download and the checksum fetch' {
        $fx = New-Fx
        try {
            $argsLog = Join-Path $fx.Root 'args.log'
            $null = Invoke-Fetch $fx 'ok' -Extra @{ FAKE_ARGS = ($argsLog -replace '\\', '/') }
            $calls = @(Get-Content -LiteralPath $argsLog)
            $calls | Should -HaveCount 3
            $lookup = @($calls | Where-Object { $_ -match 'api\.github\.com' })
            $asset = @($calls | Where-Object { $_ -match 'tar\.gz(\s|$)' -and $_ -notmatch 'sha256' })
            $sum = @($calls | Where-Object { $_ -match '\.sha256' })
            $lookup | Should -HaveCount 1; $asset | Should -HaveCount 1; $sum | Should -HaveCount 1
            $lookup[0] | Should -Match '--connect-timeout 5 --max-time 30'
            $asset[0] | Should -Match '--connect-timeout 5 --max-time 90'
            $sum[0] | Should -Match '--connect-timeout 5 --max-time 30'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'a failed lookup writes a negative stamp, and the next event inside 10 minutes makes NO network call' {
        $fx = New-Fx
        try {
            $log = Join-Path $fx.Root 'urls.log'; $extra = @{ FAKE_LOG = ($log -replace '\\', '/') }
            $null = Invoke-Fetch $fx 'fail' -Extra $extra
            $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version.fail'
            Test-Path -LiteralPath $stamp | Should -BeTrue
            (Get-Content -Raw -LiteralPath $stamp).Trim() | Should -Match '^[0-9]+$'
            Remove-Item -LiteralPath $log -ErrorAction SilentlyContinue
            $res = Invoke-Fetch $fx 'ok' -Extra $extra
            $res.ExitCode | Should -Be 0
            $res.StdOut | Should -BeNullOrEmpty
            Test-Path -LiteralPath $log | Should -BeFalse -Because 'inside the backoff window the hook must not touch the network'
            Test-Path -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'retries once the negative stamp is older than 10 minutes, and a success clears it' {
        $fx = New-Fx
        try {
            New-Item -ItemType Directory -Path (Join-Path $fx.Data 'bin') -Force | Out-Null
            $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version.fail'
            [IO.File]::WriteAllText($stamp, ([string]([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() - 3600)))
            $msg = Get-Message (Invoke-Fetch $fx 'ok')
            $msg | Should -Match 'fetched'
            Test-Path -LiteralPath $stamp | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'refuses to install when a checksum asset exists but no sha256 tool does, writing no version stamp' {
        $fx = New-Fx
        try {
            # CLAVITY_SHA_TOOLS lists the tools the hook may try; 'none' matches neither sha256sum nor shasum. A restricted-PATH fixture
            # was tried first and broke under Git Bash on Windows (copied binaries cannot find their runtime), so the hook takes the list.
            $r = Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_SHA_TOOLS = 'none' }
            $r.ExitCode | Should -Be 0 -Because $r.StdErr
            ($r.StdOut | ConvertFrom-Json).systemMessage | Should -Match 'neither sha256sum nor shasum'
            Test-Path -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeFalse
            Test-Path -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'installs and says UNVERIFIED when the release publishes no checksum asset' {
        $fx = New-Fx
        try {
            # a curl mode that lists the archive but no .sha256
            $c = Get-Content -Raw -LiteralPath (Join-Path $fx.Shim 'curl')
            $c = $c.Replace("  ok) printf", "  nosum) printf '[{`"assets`":[{`"name`":`"%s`",`"browser_download_url`":`"https://x/d/%s`"}]}]' `"`$FAKE_ASSET`" `"`$FAKE_ASSET`";;`n  ok) printf")
            [IO.File]::WriteAllText((Join-Path $fx.Shim 'curl'), $c)
            $msg = Get-Message (Invoke-Fetch $fx 'nosum')
            $msg | Should -Match 'UNVERIFIED'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeExactly 'BIN'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

# Issue #156. A single-file clavity-ls re-opens ITS OWN EXE BY PATH every time it lazily loads an assembly (dotnet/runtime
# v10.0.0 src/coreclr/vm/peimage.cpp:763-797), so replacing the file a running process started from - in place, with rename-aside,
# or with cp -f - breaks that process (measured: FileNotFoundException). The hook therefore installs each version into its OWN
# directory and never touches an installed one; the stable bin/clavity-ls.exe is only an entry point that points at the current one.
Describe 'fetch-clavity-ls.sh never replaces a binary a running server may be using (issue #156)' {
    It 'installs into its own versions directory and points the stable bin entry at it' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match ([regex]::Escape('versions/9.9.9/clavity-ls.exe'))
            $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            Get-Content -Raw -LiteralPath $ver | Should -BeExactly 'BIN'
            $stable = Join-Path $fx.Data 'bin/clavity-ls.exe'
            (Get-Item -LiteralPath $stable).LinkType | Should -BeExactly 'SymbolicLink'
            (Get-Item -LiteralPath $stable).LinkTarget | Should -BeExactly '../versions/9.9.9/clavity-ls.exe'
            Get-Content -Raw -LiteralPath $stable | Should -BeExactly 'BIN'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'leaves a previously installed version byte-for-byte and inode-for-inode untouched when a new one arrives' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            # A previous plugin version left its binary in its own directory, with the stamp naming it.
            $old = Join-Path $fx.Data 'versions/9.9.8'
            New-Item -ItemType Directory -Force -Path $old, (Join-Path $fx.Data 'bin') | Out-Null
            [IO.File]::WriteAllText((Join-Path $old 'clavity-ls.exe'), 'OLD-BUILD'); Set-ShimExecutable -Path (Join-Path $old 'clavity-ls.exe')
            [IO.File]::WriteAllText((Join-Path $fx.Data 'bin/.clavity-ls.version'), '9.9.8')
            & $script:Bash -c 'ln -s ../versions/9.9.8/clavity-ls.exe "$1"' _ ((Join-Path $fx.Data 'bin/clavity-ls.exe') -replace '\\', '/')
            $before = & $script:Bash -c 'ls -i "$1"; wc -c < "$1"' _ (($old -replace '\\', '/') + '/clavity-ls.exe')
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            Get-Content -Raw -LiteralPath (Join-Path $old 'clavity-ls.exe') | Should -BeExactly 'OLD-BUILD'
            (& $script:Bash -c 'ls -i "$1"; wc -c < "$1"' _ (($old -replace '\\', '/') + '/clavity-ls.exe')) | Should -BeExactly $before
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe') | Should -BeExactly 'BIN'
            (Get-Item -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe')).LinkTarget | Should -BeExactly '../versions/9.9.9/clavity-ls.exe'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'leaves no staging file behind after a successful install' {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            # The binary and the record of its sha256 (review fold I1), nothing else.
            @(Get-ChildItem -LiteralPath (Join-Path $fx.Data 'versions/9.9.9') -Force | ForEach-Object Name | Sort-Object) | Should -BeExactly @('.clavity-ls.sha256', 'clavity-ls.exe')
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'with the Windows strategy (a real copy, not a link) still places a complete stable entry and moves the old one aside' {
        $fx = New-Fx
        try {
            $bin = Join-Path $fx.Data 'bin'
            New-Item -ItemType Directory -Force -Path $bin | Out-Null
            [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe'), 'FLAT-OLD'); Set-ShimExecutable -Path (Join-Path $bin 'clavity-ls.exe')
            $res = Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' }
            Get-Message $res | Should -Match 'fetched'
            (Get-Item -LiteralPath (Join-Path $bin 'clavity-ls.exe')).LinkType | Should -BeNullOrEmpty
            Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeExactly 'BIN'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe') | Should -BeExactly 'BIN'
            # The previous flat file was RENAMED, never overwritten in place: whatever still runs from it keeps a file.
            $aside = @(Get-ChildItem -LiteralPath $bin -Filter 'clavity-ls.exe.old.*' -Force)
            $aside.Count | Should -Be 1
            Get-Content -Raw -LiteralPath $aside[0].FullName | Should -BeExactly 'FLAT-OLD'
            # The name carries the epoch of the MOVE (a rename keeps the old binary's own mtime, so the sweep cannot go by that).
            ($aside[0].Name -match '\.old\.(\d+)\.\d+$') | Should -BeTrue -Because $aside[0].Name
            [Math]::Abs([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() - [long]$Matches[1]) | Should -BeLessThan 120
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'resumes from an installed versioned binary WITHOUT touching the network when only the stamp or stable entry is stale' {
        $fx = New-Fx
        try {
            Set-Installed $fx
            Remove-Item -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') -Force
            $log = Join-Path $fx.Root 'curl.log'
            Invoke-Fetch $fx 'ok' -Extra @{ FAKE_LOG = ($log -replace '\\', '/') } | Out-Null
            Test-Path -LiteralPath $log | Should -BeFalse -Because 'an installed versioned binary needs no download'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # Review fold I1. Hooks up to 0.21.0 place their download with `cp -f "$_bin" "$TARGET"`, and TARGET is now a symlink into
    # versions/<VER>/. cp opens the destination for writing THROUGH the link, so a writable versioned binary is overwritten in
    # place and the next run of the newer hook trusts it. A read-only one makes that open fail, and cp -f then replaces the
    # LINK instead (measured with GNU cp). The statements below are the old hook's own placement lines, in its order.
    It 'keeps an installed version intact when a pre-versioned hook copies its binary over the stable link' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        if ((& id -u) -eq '0') { Set-ItResult -Skipped -Because 'APPROVED:NotAsRoot: root ignores a read-only file, so nothing can stop its copy through the link'; return }
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $bin = Join-Path $fx.Data 'bin'; $entry = Join-Path $bin 'clavity-ls.exe'; $stamp = Join-Path $bin '.clavity-ls.version'
            $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            (Get-Item -LiteralPath $entry).LinkType | Should -BeExactly 'SymbolicLink'
            $old = Join-Path $fx.Root 'old-binary'; [IO.File]::WriteAllText($old, 'OLD-9.9.8')
            & $script:Bash -c 'cp -f "$1" "$2" 2>/dev/null || exit 9; chmod +x "$2" 2>/dev/null; printf %s 9.9.8 > "$3"' _ $old $entry $stamp
            $LASTEXITCODE | Should -Be 0
            Get-Content -Raw -LiteralPath $ver | Should -BeExactly 'BIN' -Because 'the old hook must not be able to write into versions/'
            Get-Content -Raw -LiteralPath $entry | Should -BeExactly 'OLD-9.9.8' -Because 'the old hook still gets the entry it expects'
            # The newer hook comes back with no network: it must re-point the entry at the untouched version and re-stamp.
            $log = Join-Path $fx.Root 'curl.log'
            Invoke-Fetch $fx 'fail' -Extra @{ FAKE_LOG = $log } | Out-Null
            Test-Path -LiteralPath $log | Should -BeFalse
            (Get-Item -LiteralPath $entry).LinkType | Should -BeExactly 'SymbolicLink'
            Get-Content -Raw -LiteralPath $entry | Should -BeExactly 'BIN'
            Get-Content -Raw -LiteralPath $stamp | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # Review fold I1, the root case. A read-only file does not stop root, so the hook also records the sha256 of the binary it
    # placed and compares it whenever it is about to activate that version again (stamp or stable entry not current). It only
    # REPORTS a difference: replacing the file could break a server still running from it (issue #156 itself).
    It 'records the sha256 of the binary it placed, on one line beside it' {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $ver = Join-Path $fx.Data 'versions/9.9.9'
            $want = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $ver 'clavity-ls.exe')).Hash.ToLowerInvariant()
            Get-Content -Raw -LiteralPath (Join-Path $ver '.clavity-ls.sha256') | Should -BeExactly "$want`n"
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'reports a versioned binary that no longer matches its recorded sha256 and does not activate it' {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $bin = Join-Path $fx.Data 'bin'; $stamp = Join-Path $bin '.clavity-ls.version'
            $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            # What root's copy through the link leaves behind: other content in the versioned file, an older version in the stamp.
            # The hook made it read-only (on a Windows host too: the fixture runs the hook as linux-gnu, so it takes the link
            # strategy, and Git Bash maps chmod a-w to the read-only attribute). Root needs no such step; the test does.
            (Get-Item -LiteralPath $ver).IsReadOnly = $false
            [IO.File]::WriteAllText($ver, 'OLD-9.9.8'); [IO.File]::WriteAllText($stamp, '9.9.8')
            $log = Join-Path $fx.Root 'curl.log'
            $msg = Get-Message (Invoke-Fetch $fx 'fail' -Extra @{ FAKE_LOG = $log })
            $msg | Should -Match 'is not the binary this plugin version installed'
            $msg | Should -Match ([regex]::Escape('versions/9.9.9'))
            # .mcp.json starts the MCP server from that very file, so the message must not read as if it had been kept out of use.
            $msg | Should -Match 'MCP server .* starts from that file'
            $msg | Should -Not -Match 'NOT activated'
            $msg | Should -Not -Match 'install clavity-ls manually'
            Test-Path -LiteralPath $log | Should -BeFalse -Because 'it reports; it does not fetch over a file a server may run from'
            Get-Content -Raw -LiteralPath $stamp | Should -BeExactly '9.9.8' -Because 'a binary that failed the check is not activated'
            Get-Content -Raw -LiteralPath $ver | Should -BeExactly 'OLD-9.9.8' -Because 'the file is left for the user to remove'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # The distractors for the row above: each state that must NOT be reported, because the hook cannot know better.
    It 'activates a versioned binary without complaint when <Case>' -ForEach @(
        @{ Case = 'the record matches';                 Record = 'keep';    Tools = $null }
        @{ Case = 'there is no record (placed by hand)'; Record = 'remove';  Tools = $null }
        @{ Case = 'the record is not a sha256';         Record = 'garbage'; Tools = $null }
        @{ Case = 'the record differs but no sha256 tool is available'; Record = 'wrong'; Tools = 'none' }
        @{ Case = 'the record is hex but not 64 characters (a truncated write)'; Record = 'short'; Tools = $null }
        @{ Case = 'the record is hex but longer than 64 characters';             Record = 'long';  Tools = $null }
        @{ Case = 'the record matches and ends with a Windows line ending';     Record = 'crlf';  Tools = $null }
        @{ Case = 'the record has a space before the digest';                   Record = 'padl';    Tools = $null }
        @{ Case = 'the record has a space after the digest';                    Record = 'padr';    Tools = $null }
        @{ Case = 'the record has a tab after the digest';                      Record = 'tab';     Tools = $null }
        @{ Case = 'the record starts with a backslash (GNU escaped output)';    Record = 'bslash';  Tools = $null }
        @{ Case = 'the record is 63 hex characters';                            Record = 'short63'; Tools = $null }
        @{ Case = 'the digest is on the second line, the first being empty';    Record = 'line2';   Tools = $null }
    ) {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version'; $rec = Join-Path $fx.Data 'versions/9.9.9/.clavity-ls.sha256'
            switch ($Record) {
                'remove'  { Remove-Item -LiteralPath $rec -Force }
                'garbage' { [IO.File]::WriteAllText($rec, "not a hash`n") }
                'wrong'   { [IO.File]::WriteAllText($rec, ('0' * 64) + "`n") }
                'short'   { [IO.File]::WriteAllText($rec, "deadbeef`n") }
                'long'    { [IO.File]::WriteAllText($rec, ('0' * 65) + "`n") }
                'padl'    { [IO.File]::WriteAllText($rec, ' ' + ('0' * 64) + "`n") }
                'padr'    { [IO.File]::WriteAllText($rec, ('0' * 64) + " `n") }
                'tab'     { [IO.File]::WriteAllText($rec, ('0' * 64) + "`t`n") }
                'bslash'  { [IO.File]::WriteAllText($rec, '\' + ('0' * 64) + "`n") }
                'short63' { [IO.File]::WriteAllText($rec, ('0' * 63) + "`n") }
                'line2'   { [IO.File]::WriteAllText($rec, "`n" + ('0' * 64) + "`n") }
                'crlf'    { [IO.File]::WriteAllText($rec, (Get-Content -Raw -LiteralPath $rec).TrimEnd() + "`r`n") }
            }
            [IO.File]::WriteAllText($stamp, '9.9.8')
            $extra = @{}; if ($Tools) { $extra.CLAVITY_SHA_TOOLS = $Tools }
            (Invoke-Fetch $fx 'fail' -Extra $extra).StdOut | Should -BeNullOrEmpty
            Get-Content -Raw -LiteralPath $stamp | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'reports a record that differs when the sha256 tool is available (the control for the no-tool row above), line ending <Name>' -ForEach @(
        @{ Name = 'LF'; Eol = "`n" }, @{ Name = 'CRLF'; Eol = "`r`n" }
    ) {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version'
            [IO.File]::WriteAllText((Join-Path $fx.Data 'versions/9.9.9/.clavity-ls.sha256'), ('0' * 64) + $Eol); [IO.File]::WriteAllText($stamp, '9.9.8')
            Get-Message (Invoke-Fetch $fx 'fail') | Should -Match 'is not the binary this plugin version installed'
            Get-Content -Raw -LiteralPath $stamp | Should -BeExactly '9.9.8'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # --- capstone round 1 of the review folds: each row names the defect it pins ---
    # A binary the tool cannot read gives no sha256 at all. That is "cannot tell", not "differs": no report, and no raw shell
    # diagnostic on stderr either (the redirect of stderr must come before the input redirect that can fail).
    It 'activates quietly, with nothing on stderr, when the versioned binary cannot be read to check it (<Tool>)' -Tag 'LinuxOnly' -Skip:($IsWindows) -ForEach @(
        @{ Tool = 'sha256sum' }, @{ Tool = 'shasum' }
    ) {
        if ((& id -u) -eq '0') { Set-ItResult -Skipped -Because 'APPROVED:NotAsRoot: root reads a file whatever its mode, so the unreadable case cannot be made'; return }
        $fx = New-Fx
        try {
            $extra = @{ CLAVITY_SHA_TOOLS = $Tool }
            Get-Message (Invoke-Fetch $fx 'ok' -Extra $extra) | Should -Match 'fetched'
            $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version'; $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            & chmod 0111 $ver; [IO.File]::WriteAllText($stamp, '9.9.8')
            $res = Invoke-Fetch $fx 'fail' -Extra $extra
            $res.StdOut | Should -BeNullOrEmpty
            $res.StdErr | Should -BeNullOrEmpty
            Get-Content -Raw -LiteralPath $stamp | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # Audit of the review folds, item D1. The record read is an INPUT redirect that fails to open when the record is missing
    # (a binary placed by hand, or by a hook before the record existed): stderr must be silenced BEFORE it, or bash prints
    # `No such file or directory` on every resume. The distractor rows above check stdout only, so they cannot see it.
    It 'resumes a binary that has no record with nothing on stderr (the failed open of the record is silenced)' {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version'
            Remove-Item -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/.clavity-ls.sha256') -Force
            [IO.File]::WriteAllText($stamp, '9.9.8')
            $res = Invoke-Fetch $fx 'fail'
            $res.StdOut | Should -BeNullOrEmpty
            $res.StdErr | Should -BeNullOrEmpty
            Get-Content -Raw -LiteralPath $stamp | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # A record left behind by an EARLIER binary of this version (the user removed only the binary) must not outlive it: a run that
    # places a new binary and cannot hash it (unverified release, no tool) removes the record instead of leaving a false accuser.
    It 'removes a stale sha256 record when it places a binary it cannot hash' {
        $fx = New-Fx
        try {
            $c = Get-Content -Raw -LiteralPath (Join-Path $fx.Shim 'curl')
            $c = $c.Replace("  ok) printf", "  nosum) printf '[{`"assets`":[{`"name`":`"%s`",`"browser_download_url`":`"https://x/d/%s`"}]}]' `"`$FAKE_ASSET`" `"`$FAKE_ASSET`";;`n  ok) printf")
            [IO.File]::WriteAllText((Join-Path $fx.Shim 'curl'), $c)
            $ver = Join-Path $fx.Data 'versions/9.9.9'; New-Item -ItemType Directory -Force -Path $ver | Out-Null
            [IO.File]::WriteAllText((Join-Path $ver '.clavity-ls.sha256'), ('0' * 64) + "`n")
            Get-Message (Invoke-Fetch $fx 'nosum' -Extra @{ CLAVITY_SHA_TOOLS = 'none' }) | Should -Match 'UNVERIFIED'
            @(Get-ChildItem -LiteralPath $ver -Force | ForEach-Object Name) | Should -BeExactly @('clavity-ls.exe')
            # ...so the next activation, with a tool again, has nothing false to compare against.
            [IO.File]::WriteAllText((Join-Path $fx.Data 'bin/.clavity-ls.version'), '9.9.8')
            (Invoke-Fetch $fx 'fail').StdOut | Should -BeNullOrEmpty
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'leaves neither a record nor its staging file when the record cannot be renamed into place' {
        $fx = New-Fx
        try {
            Add-MvShim $fx
            # An EARLIER binary's record is already there (the user removed only the binary): it must not outlive this failure.
            $ver = Join-Path $fx.Data 'versions/9.9.9'; New-Item -ItemType Directory -Force -Path $ver | Out-Null
            [IO.File]::WriteAllText((Join-Path $ver '.clavity-ls.sha256'), ('0' * 64) + "`n")
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ FAKE_MV_FAIL_SUFFIX = '.clavity-ls.sha256' }) | Should -Match 'fetched'
            @(Get-ChildItem -LiteralPath (Join-Path $fx.Data 'versions/9.9.9') -Force | ForEach-Object Name) | Should -BeExactly @('clavity-ls.exe')
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # macOS has shasum and no sha256sum. CLAVITY_SHA_TOOLS removes sha256sum here so that arm runs on Linux too.
    It 'records and checks with shasum when sha256sum is not available' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            $extra = @{ CLAVITY_SHA_TOOLS = 'shasum' }
            Get-Message (Invoke-Fetch $fx 'ok' -Extra $extra) | Should -Match 'fetched'
            $ver = Join-Path $fx.Data 'versions/9.9.9'; $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version'
            $want = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $ver 'clavity-ls.exe')).Hash.ToLowerInvariant()
            Get-Content -Raw -LiteralPath (Join-Path $ver '.clavity-ls.sha256') | Should -BeExactly "$want`n"
            [IO.File]::WriteAllText($stamp, '9.9.8')
            (Invoke-Fetch $fx 'fail' -Extra $extra).StdOut | Should -BeNullOrEmpty -Because 'a matching record is not reported'
            [IO.File]::WriteAllText((Join-Path $ver '.clavity-ls.sha256'), ('0' * 64) + "`n"); [IO.File]::WriteAllText($stamp, '9.9.8')
            Get-Message (Invoke-Fetch $fx 'fail' -Extra $extra) | Should -Match 'is not the binary this plugin version installed'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # "Not a sha256" must mean the same in every locale. bash collates bracket ranges by locale before 4.3, and from 4.3 on once
    # globasciiranges is off, which BASH_ENV arranges here; in glibc's en_US.UTF-8, A-E and accented letters then sort inside
    # a-f (measured). Without LC_ALL=C in the check, 64 such characters pass as a record and a good binary is reported. The row
    # can fail only where that holds: with no en_US.UTF-8 locale installed bash falls back to C, and a locale that collates by
    # code point (reported for macOS, unmeasured) never had the defect. It is not skipped, so it needs no inventory entry.
    It 'does not take 64 characters that are not lowercase hex for a record, whatever the locale: <Name>' -Tag 'LinuxOnly' -Skip:($IsWindows) -ForEach @(
        @{ Name = 'uppercase A'; Char = 'A' }, @{ Name = 'a-acute'; Char = [string][char]0xE1 }
    ) {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version'
            [IO.File]::WriteAllText((Join-Path $fx.Data 'versions/9.9.9/.clavity-ls.sha256'), ($Char * 64) + "`n"); [IO.File]::WriteAllText($stamp, '9.9.8')
            $rc = Join-Path $fx.Root 'bashenv'; [IO.File]::WriteAllText($rc, "shopt -u globasciiranges 2>/dev/null`n")
            (Invoke-Fetch $fx 'fail' -Extra @{ BASH_ENV = $rc; LC_ALL = 'en_US.UTF-8' }).StdOut | Should -BeNullOrEmpty
            Get-Content -Raw -LiteralPath $stamp | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # --- capstone round 2: the concurrency of the placement ---
    # Another run installs the same version WHILE this one is hashing its staged copy (the tool's call on stdin is the staged
    # copy; the shim makes the other run's binary and record appear exactly then). The other run's install must stand untouched:
    # its binary is not renamed over (a server may run from it, and it may already be read-only) and its record is not removed.
    It 'leaves a concurrent run''s binary and record alone when that run finishes while this one is hashing' {
        $fx = New-Fx
        try {
            $ver = Join-Path $fx.Data 'versions/9.9.9'
            Add-Shim $fx 'sha256sum' @'
#!/usr/bin/env bash
if [ $# -eq 0 ] && [ -n "${FAKE_SHA_RACE_DIR:-}" ] && [ ! -e "$FAKE_SHA_RACE_DIR/clavity-ls.exe" ]; then
  /usr/bin/mkdir -p "$FAKE_SHA_RACE_DIR"; printf RACER > "$FAKE_SHA_RACE_DIR/clavity-ls.exe"; chmod +x "$FAKE_SHA_RACE_DIR/clavity-ls.exe"
  printf '%s\n' "$FAKE_SHA_RACE_REC" > "$FAKE_SHA_RACE_DIR/.clavity-ls.sha256"
fi
exec /usr/bin/sha256sum "$@"
'@
            $rec = 'f' * 64
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ FAKE_SHA_RACE_DIR = ($ver -replace '\\', '/'); FAKE_SHA_RACE_REC = $rec }) | Should -Match 'fetched'
            Get-Content -Raw -LiteralPath (Join-Path $ver 'clavity-ls.exe') | Should -BeExactly 'RACER'
            Get-Content -Raw -LiteralPath (Join-Path $ver '.clavity-ls.sha256') | Should -BeExactly "$rec`n"
            @(Get-ChildItem -LiteralPath $ver -Force | ForEach-Object Name | Sort-Object) | Should -BeExactly @('.clavity-ls.sha256', 'clavity-ls.exe')
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # A run that placed the binary but found another run activating (the lock is held) leaves activation to that run. The binary
    # it placed must still end up read-only: the other run may have made ITS copy read-only before this one renamed over it.
    It 'when another run holds the activation lock, the binary it placed ends up <Want> under the <Mode> strategy' -Tag 'LinuxOnly' -Skip:($IsWindows) -ForEach @(
        @{ Mode = 'link'; Want = 'read-only' }, @{ Mode = 'copy'; Want = 'writable' }
    ) {
        $fx = New-Fx
        try {
            $bin = Join-Path $fx.Data 'bin'; New-Item -ItemType Directory -Force -Path (Join-Path $bin '.stable.lock') | Out-Null
            Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = $Mode } | Out-Null
            $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            Get-Content -Raw -LiteralPath $ver | Should -BeExactly 'BIN'
            $mode = (Get-Item -LiteralPath $ver).UnixFileMode
            $write = [IO.UnixFileMode]::UserWrite -bor [IO.UnixFileMode]::GroupWrite -bor [IO.UnixFileMode]::OtherWrite
            ($mode -band [IO.UnixFileMode]::UserExecute) | Should -Not -Be 0 -Because 'read-only must not cost the execute bit'
            if ($Want -eq 'read-only') { ($mode -band $write) | Should -Be 0 } else { ($mode -band [IO.UnixFileMode]::UserWrite) | Should -Not -Be 0 }
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # --- capstone round 3 ---
    # The version is ALREADY active (the stable link and a current stamp are in bin/) and only its directory is gone - which is
    # what the repair the mismatch message asks for leaves behind. The link resolves again the moment the new binary gets its
    # name, and with a current stamp no later run will pass through activation, so the binary must be read-only BEFORE that
    # rename: a hook killed right after it (here, by the shim) must not leave a writable binary behind a live link for good.
    It 'when a stable link is already waiting, the binary is placed <Want> from the start under the <Mode> strategy' -Tag 'LinuxOnly' -Skip:($IsWindows) -ForEach @(
        @{ Mode = 'link'; Want = 'read-only' }, @{ Mode = 'copy'; Want = 'writable' }
    ) {
        $fx = New-Fx
        try {
            Add-MvShim $fx
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $verDir = Join-Path $fx.Data 'versions/9.9.9'; $ver = Join-Path $verDir 'clavity-ls.exe'
            (Get-Item -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe')).LinkType | Should -BeExactly 'SymbolicLink'
            Remove-Item -LiteralPath $verDir -Recurse -Force
            Invoke-Fetch $fx 'ok' -Extra @{ FAKE_MV_KILL_AFTER = '/versions/9.9.9/clavity-ls.exe'; CLAVITY_STABLE_ENTRY = $Mode } | Out-Null
            Get-Content -Raw -LiteralPath $ver | Should -BeExactly 'BIN' -Because 'the shim let the rename happen before it ended the hook'
            Test-Path -LiteralPath (Join-Path $verDir '.clavity-ls.sha256') | Should -BeFalse -Because 'the hook was ended before it wrote the record, or this row is not testing the gap'
            $mode = (Get-Item -LiteralPath $ver).UnixFileMode
            $write = [IO.UnixFileMode]::UserWrite -bor [IO.UnixFileMode]::GroupWrite -bor [IO.UnixFileMode]::OtherWrite
            ($mode -band [IO.UnixFileMode]::UserExecute) | Should -Not -Be 0
            if ($Want -eq 'read-only') { ($mode -band $write) | Should -Be 0 } else { ($mode -band [IO.UnixFileMode]::UserWrite) | Should -Not -Be 0 }
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # --- capstone round 4: what the steady state would otherwise leave for good ---
    # A WRITABLE binary behind a live stable link under a current stamp can still come about (the binary placed by hand after
    # its directory was removed while link and stamp stayed; a concurrent first install renamed over and then killed). Every
    # later run takes the steady-state exit, so that is where it is made read-only. The tests for it are builtins: a healthy
    # link install starts no process (the chmod-counting row below pins that; hook-spawn-budget runs on Windows under the copy
    # strategy and never reaches this arm), and root, for whom every file is writable, is left out.
    It 'makes a writable versioned binary behind the stable link read-only on the steady-state path' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        if ((& id -u) -eq '0') { Set-ItResult -Skipped -Because 'APPROVED:NotAsRoot: every file is writable to root, so the hook leaves root out of this repair'; return }
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            & chmod 0775 $ver      # writable for owner AND group: removing only the owner's bit must not satisfy the row
            $write = [IO.UnixFileMode]::UserWrite -bor [IO.UnixFileMode]::GroupWrite -bor [IO.UnixFileMode]::OtherWrite
            ((Get-Item -LiteralPath $ver).UnixFileMode -band $write) | Should -Be ([IO.UnixFileMode]::UserWrite -bor [IO.UnixFileMode]::GroupWrite) -Because 'the fixture must start writable for owner and group'
            $log = Join-Path $fx.Root 'curl.log'
            $res = Invoke-Fetch $fx 'fail' -Extra @{ FAKE_LOG = $log }
            $res.StdOut | Should -BeNullOrEmpty -Because 'the steady state says nothing'
            Test-Path -LiteralPath $log | Should -BeFalse -Because 'this is the steady-state exit, not a fetch'
            $mode = (Get-Item -LiteralPath $ver).UnixFileMode
            ($mode -band $write) | Should -Be 0
            ($mode -band [IO.UnixFileMode]::UserExecute) | Should -Not -Be 0
            Get-Content -Raw -LiteralPath $ver | Should -BeExactly 'BIN'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # The distractors: where no link reaches the binary there is nothing to protect, and the mode is left alone.
    It 'leaves a writable versioned binary alone on the steady-state path when <Case>' -Tag 'LinuxOnly' -Skip:($IsWindows) -ForEach @(
        @{ Case = 'the strategy is copy and the entry is a copy';                              Setup = 'copy';      Extra = @{ CLAVITY_STABLE_ENTRY = 'copy' } }
        @{ Case = 'the strategy is copy although a symlink sits at the stable name';           Setup = 'link';      Extra = @{ CLAVITY_STABLE_ENTRY = 'copy' } }
        @{ Case = 'the stable entry is a regular file although the strategy is link';          Setup = 'installed'; Extra = @{ CLAVITY_STABLE_ENTRY = 'link' } }
        @{ Case = 'the hook runs as root (EUID 0), to whom every file is writable';            Setup = 'link';      Extra = @{ EUID = '0' } }
    ) {
        $fx = New-Fx
        try {
            switch ($Setup) {
                'copy'      { Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' }) | Should -Match 'fetched' }
                'link'      { Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched' }
                'installed' { Set-Installed $fx }
            }
            $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'; & chmod 0775 $ver
            $isLink = (Get-Item -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe')).LinkType -eq 'SymbolicLink'
            $isLink | Should -Be ($Setup -eq 'link') -Because 'the case is about exactly this shape of stable entry'
            (Invoke-Fetch $fx 'fail' -Extra $Extra).StdOut | Should -BeNullOrEmpty
            ((Get-Item -LiteralPath $ver).UnixFileMode -band [IO.UnixFileMode]::UserWrite) | Should -Not -Be 0
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # A HEALTHY link install: the steady state must start no chmod at all (the test for a writable binary is a builtin). The
    # shim records every chmod the hook runs; the install itself runs some, so the log is cleared before the steady-state run.
    It 'starts no chmod on the steady-state path of a healthy link install' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        if ((& id -u) -eq '0') { Set-ItResult -Skipped -Because 'APPROVED:NotAsRoot: every file is writable to root, so the hook leaves root out of this repair'; return }
        $fx = New-Fx
        try {
            $log = Join-Path $fx.Root 'chmod.log'
            Add-Shim $fx 'chmod' "#!/usr/bin/env bash`nprintf '%s\n' `"`$*`" >> `"`$FAKE_CHMOD_LOG`"`nexec /usr/bin/chmod `"`$@`"`n"
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ FAKE_CHMOD_LOG = $log }) | Should -Match 'fetched'
            Get-Content -Raw -LiteralPath $log | Should -Match 'a-w' -Because 'the shim must be the chmod the hook runs, or an empty log below proves nothing'
            Remove-Item -LiteralPath $log -Force
            (Invoke-Fetch $fx 'fail' -Extra @{ FAKE_CHMOD_LOG = $log }).StdOut | Should -BeNullOrEmpty
            Test-Path -LiteralPath $log | Should -BeFalse -Because 'a read-only binary behind the link needs nothing done to it'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # The read-only step in _stable_entry must come BEFORE the rename that publishes the link: the shim reports, at that very
    # rename, whether the versioned binary is still writable.
    It 'has made the versioned binary read-only by the time the stable link is renamed into place' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        if ((& id -u) -eq '0') { Set-ItResult -Skipped -Because 'APPROVED:NotAsRoot: every file is writable to root, so the probe would always say writable'; return }
        $fx = New-Fx
        try {
            Add-MvShim $fx
            $log = Join-Path $fx.Root 'mode.log'; $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ FAKE_MV_PROBE = ($ver -replace '\\', '/'); FAKE_MV_PROBE_LOG = $log }) | Should -Match 'fetched'
            (Get-Content -Raw -LiteralPath $log).Trim() | Should -BeExactly 'read-only'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # --- test audit: rows for the paths the capstone rounds did not pin ---
    # A mismatch ends the run BEFORE activation: the stable entry, the PATH launcher and the stamp stay exactly as they were, and the
    # run prints ONE JSON object. The fixture starts with an entry that is NOT the link activation would make, no launcher, and a
    # stale stamp, so any activation (or launcher run) shows.
    It 'leaves the stable entry, the PATH launcher and the stamp alone when the record mismatches' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $bin = Join-Path $fx.Data 'bin'; $entry = Join-Path $bin 'clavity-ls.exe'; $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            Remove-Item -LiteralPath $entry -Force
            [IO.File]::WriteAllText($entry, 'ENTRY-9.9.8'); Set-ShimExecutable -Path $entry
            Remove-Item -LiteralPath $fx.Link -Force -ErrorAction SilentlyContinue
            & chmod u+w $ver; [IO.File]::WriteAllText($ver, 'TAMPERED'); Set-ShimExecutable -Path $ver
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            $res = Invoke-Fetch $fx 'fail' -Launcher -HomeOffPath
            Get-Message $res | Should -Match 'is not the binary this plugin version installed'
            (Get-Item -LiteralPath $entry -Force).LinkType | Should -BeNullOrEmpty -Because 'the entry was not re-pointed'
            Get-Content -Raw -LiteralPath $entry | Should -BeExactly 'ENTRY-9.9.8'
            Get-Item -LiteralPath $fx.Link -Force -ErrorAction SilentlyContinue | Should -BeNullOrEmpty -Because 'the PATH launcher did not run'
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.8'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # A run that loses the placement race touches neither the winner's binary nor the winner's record, whether the winner wrote one
    # or not. (The loser hashed its own staged copy, so a write would put ITS digest beside the winner's binary.)
    It 'leaves a concurrent run''s record alone when this run loses the placement race: <Case>' -ForEach @(
        @{ Case = 'the other run recorded its binary'; Rec = ('f' * 64) }
        @{ Case = 'the other run recorded nothing';    Rec = $null }
    ) {
        $fx = New-Fx
        try {
            Add-MvShim $fx
            $extra = @{ FAKE_MV_FAIL_SUFFIX = '/versions/9.9.9/clavity-ls.exe'; FAKE_MV_RACER = 'RACER'; FAKE_MV_RACER_EXEC = '1' }
            if ($Rec) { $extra.FAKE_MV_RACER_REC = $Rec }
            Get-Message (Invoke-Fetch $fx 'ok' -Extra $extra) | Should -Match 'fetched'
            $recPath = Join-Path $fx.Data 'versions/9.9.9/.clavity-ls.sha256'
            if ($Rec) { Get-Content -Raw -LiteralPath $recPath | Should -BeExactly "$Rec`n" } else { Test-Path -LiteralPath $recPath | Should -BeFalse }
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # An earlier binary's leftover record is REPLACED by the record of the binary this run placed (the install-path counterpart of the
    # no-tool row above): only the real digest and the binary are left, no staging file.
    It 'replaces a leftover record of an earlier binary with the digest of the one it placed' {
        $fx = New-Fx
        try {
            $ver = Join-Path $fx.Data 'versions/9.9.9'; New-Item -ItemType Directory -Force -Path $ver | Out-Null
            [IO.File]::WriteAllText((Join-Path $ver '.clavity-ls.sha256'), ('0' * 64) + "`n")
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            @(Get-ChildItem -LiteralPath $ver -Force | ForEach-Object Name | Sort-Object) | Should -BeExactly @('.clavity-ls.sha256', 'clavity-ls.exe')
            $want = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $ver 'clavity-ls.exe')).Hash.ToLowerInvariant()
            Get-Content -Raw -LiteralPath (Join-Path $ver '.clavity-ls.sha256') | Should -BeExactly "$want`n"
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # An install killed right before the record's rename leaves its staging file in the version directory. The next activation sweeps
    # a stale one (older than ten minutes) and leaves a fresh one, which may belong to a run that is still going.
    It 'sweeps a stale staging file of the record left by a killed install and keeps a fresh one' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Add-MvShim $fx
            Invoke-Fetch $fx 'ok' -Extra @{ FAKE_MV_KILL_BEFORE = '.clavity-ls.sha256' } | Out-Null
            $verDir = Join-Path $fx.Data 'versions/9.9.9'
            $stale = @(Get-ChildItem -LiteralPath $verDir -Force | Where-Object Name -Like '.clavity-ls.new.*.sha')
            $stale.Count | Should -Be 1 -Because 'the hook was ended before the record rename, or this row tests nothing'
            Set-OldAge $stale[0].FullName 1
            $fresh = Join-Path $verDir '.clavity-ls.new.99999.sha'; [IO.File]::WriteAllText($fresh, 'x')
            Invoke-Fetch $fx 'fail' | Out-Null
            Test-Path -LiteralPath $stale[0].FullName | Should -BeFalse -Because 'a staging file older than ten minutes is swept'
            Test-Path -LiteralPath $fresh | Should -BeTrue -Because 'a fresh one may still be in use'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # A session of an OLDER plugin version, while a newer one is active: it checks nothing (no hashing), says nothing, and leaves the
    # newer version's entry and stamp alone - even when this older version's own record would mismatch.
    It 'checks nothing and says nothing when a newer version is active, even if this version''s record would mismatch' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $bin = Join-Path $fx.Data 'bin'; $entry = Join-Path $bin 'clavity-ls.exe'
            [IO.File]::WriteAllText((Join-Path $fx.Data 'versions/9.9.9/.clavity-ls.sha256'), ('0' * 64) + "`n")
            $newer = Join-Path $fx.Data 'versions/9.9.10'; New-Item -ItemType Directory -Force -Path $newer | Out-Null
            [IO.File]::WriteAllText((Join-Path $newer 'clavity-ls.exe'), 'NEWER-BIN'); Set-ShimExecutable -Path (Join-Path $newer 'clavity-ls.exe')
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.10')
            Remove-Item -LiteralPath $entry -Force; [IO.File]::WriteAllText($entry, 'NEWER-ENTRY'); Set-ShimExecutable -Path $entry
            $log = Join-Path $fx.Root 'sha.log'
            Add-Shim $fx 'sha256sum' "#!/usr/bin/env bash`necho called >> `"`$FAKE_SHA_LOG`"`nexec /usr/bin/sha256sum `"`$@`"`n"
            $res = Invoke-Fetch $fx 'fail' -Extra @{ FAKE_SHA_LOG = $log }
            $res.StdOut | Should -BeNullOrEmpty
            Test-Path -LiteralPath $log | Should -BeFalse -Because 'nothing is hashed for a version that is not the active one'
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.10'
            Get-Content -Raw -LiteralPath $entry | Should -BeExactly 'NEWER-ENTRY'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # Making the binary read-only is a convenience around an install that worked: a chmod that FAILS (a binary another user owns, a
    # share that refuses it) must not stop the stable link from being published, on a fresh install or a reinstall behind a link.
    It 'still publishes the stable link when making the binary read-only fails: <Case>' -Tag 'LinuxOnly' -Skip:($IsWindows) -ForEach @(
        @{ Case = 'a fresh install'; Reinstall = $false }
        @{ Case = 'a reinstall behind a waiting link'; Reinstall = $true }
    ) {
        $fx = New-Fx
        try {
            if ($Reinstall) {
                Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
                Remove-Item -LiteralPath (Join-Path $fx.Data 'versions/9.9.9') -Recurse -Force
            }
            Add-Shim $fx 'chmod' "#!/usr/bin/env bash`ncase `"`$*`" in *a-w*) echo 'chmod: changing permissions: Operation not permitted' >&2; exit 1;; esac`nexec /usr/bin/chmod `"`$@`"`n"
            $res = Invoke-Fetch $fx 'ok'
            Get-Message $res | Should -Match 'fetched'
            Get-Message $res | Should -Not -Match 'Could not refresh'
            $res.StdErr | Should -Not -Match 'Operation not permitted' -Because 'the failure of the chmod is not shown'
            (Get-Item -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe')).LinkType | Should -BeExactly 'SymbolicLink'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe') | Should -BeExactly 'BIN'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # A tool that prints something other than a 64-character lowercase hex digest gave no digest: "cannot tell", never "differs".
    # (Mutants measured: dropping the length test on the digest survived every other row; so did dropping LC_ALL=C in _sha_of.)
    It 'activates quietly when the sha256 tool prints a digest of the wrong length (<Name>)' -ForEach @(
        @{ Name = 'short'; Digest = 'deadbeef' }, @{ Name = 'long'; Digest = ('0' * 65) }
    ) {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version'; [IO.File]::WriteAllText($stamp, '9.9.8')
            Add-Shim $fx 'sha256sum' "#!/usr/bin/env bash`ncat >/dev/null`necho '$Digest  -'`n"
            (Invoke-Fetch $fx 'fail').StdOut | Should -BeNullOrEmpty
            Get-Content -Raw -LiteralPath $stamp | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # At INSTALL the same rule decides what gets recorded: output that is not a lowercase hex digest is no digest, so no record
    # is written (a release with no checksum asset, so the tool is not also verifying the download). The check on resume runs
    # the parser inside its own LC_ALL=C, so only this path shows whether the parser sets it itself.
    It 'records nothing when the sha256 tool prints 64 characters that are not lowercase hex, whatever the locale' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            $c = Get-Content -Raw -LiteralPath (Join-Path $fx.Shim 'curl')
            $c = $c.Replace("  ok) printf", "  nosum) printf '[{`"assets`":[{`"name`":`"%s`",`"browser_download_url`":`"https://x/d/%s`"}]}]' `"`$FAKE_ASSET`" `"`$FAKE_ASSET`";;`n  ok) printf")
            [IO.File]::WriteAllText((Join-Path $fx.Shim 'curl'), $c)
            Add-Shim $fx 'sha256sum' ("#!/usr/bin/env bash`ncat >/dev/null`necho '" + ('A' * 64) + "  -'`n")
            $rc = Join-Path $fx.Root 'bashenv'; [IO.File]::WriteAllText($rc, "shopt -u globasciiranges 2>/dev/null`n")
            Get-Message (Invoke-Fetch $fx 'nosum' -Extra @{ BASH_ENV = $rc; LC_ALL = 'en_US.UTF-8' }) | Should -Match 'UNVERIFIED'
            @(Get-ChildItem -LiteralPath (Join-Path $fx.Data 'versions/9.9.9') -Force | ForEach-Object Name) | Should -BeExactly @('clavity-ls.exe')
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # The same protection for a binary the hook did not place itself (put there by hand, as the manual-install note says, or
    # by a build that predates the rule): it is made read-only before a link to it is published.
    It 'makes a versioned binary it did not place itself read-only before linking to it' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Set-Installed $fx
            Remove-Item -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') -Force
            $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            $write = [IO.UnixFileMode]::UserWrite -bor [IO.UnixFileMode]::GroupWrite -bor [IO.UnixFileMode]::OtherWrite
            ((Get-Item -LiteralPath $ver).UnixFileMode -band $write) | Should -Not -Be 0 -Because 'the fixture starts writable, or this row proves nothing'
            Invoke-Fetch $fx 'fail' | Out-Null
            (Get-Item -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe')).LinkType | Should -BeExactly 'SymbolicLink'
            ((Get-Item -LiteralPath $ver).UnixFileMode -band $write) | Should -Be 0
            ((Get-Item -LiteralPath $ver).UnixFileMode -band [IO.UnixFileMode]::UserExecute) | Should -Not -Be 0
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # The copy strategy never publishes a link into versions/, so there is nothing to protect and the mode is left alone (on
    # Windows a read-only attribute would only get in the way of a later delete).
    It 'leaves the versioned binary writable under the copy strategy' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' }) | Should -Match 'fetched'
            $ver = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            ((Get-Item -LiteralPath $ver).UnixFileMode -band [IO.UnixFileMode]::UserWrite) | Should -Not -Be 0
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'prunes version directories older than a week but keeps the current and the previous one' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            $v = Join-Path $fx.Data 'versions'
            foreach ($n in '1.0.0', '9.9.8', '9.9.7') {
                New-Item -ItemType Directory -Force -Path (Join-Path $v $n) | Out-Null
                [IO.File]::WriteAllText((Join-Path $v "$n/clavity-ls.exe"), $n)
            }
            New-Item -ItemType Directory -Force -Path (Join-Path $fx.Data 'bin') | Out-Null
            [IO.File]::WriteAllText((Join-Path $fx.Data 'bin/.clavity-ls.version'), '9.9.8')   # the previous version
            (Get-Item -LiteralPath (Join-Path $v '1.0.0')).LastWriteTime = (Get-Date).AddDays(-40)   # oldest of all
            (Get-Item -LiteralPath (Join-Path $v '9.9.8')).LastWriteTime = (Get-Date).AddDays(-30)   # old, but the previous version; 9.9.7 is fresh
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            Test-Path -LiteralPath (Join-Path $v '1.0.0') | Should -BeFalse -Because 'old and neither current nor previous'
            Test-Path -LiteralPath (Join-Path $v '9.9.8') | Should -BeTrue -Because 'the previous version is kept however old'
            Test-Path -LiteralPath (Join-Path $v '9.9.7') | Should -BeTrue -Because 'it is recent'
            Test-Path -LiteralPath (Join-Path $v '9.9.9/clavity-ls.exe') | Should -BeTrue
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    It 'never renames over a version a concurrent hook installed while this one was downloading' {
        $fx = New-Fx
        try {
            $racer = Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe'
            $res = Invoke-Fetch $fx 'ok' -Extra @{ FAKE_RACE_FILE = ($racer -replace '\\', '/') }
            Get-Message $res | Should -Match 'fetched' -Because 'already placed by the other run counts as placed, not as a failure'
            Get-Content -Raw -LiteralPath $racer | Should -BeExactly 'RACER' -Because 'a server may already run from that file'
            @(Get-ChildItem -LiteralPath (Join-Path $fx.Data 'versions/9.9.9') -Force | ForEach-Object Name) | Should -BeExactly @('clavity-ls.exe')
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'leaves a concurrent run''s staging file for the stable entry alone' {
        $fx = New-Fx
        try {
            $bin = Join-Path $fx.Data 'bin'; New-Item -ItemType Directory -Force -Path $bin | Out-Null
            [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe.new.4242'), 'IN-FLIGHT')
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' }) | Should -Match 'fetched'
            Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe.new.4242') | Should -BeExactly 'IN-FLIGHT'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # A bin directory that cannot be written: the stable entry cannot be refreshed. The install itself succeeded, so the message
    # must say THAT (and not "install clavity-ls manually"), the old entry must be intact, and the stamp must NOT advance so the
    # next session resumes from the installed binary instead of downloading again.
    It 'reports an unrefreshable stable entry as such, keeps the old entry, and leaves the stamp unadvanced' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        if ((& id -u) -eq '0') { Set-ItResult -Skipped -Because 'APPROVED:NotAsRoot: root ignores a read-only directory, so the stable entry cannot be made unrefreshable'; return }
        foreach ($mode in 'link', 'copy') {
            $fx = New-Fx
            $bin = Join-Path $fx.Data 'bin'
            try {
                New-Item -ItemType Directory -Force -Path $bin | Out-Null
                [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe'), 'FLAT-OLD'); Set-ShimExecutable -Path (Join-Path $bin 'clavity-ls.exe')
                [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
                & $script:Bash -c 'chmod a-w "$1"' _ ($bin -replace '\\', '/')
                $msg = Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = $mode })
                $msg | Should -Match 'could not refresh' -Because "mode $mode"
                $msg | Should -Match 'unaffected' -Because "mode $mode"
                $msg | Should -Not -Match 'install clavity-ls manually' -Because "the install itself succeeded (mode $mode)"
                Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe') | Should -BeExactly 'BIN'
                Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeExactly 'FLAT-OLD' -Because "the old entry is untouched (mode $mode)"
                Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.8' -Because "the stamp stays unadvanced (mode $mode)"
                # The next session resumes from the installed binary WITHOUT downloading, and says the same thing again.
                $log = Join-Path $fx.Root "curl-$mode.log"
                $again = Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = $mode; FAKE_LOG = ($log -replace '\\', '/') })
                $again | Should -Match 'could not refresh' -Because "mode $mode"
                Test-Path -LiteralPath $log | Should -BeFalse -Because "the resume path needs no download (mode $mode)"
            } finally {
                & $script:Bash -c 'chmod -R u+w "$1"' _ ($fx.Root -replace '\\', '/')
                Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue
            }
        }
    }

    BeforeAll {
        # Test shims that make a race or a lock reproducible: a bash script placed first on the hook's PATH. mv behaves as mv unless a
        # FAKE_MV_* variable asks it to FAIL a placement (the `.new.` staging file renamed onto a name ending FAKE_MV_FAIL_SUFFIX),
        # optionally leaving FAKE_MV_RACER in the destination as a concurrent run would; FAKE_MV_ASIDE_VANISHES makes the
        # move-aside lose a race (the entry was already moved away). ln only LOGS its arguments, then runs the real ln.
        function Add-Shim($Fx, [string]$Name, [string]$Body) {
            $path = Join-Path $Fx.Shim $Name
            [IO.File]::WriteAllText($path, $Body)
            Set-ShimExecutable -Path $path
        }
        function Add-MvShim($Fx) {
            Add-Shim $Fx 'mv' @'
#!/usr/bin/env bash
last="${!#}"; hasnew=0; for a in "$@"; do case "$a" in *.new.*) hasnew=1;; esac; done
if [ -n "${FAKE_MV_FAIL_SUFFIX:-}" ] && [ "$hasnew" = 1 ] && [[ "$last" == *"$FAKE_MV_FAIL_SUFFIX" ]]; then
  [ -n "${FAKE_MV_RACER:-}" ] && { printf '%s' "$FAKE_MV_RACER" > "$last"; [ -n "${FAKE_MV_RACER_EXEC:-}" ] && chmod +x "$last"; [ -n "${FAKE_MV_RACER_REC:-}" ] && printf '%s\n' "$FAKE_MV_RACER_REC" > "${last%/*}/.clavity-ls.sha256"; }
  exit 1
fi
if [ -n "${FAKE_MV_PROBE:-}" ] && [[ "$last" == */bin/clavity-ls.exe ]]; then
  if [ -w "$FAKE_MV_PROBE" ]; then echo writable >> "$FAKE_MV_PROBE_LOG"; else echo read-only >> "$FAKE_MV_PROBE_LOG"; fi
fi
if [ -n "${FAKE_MV_KILL_BEFORE:-}" ] && [[ "$last" == *"$FAKE_MV_KILL_BEFORE" ]]; then
  kill -TERM "$PPID"; sleep 2; exit 1
fi
if [ -n "${FAKE_MV_KILL_AFTER:-}" ] && [[ "$last" == *"$FAKE_MV_KILL_AFTER" ]]; then
  /usr/bin/mv "$@"; kill -TERM "$PPID"; sleep 2; exit 0
fi
if [ -n "${FAKE_MV_LOCK_LOG:-}" ] && [[ "$last" == *.clavity-ls.version ]]; then
  [ -d "${FAKE_LOCK_PATH:-/nonexistent}" ] && echo "the lock is held at the stamp rename" >> "$FAKE_MV_LOCK_LOG"
fi
if [ -n "${FAKE_MV_KILL_PARENT:-}" ] && [[ "$last" == *.clavity-ls.version ]]; then
  kill -TERM "$PPID"; sleep 2; exit 1
fi
if [ -n "${FAKE_MV_ASIDE_VANISHES:-}" ] && [[ "$last" == *.old.* ]]; then
  for a in "$@"; do case "$a" in -*) ;; *) rm -f "$a"; break;; esac; done
  exit 1
fi
exec /usr/bin/mv "$@"
'@
        }
        # find: the FIRST staleness probe of the stable lock (find <lock> -maxdepth 0 -mmin +3) answers "stale" whatever the lock's age is, as
        # a contender that looked a moment before another reclaimed the lock would have seen; every other call is the real find.
        function Add-FindShim($Fx) {
            Add-Shim $Fx 'find' @'
#!/usr/bin/env bash
if [ -n "${FAKE_FIND_LIE_ONCE:-}" ] && [[ "$1" == */.stable.lock ]] && [ ! -e "$FAKE_FIND_LIE_ONCE" ]; then
  : > "$FAKE_FIND_LIE_ONCE"; [ -n "${FAKE_FIND_VANISH:-}" ] && /usr/bin/rmdir "$1"; printf '%s\n' "$1"; exit 0
fi
exec /usr/bin/find "$@"
'@
        }
        # rm: FAKE_RM_LOG gets a line for every rm -rf that runs while FAKE_LOCK_PATH still exists; FAKE_RM_RECREATE makes removing the lock
        # immediately be followed by ANOTHER run taking it (the gap between a reclaimer's remove and its mkdir).
        function Add-RmShim($Fx) {
            Add-Shim $Fx 'rm' @'
#!/usr/bin/env bash
case " $* " in *" -rf "*|*" -fr "*)
  if [ -n "${FAKE_RM_LOG:-}" ] && [[ "${!#}" != */.stable.lock ]]; then
    [ -d "${FAKE_LOCK_PATH:-/nonexistent}" ] && echo "rm -rf while the lock exists: $*" >> "$FAKE_RM_LOG"
    [ -d "${FAKE_RECLAIM_PATH:-/nonexistent}" ] && echo "rm -rf while the reclaim marker exists: $*" >> "$FAKE_RM_LOG"
  fi;; esac
/usr/bin/rm "$@"; rc=$?
if [ -n "${FAKE_RM_RECREATE:-}" ] && [[ "${!#}" == */.stable.lock ]]; then /usr/bin/mkdir "${!#}"; fi
if [ -n "${FAKE_RM_KILL_PARENT:-}" ] && [[ "${!#}" == */.stable.lock ]]; then kill -TERM "$PPID"; sleep 2; fi
exit $rc
'@
        }
        # mkdir: the FIRST attempt on a path ending FAKE_MKDIR_SUFFIX fails although nothing is there any more (the holder finished a moment
        # after it made the attempt fail); every other call is the real mkdir.
        function Add-MkdirShim($Fx) {
            Add-Shim $Fx 'mkdir' @'
#!/usr/bin/env bash
if [ -n "${FAKE_MKDIR_FAIL_ONCE:-}" ] && [[ "${!#}" == *"${FAKE_MKDIR_SUFFIX:-@@}" ]] && [ ! -e "$FAKE_MKDIR_FAIL_ONCE" ]; then : > "$FAKE_MKDIR_FAIL_ONCE"; exit 1; fi
# FAKE_MKDIR_CONTEND: the SECOND attempt also fails, but because another run has taken the path in the meantime (it is created, fresh).
if [ -n "${FAKE_MKDIR_CONTEND:-}" ] && [[ "${!#}" == *"${FAKE_MKDIR_SUFFIX:-@@}" ]] && [ ! -e "$FAKE_MKDIR_FAIL_ONCE.second" ]; then : > "$FAKE_MKDIR_FAIL_ONCE.second"; /usr/bin/mkdir "$@"; exit 1; fi
exec /usr/bin/mkdir "$@"
'@
        }
        function Add-LnShim($Fx) {
            Add-Shim $Fx 'ln' @'
#!/usr/bin/env bash
printf '%s\n' "$*" >> "$FAKE_LN_LOG"
if [ -n "${FAKE_LN_FAIL_STAGING:-}" ]; then case "$*" in *clavity-ls.exe.new.*) exit 1;; esac; fi
exec /usr/bin/ln "$@"
'@
        }
        function Set-OldAge([string]$Path, [int]$Hours) { (Get-Item -LiteralPath $Path -Force).LastWriteTime = (Get-Date).AddHours(-$Hours) }
    }

    # --- capstone round 1 (issue #156): each row below names the defect it pins and fails with that defect present ---
    It 'does not downgrade the stable entry or the stamp when an OLDER plugin version runs (compact or clear in a live older session)' {
        foreach ($case in @(@{ Stamp = '9.9.10'; Note = 'numeric, not lexical: 9.9.10 is newer than 9.9.9' }, @{ Stamp = '10.0.0'; Note = 'major' }, @{ Stamp = '9.10.0'; Note = 'minor' })) {
            $fx = New-Fx
            try {
                Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'                    # 9.9.9 installed and active
                $bin = Join-Path $fx.Data 'bin'
                [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), $case.Stamp)   # a NEWER version was activated since
                $newer = Join-Path $fx.Data "versions/$($case.Stamp)"; New-Item -ItemType Directory -Force -Path $newer | Out-Null
                [IO.File]::WriteAllText((Join-Path $newer 'clavity-ls.exe'), 'NEWER-BIN'); Set-ShimExecutable -Path (Join-Path $newer 'clavity-ls.exe')
                # The entry is a symlink into versions/9.9.9 here (a copy on Windows). Replace the ENTRY: writing to the name would
                # go through the link into the installed version, which is read-only for exactly that reason (review fold I1).
                Remove-Item -LiteralPath (Join-Path $bin 'clavity-ls.exe') -Force
                [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe'), 'NEWER-ENTRY'); Set-ShimExecutable -Path (Join-Path $bin 'clavity-ls.exe')
                Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe') | Should -BeExactly 'BIN' -Because 'the setup must not have touched the installed version'
                $res = Invoke-Fetch $fx 'fail'                                                  # this session runs 9.9.9, already installed
                $res.StdOut | Should -BeNullOrEmpty -Because $case.Note
                Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeExactly 'NEWER-ENTRY' -Because $case.Note
                Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly $case.Stamp -Because $case.Note
            } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
    It 'still upgrades the stable entry and the stamp when the stamp names an OLDER version' {
        $fx = New-Fx
        try {
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe'), 'STALE'); Set-ShimExecutable -Path (Join-Path $bin 'clavity-ls.exe')
            Invoke-Fetch $fx 'fail' | Out-Null
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9'
            Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeExactly 'BIN' -Because 'a resume must actually refresh a stale entry'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'refetches when the stamp and the stable entry are current but the versioned binary is missing' {
        $fx = New-Fx
        try {
            # A COPY entry is a regular file, so it stays executable when versions/ goes away: only the VERBIN guard can notice. (A
            # symlink entry would dangle and trip the TARGET guard by itself, which would hide a missing VERBIN guard.)
            $copy = @{ CLAVITY_STABLE_ENTRY = 'copy' }
            Get-Message (Invoke-Fetch $fx 'ok' -Extra $copy) | Should -Match 'fetched'
            Remove-Item -LiteralPath (Join-Path $fx.Data 'versions') -Recurse -Force
            Get-Message (Invoke-Fetch $fx 'ok' -Extra $copy) | Should -Match 'fetched' -Because 'the MCP server runs from the versioned binary'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe') | Should -BeExactly 'BIN'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'keeps the previous version when the stamp has Windows line endings, and stays quiet on a CRLF stamp for the current one' {
        $fx = New-Fx
        try {
            $v = Join-Path $fx.Data 'versions'
            # 9.9.8 is the OLDEST of all, so only the stamp (with its CR) can be what keeps it; 9.9.5 is old and none of the newest three.
            $ages = [ordered]@{ '9.9.8' = 60; '9.9.7' = 30; '9.9.6' = 31; '9.9.5' = 32 }
            foreach ($n in $ages.Keys) {
                New-Item -ItemType Directory -Force -Path (Join-Path $v $n) | Out-Null
                [IO.File]::WriteAllText((Join-Path $v "$n/clavity-ls.exe"), $n)
                Set-OldAge (Join-Path $v $n) (24 * $ages[$n])
            }
            New-Item -ItemType Directory -Force -Path (Join-Path $fx.Data 'bin') | Out-Null
            [IO.File]::WriteAllText((Join-Path $fx.Data 'bin/.clavity-ls.version'), "9.9.8`r`n")   # Notepad / Set-Content
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            Test-Path -LiteralPath (Join-Path $v '9.9.8') | Should -BeTrue -Because 'the CR must not hide the previous version from the prune'
            Test-Path -LiteralPath (Join-Path $v '9.9.5') | Should -BeFalse -Because 'old, not the previous version, not among the three newest'
            # Steady state with a CRLF stamp for THIS version: nothing is rewritten.
            $stamp = Join-Path $fx.Data 'bin/.clavity-ls.version'
            [IO.File]::WriteAllText($stamp, "9.9.9`r`n")
            (Invoke-Fetch $fx 'fail').StdOut | Should -BeNullOrEmpty
            Get-Content -Raw -LiteralPath $stamp | Should -BeExactly "9.9.9`r`n" -Because 'steady state rewrites nothing'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'sweeps only STALE leftovers of earlier runs: the moved-aside file by the epoch in its NAME, the staging files by mtime' {
        $fx = New-Fx
        try {
            $bin = Join-Path $fx.Data 'bin'; New-Item -ItemType Directory -Force -Path $bin | Out-Null
            $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
            # An aside file keeps the modification time of the OLD BINARY (a rename does not touch it): 3 days here. Only its name says when it was moved.
            $files = @{
                "clavity-ls.exe.old.$($now - 3 * 3600).111" = 'stale-aside'      # moved aside 3 hours ago
                'clavity-ls.exe.old.222'                    = 'legacy-name'       # not a name this code writes
                "clavity-ls.exe.old.$($now - 5).333"        = 'fresh-aside'       # moved aside 5 seconds ago, but the file is 3 days old
            }
            foreach ($n in $files.Keys) { [IO.File]::WriteAllText((Join-Path $bin $n), $files[$n]); Set-OldAge (Join-Path $bin $n) (24 * 3) }
            foreach ($n in 'clavity-ls.exe.new.333', '.clavity-ls.version.new.555') { [IO.File]::WriteAllText((Join-Path $bin $n), 'x'); Set-OldAge (Join-Path $bin $n) 3 }
            foreach ($n in 'clavity-ls.exe.new.444') { [IO.File]::WriteAllText((Join-Path $bin $n), 'fresh') }
            [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe.new.666'), 'nine minutes'); (Get-Item -LiteralPath (Join-Path $bin 'clavity-ls.exe.new.666')).LastWriteTime = (Get-Date).AddMinutes(-9)
            [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe.new.777'), 'eleven minutes'); (Get-Item -LiteralPath (Join-Path $bin 'clavity-ls.exe.new.777')).LastWriteTime = (Get-Date).AddMinutes(-11)
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' }) | Should -Match 'fetched'
            Test-Path -LiteralPath (Join-Path $bin "clavity-ls.exe.old.$($now - 3 * 3600).111") | Should -BeFalse -Because 'moved aside hours ago'
            Test-Path -LiteralPath (Join-Path $bin 'clavity-ls.exe.old.222') | Should -BeFalse -Because 'no epoch in the name'
            Test-Path -LiteralPath (Join-Path $bin "clavity-ls.exe.old.$($now - 5).333") | Should -BeTrue -Because 'moved aside seconds ago: its rollback copy, whatever the old binary''s mtime says'
            foreach ($n in 'clavity-ls.exe.new.333', '.clavity-ls.version.new.555') { Test-Path -LiteralPath (Join-Path $bin $n) | Should -BeFalse -Because "$n is hours old" }
            Test-Path -LiteralPath (Join-Path $bin 'clavity-ls.exe.new.444') | Should -BeTrue -Because 'it may belong to a concurrent run'
            Test-Path -LiteralPath (Join-Path $bin 'clavity-ls.exe.new.666') | Should -BeTrue -Because 'nine minutes is inside the 10-minute threshold'
            Test-Path -LiteralPath (Join-Path $bin 'clavity-ls.exe.new.777') | Should -BeFalse -Because 'eleven minutes is past it'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'leaves no .new or .old file in bin after an install that replaced a regular-file entry (link strategy)' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            $bin = Join-Path $fx.Data 'bin'; New-Item -ItemType Directory -Force -Path $bin | Out-Null
            [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe'), 'FLAT-OLD'); Set-ShimExecutable -Path (Join-Path $bin 'clavity-ls.exe')
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            @(Get-ChildItem -LiteralPath $bin -Force | Where-Object Name -Match '\.(new|old)\.' ).Count | Should -Be 0
            (Get-Item -LiteralPath (Join-Path $bin 'clavity-ls.exe')).LinkType | Should -BeExactly 'SymbolicLink'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'points the stable link by staging a new link and renaming it, never by ln -f over the live name' {
        $fx = New-Fx
        try {
            Add-LnShim $fx
            $log = Join-Path $fx.Root 'ln.log'
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ FAKE_LN_LOG = ($log -replace '\\', '/'); CLAVITY_STABLE_ENTRY = 'link' }) | Should -Match 'fetched'
            # Only the links made INSIDE the plugin's bin/ (the PATH launcher's own ln into ~/.local/bin is a different link). They are
            # picked out by NAME (anything ending clavity-ls.exe, the live name AS WELL AS its staging link, so a link made over the live
            # name is selected and fails the loop below), not by a "/data/bin/" path fragment: the hook does not normalise
            # CLAUDE_PLUGIN_DATA, so on a Windows runner the logged path is "C:\...\data/bin/clavity-ls.exe.new.<pid>", the backslash
            # before "data" defeated the fragment, no call matched, and this row failed there with "greater than 0, but got 0".
            # The launcher's link ends in plain "clavity-ls" (no .exe), so it is still excluded.
            $calls = @(Get-Content -LiteralPath $log | Where-Object { ($_ -split '\s+')[-1] -match 'clavity-ls\.exe(\.new\.\d+)?$' })
            $calls.Count | Should -BeGreaterThan 0 -Because "the stable entry's staging link was never made; ln.log was: $(Get-Content -Raw -LiteralPath $log)"
            foreach ($c in $calls) { $c | Should -Not -Match '(^|\s)-\w*f' -Because "ln -f/-sfn unlinks the live name first: $c" ; $c | Should -Match '\.new\.\d+$' -Because $c }
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'defaults to the COPY strategy on win-x64, where Git Bash ln -s only copies' {
        $fx = New-Fx
        try {
            $p = $fx.Srv -replace '\\', '/'
            $winAsset = 'clavity-ls-win-x64-9.9.9.tar.gz'
            & $script:Bash -c "cd '$p' && printf 'BIN' > clavity-ls.exe && tar -czf $winAsset clavity-ls.exe && rm clavity-ls.exe && sha256sum $winAsset > $winAsset.sha256"
            $res = Invoke-Fetch $fx 'ok' -OsType 'msys' -Extra @{ FAKE_ASSET = $winAsset; CLAVITY_SKIP_PATH = '1' }
            Get-Message $res | Should -Match ([regex]::Escape("fetched $winAsset"))
            $stable = Join-Path $fx.Data 'bin/clavity-ls.exe'
            (Get-Item -LiteralPath $stable).LinkType | Should -BeNullOrEmpty -Because 'win-x64 selects the copy strategy without any override'
            Get-Content -Raw -LiteralPath $stable | Should -BeExactly 'BIN'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'restores the old stable entry when placing the new copy fails, and does not clobber an entry a concurrent run installed meanwhile' {
        foreach ($racer in '', 'NEWER-FROM-OTHER-RUN') {
            $fx = New-Fx
            try {
                Add-MvShim $fx
                $bin = Join-Path $fx.Data 'bin'; New-Item -ItemType Directory -Force -Path $bin | Out-Null
                [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe'), 'FLAT-OLD'); Set-ShimExecutable -Path (Join-Path $bin 'clavity-ls.exe')
                [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
                $extra = @{ CLAVITY_STABLE_ENTRY = 'copy'; FAKE_MV_FAIL_SUFFIX = '/bin/clavity-ls.exe' }
                if ($racer) { $extra.FAKE_MV_RACER = $racer }
                $msg = Get-Message (Invoke-Fetch $fx 'ok' -Extra $extra)
                $msg | Should -Match 'could not refresh'
                $expect = if ($racer) { $racer } else { 'FLAT-OLD' }
                Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeExactly $expect -Because "racer='$racer'"
                Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.8' -Because 'a failed refresh never advances the stamp'
            } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
    It 'treats losing the move-aside race (the entry was already moved away) as success, not as a failed refresh' {
        $fx = New-Fx
        try {
            Add-MvShim $fx
            $bin = Join-Path $fx.Data 'bin'; New-Item -ItemType Directory -Force -Path $bin | Out-Null
            [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe'), 'FLAT-OLD'); Set-ShimExecutable -Path (Join-Path $bin 'clavity-ls.exe')
            $msg = Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy'; FAKE_MV_ASIDE_VANISHES = '1' })
            $msg | Should -Not -Match 'could not refresh'
            Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeExactly 'BIN'
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'writes the stamp atomically and reports a stamp it cannot write instead of claiming a clean install' {
        $fx = New-Fx
        try {
            Add-MvShim $fx
            $msg = Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ FAKE_MV_FAIL_SUFFIX = '.clavity-ls.version' })
            $msg | Should -Match 'could not record'
            $msg | Should -Match 'fetched' -Because 'the binary itself was installed'
            Test-Path -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') | Should -BeFalse
            @(Get-ChildItem -LiteralPath (Join-Path $fx.Data 'bin') -Force | Where-Object Name -Match '\.version\.new\.').Count | Should -Be 0 -Because 'the temp stamp is removed on failure'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'an unrefreshable stable entry does not hide UNVERIFIED or the /mcp hint of a first install' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        $bin = Join-Path $fx.Data 'bin'
        try {
            New-Item -ItemType Directory -Force -Path $bin | Out-Null
            & $script:Bash -c 'chmod a-w "$1"' _ ($bin -replace '\\', '/')
            if ((& id -u) -eq '0') { Set-ItResult -Skipped -Because 'APPROVED:NotAsRoot: root ignores a read-only directory, so the stable entry cannot be made unrefreshable'; return }
            $c = Get-Content -Raw -LiteralPath (Join-Path $fx.Shim 'curl')   # a curl mode that lists the archive but no .sha256 (as above)
            $c = $c.Replace("  ok) printf", "  nosum) printf '[{`"assets`":[{`"name`":`"%s`",`"browser_download_url`":`"https://x/d/%s`"}]}]' `"`$FAKE_ASSET`" `"`$FAKE_ASSET`";;`n  ok) printf")
            [IO.File]::WriteAllText((Join-Path $fx.Shim 'curl'), $c)
            $msg = Get-Message (Invoke-Fetch $fx 'nosum')
            $msg | Should -Match 'UNVERIFIED'
            $msg | Should -Match '/mcp'
            $msg | Should -Match 'could not refresh'
            $msg | Should -Not -Match 'launcher' -Because 'the entry does not exist, so the launcher step has nothing to say and must not run'
        } finally {
            & $script:Bash -c 'chmod -R u+w "$1"' _ ($fx.Root -replace '\\', '/')
            Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    # --- capstone round 1, design consult on the new code (issue #156) ---
    It 'does not let a stamp that names no installed version, or no valid version at all, pin the stable entry' {
        foreach ($stamp in '99.0.0', '10.0', '..9', '9.9.99999999999', '9.9.9-rc.1') {
            $fx = New-Fx
            try {
                Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' }) | Should -Match 'fetched'
                $bin = Join-Path $fx.Data 'bin'
                [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), $stamp)
                [IO.File]::WriteAllText((Join-Path $bin 'clavity-ls.exe'), 'STALE'); Set-ShimExecutable -Path (Join-Path $bin 'clavity-ls.exe')
                if ($stamp -ne '99.0.0') {   # 99.0.0 is the PHANTOM (no directory); the malformed ones HAVE a directory and still must not pin the entry
                    $d = Join-Path $fx.Data "versions/$stamp"; New-Item -ItemType Directory -Force -Path $d | Out-Null
                    [IO.File]::WriteAllText((Join-Path $d 'clavity-ls.exe'), 'X'); Set-ShimExecutable -Path (Join-Path $d 'clavity-ls.exe')
                }
                Invoke-Fetch $fx 'fail' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' } | Out-Null
                Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9' -Because "stamp '$stamp' is not a newer INSTALLED version"
                Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeExactly 'BIN' -Because "stamp '$stamp'"
            } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
    It 're-reads the stamp after the download: a newer version that finished installing meanwhile is not overwritten (also with a CRLF stamp)' {
        foreach ($eol in '', '\r\n') {
            $fx = New-Fx
            try {
                $d = $fx.Data -replace '\\', '/'
                $snippet = "mkdir -p '$d/bin' '$d/versions/9.9.10'; printf NEWER > '$d/bin/clavity-ls.exe'; chmod +x '$d/bin/clavity-ls.exe'; printf '9.9.10$eol' > '$d/bin/.clavity-ls.version'; printf B > '$d/versions/9.9.10/clavity-ls.exe'; chmod +x '$d/versions/9.9.10/clavity-ls.exe'"
                $res = Invoke-Fetch $fx 'ok' -Extra @{ FAKE_ON_DOWNLOAD = $snippet; CLAVITY_STABLE_ENTRY = 'copy' }
                Get-Message $res | Should -Match 'fetched' -Because 'this version is still installed for its own sessions'
                Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe') | Should -BeExactly 'BIN'
                (Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version')).TrimEnd() | Should -BeExactly '9.9.10' -Because "eol='$eol'"
                Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeExactly 'NEWER' -Because "eol='$eol'"
            } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
    It 'serializes the stable entry and the stamp: a fresh lock means skip (and say nothing wrong), a stale lock is reclaimed, and the lock is always released' {
        $fx = New-Fx
        try {
            $bin = Join-Path $fx.Data 'bin'; New-Item -ItemType Directory -Force -Path (Join-Path $bin '.stable.lock') | Out-Null    # another run is activating, right now
            $msg = Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' })
            $msg | Should -Match 'fetched'
            $msg | Should -Not -Match 'could not'
            $msg | Should -Not -Match 'launcher' -Because 'the entry does not exist yet (the lock holder is creating it), so a launcher complaint would be spurious'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe') | Should -BeExactly 'BIN'
            Test-Path -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeFalse -Because 'the run holding the lock owns the entry and the stamp'
            Test-Path -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeFalse
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock') | Should -BeTrue -Because 'a lock this run did not take is not this run''s to remove'
            # The holder was killed: its lock is older than the hook's timeout and is reclaimed.
            (Get-Item -Force -LiteralPath (Join-Path $bin '.stable.lock')).LastWriteTime = (Get-Date).AddMinutes(-10)
            Invoke-Fetch $fx 'fail' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' } | Out-Null
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9'
            Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeExactly 'BIN'
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock') | Should -BeFalse -Because 'released after the step, success or not'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'releases the lock when the stable entry fails too' {
        $fx = New-Fx
        try {
            Add-MvShim $fx
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy'; FAKE_MV_FAIL_SUFFIX = '/bin/clavity-ls.exe' }) | Should -Match 'could not refresh'
            Test-Path -LiteralPath (Join-Path $fx.Data 'bin/.stable.lock') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'keeps the three NEWEST versions however old, so a session on an older release survives more than one hotfix' {
        $fx = New-Fx
        try {
            $v = Join-Path $fx.Data 'versions'
            # The alphabetical order is the OPPOSITE of the age order, so listing by name instead of by time would keep the wrong ones.
            $ages = [ordered]@{ '1.0.3' = 40; '1.0.2' = 30; '1.0.1' = 29; '1.0.0' = 28 }
            foreach ($n in $ages.Keys) {
                New-Item -ItemType Directory -Force -Path (Join-Path $v $n) | Out-Null
                [IO.File]::WriteAllText((Join-Path $v "$n/clavity-ls.exe"), $n)
                (Get-Item -LiteralPath (Join-Path $v $n)).LastWriteTime = (Get-Date).AddDays(-$ages[$n])
            }
            [IO.File]::WriteAllText((Join-Path $v 'stray.txt'), 'a file, newer than every directory')   # must not take one of the three slots
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            foreach ($n in '1.0.3', '1.0.2') { Test-Path -LiteralPath (Join-Path $v $n) | Should -BeFalse -Because "$n is old and not among the three newest DIRECTORIES" }
            foreach ($n in '1.0.1', '1.0.0', '9.9.9') { Test-Path -LiteralPath (Join-Path $v $n) | Should -BeTrue -Because "$n is among the three newest directories" }
            Test-Path -LiteralPath (Join-Path $v 'stray.txt') | Should -BeTrue -Because 'the prune removes directories only'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # --- capstone round 2 (issue #156) ---
    It 'does not let a stamp naming a newer version pin the stable entry when the entry itself is missing' {
        $fx = New-Fx
        try {
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' }) | Should -Match 'fetched'
            $bin = Join-Path $fx.Data 'bin'
            $d = Join-Path $fx.Data 'versions/9.9.10'; New-Item -ItemType Directory -Force -Path $d | Out-Null
            [IO.File]::WriteAllText((Join-Path $d 'clavity-ls.exe'), 'NEWER-BIN'); Set-ShimExecutable -Path (Join-Path $d 'clavity-ls.exe')
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.10')
            Remove-Item -LiteralPath (Join-Path $bin 'clavity-ls.exe') -Force
            Invoke-Fetch $fx 'fail' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' } | Out-Null
            Test-Path -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeTrue -Because 'there is no entry to protect, so the run recreates it'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'sweeps a leftover whose name carries no epoch, or an octal-looking one, without aborting and without leaking the lock' {
        $fx = New-Fx
        try {
            $bin = Join-Path $fx.Data 'bin'; New-Item -ItemType Directory -Force -Path $bin | Out-Null
            foreach ($n in 'clavity-ls.exe.old.abc', 'clavity-ls.exe.old.08.1', 'clavity-ls.exe.old.99999999999999999.1') { [IO.File]::WriteAllText((Join-Path $bin $n), 'x') }
            foreach ($n in 'clavity-ls.exe.old.zzz', 'clavity-ls.exe.old.99999999999999999.2') {   # the same two kinds of name, as DIRECTORIES (a moved-aside directory)
                New-Item -ItemType Directory -Force -Path (Join-Path $bin $n) | Out-Null; [IO.File]::WriteAllText((Join-Path $bin "$n/inner"), 'x')
            }
            $msg = Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'copy' })
            $msg | Should -Match 'fetched' -Because '08 must not be read as octal (an arithmetic error aborts the whole hook)'
            foreach ($n in 'clavity-ls.exe.old.abc', 'clavity-ls.exe.old.08.1', 'clavity-ls.exe.old.99999999999999999.1', 'clavity-ls.exe.old.zzz', 'clavity-ls.exe.old.99999999999999999.2') { Test-Path -LiteralPath (Join-Path $bin $n) | Should -BeFalse -Because "$n is not a name this code writes, or is long gone" }
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock') | Should -BeFalse
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'sweeps a stale staging file out of the version directory too' {
        $fx = New-Fx
        try {
            Set-Installed $fx
            Remove-Item -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') -Force
            $stale = Join-Path $fx.Data 'versions/9.9.9/.clavity-ls.new.4242'; $fresh = Join-Path $fx.Data 'versions/9.9.9/.clavity-ls.new.4243'
            [IO.File]::WriteAllText($stale, 'x'); Set-OldAge $stale 3; [IO.File]::WriteAllText($fresh, 'y')
            Invoke-Fetch $fx 'fail' | Out-Null
            Test-Path -LiteralPath $stale | Should -BeFalse
            Test-Path -LiteralPath $fresh | Should -BeTrue -Because 'it may be a concurrent run''s'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'lets only ONE contender reclaim a stale lock: while a reclaim is in progress the others skip and leave the lock alone' {
        $fx = New-Fx
        try {
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            foreach ($n in '.stable.lock', '.stable.lock.reclaim') { New-Item -ItemType Directory -Force -Path (Join-Path $bin $n) | Out-Null }
            (Get-Item -Force -LiteralPath (Join-Path $bin '.stable.lock')).LastWriteTime = (Get-Date).AddMinutes(-10)   # stale, and another run is already reclaiming it
            $res = Invoke-Fetch $fx 'fail'
            $res.StdOut | Should -BeNullOrEmpty -Because 'a skip is silent, and says nothing about a launcher that may not exist yet'
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.8' -Because 'the run that is reclaiming owns the stamp'
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock') | Should -BeTrue
            # A reclaimer that was itself killed leaves a stale reclaim marker; the next run clears it and the one after reclaims.
            (Get-Item -Force -LiteralPath (Join-Path $bin '.stable.lock.reclaim')).LastWriteTime = (Get-Date).AddMinutes(-10)
            Invoke-Fetch $fx 'fail' | Out-Null
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock.reclaim') | Should -BeFalse
            Invoke-Fetch $fx 'fail' | Out-Null
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9'
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'releases the lock when the hook is TERMinated while holding it' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Add-MvShim $fx; Add-RmShim $fx
            $log = Join-Path $fx.Root 'rm.log'
            Invoke-Fetch $fx 'ok' -Extra @{ FAKE_MV_KILL_PARENT = '1'; CLAVITY_STABLE_ENTRY = 'copy'; FAKE_RM_LOG = ($log -replace '\\', '/'); FAKE_LOCK_PATH = ((Join-Path $fx.Data 'bin/.stable.lock') -replace '\\', '/') } | Out-Null
            Test-Path -LiteralPath (Join-Path $fx.Data 'bin/.stable.lock') | Should -BeFalse -Because 'the EXIT trap runs on TERM; only a SIGKILL needs the stale reclaim'
            # A second signal can interrupt the cleanup at any point; the cheap, important release must therefore come BEFORE the slow delete of the download.
            Test-Path -LiteralPath $log | Should -BeFalse -Because 'the lock must be released before the download directory is removed'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'prunes by a stamp that changed during the download, even when this run never read it under the lock' {
        $fx = New-Fx
        try {
            $v = Join-Path $fx.Data 'versions'
            $ages = [ordered]@{ '1.0.0' = 60; '1.0.1' = 50; '1.0.2' = 45; '1.0.3' = 40 }
            foreach ($n in $ages.Keys) {
                New-Item -ItemType Directory -Force -Path (Join-Path $v $n) | Out-Null
                [IO.File]::WriteAllText((Join-Path $v "$n/clavity-ls.exe"), $n)
                (Get-Item -LiteralPath (Join-Path $v $n)).LastWriteTime = (Get-Date).AddDays(-$ages[$n])
            }
            $d = $fx.Data -replace '\\', '/'
            # Another run takes the lock AND moves the stamp to 1.0.0 while this one downloads: this run skips activation (lock held).
            $snippet = "mkdir -p '$d/bin/.stable.lock'; printf '1.0.0\r\n' > '$d/bin/.clavity-ls.version'"
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ FAKE_ON_DOWNLOAD = $snippet }) | Should -Match 'fetched'
            Test-Path -LiteralPath (Join-Path $v '1.0.0') | Should -BeTrue -Because 'the stamp names it NOW (and its CR is not part of the name)'
            Test-Path -LiteralPath (Join-Path $v '1.0.1') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'does not treat a directory at the stable name as an installed link' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            $bin = Join-Path $fx.Data 'bin'; New-Item -ItemType Directory -Force -Path (Join-Path $bin 'clavity-ls.exe') | Out-Null
            Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'link' }) | Should -Match 'fetched'
            (Test-Path -LiteralPath (Join-Path $bin 'clavity-ls.exe') -PathType Leaf) | Should -BeTrue -Because 'a link moved INTO a directory would have been reported as success'
            Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeExactly 'BIN'
            (Get-Item -LiteralPath (Join-Path $bin 'clavity-ls.exe')).LinkType | Should -BeExactly 'SymbolicLink' -Because 'the directory is moved aside and the LINK strategy still wins; a silent fall back to an 80 MB copy hides the problem'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'prunes NOTHING when the listing of the versions directory fails (no list means no basis to choose what to keep)' {
        $fx = New-Fx
        try {
            Add-Shim $fx 'ls' "#!/usr/bin/env bash`nexit 1`n"
            $v = Join-Path $fx.Data 'versions'
            foreach ($n in '1.0.0', '1.0.1', '1.0.2', '1.0.3') {
                New-Item -ItemType Directory -Force -Path (Join-Path $v $n) | Out-Null
                [IO.File]::WriteAllText((Join-Path $v "$n/clavity-ls.exe"), $n)
                (Get-Item -LiteralPath (Join-Path $v $n)).LastWriteTime = (Get-Date).AddDays(-60)
            }
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            foreach ($n in '1.0.0', '1.0.1', '1.0.2', '1.0.3') { Test-Path -LiteralPath (Join-Path $v $n) | Should -BeTrue -Because "${n}: an empty keep list must not turn into a delete-everything-old rule" }
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # --- capstone round 3 (issue #156) ---
    It 'does not steal a live lock from a contender that reclaimed it after this one had already judged it stale' {
        $fx = New-Fx
        try {
            Add-FindShim $fx
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            New-Item -ItemType Directory -Force -Path (Join-Path $bin '.stable.lock') | Out-Null     # a FRESH, live lock (another run reclaimed and holds it)
            $res = Invoke-Fetch $fx 'fail' -Extra @{ FAKE_FIND_LIE_ONCE = ((Join-Path $fx.Root 'lied') -replace '\\', '/') }
            $res.StdOut | Should -BeNullOrEmpty
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.8' -Because 'the live lock holder owns the stamp'
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock') | Should -BeTrue -Because 'the staleness is checked AGAIN inside the reclaim mutex, and the lock is fresh'
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock.reclaim') | Should -BeFalse -Because 'the reclaim mutex is released on the way out'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'leaves the lock of a run that took it in the gap after this one removed a stale lock' {
        $fx = New-Fx
        try {
            Add-RmShim $fx
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            New-Item -ItemType Directory -Force -Path (Join-Path $bin '.stable.lock') | Out-Null
            (Get-Item -Force -LiteralPath (Join-Path $bin '.stable.lock')).LastWriteTime = (Get-Date).AddMinutes(-10)
            $res = Invoke-Fetch $fx 'fail' -Extra @{ FAKE_RM_RECREATE = '1' }     # removing the stale lock is immediately followed by another run taking it
            $res.StdOut | Should -BeNullOrEmpty
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.8'
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock') | Should -BeTrue -Because 'it is the OTHER run''s lock now; this run must not release it'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'reclaims a stale lock that has something inside it, which rmdir alone would never remove' {
        $fx = New-Fx
        try {
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            $lock = Join-Path $bin '.stable.lock'; New-Item -ItemType Directory -Force -Path $lock | Out-Null
            [IO.File]::WriteAllText((Join-Path $lock 'junk'), 'x')
            (Get-Item -Force -LiteralPath $lock).LastWriteTime = (Get-Date).AddMinutes(-10)
            Invoke-Fetch $fx 'fail' | Out-Null
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9'
            Test-Path -LiteralPath $lock | Should -BeFalse
            Test-Path -LiteralPath "$lock.reclaim" | Should -BeFalse -Because 'the reclaim marker is released after a successful reclaim, or the next 3 minutes of runs skip behind it'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'reports an unwritable bin/ holding a STALE lock instead of skipping in silence for ever' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        $bin = Join-Path $fx.Data 'bin'
        try {
            Set-Installed $fx
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            $lock = Join-Path $bin '.stable.lock'; New-Item -ItemType Directory -Force -Path $lock | Out-Null
            (Get-Item -Force -LiteralPath $lock).LastWriteTime = (Get-Date).AddMinutes(-10)
            & $script:Bash -c 'chmod a-w "$1"' _ ($bin -replace '\\', '/')
            if ((& id -u) -eq '0') { Set-ItResult -Skipped -Because 'APPROVED:NotAsRoot: root ignores a read-only directory, so the reclaim cannot be made to fail'; return }
            Get-Message (Invoke-Fetch $fx 'fail') | Should -Match 'could not refresh'
            # ...and with a STALE reclaim marker as well: removing it fails too, which must be reported, not skipped in silence for ever
            & $script:Bash -c 'chmod u+w "$1"' _ ($bin -replace '\\', '/')
            New-Item -ItemType Directory -Force -Path "$lock.reclaim" | Out-Null
            (Get-Item -Force -LiteralPath "$lock.reclaim").LastWriteTime = (Get-Date).AddMinutes(-10)
            & $script:Bash -c 'chmod a-w "$1"' _ ($bin -replace '\\', '/')
            Get-Message (Invoke-Fetch $fx 'fail') | Should -Match 'could not refresh'
        } finally {
            & $script:Bash -c 'chmod -R u+w "$1"' _ ($fx.Root -replace '\\', '/')
            Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
    It 'refreshes a stable name that is a DIRECTORY even when the stamp is current, and sweeps the directory it moved aside' {
        $fx = New-Fx
        try {
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            Remove-Item -LiteralPath (Join-Path $bin 'clavity-ls.exe') -Force
            New-Item -ItemType Directory -Force -Path (Join-Path $bin 'clavity-ls.exe') | Out-Null    # stamp current, VERBIN installed, entry is a directory
            $stale = Join-Path $bin ('clavity-ls.exe.old.' + ([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() - 7200) + '.1')
            New-Item -ItemType Directory -Force -Path $stale | Out-Null; [IO.File]::WriteAllText((Join-Path $stale 'inner'), 'x')
            Invoke-Fetch $fx 'fail' | Out-Null
            (Test-Path -LiteralPath (Join-Path $bin 'clavity-ls.exe') -PathType Leaf) | Should -BeTrue -Because 'a directory is not an installed entry, whatever -x says'
            Get-Content -Raw -LiteralPath (Join-Path $bin 'clavity-ls.exe') | Should -BeExactly 'BIN'
            Test-Path -LiteralPath $stale | Should -BeFalse -Because 'a moved-aside DIRECTORY is swept like a moved-aside file'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'releases the reclaim marker BEFORE the download directory when the hook is TERMinated in the middle of a reclaim' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        $fx = New-Fx
        try {
            Add-RmShim $fx
            $bin = Join-Path $fx.Data 'bin'; New-Item -ItemType Directory -Force -Path $bin | Out-Null
            $lock = Join-Path $bin '.stable.lock'; New-Item -ItemType Directory -Force -Path $lock | Out-Null
            (Get-Item -Force -LiteralPath $lock).LastWriteTime = (Get-Date).AddMinutes(-10)
            $log = Join-Path $fx.Root 'rm.log'
            # A fresh install, so the download directory exists while the reclaim runs and the ORDER of the cleanup is observable.
            Invoke-Fetch $fx 'ok' -Extra @{ FAKE_RM_KILL_PARENT = '1'; FAKE_RM_LOG = ($log -replace '\\', '/'); FAKE_RECLAIM_PATH = (("$lock.reclaim") -replace '\\', '/') } | Out-Null
            Test-Path -LiteralPath "$lock.reclaim" | Should -BeFalse -Because 'otherwise every run for the next 3 minutes skips behind a marker whose owner is gone'
            Test-Path -LiteralPath $log | Should -BeFalse -Because 'the reclaim marker is released before the download directory is deleted'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'takes the lock itself when the lock it judged stale has been released by the time it looks again' {
        $fx = New-Fx
        try {
            Add-FindShim $fx
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            New-Item -ItemType Directory -Force -Path (Join-Path $bin '.stable.lock') | Out-Null
            Invoke-Fetch $fx 'fail' -Extra @{ FAKE_FIND_LIE_ONCE = ((Join-Path $fx.Root 'lied') -replace '\\', '/'); FAKE_FIND_VANISH = '1' } | Out-Null
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9' -Because 'nobody holds the lock any more, so this run does the activation instead of skipping'
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'does not let a stamp naming a newer version leave a DIRECTORY in place of the stable entry' {
        $fx = New-Fx
        try {
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            $d = Join-Path $fx.Data 'versions/9.9.10'; New-Item -ItemType Directory -Force -Path $d | Out-Null
            [IO.File]::WriteAllText((Join-Path $d 'clavity-ls.exe'), 'NEWER-BIN'); Set-ShimExecutable -Path (Join-Path $d 'clavity-ls.exe')
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.10')
            Remove-Item -LiteralPath (Join-Path $bin 'clavity-ls.exe') -Force
            New-Item -ItemType Directory -Force -Path (Join-Path $bin 'clavity-ls.exe') | Out-Null
            Invoke-Fetch $fx 'fail' | Out-Null
            (Test-Path -LiteralPath (Join-Path $bin 'clavity-ls.exe') -PathType Leaf) | Should -BeTrue -Because 'a directory is not an entry to protect'
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9' -Because 'with no entry to protect the run activates itself'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'takes the lock when its first mkdir failed only because the holder had just finished' {
        $fx = New-Fx
        try {
            Add-MkdirShim $fx; Add-MvShim $fx
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            $held = Join-Path $fx.Root 'held.log'
            $res = Invoke-Fetch $fx 'fail' -Extra @{ FAKE_MKDIR_FAIL_ONCE = ((Join-Path $fx.Root 'failed') -replace '\\', '/'); FAKE_MKDIR_SUFFIX = '/.stable.lock'
                FAKE_MV_LOCK_LOG = ($held -replace '\\', '/'); FAKE_LOCK_PATH = ((Join-Path $bin '.stable.lock') -replace '\\', '/') }
            $res.StdOut | Should -BeNullOrEmpty -Because 'nothing is wrong: the second attempt succeeds, and a warning would be false'
            # Absent AFTER the run proves only that it was released, not that it was ever taken: a retry that proceeds without the
            # lock leaves the same picture. The mv shim saw the lock on disk at the moment the stamp was renamed.
            Test-Path -LiteralPath $held | Should -BeTrue -Because 'the retry must hold .stable.lock while it writes the stamp'
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9'
            Test-Path -LiteralPath (Join-Path $bin '.stable.lock') | Should -BeFalse
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'takes the reclaim marker when its first mkdir failed only because the other reclaimer had just finished' {
        $fx = New-Fx
        try {
            Add-MkdirShim $fx
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            $lock = Join-Path $bin '.stable.lock'; New-Item -ItemType Directory -Force -Path $lock | Out-Null
            (Get-Item -Force -LiteralPath $lock).LastWriteTime = (Get-Date).AddMinutes(-10)
            $res = Invoke-Fetch $fx 'fail' -Extra @{ FAKE_MKDIR_FAIL_ONCE = ((Join-Path $fx.Root 'failed') -replace '\\', '/'); FAKE_MKDIR_SUFFIX = '/.stable.lock.reclaim' }
            $res.StdOut | Should -BeNullOrEmpty
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9'
            Test-Path -LiteralPath "$lock.reclaim" | Should -BeFalse
            Test-Path -LiteralPath $lock | Should -BeFalse -Because 'the run that took the lock through the reclaim must release it as well'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }

    # --- test-audit round 1 (issue #156): each row below names the guard it pins and goes RED when that guard is removed ---
    It 'keeps a version directory younger than a week even when it is neither current, stamped, nor among the three newest' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        # The three-newest keep list used to hide the age rule: the older prune rows seed only directories 28+ days old (or put the
        # one young directory inside the keep list), so deleting `-mtime +7` left every row green. The 3d and 5d directories are NOT
        # in the keep list (1d, 2d and the fresh 9.9.9 take its three slots), so only the age rule keeps them.
        $fx = New-Fx
        try {
            $v = Join-Path $fx.Data 'versions'
            $ages = [ordered]@{ '8.0.1' = 1; '8.0.2' = 2; '8.0.3' = 3; '8.0.4' = 5; '8.0.5' = 9 }
            foreach ($n in $ages.Keys) {
                New-Item -ItemType Directory -Force -Path (Join-Path $v $n) | Out-Null
                [IO.File]::WriteAllText((Join-Path $v "$n/clavity-ls.exe"), $n)
                (Get-Item -LiteralPath (Join-Path $v $n)).LastWriteTime = (Get-Date).AddDays(-$ages[$n])
            }
            Get-Message (Invoke-Fetch $fx 'ok') | Should -Match 'fetched'
            foreach ($n in '8.0.1', '8.0.2', '8.0.3', '8.0.4', '9.9.9') {
                Test-Path -LiteralPath (Join-Path $v $n) | Should -BeTrue -Because "$n is younger than a week or current: a live session may still be running from it"
            }
            Test-Path -LiteralPath (Join-Path $v '8.0.5') | Should -BeFalse -Because 'older than a week and outside the three newest'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'removes its download directory on a clean install, on a sha256 mismatch and when TERMinated' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        # Rows that watch for an rm -rf that ran too EARLY pass just as well when it never runs at all. An isolated TMPDIR makes the
        # hook's mktemp -d land somewhere the row can list afterwards.
        foreach ($case in 'install', 'sha256', 'term') {
            $fx = New-Fx
            try {
                $tmp = Join-Path $fx.Root 'tmp'; New-Item -ItemType Directory -Force -Path $tmp | Out-Null
                $extra = @{ TMPDIR = ($tmp -replace '\\', '/') }
                if ($case -eq 'sha256') { Set-Content -LiteralPath (Join-Path $fx.Srv "$($script:Asset).sha256") -Value ('0' * 64 + "  $($script:Asset)") -NoNewline }
                if ($case -eq 'term') { Add-MvShim $fx; $extra.FAKE_MV_KILL_PARENT = '1'; $extra.CLAVITY_STABLE_ENTRY = 'copy' }
                $res = Invoke-Fetch $fx 'ok' -Extra $extra
                if ($case -eq 'sha256') { Get-Message $res | Should -Match 'sha256 mismatch' }
                if ($case -eq 'install') { Get-Message $res | Should -Match 'fetched' }
                @(Get-ChildItem -Force -LiteralPath $tmp | ForEach-Object Name) | Should -BeExactly @() -Because "the download directory must be gone ($case)"
            } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
    It 'falls back to a copy, leaving no staging link behind, when ln -s fails on a writable bin directory' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        # A symlink-hostile filesystem (exFAT, SMB, a bind mount). The read-only-bin row makes ln AND the copy fail, so it never
        # reached the fallback; this one fails only the staging link.
        $fx = New-Fx
        try {
            Add-LnShim $fx
            $log = Join-Path $fx.Root 'ln.log'
            $msg = Get-Message (Invoke-Fetch $fx 'ok' -Extra @{ CLAVITY_STABLE_ENTRY = 'link'; FAKE_LN_FAIL_STAGING = '1'; FAKE_LN_LOG = ($log -replace '\\', '/') })
            $msg | Should -Match 'fetched'
            $msg | Should -Not -Match 'could not refresh'
            Get-Content -Raw -LiteralPath $log | Should -Match 'clavity-ls\.exe\.new\.' -Because 'the link strategy was attempted, so the copy is the FALLBACK and not copy mode'
            $entry = Get-Item -Force -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe')
            $entry.LinkType | Should -BeNullOrEmpty -Because 'the fallback is a regular file'
            # No link was published, so nothing reaches the versioned binary and it must not have been made read-only.
            ((Get-Item -LiteralPath (Join-Path $fx.Data 'versions/9.9.9/clavity-ls.exe')).UnixFileMode -band [IO.UnixFileMode]::UserWrite) | Should -Not -Be 0
            Get-Content -Raw -LiteralPath $entry.FullName | Should -BeExactly 'BIN'
            Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') | Should -BeExactly '9.9.9'
            @(Get-ChildItem -Force -LiteralPath (Join-Path $fx.Data 'bin') | Where-Object Name -Match '\.new\.').Count | Should -Be 0 -Because 'no staging file or link is left behind'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'recovers when a concurrent run places the versioned binary between the check and the rename, and cleans up when nobody did' {
        # (a) the other run won: its binary stays and is not reported as a failure. (b) nobody won and the rename fails: say so, leave no
        # staging file and no half-installed state. The race row above creates the file BEFORE the copy, so the post-copy check
        # short-circuits and neither branch ran.
        foreach ($case in 'racer', 'nobody') {
            $fx = New-Fx
            try {
                Add-MvShim $fx
                $extra = @{ FAKE_MV_FAIL_SUFFIX = '/versions/9.9.9/clavity-ls.exe' }
                if ($case -eq 'racer') { $extra.FAKE_MV_RACER = 'RACER'; $extra.FAKE_MV_RACER_EXEC = '1' }
                $res = Invoke-Fetch $fx 'ok' -Extra $extra
                $ver = Join-Path $fx.Data 'versions/9.9.9'
                @(Get-ChildItem -Force -LiteralPath $ver | Where-Object Name -Match '\.new\.').Count | Should -Be 0 -Because "no staging file is left ($case)"
                if ($case -eq 'racer') {
                    Get-Message $res | Should -Match 'fetched' -Because 'already placed by the other run counts as placed'
                    Get-Content -Raw -LiteralPath (Join-Path $ver 'clavity-ls.exe') | Should -BeExactly 'RACER' -Because 'a server may already run from that file'
                    Get-Content -Raw -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') | Should -BeExactly '9.9.9'
                } else {
                    Get-Message $res | Should -Match 'could not place binary'
                    Test-Path -LiteralPath (Join-Path $ver 'clavity-ls.exe') | Should -BeFalse
                    Test-Path -LiteralPath (Join-Path $fx.Data 'bin/clavity-ls.exe') | Should -BeFalse -Because 'the stable entry must not point at a binary that was never placed'
                    Test-Path -LiteralPath (Join-Path $fx.Data 'bin/.clavity-ls.version') | Should -BeFalse
                }
            } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
    It 'on a resume, reports a stamp it cannot write instead of saying nothing' {
        # The install-path row above covers this on a FRESH install; the resume path (binary already placed, stamp behind) has its
        # own case arm, and without it every later session silently produced no output at all.
        $fx = New-Fx
        try {
            Add-MvShim $fx
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            $res = Invoke-Fetch $fx 'fail' -Extra @{ FAKE_MV_FAIL_SUFFIX = '.clavity-ls.version' }
            Get-Message $res | Should -Match 'Could not record version 9\.9\.9'
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.8' -Because 'the stamp did not move'
            @(Get-ChildItem -Force -LiteralPath $bin | Where-Object Name -Match '\.version\.new\.').Count | Should -Be 0 -Because 'the temporary stamp is removed on failure'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'skips silently when the retry of the lock, or of the reclaim marker, is lost to a run that took it meanwhile' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        # AddMkdirShim's plain retry always succeeds, so the arm "the retry failed AND the path now exists: someone else holds it" never ran.
        # Reading it as "cannot be created" would print a false "Could not refresh" every time two sessions start together.
        foreach ($case in @(@{ Suffix = '/.stable.lock'; Stale = $false }, @{ Suffix = '/.stable.lock.reclaim'; Stale = $true })) {
            $fx = New-Fx
            try {
                Add-MkdirShim $fx
                Set-Installed $fx
                $bin = Join-Path $fx.Data 'bin'
                [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
                if ($case.Stale) {
                    $lock = Join-Path $bin '.stable.lock'; New-Item -ItemType Directory -Force -Path $lock | Out-Null
                    Set-OldAge $lock 1
                }
                $res = Invoke-Fetch $fx 'fail' -Extra @{ FAKE_MKDIR_FAIL_ONCE = ((Join-Path $fx.Root 'failed') -replace '\\', '/'); FAKE_MKDIR_SUFFIX = $case.Suffix; FAKE_MKDIR_CONTEND = '1' }
                $res.StdOut | Should -BeNullOrEmpty -Because "a lost retry is a skip, not a failure ($($case.Suffix))"
                Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.8' -Because "the run that holds it owns the stamp ($($case.Suffix))"
            } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
    It 'treats a lock or a reclaim marker as live inside three minutes and as stale after it' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        # Every other staleness row ages a lock by 10 minutes against a fresh one, so any threshold between 0 and 10 passed. The
        # hook's own timeout is 120 s and its lock is reclaimed after 3 minutes: a straddling pair (2 live, 4 stale) pins that margin.
        $fx = New-Fx
        try {
            Set-Installed $fx
            $bin = Join-Path $fx.Data 'bin'
            $lock = Join-Path $bin '.stable.lock'
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            New-Item -ItemType Directory -Force -Path $lock | Out-Null
            (Get-Item -Force -LiteralPath $lock).LastWriteTime = (Get-Date).AddMinutes(-2)
            Invoke-Fetch $fx 'fail' | Out-Null
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.8' -Because 'a lock two minutes old is a live run'
            Test-Path -LiteralPath $lock | Should -BeTrue -Because 'a live run''s lock is never removed'
            (Get-Item -Force -LiteralPath $lock).LastWriteTime = (Get-Date).AddMinutes(-4)
            Invoke-Fetch $fx 'fail' | Out-Null
            Get-Content -Raw -LiteralPath (Join-Path $bin '.clavity-ls.version') | Should -BeExactly '9.9.9' -Because 'a lock four minutes old belongs to a killed run'
            # The reclaim marker has its own threshold: live at 2 minutes (left alone), stale at 4 (cleared).
            [IO.File]::WriteAllText((Join-Path $bin '.clavity-ls.version'), '9.9.8')
            New-Item -ItemType Directory -Force -Path $lock, "$lock.reclaim" | Out-Null
            (Get-Item -Force -LiteralPath $lock).LastWriteTime = (Get-Date).AddMinutes(-10)
            (Get-Item -Force -LiteralPath "$lock.reclaim").LastWriteTime = (Get-Date).AddMinutes(-2)
            Invoke-Fetch $fx 'fail' | Out-Null
            Test-Path -LiteralPath "$lock.reclaim" | Should -BeTrue -Because 'a reclaim marker two minutes old is a live reclaimer'
            (Get-Item -Force -LiteralPath "$lock.reclaim").LastWriteTime = (Get-Date).AddMinutes(-4)
            Invoke-Fetch $fx 'fail' | Out-Null
            Test-Path -LiteralPath "$lock.reclaim" | Should -BeFalse -Because 'a reclaim marker four minutes old belongs to a killed reclaimer'
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
    It 'installs, prunes and releases its lock on a TERM when the data directory path contains a space' -Tag 'LinuxOnly' -Skip:($IsWindows) {
        # A Windows profile is "C:\Users\First Last\...". The only space-bearing path the suite used was a control-character row, so an
        # unquoted expansion in the cleanup trap or in the prune (both found by review, neither by a test) could return.
        $fx = New-Fx
        try {
            $data = Join-Path $fx.Root 'dir with spaces/data'
            $v = Join-Path $data 'versions'
            New-Item -ItemType Directory -Force -Path (Join-Path $v '1.0.0') | Out-Null
            [IO.File]::WriteAllText((Join-Path $v '1.0.0/clavity-ls.exe'), '1.0.0')
            foreach ($n in '1.0.1', '1.0.2', '1.0.3') { New-Item -ItemType Directory -Force -Path (Join-Path $v $n) | Out-Null }
            foreach ($n in '1.0.0', '1.0.1', '1.0.2', '1.0.3') { (Get-Item -LiteralPath (Join-Path $v $n)).LastWriteTime = (Get-Date).AddDays(-40) }
            Get-Message (Invoke-Fetch $fx 'ok' -Data $data) | Should -Match 'fetched'
            Get-Content -Raw -LiteralPath (Join-Path $v '9.9.9/clavity-ls.exe') | Should -BeExactly 'BIN'
            Get-Content -Raw -LiteralPath (Join-Path $data 'bin/.clavity-ls.version') | Should -BeExactly '9.9.9'
            Test-Path -LiteralPath (Join-Path $v '1.0.0') | Should -BeFalse -Because 'old, outside the three newest, and the prune must still find it through a space'
            # TERM at the stamp rename, under a data path with a space: the lock must still be released.
            $fx2 = New-Fx
            try {
                $data2 = Join-Path $fx2.Root 'dir with spaces/data'
                Add-MvShim $fx2
                Invoke-Fetch $fx2 'ok' -Data $data2 -Extra @{ FAKE_MV_KILL_PARENT = '1'; CLAVITY_STABLE_ENTRY = 'copy' } | Out-Null
                Test-Path -LiteralPath (Join-Path $data2 'bin/.stable.lock') | Should -BeFalse -Because 'the EXIT trap must release a lock whose path has a space'
            } finally { Remove-Item $fx2.Root -Recurse -Force -ErrorAction SilentlyContinue }
        } finally { Remove-Item $fx.Root -Recurse -Force -ErrorAction SilentlyContinue }
    }
}
