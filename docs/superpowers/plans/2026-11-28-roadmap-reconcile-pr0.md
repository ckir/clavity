# ROADMAP reconcile (PR 0) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make `clavity-dotnet/ROADMAP.md` tell the truth about every open entry except section 114, so the fix PRs (1-4) start from an accurate tracker.

**Architecture:** One docs-only branch (`docs/triage-anomalies-2026-11-28`, already carries the design doc). Edits are to ONE file, `clavity-dotnet/ROADMAP.md`, in seven committing tasks (Tasks 2 to 7 and 6b; Tasks 1 and 8 do not edit), each gated by `just check-tracker-status`; the claims checker and the other gates run in Task 7 and before the hand-off. No product code, no tests.

**Tech Stack:** Markdown, `pwsh` gate scripts, `just`, `git`.

**Spec:** `docs/superpowers/specs/2026-11-28-roadmap-reconcile-and-prerelease-fixes-design.md` (owner-approved 2026-11-28; rulings confirmed).

**Scope of this plan:** PR 0 only. PRs 1-4 (CI lane, test hygiene, wording, pruning) each get their OWN plan, written when that PR is next, because each plan must cite code as it exists then. PR 5 (macOS probe) and PR 6 (batched SHIPPED flips) are also separate.

## Global Constraints

- Status line shape: `**Status:** <TOKEN> <YYYY-MM-DD> - <one line>`; date is `2026-11-28`; the old status line is kept as `> **Previous status:** ...` (docs/tracker-format.md "The status line").
- SHIPPED needs a backticked 7-40 hex sha that is a commit on `main`, and may carry ONE `**Released:** clavity-v<N>` line directly under the status line. Only SHIPPED may carry it.
- CLOSED-BY-RULING needs a bullet starting `- **§<N>` under `## Non-goals / accepted limitations` and NO `**Released:**` line.
- No open sub-item inside a closed entry (`docs/tracker-format.md:45-47`): a remainder becomes its own entry titled `... (formerly §N)`.
- Headings carry the title only (`### §N — Title`, with an em dash), no status word.
- Never write the shape `` `path` (N lines) ``; write sizes as plain prose ("977 lines at the time of writing"). `scripts/check-roadmap-claims.ps1` arms on it. A path pointer with a slash and a line number (`dir/file.cs:N`) IS range-checked (Check C) and drifts; a bare `File.cs:N` is skipped by Check C (counted as unchecked), so use bare pointers only for the ones this plan lists and re-read each line before writing it. Do not invent new ones.
- Never put a literal control byte or a written escape that gets interpreted in the file (`just check-control-bytes`).
- Do NOT touch section 114. Do NOT run `just release`, push a tag, or push the branch (owner-gated).
- New section numbers (next free after 118): §119 file splits, §120 `send-keys -l`, §121 `$TMPDIR` markers, §122 workflow hardening, §123 BSD check (formerly §100), §124 script-suite leftovers (formerly §93), §125 seam-notice backfill ruling (formerly §104).
- Placement: new entries go between `### §118` and `## Non-goals / accepted limitations`, in numeric order. Whichever task inserts one inserts it BEFORE the first higher-numbered new entry already present (or before `## Non-goals` if none), so the headings always read §119, §120, ... in order whatever order the tasks ran.
- Shas used (all verified on `main`): `b461644f` (§108, `clavity-v30`), `7956dcea` (§108 candidate d), `c651db83` (§93 item 10, `clavity-v35`), `a1734639` (§93 item 7, `clavity-v28`), `fa8ddee1` (§93 item 2), `0bead999` (§93 item 4), `d5951ca3` (§100, `clavity-v27`), `de009d65`, `121749b7` (§107), `7e5ed74d` (§82), `d293f78f` and `a7dc5007` (§93 item 7 capstone and test-audit rows, `clavity-v28`).

## Review Focus

- A flipped entry whose body still says "awaiting merge", "Still open", "stays OPEN", "Not built" (the gate cannot read prose): Task 7's body-marker scan.
- A `CLOSED-BY-RULING` entry that keeps a `**Released:**` line or lacks its `- **§N` bullet: caught by the gate, but only if the bullet regex matches `§107`/`§111` exactly (no `§1070`).
- A sha that exists but is a tree or blob, or is not on `main`: Task 1 checks `^{commit}` and ancestry.
- New prose that arms `check-roadmap-claims.ps1` (a `(N lines)` shape or a path pointer that goes out of range later): Task 7 runs it.
- A numbering collision (two entries named §119): Task 7 greps headings for duplicates.

---

### Task 1: Preflight (no edits)

**Files:** none modified.

