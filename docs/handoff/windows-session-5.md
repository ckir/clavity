# Handoff: Windows measurements for issue #156 (fifth Windows session)

For an agent session started on the owner's real Windows 11 machine, after
`git fetch origin && git switch docs/handoff-issue-156` (or `main`, once the pull request that adds this file is merged).
The Linux session that wrote this has no Windows box (measured 2026-12-01: Linux 7.0.0-44-generic; `command -v` finds `pwsh`
but not `powershell.exe` or `wine`; no `/dev/kvm`). Written 2026-12-01 at `origin/main` `7f28696c`.

Issue: https://github.com/ckir/clavity/issues/156 (reported on Windows 11, plugin 0.21.0: every `agy_status` call failed with
`FileNotFoundException` and an empty `message` after the SessionStart hook replaced `clavity-ls.exe` under a running MCP server;
`/mcp` reconnect cured it). The fix is merged (pull request #158, merge commit `7f28696c`). The issue stays OPEN until the items
below are measured; this session decides whether it can close.

This file is independent of `windows-session.md` through `windows-session-4.md`, which cover other work (ROADMAP measurements, the
agent-driven install); it supersedes none of them, and their items are neither done nor cancelled by it.

## Ground rules (from the owner; they bind this session too)
- **No release.** Never run `just release` / `scripts/release.ps1` and never push a `clavity-v*` tag. v37 is the owner's step.
- **Commit and push only when asked, never to `main`.** Branch from `origin/main`; pull request with BASE `main`. Commits are
  Conventional Commits and end with `Co-Authored-By: <the model that wrote them>`; PR bodies end with the Claude Code line the
  harness gives you.
- **Measure, then claim.** Every result is a quoted raw output or it is unverified. None of these items is a timing; they are
  pass/fail and "what exactly happened" observations, so no idle-machine protocol applies, but quote the raw output.
- **Run as the normal user, not elevated**, from a `pwsh` (PowerShell 7) prompt at the repo root, with Git for Windows installed
  (the hooks run under `bash` from Git for Windows). Prerequisites: `pwsh`, Git for Windows, Pester 5 or 6, `gh` logged in; for
  item W2 optionally the .NET 10 SDK.
- `.clavity/` is gitignored runtime state; never commit it.
- Any code change is an **ask-the-owner-first** change. These items measure; they do not fix.

## Already done - do not redo
- Fix, capstone review and test audit are done and merged in #158. The GitHub Windows runner (`windows-latest`) ran the whole
  script suite on the merged tip `65e4f8e8`: **2929 passed, 0 failed, 49 skipped**, 742 s wall, and `SKIP-INVENTORY ok os=windows static=40 conditional=9` (run 46602913062, job "dev scripts (pwsh 7)", head `65e4f8e86af44c11191b4819a5c01c362345b15a`).
  Per-suite lines from that log: `fetch-clavity-ls.Tests.ps1 passed=71 failed=0 skipped=19`,
  `hook-spawn-budget.Tests.ps1 passed=169 failed=0 skipped=0`, `check-versions-mcpjson.Tests.ps1 passed=10 failed=0 skipped=0`,
  `clavity-ls-launcher-lib.Tests.ps1 passed=12 failed=0 skipped=5`. So "does the suite pass on Windows" is answered for a CI
  runner. What is NOT answered is the owner's real machine, real released binaries, the real Claude Code, and the real Defender.
- Linux: `Clavity.Ls.Tests` 956/956, `Clavity.Integration.Tests` 254/254, fetch suite 90/90.

## Traps
- **`scripts/tests/_skip-inventory.md` is GENERATED per OS section.** The Linux session HAND-ADDED six `LinuxOnly` fetch rows under
  `## windows` / `### static` (commit `65e4f8e8`) because only a Windows run can regenerate that section; the windows-latest gate
  accepted them. Item W1 only CHECKS the file. Do not run the `-WriteSkipInventory` form and do not edit the file by hand; a
  difference on this machine is itself a result: quote it.
- **Symlinks.** Git for Windows' `ln -s` makes a COPY unless `MSYS=winsymlinks:native*` is set. Rows that assert a symlink are
  tagged `LinuxOnly` and must show as Skipped, not Failed. Do not set `MSYS` to make them run.
- **The hook does not normalise `CLAUDE_PLUGIN_DATA`.** On Windows it can be `C:\...\data`, so paths in logs mix `\` and `/`
  (this broke one test filter in CI, fixed in `4ce77522`). Quote paths exactly as printed.
- **Never point a hook or a server at the owner's real plugin data directory** (under `%USERPROFILE%\.claude\plugins\data\`). Use a
  throwaway directory for every item, and never touch the owner's running Claude Code session or its clavity MCP server.
- **A second `clavity-ls.exe --mcp` is safe to start.** The `Local\ClavityMcpRunning` mutex (`clavity-dotnet/src/Clavity.Cli/Program.cs:22`)
  is only created, never waited on, so it does not collide with the owner's own server.
- **Released assets, not a dev build, for W2.** v35 ships `clavity-ls-win-x64-0.20.1.tar.gz` and v36 (a pre-release now, still
  downloadable) ships `clavity-ls-win-x64-0.21.0.tar.gz`; neither contains the new `fileName`/`detail` error fields (those are in
  `main` only).

## The items, in order
**W1 gates the rest.** If W1 has a failure, quote it in full and stop; do not change `-Max`, a tag or a fixture to make it green.

### W1. The four suites and the committed inventory, on the real machine
Goal: confirm the CI-runner figures above on the owner's machine. From the repo root:

    pwsh -NoProfile -c "Invoke-Pester @('scripts/tests/fetch-clavity-ls.Tests.ps1','scripts/tests/check-versions-mcpjson.Tests.ps1','scripts/tests/clavity-ls-launcher-lib.Tests.ps1','scripts/tests/hook-spawn-budget.Tests.ps1') -Output Detailed -CI"

Decision rule (fixed now): 0 Failed; Skipped counts equal the baseline (fetch 45, launcher 5, the other two 0); these two Windows
steady-state rows PASS (not Skipped): `fetch-clavity-ls.sh: binary installed, stamp matches (steady state)` in
`hook-spawn-budget.Rows.ps1` and `windows steady state spawns zero processes` in `clavity-ls-launcher-lib.Tests.ps1`.
Quote the `Tests Passed: N, Failed: 0, Skipped: M` line per suite. Then CHECK the inventory (this runs every suite, about 12 minutes
on the CI runner, 742 s wall; run it in the background):

    pwsh -NoProfile -File scripts/run-pester-parallel.ps1 -Directory scripts/tests -SkipInventory scripts/tests/_skip-inventory.md

Pass = `SKIP-INVENTORY ok os=windows ...`. Any `SKIP-INVENTORY STALE` lines: quote them, do not fix them.

### W2. The #156 mechanism with real binaries: rename and replace a running `clavity-ls.exe`
Goal: measure what the issue could only infer: (a) whether Git Bash `mv -f` over, or rename-aside of, a RUNNING single-file
`clavity-ls.exe` succeeds on Windows with Defender on; (b) what a server running from that replaced file then does on its next
tool call (the exception, its `message`, whether `message` is really empty on Windows); (c) that the NEW layout leaves a running
server untouched. Use a throwaway directory `$D` outside the repo and the real released archives
(`gh release download clavity-v35 -p 'clavity-ls-win-x64-0.20.1.tar.gz'`, `gh release download clavity-v36 -p 'clavity-ls-win-x64-0.21.0.tar.gz'`,
extract with `tar -xzf`; the single member is `clavity-ls.exe`; the `.sha256` beside each is in the form `<64 hex> *<asset name>`, compare it with `Get-FileHash -Algorithm SHA256`).

**Written on Linux, not run on Windows (the Linux proof used a purpose-built test app that is not in the repo).** Expect to adjust
the PowerShell; report each adjustment. The server is driven over MCP stdio: start `clavity-ls.exe --mcp` with redirected stdin and
stdout, keep stdin OPEN, write these three lines, and read replies (verified on Linux: with stdin closed at once the server exits
before replying, so hold it open):

    {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26","capabilities":{},"clientInfo":{"name":"probe","version":"0"}}}
    {"jsonrpc":"2.0","method":"notifications/initialized"}
    {"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"agy_status","arguments":{}}}

The reply to id 2 is a JSON text carrying `CascadeId` / `State` (a Diagnostic when no agy is paired is fine; this is a liveness
probe, not a pairing test).

Procedure, run twice:
1. **Old layout** (what 0.21.0 users had): `$D\bin\clavity-ls.exe` = the 0.20.1 binary. Start it, make call id 2, record the reply.
   While it runs, from Git Bash do exactly what the pre-fix hook did, which was an in-place overwrite
   (`git show 05089d7a:clavity-dotnet/plugin/hooks/fetch-clavity-ls.sh`, line 195: `cp -f "$_bin" "$TARGET"`, then `chmod +x`): `cp -f <the 0.21.0 binary> bin/clavity-ls.exe`.
   Record the exit code and any error text. Then write a call with `"id":3` to the
   still-running server and record the reply or the failure.
2. **Rename-aside** variant of the same: `mv -f bin/clavity-ls.exe bin/clavity-ls.exe.old.1` then place the new file at the old
   name (this is what `_stable_copy` in `clavity-dotnet/plugin/hooks/fetch-clavity-ls.sh` does on Windows), then call id 3.
3. **New layout**: server started from `$D\versions\0.20.1\clavity-ls.exe`; install the 0.21.0 binary at `$D\versions\0.21.0\clavity-ls.exe`
   and copy it to `$D\bin\clavity-ls.exe`; call id 3 on the still-running 0.20.1 server.
4. Optional, if the .NET 10 SDK is present: build current `main` the way CI does
   (from `clavity-dotnet/`: `dotnet publish src/Clavity.Cli -c Release -r win-x64 --self-contained true -p:Version=0.21.1 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -o <dir outside the repo>`)
   and repeat step 1 with that build as the running server, to see the `fileName` and `detail` members the fix adds.

Decision rule: the fix is CONFIRMED on Windows if step 3's call id 3 succeeds while step 1 or 2 shows the failure (or, if neither
fails on this machine, if step 3 still succeeds and the report says plainly that the old failure did not reproduce here). Quote the
raw reply lines, the `mv` exit codes and error text, and the Defender state:
`(Get-MpComputerStatus).RealTimeProtectionEnabled`. If step 3 FAILS, that is a finding against the fix: quote it in full, stop, and
tell the owner before anything else.

### W3. How Claude Code ends a timed-out SessionStart hook on Windows
Goal: the hook cleans up its lock on a signal, but a hard kill (`TerminateProcess`) cannot be trapped, and the plugin then relies on
a 3-minute stale-lock reclaim. Measure which one Claude Code does. The plugin's own hook is registered with `"timeout": 120`
(`clavity-dotnet/plugin/hooks/hooks.json:54`). In a throwaway project directory (not the repo), add a `.claude/settings.local.json`
with a SessionStart command hook, `"timeout": 5`, running a bash command that traps `TERM`, `INT` and `EXIT`, appends a line per trap to a
file in `$D`, then `sleep 60`. Start `claude -p "hi"` there and read the file afterwards, and check whether the `sleep` child is still alive
(`Get-Process sleep`). **Written on Linux, not run; the settings key names are from the plugin's own `hooks.json`, check the
Claude Code docs for the settings-file form.** Decision rule: record exactly which markers appear (TERM only, EXIT only, both, none) and
whether the child survives. None is a pass or a fail; it decides whether the 3-minute reclaim is the real cleanup on Windows. Do not
use the owner's own projects or plugin settings.

### W4. Defender and the install path, repeated
Goal: does the real-time scanner ever make the install's `cp` / `mv` / `[ -x ]` fail transiently? Run one cross-platform fetch row 20 times:

    $c = New-PesterConfiguration
    $c.Run.Path = 'scripts/tests/fetch-clavity-ls.Tests.ps1'
    $c.Filter.FullName = '*on success places the binary, writes the stamp*'
    $c.Output.Verbosity = 'Minimal'
    1..20 | ForEach-Object { Invoke-Pester -Configuration $c }

(Paste it at a `pwsh` prompt in the repo root; it is not a one-liner for `pwsh -c`, where the calling shell would expand `$c`.)

Decision rule: 0 failures in 20 = "no interference observed in 20 runs" (quote the count and the Defender state as in W2). Any failure:
quote the full output of that run, do NOT re-run it away, and report. This is not a timing and not proof of absence.

### W5. The sha256 record when the data path is not ASCII
Goal: the hook hashes the installed binary inside a function that sets `LC_ALL=C` (`_sha_of` and `_integrity_bad` in
`clavity-dotnet/plugin/hooks/fetch-clavity-ls.sh`), and it opens the file by redirect (`sha256sum 2>/dev/null < "$1"`) while that is in effect.
Nobody has measured whether Git Bash still opens a path with non-ASCII characters then. In Git Bash:

    d="$TEMP/J\u00fcrgen caf\u00e9"; d=$(printf '%b' "$d"); mkdir -p "$d"; printf BIN > "$d/x"
    f() { local LC_ALL=C; sha256sum 2>/dev/null < "$1"; echo "rc=$?"; }; f "$d/x"; sha256sum < "$d/x"

Decision rule: both calls print the same digest and `rc=0`, or the first prints nothing / a non-zero `rc`. In the second case the hook
writes no record and never reports a mismatch for such a user (it fails open); quote the output so the open can be moved out of `LC_ALL=C`.

## Not for this session
- **macOS** (bash 3.2, BSD `find` and `ls`): `docs/handoff/macos-session.md`. Do not start it here.
- **Closing issue #156** and **cutting v37**: the owner's. This session reports; it does not close or release.
- The unpruned launcher note files (`clavity-dotnet/ROADMAP.md` section 126) and any README work: separate, not part of this measurement.

## How to finish and report back
- Work on a branch `windows/issue-156-measure` from `origin/main`. Open a pull request with BASE `main`. Add ONE file,
  `docs/measurements/2026-12-NN-issue-156-windows.md` (use the real date), holding for each item the command run, the raw output, the
  decision-rule outcome and what you did NOT measure. The PR body quotes the same raw outputs; a figure with no output behind it is
  treated as unverified. Do not add anything to `scripts/tests/_skip-inventory.md`.
- Before pushing, run `just lint` if `just` is installed, else `pwsh -NoProfile -File scripts/check-licensing-consistent.ps1`; this PR is
  documentation only, so no test suite beyond W1 is needed.
- Leave issue #156 OPEN. If the CI is flaky (the `dev scripts (pwsh 7)` lane takes about 12 minutes), one re-run is allowed; a second
  failure is a finding.
- If you cannot finish an item, say which and why in the report; an unfinished item stays OPEN in the issue.
