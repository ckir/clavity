# Handoff: macOS measurements for issue #156 (and ROADMAP section 123)

For an agent session that can run on macOS: either the owner's Mac, or a throwaway branch on GitHub's `macos-latest` runner (ROADMAP
section 123 records that a headless probe on a throwaway branch can close this WITHOUT the owner's Mac; section 114 used exactly that
for the terminal ladder, branch `probe/macos-terminal`, with the run ids in the pull request description). Written 2026-12-01 at
`origin/main` `7f28696c` by a Linux session (measured: Linux 7.0.0-44-generic; no macOS, no `wine`). Fetch with
`git fetch origin && git switch docs/handoff-issue-156` (or `main` once that pull request is merged).

Issue: https://github.com/ckir/clavity/issues/156. The fix is merged (pull request #158, merge `7f28696c`). The Windows half is
`docs/handoff/windows-session-5.md`; do not do it here.

## Ground rules (from the owner; they bind this session too)
- **No release.** Never run `just release` and never push a `clavity-v*` tag.
- **Commit and push only when asked, never to `main`.** Work on a branch from `origin/main`; a probe branch is throwaway and is NEVER
  merged. Commits are Conventional Commits ending `Co-Authored-By: <the model that wrote them>`.
- **Measure, then claim.** Every result is a quoted raw output; a figure with no output behind it is unverified.
- `.clavity/` is gitignored runtime state; never commit it. Any code change is an **ask-the-owner-first** change: these items measure.

## Already done - do not redo
- Fix, capstone review and test audit: merged in #158. Linux and a Windows CI runner pass the whole script suite (Windows: 2929 passed,
  0 failed, run 46602913062). No CI lane runs the script suites on macOS (`.github/workflows/ci-scripts.yml` has Windows and Linux jobs).

## Traps
- **The fixture shims call GNU paths.** `scripts/tests/fetch-clavity-ls.Tests.ps1` shims `mv`, `ln`, `rm`, `mkdir` and `find` and `exec`
  `/usr/bin/<tool>`. Check where macOS keeps each with `command -v` before reading a red row: a row failing on `/usr/bin/mv: No such file`
  is a FIXTURE assumption, not a hook defect. Quote it and do not fix it (a code change: ask the owner).
- **Which bash.** The helper runs the first `bash` on `PATH`. The question is the macOS SYSTEM bash (3.2.x): confirm `/bin/bash --version`
  and put `/bin` first on `PATH` for the run, or a Homebrew bash 5 hides the very behaviour being measured.
- **No `## macos` section exists in `scripts/tests/_skip-inventory.md`**, so the skip-approval gate (`scripts/run-pester-parallel.ps1`)
  fails closed on macOS. Run `Invoke-Pester` directly (below); do not run the gate and do not write the inventory.
- **LinuxOnly rows RUN on macOS** (they are only skipped on Windows). That is expected here; a LinuxOnly row that fails on macOS is a finding.

## The items, in order
**M1 gates M2.**

### M1. The fetch and launcher suites on macOS
Goal: first data on whether the hook and its tests run on macOS at all. Needs `pwsh` 7 (for example `brew install powershell`). From the repo root:

    pwsh -NoProfile -c "Invoke-Pester @('scripts/tests/fetch-clavity-ls.Tests.ps1','scripts/tests/clavity-ls-launcher-lib.Tests.ps1') -Output Detailed -CI"

There is no macOS baseline (nobody has run it); the Linux figures are fetch 135 passed, 0 failed, 0 skipped. Decision rule: report, per failing row, its
name, the message and whether the cause is a fixture path (see Traps) or the hook. A row that fails inside `fetch-clavity-ls.sh` itself
is the finding to quote in full.

### M2. The BSD and bash 3.2 facts the hook depends on, probed directly
Goal: settle by measurement the four things the Linux review could only reason about. Run in a scratch directory, with `/bin/bash`.
**Written on Linux, not run on macOS** (BSD `date -v` and `touch` forms; adjust and report each change):

1. `find -mmin` at the 3-minute line, which the hook uses for lock and reclaim-marker staleness
   (`clavity-dotnet/plugin/hooks/fetch-clavity-ls.sh`, `find "$_lk" -maxdepth 0 -mmin +3`): make two directories, `touch -t "$(date -v-2M +%Y%m%d%H%M.%S)"`
   the first and `-v-4M` the second, run `/usr/bin/find <dir> -maxdepth 0 -mmin +3` on each. Expected by the hook's tests: nothing for the 2-minute
   directory, the path for the 4-minute one. Quote both outputs.
2. `ls -1tp` ordering, which the hook's prune keep-list uses (`ls -1tp "$DATA/versions" | grep '/$' | head -n 3`): make four directories with
   distinct mtimes (and a fifth with the SAME second as the fourth, to see the tie), run `ls -1tp`, quote it. Expected: newest first, directories
   marked with a trailing slash.
3. The EXIT trap on a signal under bash 3.2: a script with `local` variables in a cleanup function, `trap _cleanup EXIT`, then `kill -TERM $$`;
   the cleanup must run and see the variables. Quote the output. (`fetch-clavity-ls.sh` relies on this to release its lock.)
4. `cp -f` onto a symlink whose target is read-only, which protects an installed version from the hooks up to 0.21.0 (their placement is
   `cp -f "$_bin" "$TARGET"`, and TARGET is now a symlink into `versions/<VER>/`; the hook makes the versioned binary read-only before it
   links to it, see `_stable_entry`). As a NON-root user: `mkdir -p d/versions/1 d/bin; echo NEW > d/versions/1/x; chmod 0555 d/versions/1/x;
   ln -s ../versions/1/x d/bin/x; echo OLD > src; /bin/cp -f src d/bin/x; echo "rc=$?"; cat d/versions/1/x; ls -l d/bin/x`. Measured on Linux
   (GNU cp): `rc=0`, the versioned file still reads `NEW`, and `d/bin/x` is now a regular file holding `OLD`. Then repeat with a RUNNING
   binary as the target (copy `/bin/sleep` to `d/versions/1/x`, `chmod 0555`, start `d/bin/x 60 &`, run the same `cp -f`): the process must
   survive and the versioned file must be unchanged (`shasum -a 256` before and after). Also run the first form once with the target left
   `0755` and quote what happens to the versioned file; that is the unprotected behaviour on macOS, which nobody has measured.

Decision rule: each expectation either holds (quote the raw output) or does not (quote it and say which line of the hook it affects).

## Not for this session
- Windows items (`docs/handoff/windows-session-5.md`), closing issue #156, cutting v37, and the real-Mac terminal check of section 114.

## How to finish and report back
- Branch `macos/issue-156-measure` from `origin/main`; pull request with BASE `main`, adding ONE file `docs/measurements/2026-12-NN-issue-156-macos.md`
  with, per item, the command, the raw output, the decision-rule outcome and what was NOT measured. If you used a `macos-latest` probe, give the run id and
  keep the probe workflow on its throwaway `probe/macos-issue-156` branch only; never add it to this PR.
- Leave issue #156 OPEN. One re-run of a flaky CI job is allowed; a second failure is a finding.