- [ ] **Step 1: Confirm branch and clean tree.** Run `git status --short; git branch --show-current; git log --oneline -1`. Expected: clean, `docs/triage-anomalies-2026-11-28`, head `2d294b65` or later.
- [ ] **Step 2: Baseline gates are green before any edit.** Run `just check-tracker-status`, `just check-control-bytes`, `just check-licensing`, `pwsh -NoProfile -File scripts/check-roadmap-claims.ps1`. Expected: all exit 0. If any is red, STOP and report (the baseline is not ours to fix silently).
- [ ] **Step 3: Verify every sha is a commit on main.** For each of `b461644f 7956dcea c651db83 a1734639 fa8ddee1 0bead999 d5951ca3 de009d65 121749b7 7e5ed74d d293f78f a7dc5007` run `git cat-file -e "<sha>^{commit}" && git merge-base --is-ancestor <sha> main && echo ok`. Expected: `ok` for all twelve.
- [ ] **Step 4: Record which release carries each flipped sha.** Run `git tag --contains <sha> | sort -V | head -1` for `b461644f`, `c651db83`, `a1734639`, `d5951ca3`. Expected: `clavity-v30`, `clavity-v35`, `clavity-v28`, `clavity-v27` (these are the `**Released:**` values used below; if a value differs, the measured one wins).
- [ ] **Step 5: Re-measure the sizes the §119 text quotes.** Run `wc -l clavity-dotnet/src/Clavity.Ls/AgyView.cs clavity-dotnet/src/Clavity.Mcp/McpTools.cs clavity-classic/src/main.rs clavity-classic/src/golden_header.rs`. Expected today: 977, 393, 1095, 1104. Use the measured numbers in Task 6.
- [ ] **Step 6: Re-read the pointers the new text cites.** `GoldenHeader.cs:191-193` is `case SidecarVerdict.Mismatch:` plus its warn and return; `GoldenHeader.cs:287` is the "Re-running curate-commit repairs it" comment line; `DriverCheatsheet.cs:143-145` is the cheatsheet `Mismatch` case returning `BaselineFloor`; `clavity-dotnet/src/Clavity.Cli/RealStartEffects.cs` lines 54-62 hold `OpenPosixTerminal` and `WaitForPairing`; `agy-autotrain/hooks/agy-curate-nudge.sh` holds the `find -L "$SNOOZE" -mmin -10080` line (62) and the `now=$(date +%s)` fallback (148). Spot-check each with `sed -n` before writing it down; if a number moved, use the measured one.

### Task 2: Flip §108 to SHIPPED

**Files:** Modify `clavity-dotnet/ROADMAP.md` (entry `### §108`, about lines 4636-4644).

**Interfaces:** Produces the SHIPPED status for §108; no later task depends on it.

- [ ] **Step 1: Replace the status line.** The current line is one very long line (status plus the incident narrative). Replace it with these three lines, in this order, directly under the heading's blank line:

```
**Status:** SHIPPED 2026-11-28 - merged to `main` in `b461644f` (PR #108, phases 1 and 2; candidate (d) in `7956dcea`, PR #106) and released; the entry still read OPEN after the merge.
**Released:** clavity-v30
> **Previous status:** OPEN 2026-11-06 - Phase 1 of the agreed fix built; candidate (d) chosen by the owner 2026-11-06 and built; candidates (a) to (c) not built, so the server still stalled on a peer that ignored the cap.
```

- [ ] **Step 2: Keep the incident as the first body paragraph.** Move the original narrative (from "found while running the AGY-CAPSTONE of the event-log branch" through "(70 steps, idle).") into its own paragraph below the status block, beginning "Found while running ...". No wording change. Immediately after it add one sentence so the record of candidate (d) survives the shortened Previous status: "Candidate (d) was built in `7956dcea` (PR #106): a `> Keep your chat reply to at most 6000 characters.` payload clause in all four discipline skills of both products, pinned by `check-agy-discipline-skills.ps1`."
- [ ] **Step 3: Fix the stale sentences.**
  - In "Candidate fixes, none chosen:" change "none chosen" to "(b) and (d) were built, (c) in part (Phase 1's `peerFile`), (a) was not"; change the closing "Pick after measuring how long the longest real consult reply takes to generate." to "The measurement is under 'Agreed fix' below."
  - In the Agreed-fix paragraph replace "Status stays OPEN until the capstone and test audit are green and the branch is merged; the 600 s default is still a placeholder to tune from real reports." with "Merged and released (see the status line); the 600 s default remains a placeholder to tune from real reports."
- [ ] **Step 4: Add the reopen condition as a last paragraph.** Append: `**Reopen if** a real report shows the 600 s generation cap tripping on a legitimate reply or never tripping on a dead one (the default needs tuning), or if a step left at status 8 after a quota stop, a consent prompt or a dropped stream makes a real hang report up to 600 s late instead of 120 s (the exposure stated above).`
- [ ] **Step 5: Gate.** Run `just check-tracker-status`. Expected: exit 0. Then run the Task 7 Step 8 scan on the §108 block (its exact command) and read the block once end to end.
- [ ] **Step 6: Commit.** `git add clavity-dotnet/ROADMAP.md && git commit -m "docs(dotnet): mark ROADMAP section 108 shipped"` (trailer per the session attribution).

### Task 3: Flip §93 to SHIPPED and open §124 for its leftovers

**Files:** Modify `clavity-dotnet/ROADMAP.md` (`### §93`, about lines 4473-4496; new `### §124`, placed by the rule in Global Constraints).

**Interfaces:** Produces `§124` (referenced by §93's status line).

- [ ] **Step 1: Replace §93's status line** (currently `SCHEDULED 2026-10-13 - scheduled - the open items ...`) with:

```
**Status:** SHIPPED 2026-11-28 - items 1 to 10 are done or ruled stale; the last piece merged in `c651db83` (item 10) and released; the three small leftovers moved to section 124.
**Released:** clavity-v35
> **Previous status:** SCHEDULED 2026-10-13 - scheduled - the open items left by the branch that made the script suites run on Linux and Windows
```

- [ ] **Step 2: Rewrite the stale body lines** (the gate cannot see them; edit each):
  - Item 8 in the numbered list (starts "Deferred minor items:"): replace the whole item with "8. Deferred minor items (the temp-dir leak and the stale TIME text are done, see the progress notes; what remains is section 124)."
  - Item 10 (the long item): replace "IMPLEMENTED 2026-11-26 on `fix/pester-runner-container-errors`, awaiting merge:" with "Fixed 2026-11-26 in `c651db83`, released in `clavity-v35`:".
  - In the 2026-10-29 `fix/s93-child-json-utf8` paragraph replace "item 7 is IMPLEMENTED on that branch, awaiting merge." with "item 7 was fixed in `a1734639` (released in `clavity-v28`)." and replace the closing "Capstone and test-audit still to run." with "Capstone and test-audit rows: `d293f78f`, `a7dc5007` (both on `main`, in `clavity-v28`)."
  - In the 2026-10-27 progress paragraph, item 2 and item 4 may cite `fa8ddee1` and `0bead999` after "DONE" (add the shas in backticks; Task 1 verified them).
  - Item 6's 2026-10-28 paragraph ends "Not built." (the item 7 fix): replace that closing "Not built." with "Built later, see the item 7 paragraph below." The 2026-10-29 `docs/s93-partition-time` paragraph ends "Item 7's fix and the other item 8 leftovers stay open.": replace it with "Item 7's fix shipped (`a1734639`); the other item 8 leftovers are section 124."
  - Replace the paragraph beginning "Still open: item 7's fix (above); item 8's" with: "**Closed 2026-11-28.** Item 7 shipped (`a1734639`), item 10 shipped (`c651db83`), items 1-6 and 9 are done or stale as recorded above. What remains of item 8 is three small items, now section 124."
- [ ] **Step 3: Add the new entry** (placement rule in Global Constraints), exactly:

```
### §124 — Leftovers of the script-suite parity work (formerly §93)

**Status:** OPEN 2026-11-28 - dev-only `scripts/` debt split out of §93 and deferred past the dotnet release; none of it changes shipped behaviour.

Three items. (1) A `Set-ItResult -Skipped` inside a `try`/`catch` is swallowed: a test-discipline rule candidate, not written. (2) `release-lib.Tests.ps1`, the row that fails closed to 'unknown' when `merge-tree` exits above 1, returned `conflict` under the older git of an Ubuntu 24.04 container; `dev-scripts-linux` already runs that suite on `ubuntu-latest`, so measure the CI git version before changing anything. (3) `Select-Object -Unique` in the inventory merge of `scripts/run-pester-parallel.ps1` (around lines 252 and 264-265) hides a duplicate row text, but it must NOT simply be removed: the conditional-table merge relies on it for idempotency (the row 'writing twice produces a byte-identical file (idempotent)' in `scripts/tests/run-pester-parallel.Tests.ps1` pins it). A fix de-duplicates explicitly and reports the duplicate, with a mutant-proved row.

Deferred because it is dev tooling, none of it is a defect a user can hit, and the third item is not a one-line change.
```

- [ ] **Step 4: Gate and body scan.** `just check-tracker-status` exit 0; the Task 7 Step 8 scan on the §93 block (use its exact command), and read the block once end to end; note that the scan must also catch "stay open".
- [ ] **Step 5: Commit.** `docs(dotnet): mark ROADMAP section 93 shipped and split its leftovers into section 124`.

### Task 4: Split §100 (Windows half SHIPPED) and open §123

**Files:** Modify `clavity-dotnet/ROADMAP.md` (`### §100`, about lines 4548-4555; new `### §123`, placed by the rule in Global Constraints).

**Interfaces:** Produces `§123`.

- [ ] **Step 1: Replace §100's status line** with:

```
**Status:** SHIPPED 2026-11-28 - the Windows half merged in `d5951ca3` (PR #43) and was released; the BSD check that needs a Mac is now section 123.
**Released:** clavity-v27
> **Previous status:** OPEN 2026-10-28 - the Windows half is done on branch `measure/windows-session` (pins lowered to the measured counts, the snooze row measured at its limit of 9); only the BSD `date`/`find -mmin` check on a Mac remains, and it cannot be done without a Mac
```
  Keep the existing older `> **Previous status:** OPEN 2026-10-27 ...` line below it.
- [ ] **Step 2: Fix the first body paragraph's tail.** Replace "The Windows part rides the same run as section 86; the Mac part needs a Mac (section 75 recorded that none was available), so it may be closed by ruling if no Mac is ever available." with "The Windows part rode the same run as section 86. The Mac part moved to section 123."
- [ ] **Step 3: Add the entry** (placement rule in Global Constraints):

```
### §123 — BSD `find -mmin` and bash 3.2 `date +%s` were never run on a Mac (formerly §100)

**Status:** OPEN 2026-11-28 - headless, so a GitHub `macos-latest` probe on a throwaway branch can close it without the owner's Mac; deferred past the release.

Split out of section 100 when its Windows half shipped. Two lines of `agy-autotrain/hooks/agy-curate-nudge.sh` are read from documentation and shimmed, never run on a Mac: the snooze age check `find -L "$SNOOZE" -mmin -10080` (BSD `find`), and the `now=$(date +%s)` fallback taken under bash 3.2, the macOS system bash (the branch is chosen by `CLAVITY_HOOK_BASH3` and `BASH_VERSINFO`). The two-line probe needs no desktop session.

How it closes. A passing probe ships nothing, so it closes this entry with CLOSED-BY-RULING (the evidence is the `macos-latest` run id; the reopen condition is a change to either line) and a `- **§123` bullet under Non-goals, never SHIPPED against a throwaway-branch sha that would be gone. If the owner declines a probe, fold it into section 114 as a bullet naming the two lines and close this entry KILLED with the reason "folded into §114".
```
- [ ] **Step 4: Gate.** `just check-tracker-status` exit 0; body scan of §100 for "remains", "cannot be done", "OPEN" outside quoted history.
- [ ] **Step 5: Commit.** `docs(dotnet): mark ROADMAP section 100 shipped and split the Mac check into section 123`.

### Task 5: Close §111 by ruling

**Files:** Modify `clavity-dotnet/ROADMAP.md` (`### §111`, about lines 4661-4667, and the Non-goals list).

- [ ] **Step 1: Replace the status line** with (no `**Released:**`):

```
**Status:** CLOSED-BY-RULING 2026-11-28 - closed by ruling, see Non-goals / accepted limitations
> **Previous status:** OPEN 2026-11-18 - found while reviewing the cheatsheet consolidation design (2026-11-17) and verified by reading `clavity-dotnet/src/Clavity.Ls/GoldenHeader.cs`: `Commit` moves the temp header over the target first, and only afterwards writes and moves the sidecar. Each move is atomic, the PAIR is not.
```
- [ ] **Step 2: Fix the body.** (a) In the first body paragraph, the sentence "The reader then sees a digest mismatch and degrades to the compiled baseline floor with a warning prefix until `curate-commit` is run again; the published cheatsheet is silently not delivered in the meantime." is only true of the cheatsheet: replace it with "The reader then sees a digest mismatch and degrades: the golden header reads as 'region absent', the driver cheatsheet falls back to the compiled baseline floor, each with a warning, until `curate-commit` (or `curate-commit --cheatsheet`) is run again." (b) The Previous status drops the stale pointer "(about line 463)" on purpose; the live pointers are in the Non-goals bullet below. (c) Replace the last paragraph ("Decide when picked up: ...") with: "**Ruled 2026-11-28 (negotiated with the live peer, owner confirmed): accept the window.** The cost is a skipped region, never an injected header nobody vouched for, and the repair is one command. Not reproduced by a real crash. See the Non-goals bullet for the two affected artifacts, their exact degradation and the reopen condition. A fault-injection test that kills between the moves was never built and is not needed for an accepted window."
- [ ] **Step 3: Add the bullet** at the END of the Non-goals list (after the `- **§97 ...` bullet, before the `_(The former ...)_` italic block), exactly:

```
- **§111 - the header and its `.sha256` sidecar are published in two atomic moves** (closed by ruling 2026-11-28): a crash between the moves leaves the new file beside the old digest, and the reader degrades instead of trusting it. `golden-header.growth.md` reads as "region absent" (`GoldenHeader.cs:191-193`) and `curate-commit` repairs it (`curate-commit` writes only the growth file; the seed file is copied by setup and shares the read check only where a sidecar exists); `driver-cheatsheet.growth.md` falls back to the compiled `BaselineFloor` (`DriverCheatsheet.cs:143-145`) and `curate-commit --cheatsheet` repairs it. The recovery is documented only in the `Commit` comment (`GoldenHeader.cs:287`). The Rust variant makes the same trade. Never reproduced by a real crash. Reopen if a torn pair is observed, or if the Rust and dotnet variants adopt a journal or a single-file format.
```
- [ ] **Step 4: Gate.** Also check the §111 block has no stale text: `grep -c 'Decide when picked up' <(awk ...)` is not needed; instead read the block once and confirm the phrases "Decide when picked up" and "silently not delivered" are gone (single-quote any grep pattern that contains a backtick). `just check-tracker-status` exit 0 (it must now find the bullet; remove the bullet temporarily to see it go red once, then restore it — this proves the gate sees §111).
- [ ] **Step 5: Commit.** `docs(dotnet): close ROADMAP section 111 by ruling`.

### Task 6: Split §107 into §119-§122 and close it by ruling

**Files:** Modify `clavity-dotnet/ROADMAP.md` (`### §107`, about lines 4625-4634; new entries §119 to §122, placed by the rule in Global Constraints; Non-goals list).

**Interfaces:** Produces §119-§122 (referenced by §107's body).

- [ ] **Step 1: Add the four entries** (each `**Status:** OPEN 2026-11-28 - ...`, one concern each; sizes in plain prose; use the Task 1 measurements):

```
### §119 — Split the large files along their seams (formerly §107)

**Status:** OPEN 2026-11-28 - a refactor with no defect behind it, deferred past the release (a split of files this size is review risk right before a release).

`AgyView.cs` is 977 lines at the time of writing and mixes the connect race, model resolution, judgement and wait logic. `clavity-classic/src/main.rs` is 1095 lines and `clavity-classic/src/golden_header.rs` is 1104 at the time of writing. The earlier claim that `McpTools.AgyAsk` carries about 170 lines of notice-assembly policy in the transport layer is NOT re-measured here (`McpTools.cs` is 393 lines at the time of writing); measure the current seam before splitting. Split along the seams the measurement finds.

### §120 — `send-keys -l` text that starts with `-` can parse as an option (formerly §107)

**Status:** OPEN 2026-11-28 - blocked on `psmux` support for `--`, deferred past the release.

`--` works on tmux 3.6 but `psmux` support is unverified, so the call is unchanged. Verify `psmux`'s behaviour (read its source at the installed tag first) before changing the call.

### §121 — Hook marker files still live in `$TMPDIR` (formerly §107)

**Status:** OPEN 2026-11-28 - needs the spawn-budget and Pester pins re-measured, deferred past the release.

The marker files for test-audit, anomaly-capture and assertion-strength still live in `$TMPDIR` (now refused through a symlink) because Pester suites and spawn budgets pin the path. `agy-discipline-reaching` drops suspect values instead of building rows with `jq`, pinned at two processes. Moving both needs those pins re-measured on Windows (the pins are in `scripts/tests/hook-spawn-budget.Rows.ps1`).

### §122 — Workflow `run:` lines interpolate `${{ ... }}` outputs directly, and `republish-member.yml` has no version check (formerly §107)

**Status:** OPEN 2026-11-28 - a real gap in `republish-member.yml` that no test pin blocks; deferred past the release.

`umbrella-release.yml` passes `needs.publish.outputs.tag` straight into the release-channel `run:` line, and `build-dotnet.yml` the validated version, because `marketplace-manifest.Tests.ps1` and `release-workflow-refs.Tests.ps1` pin the text verbatim: changing the text means changing those pins together. Separately `republish-member.yml` builds the dispatch ref but attaches assets to the input tag with no check that the built version matches the tag; add that check.
```
  (Placement rule in Global Constraints: before §123 and §124 if they already exist.)
- [ ] **Step 2: Rewrite §107.** Replace the status line with `**Status:** CLOSED-BY-RULING 2026-11-28 - closed by ruling, see Non-goals / accepted limitations` plus `> **Previous status:** OPEN 2026-11-04 - each item below was reviewed, verified where stated, and left out of the fix commits on purpose. Pick them up individually.` Replace the six-bullet body with: the two struck-through bullets kept verbatim (profile lock wait; launch-path coverage), and one new paragraph: "**Split 2026-11-28.** The four open bullets became their own entries: file splits (section 119), `send-keys -l` (section 120), `$TMPDIR` markers (section 121), workflow hardening and the `republish-member.yml` version check (section 122). What is left of this entry is the launch-path bullet's remainder, closed by ruling (see Non-goals)." Remove nothing else; keep the struck text because it is closure history.
- [ ] **Step 3: Add the Non-goals bullet** at the END of the Non-goals list, just before the `_(The former ...)_` italic block (after the §111 bullet if Task 5 already ran), exactly:

```
- **§107 - `OpenPosixTerminal` and `WaitForPairing` have no behavioural test** (closed by ruling 2026-11-28): the two thin wrappers in `RealStartEffects.cs` (lines 54-62 of `clavity-dotnet/src/Clavity.Cli/RealStartEffects.cs`) need a real terminal and a real agy pairing, which a unit test cannot supply. Compensated by the `macos-latest` probe that called the real `PosixAgyTab.TryOpen` (3 of 3) and by section 114 for a real Mac; the rest of the launch path is pinned (merged in `121749b7`; the profile-lock-wait bullet of the same review merged in `de009d65`). Reopen if either wrapper gains logic beyond forwarding its arguments.
```
- [ ] **Step 4: Gate.** `just check-tracker-status` exit 0; `pwsh -NoProfile -File scripts/check-roadmap-claims.ps1` exit 0 (the new sizes are prose, so it must not arm).
- [ ] **Step 5: Commit.** `docs(dotnet): split ROADMAP section 107 into sections 119 to 122 and close it by ruling`.

### Task 6b: Repair the bodies of the five entries flipped in `6fe10520`

**Files:** Modify `clavity-dotnet/ROADMAP.md` (`### §83`, `§86`, `§103`, `§104`, `§105`; new `### §125`).

The earlier flip (`6fe10520`, on this branch) changed only the status lines. The format forbids an open item inside a closed entry, and the panel found two such bodies.

- [ ] **Step 1: §104.** The paragraph beginning "**Not done, a separate ruling:**" (rank 2 backfill of unrecognised seams; waits for the owner) is an open owner decision inside a SHIPPED entry. Move it out: replace it in §104 with "The remaining owner ruling moved to section 125." and add, in numeric order:

```
### §125 — Whether the session-start seam list may stop backfilling unrecognised seams (formerly §104)

**Status:** OPEN 2026-11-28 - an owner ruling, not work; deferred past the release.

Rank 2 of `agy-consult-recovery.sh` fills whatever the 3 slots leave free (`_shown_r2`), so a repository with no open on-convention seam lists the 3 newest unrecognised seams, one per line, at every session start. Not backfilling would be the largest cut to that noise, but it changes what a recovery hook shows for a seam that may really be interrupted, and the hook's rule is that recovery errs loud, so it waits for the owner. The peer's other idea, a first-class `agy-negotiate` token, needs a fifth marker and writer; its claim that 101 of the 229 off-convention seams are negotiate seams restates the fork-or-negotiat count and is not measured for `negotiate` alone (6 of 22 on the Linux box).
```
- [ ] **Step 2: §105.** In the paragraph beginning "**Not done:** a Windows run is unmeasured (this box is Linux)." replace exactly that lead-in with "**Not measured when it merged:** a Windows run (that box was Linux)." Keep the rest of the paragraph (it is a record of what was unmeasured, not open work). No other change.
- [ ] **Step 3: §83, §86, §103.** These three entries describe their original problem in the first paragraphs and then a "Built"/"MEASURED" paragraph; the original-problem text (for example section 86's "cannot run on Linux", section 103's "Fix shape (not chosen)", section 83's "Before wiring the runner into CI: measure it") is history and stays. Check only that no sentence says work REMAINS after the built paragraph: grep each block (Step 8's command) and read the hits; edit a hit only if it reads as outstanding work, and show the owner every edit. Expected: no edit.
- [ ] **Step 4: Gate and commit.** `just check-tracker-status`; `docs(dotnet): repair the bodies of the five sections flipped to shipped and split section 125`.

### Task 7: Correct §82, §112 and §115-§118, then run every gate

**Files:** Modify `clavity-dotnet/ROADMAP.md` (`### §82`, `### §112`, `### §115` to `### §118`).

**Interfaces:** Statuses stay OPEN (the fix PRs mark IMPLEMENTED; PR 6 flips). Only text is corrected.

- [ ] **Step 1: §82.** Replace the status line with `**Status:** OPEN 2026-11-28 - measured green under parallel load on Windows (169 of 169 in seven CI runs and in two local parallel sweeps); the owner ruled 2026-11-28 to drop the exclusion, built in the test-hygiene PR.` Keep the old status as `> **Previous status:** ...`. Append to the last paragraph: "**Ruled 2026-11-28 (negotiated with the live peer, owner confirmed):** drop `-Exclude hook-spawn-budget` from `test-scripts-slow-parallel` and refresh its comment and `scripts/README.md`. Correction: the first paragraph's 'all 165 of its failures on Linux are structural' is stale; commit `7e5ed74d` turned the Job Object rows into `WindowsOnly` skips, so the suite runs on Linux. Cost: this suite takes about 2.0-2.1x its serial time under parallel load, so the local parallel lane gets longer (the added Windows wall time is not measured). Fallback if the owner prefers a fast lane: close by ruling, where a Windows CI flake of this suite would reopen section 83 (the Windows CI parallel run), not this entry."
- [ ] **Step 2: §112.** Leave the status line alone. In the first body paragraph replace the sentence beginning "Not measured: how many tests early-return on Windows" with "Measured 2026-11-28 on Linux: both suites are green (930 and 249 tests); about 40 test cases (42 matches of `if (OperatingSystem.IsWindows()) return;` and its variants) early-return ON Windows, so they pass vacuously on the Windows runner and are what a Linux lane newly runs, and about a dozen early-return off Windows; re-measure when the lane lands. not measured on CI: the added minutes and the image's behaviour." Replace the last paragraph ("Decide when picked up: ...") with: "Decided 2026-11-28 (design `docs/superpowers/specs/2026-11-28-roadmap-reconcile-and-prerelease-fixes-design.md`): a SEPARATE `test-linux` job on `ubuntu-latest` in `ci-dotnet.yml`, not a matrix leg, because `scripts/tests/test-count-wiring.Tests.ps1` forbids a `strategy` matrix on job `test`. That test also says a workflow that declares no `canonical_only` input may have only its canonical jobs, and `ci-dotnet.yml` declares none today: the lane needs the `workflow_call` input `canonical_only` added, the job gated `if: !inputs.canonical_only`, and the `dotnet` call in `test-count.yml` passing `canonical_only: true`, so the main-only snapshot keeps counting only the Windows job. It also needs its own pinned `just` install (no `choco` on `ubuntu-latest`), a `timeout-minutes`, and must be green on its first PR run."
- [ ] **Step 3: §115.** Replace the "Each `start` writes ..." paragraph's inventory with the corrected family: `agy-session.<id>.sh`, `.claim` (the generated POSIX script claims it, `Launcher.BuildPosixScript`; grep `paths.Claim` writers to confirm Windows creates none before saying so), `.exited`, `.folder`, `.lock`, `.alive`, and `agy-session.<id>.claim.gaveup` (the give-up marker, `SessionPaths.GaveUpFor`), plus the per-session endpoint `agy-endpoint.<id>.json`; neighbours that are NOT session files and must be protected: the shared `agy-endpoint.json` and the per-folder `agy-folder.<16 hex>.lock`. Counts on one machine since 2026-11-01: 140 `.sh`, 140 `.claim`, 133 `.exited`. Requirements for the fix: never delete files of a running session (guard on `.exited` and claim age; never delete an endpoint younger than the retention window, which is what protects a live Windows session since Windows writes no claim, lock or alive file; never unlink a held `.lock` or `.alive`); reuse the `LogRetention.Prune` age model; it is shipped product behaviour so it runs AGY-FIRST, AGY-CAPSTONE and AGY-TEST-AUDIT. Scheduled last, may slip to 0.21.1. (Before writing, re-read `SessionPaths.cs` `For(...)` and confirm the eight names it holds: `Endpoint`, `AgyScript`, `Claim`, `Exited`, `Folder`, `Lock`, `Alive`, `GaveUp`.)
- [ ] **Step 4: §116.** Replace the body with the true mechanism: the test sets the process `PATH` with a hard-coded `;` at `CliRouterTests.cs` (the `Environment.SetEnvironmentVariable` pair) and the code under test is `PowerShellRegistrar.Stream`, which starts a child `powershell.exe` that inherits it, so this is NOT an injected-reader problem like `FindOnPath`. The fix needs a way to hand the child its own `PATH` (`psi.Environment["PATH"]`, joined with `Path.PathSeparator`), a small change to shipped code: extract a pure `BuildStartInfo` step from `Stream` so the override and the separator can be proved by a mutant on Linux; `RegistrarRequest` is a `readonly record struct`, so do not add a dictionary field; keep the one-argument `PowerShellStreamer` delegate. The end-to-end test returns off Windows, so its verification is the PR's Windows CI run.
- [ ] **Step 5: §117.** Add to the body: lines 45 and 51-52 of `PairingWait.cs` both say "tab" (only the `:52` text is pinned today, `PairingWaitTests.cs:131`); the same word appears in `StartFlow.cs`, `ChannelDown.cs`, `CliVerbs.cs`, `ModalGuard.cs` and both READMEs; wording decision: the platform-neutral "agy's terminal" (agy runs in a Windows Terminal tab, a Linux window and a macOS Terminal.app window), replacing the draft "agy's terminal window". Replace "Decide when picked up: say 'agy's terminal window' and update the test that pins the wording." accordingly. (Use the Task 1 style spot-check for each file named; do not add path:line pointers beyond those already in the entry.)
- [ ] **Step 6: §118.** Replace the body's "Decide when picked up:" sentence. The probe is `RunWaitProbe` in `PosixScriptRunTests.cs`: it holds stdin open (a writer side that waits up to about 6 s) so a script sitting at "Press Enter" proves it waited; `RunShOut` is the shared runner that closes stdin at once for the other rows. The faster design streams stdout and, when "Press Enter to close." appears, waits a bounded dwell and asserts the child is STILL alive (a child with `read _` deleted exits right after printing the prompt, so an immediate check would race), THEN closes stdin and asserts it exits; stderr is drained asynchronously; the helper fails fast if stdout closes before the prompt. The two NEGATIVE-wait rows (`Lost_claim_without_gaveup_prints_one_line_and_does_not_wait` and the `Lost_claim_with_here_never_waits` theory, which runs twice) never print the prompt: they keep the open-stdin probe and assert the script does not wait, so they stay as they are and still prove the absence of a wait. Mutant: delete `read _`. The Windows Git Bash flush behaviour is verified by Windows CI, not assumed.
- [ ] **Step 7: Run every gate.** `just check-tracker-status`, `just check-control-bytes`, `just check-licensing`, `pwsh -NoProfile -File scripts/check-roadmap-claims.ps1`. Expected: all exit 0.
- [ ] **Step 8: Body-marker scan (the gate cannot see prose).** For every entry that is closed after this PR (§83 §86 §93 §100 §103 §104 §105 §107 §108 §111), run, per number N: `awk -v n=N '$0 ~ "^### §" n " "{p=1;next} /^##+ /{p=0} p' clavity-dotnet/ROADMAP.md | grep -v '^> \*\*Previous status' | grep -v '^\*\*Status:\*\*' | grep -n -i -E 'awaiting|still open|stays? open|status stays|not built|not done|waits for|decide when picked up|still to run'`. (The awk stops at any `##` heading, so the last entry never bleeds into Non-goals; Status lines are excluded because a flipped status line legitimately says "still read IMPLEMENTED"; `IMPLEMENTED` and `remains` are not patterns.) Read every hit and classify it as quoted history, a statement of what was NOT built that is now a separate entry, or needs edit; only "needs edit" blocks the PR. Show the owner the classified hit list.
- [ ] **Step 9: Duplicate-number check.** `grep -oE '^### §[0-9]+' clavity-dotnet/ROADMAP.md | sort | uniq -d` prints nothing (this catches both the em-dash and the ASCII-hyphen heading forms).
- [ ] **Step 10: Commit.** `docs(dotnet): correct ROADMAP sections 82, 112 and 115 to 118`.

### Task 8: Hand-off

- [ ] **Step 1:** Run `git log --oneline main..HEAD` and `git diff --stat main..HEAD`; confirm only `clavity-dotnet/ROADMAP.md`, the design doc and this plan changed.
- [ ] **Step 2:** Report to the owner: commits, gate results, the Task 7 Step 8 hit list. Do NOT push. Ask for the push-and-PR decision (owner-gated).
- [ ] **Step 3:** Update the memory execution index with the PR 0 state and the next resume point (write the PR 1 plan once PR 0 is merged or on the owner's say-so).
