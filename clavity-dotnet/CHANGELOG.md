# dotnet changelog
## 0.22.0 - 2026-12-29

### Features
- feat(dotnet): log how each wait for agy ended and what pruning deleted

### Fixes
- fix(dotnet): do not call a spent budget "NOT a hang" while agy pauses after a finished tool step
- fix(dotnet): keep waiting while agy pauses after a finished tool step
- fix(dotnet): do not count a linked .gitignore as the .clavity shield
- fix(dotnet): check for links first and never throw while pruning
- fix(dotnet): use one link rule for writing and pruning peer reply files
- fix(dotnet): never prune through a link inside the workspace
- fix(dotnet): look for the repository where the reply folder really is
- fix(dotnet): fold the peer review of the reply-pruning and stall-hint fixes
- fix(dotnet): report the real length of the last wait; log every skipped prune
- fix(dotnet): never prune git-tracked reply files; say what a stall means

## 0.21.1 - 2026-12-02

### Fixes
- fix(plugin): make a writable binary behind the stable link read-only on the steady-state path (issue #156)
- fix(plugin): fold capstone round 3 for the issue #156 review folds
- fix(plugin): fold capstone round 2 for the issue #156 review folds
- fix(plugin): fold capstone round 1 for the issue #156 review folds
- fix(plugin): record the sha256 of an installed binary and report a mismatch before activating it (issue #156)
- fix(plugin): make the installed binary read-only before the stable entry links to it (issue #156)
- fix(plugin): refuse a manifest version that is not a plain version token (issue #156)
- fix(ls): cap the file name a fault names at 300 characters (issue #156)
- fix(plugin): fold capstone round 4 for issue #156
- fix(plugin): fold capstone round 3 for issue #156
- fix(plugin): fold capstone round 2 for issue #156
- fix(plugin): put the stderr redirect before the target in _stamp_write (issue #156)
- fix(plugin): fold the capstone design consult on the round-1 fold (issue #156)
- fix(plugin): fold capstone round 1 for issue #156
- fix(plugin): harden the versioned install against a concurrent hook and a stale stable entry (issue #156)
- fix(plugin): install each clavity-ls version into its own directory (issue #156)
- fix(ls): name the cause of an unexpected tool error (issue #156)

## 0.21.0 - 2026-11-29

### Features
- feat(dotnet): open agy in Terminal.app on macOS (ladder exercised on a CI macOS runner only)

### Fixes
- fix(dotnet): a terminal that loses the claim says why instead of closing silently
- fix(dotnet): PATH lookup ignores non-executable files and returns absolute paths

## 0.20.1 - 2026-11-27

### Fixes
- fix(scripts): print a failed container's error under -ShowMessages (ROADMAP 93 item 10)

## 0.20.0 - 2026-11-18

### Features
- feat(ls): AgyViewOptions.TimeProvider drives AgyView's idle wait and boot race
- feat(mcp): agy_ask appends a [conv] notice when the conversation changed
- feat(ls): agy_ask records the last delivered conversation and reports a switch
- feat(ls): AskReply.PreviousCascadeId, serialized only when set

### Fixes
- fix(plugin): append to the Windows user PATH without expanding or retyping it
- fix(ls): cover BoundedProcess's per-step exit slack in the profile lock wait
- fix(ls): a second start --profile waits as long as the holder can legitimately run, and says it is waiting

## 0.19.0 - 2026-11-12

### Features
- feat(plugin): peer-reviewed-design skill in both plugins

### Fixes
- fix(plugin): classic recovery for an incomplete peer reply in peer-reviewed-design
- fix(plugin): fold the six deferred minors of peer-reviewed-design

## 0.18.0 - 2026-11-10

### Features
- feat(install): agent-driven install - one sentence to paste, install.sh, INSTALL.md, clavity-ls launcher on PATH (#117)

## 0.17.0 - 2026-11-07

### Features
- feat(clavity-ls): fault replies name the event-log file and the call id (#113)

## 0.16.0 - 2026-11-06

### Features
- feat(clavity-ls): a long single reply no longer reads as a stall (ROADMAP §108 phases 1 and 2) (#108)
- feat(clavity-ls): event log - fault-reply ring, stderr echo, opt-in CLAVITY_LS_LOG file (#105)

### Fixes
- fix(golden-header): tolerate sharing violations on snapshot read and copy under concurrent commits (#112)
- fix(golden-header): a lost race on the snapshot-ring prune no longer fails the commit (#111)
- fix(skills): cap the peer's chat reply in every discipline brief (ROADMAP §108 candidate d) (#106)
- fix(skills): fold capstone r2 - test-audit deferral destination is the repo's own tracker
- fix(skills): fold capstone r1 - tracker-paragraph pointer, immediate-fix order, hook wording
- fix(skills): make open-issues triage portable to host repositories

## 0.15.0 - 2026-11-04

### Features
- feat(clavity-ls): start --profile launches Claude under an agent-profile profile
- feat(clavity-ls): ProfileSetup - agent-profile create/doctor, clavity and superpowers plugins
- feat(clavity-ls): readers for agent-profile doctor and claude plugin JSON
- feat(clavity-ls): parse start --profile

### Fixes
- fix(hooks): keep the original state-dir code on Git Bash; redirect stderr before the stamp target
- fix(hooks): make the new guards work under Git Bash on Windows and inside the pinned spawn budgets
- fix(clavity-ls): bounded process capture, exact plugin matching, validated profiles, safer start
- fix(hooks): verify the clavity-ls download, back off failed fetches, refuse unsafe temp paths
- fix(release): harden the release gate, workflow inputs and script gates
- fix(clavity-ls): --help documents install, every command and the exit codes; <verb> --help no longer runs the verb
- fix(clavity-ls): final review - correct agent-profile link, command output in setup failures, enable --scope user, pin setup-once
- fix(clavity-ls): RunCaptured bounds the whole call by its timeout, closes stdin
- fix(clavity-ls): ProfileJson reads a non-boolean enabled as disabled (fail closed)

## 0.14.0 - 2026-10-31

### Features
- feat(plugin): platform-handoff skill, hand platform-bound work to a session that can run it

### Fixes
- fix(dotnet): serialize McpTools integration test classes to prevent cold reflection race
- fix(dotnet): resolve plugin knowledge dir fallback and installer binary name
- fix(ci): encode tracker output as UTF-8, retry concurrent header moves, and extend merge-gate timeout
- fix(plugin): section 104 capstone round 1 fold - the skills say "contain", the rows pin the round and the second remainder line
- fix(plugin): new seams are born recognised and the unrecognised-seams notice is shorter (ROADMAP section 104)
- fix(pester): keep non-ASCII row names intact across the runner's child process (ROADMAP section 93 item 7)

## 0.13.0 - 2026-10-29

### Features
- feat(ls): the TRUNCATED REPLY notice names the expected token and the last line it saw
- feat(guard): an unfinished consult leaves a sentinel and the next consult says its baseline absorbs what follows (ROADMAP 87)
- feat(clavity-ls): one Claude per folder - a second start in the same folder is refused (section 101)

### Fixes
- fix(dotnet): prevent cold MethodInfo.GetParameters race on McpTools and use unique .tmp names in GoldenHeader.Commit
- fix(site): outline the clavity.svg wordmark into a path so it needs no installed font (ROADMAP section 94)
- fix(start): key the folder lock on the kernel's final path on Windows, so a subst drive and a loopback admin share reach the same lock (ROADMAP section 103)
- fix(golden-header): a GROWTH file with no sidecar is refused in both drivers (backlog stub, owner ruling 2026-10-27)
- fix(guard): redirect order and message variable shape required by the repo's own gates (plugin-hooks-payload, injected-context, test-temp)
- fix(guard): a backgrounded Bash consult is an unfinished consult (ROADMAP 85)
- fix(guard): the git-metadata axis sees a symlinked hook (ROADMAP 90)
- fix(clavity-ls): resolve folder links like realpath, and count only links toward the hop cap (capstone round 1, section 101)
- fix(ls): hold the just-written snapshot out of the ring prune; pin the full stamp (capstone round 1)
- fix(ls): stamp snapshot ring slots with UTC date-time plus counter, evict legacy hex slots first (section 99)
- fix(site-checks): check each attribute value on its own for check 6 (capstone round 1)
- fix(site-checks): check 6 scans attribute values a visitor sees or hears (§96)

## 0.12.0 - 2026-10-13

### Features
- feat(clavity-ls): name the running build in the hints a stale client can cause, add --version, stamp the release build (stale-client backlog item)

### Fixes
- fix(release): the four other member builds and the release notes checkout also take the tag (section 92)
- fix(clavity-dotnet): re-register agy's plugin copy whenever the plugin version changes (section 68)
- fix(hooks): .no-agy makes the liveness hook silent; ownership notes still reach the owner (section 80)
- fix(hooks): the consult guard says NOT VERIFIED when the consult has not finished (section 78, H)
- fix(dotnet): name a stale endpoint file in channel_down and say relaunch agy

## 0.11.0 - 2026-10-11

### Features
- feat(agy-curate): compile the cheatsheet to a staging path, show both proposals at the gate, publish both through curate-commit after approval (branch G)
- feat(ls): curate-commit --cheatsheet publishes the cheatsheet growth with its sidecar; unknown arguments refused; a sidecar-less file degrades end to end (failing controls first) (branch G)
- feat(ls): the cheatsheet reader requires the sidecar only CommitGrowth writes (failing controls first; shared VerifySidecar) (branch G)
- feat(trackers): normalise every ROADMAP section, backlog stub, fix-the-tool entry and the review-relay / agy-autotrain items to docs/tracker-format.md (Branch T task 4)
- feat(skills): tracker-format excerpt in open-issues, agy-capstone and agy-test-audit (both plugins) + parity gate
- feat(gates): check C - ROADMAP path:N pointers are range-checked, anchored ones content-checked (section 77)
- feat(ask): agy_ask names an agy quota stop read from agy's own log instead of reporting a truncated reply (section 66)
- feat(mcp): a call with a wrong argument name is refused naming the real names, before the SDK binds (section 71b)
- feat(13b): a healthy discipline reply carries no file pointers (owner ruling, capstone R2 CA1, option 3)
- feat(13b): every flagged notice names one recovery order with its paths; ANSWER CUT and RESCUED notices (section 74)
- feat(13b): capture every reply, request + read the peer file, check the untruncated run (section 74)
- feat(13b): RecoveryNotice - one recovery order, one bounded sentence (section 74)
- feat(13b): PeerReplyFile - agy-workspace root, shield gate, nonce request, bounded read (section 74)
- feat(13b): ReplyCapture - the server's capped copy of every reply, pruned to 50 (section 74)
- feat(13b): expose the untruncated trailing run; add the recovery fields to AskReply (section 74)
- feat(start): --attach without an id pairs with the one waiting agy; one Claude per agy (section 65)
- feat(start): SessionRegistry - the live agy sessions in a folder, taken ones flagged (section 65)
- feat(start): SessionLock - an exclusive per-session lock as the 'taken' marker (section 65)
- feat(start): per-session folder record, lock and alive paths (section 65)
- feat(start): wait for agy to pair before launching Claude - Windows, Linux and --attach (owner request)
- feat(start): Linux opens agy via PosixAgyTab; new 'agy' verb and 'start --attach' (sections 60+62)
- feat(ls): PosixAgyTab - open agy in the user's terminal tab, claim-file readiness, fallback text (section 62)
- feat(launcher): BuildPosixScript - claim-once POSIX agy script with the pairing prompt (sections 60+62)
- feat(start): parse --attach <session-id> (section 62)
- feat(hooks): fetch-clavity-ls reports every user-actionable outcome on stdout (section 61)

### Fixes
- fix(classic,ls,agy-curate): guard against a pre-branch binary that ignores --cheatsheet; pin leading-whitespace trimming; classic raw-size label (branch G capstone round 2)
- fix(classic,ls): commit_growth refuses a raw size the reader would drop; pin the trimmed measurement (branch G capstone round 1)
- fix(ls): only a resolved port that is not listening clears an earlier reach; an unreadable log keeps it (branch C capstone round 2)
- fix(ls): a discovery miss after a reach clears the stale unanswered/empty flags, so a peer that exits mid-boot-race is reported as gone, not busy or waiting-for-human; Diag swallows only sink exceptions (branch C capstone round 1)
- fix(curate-commit): empty or blank stdin is bad input and no longer wipes the GROWTH region (both variants; branch C)
- fix(ls): a busy peer is reported as busy with a retry hint, and advisory Diagnostics writes can no longer fail an ask (branch C: two AgyView backlog stubs)
- fix(ls): LsDiscovery requires a full glog header before the pid, so a missing thread-id field no longer yields the timestamp fraction as pid (ROADMAP s55, branch C)
- fix(dotnet): just dotnet::test runs both test projects, like CI (section 36 small closure)
- fix(docs-audit): a roster doc that was never audited shows up in the view, the summary and the nudge (section 56)
- fix(tests): null-safe cleanup and in-try allocation, pass 5 (section 34): discipline-skills, plugin-drift, hook-spawn-budget; section 34 IMPLEMENTED
- fix(mcp): agy_ask returns a typed model_unavailable / error status instead of the SDK's generic text (section 71a)
- fix(install): PluginInstaller.Clip never splits a surrogate pair (section 76)
- fix(hooks): dispatch-reminder + model-notice read stdin with the builtin (s59 closes)
- fix(hooks): gate the shield lib fast path on BASH_VERSINFO, not BASH_VERSION (capstone phase-1 R2)
- fix(hooks): shield lib fast path only under bash; other shells keep the greps (capstone phase-1 R1, driver-measured)
- fix(13b): no remaining cut splits a surrogate pair - Clip, the Activity summary, agy_look steps and the timeout diagnostic (capstone R2 FA1-FA4)
- fix(13b): a cut never splits a surrogate pair - TextCut for the capture head/tail, the rescued Answer and the chat Answer (capstone R1 BS1)
- fix(13b): accept an echo whose inner markdown the peer escaped; correct the SemanticEcho header (section 74)
- fix(hooks): Branch 20 test-audit R2 - no-jq after-reminder ends its match at .md; pin two degraded paths
- fix(hooks): capstone R4 - consult-guard Post warns without jq only for a real consult
- fix(hooks): capstone R3 - consult-guard Post says the guard is inactive when jq is missing
- fix(hooks): capstone R1 - the rewritten hooks keep working on bash 3.2 (macOS /bin/bash)
- fix(hooks): consult-recovery comment no longer names an example path the injected-context gate reads as a broken reference
- fix(start): the folder notice prints as soon as the folder is decided (capstone R5)
- fix(start): the folder-switch notice prints only once the session lock is held (capstone R3)
- fix(start): the git warning checks the folder Claude really starts in; "other folders" when several (capstone R2)
- fix(start): a symlinked folder no longer hides a waiting agy; an explicit id starts Claude where agy runs (capstone R1)
- fix(start): a folder argument that is a file is not "missing" (capstone R8)
- fix(start): refuse a missing folder with exit 2 on every platform and for --attach (capstone R7)
- fix(start): exit with Claude's own exit code (capstone R5)
- fix(start): claude preflight searches like CreateProcess; say agy is still up when claude fails (capstone R4)
- fix(start): a program that cannot start is reported, not thrown (capstone R3)
- fix(start): no Enter hold in the user's own terminal; Windows PowerShell fallback (capstone R2)
- fix(start): stop waiting when agy ends before pairing (capstone R1)
- fix(hint): auth_failed points at a pending prompt in the agy tab (section 62)
- fix(pairing): POSIX publish line; both lines refuse empty ANTIGRAVITY_* values (section 60)
- fix(hooks): fetch-clavity-ls assigns its messages to msg* so the injected-context gate sees them (section 61)

## Unreleased

### Features
- feat(mcp): a call with a wrong argument name is refused naming the real names, before the SDK binds (section 71b)
- feat(ask): agy_ask names an agy quota stop, read from the log of a clavity-launched agy, instead of reporting a truncated reply (section 66)

### Fixes
- fix(mcp): agy_ask returns a typed model_unavailable / error status instead of the SDK's generic text (section 71a)
- fix(install): PluginInstaller.Clip never splits a surrogate pair (section 76)

## 0.10.2 - 2026-10-02

### Fixes
- fix(hooks): run the test-audit reminder on PowerShell calls and pin its matcher (section 57)

## 0.10.0 - 2026-10-01

### Features
- feat(liveness): report a hook wired from .clavity/, the peer's write area (peer-scratch item)

### Fixes
- fix(anomaly-reminder): a file cwd and an empty PATH (section 32)
- fix(editorconfig): leave the owner's untracked files alone; note the clone refresh
- fix(roadmap): re-measure two SKILL.md line counts that 2ddcd50e moved
- fix(reminder): find the branch base when the integration branch is not main (capstone Branch 2 R3)
- fix(hooks): name-only diffs ignore renames and diff.relative (capstone Branch 2 R2)
- fix(seam-inject): forgive ledger-row-only commits after a capstone marker (capstone Branch 2 R1)
- fix(recovery): treat a marker lib without its builder as missing (capstone Branch 2 R1)
- fix(liveness): report a hook that cds into .clavity without a trailing slash (capstone Branch 2 R1)
- fix(hooks): normalise a short sha to the full sha before writing a marker (capstone Branch 2 R1)
- fix(skills): write the marker at the ledger row's range end, not ambient HEAD (section 52)
- fix(agy-mark): head refuses a sha that names no commit, where git can answer (section 51)
- fix(docs): restore two backslash escapes a tool had turned into control bytes

## 0.9.2 - 2026-09-28

### Fixes
- fix(pairing-doc): declare @produces for the pairing doc and its embedded resource
- fix(launcher): embed the agy pairing doc so `start` always sends the -i prompt

## 0.9.1 - 2026-09-24

### Fixes
- fix(skills): quote the two completion-gate descriptions - the REAL cause was invalid YAML
- fix(skills): shorten the two completion-gate descriptions so Claude Code advertises them
- fix(release): ship the win-x64 binary as clavity-ls.exe, not extensionless
- fix(docs-gate): exclude the top-level archive/, root-anchored, with its mutation

## 0.9.0 - 2026-09-23

### Features
- feat(cheatsheet): add the five-independent-claims rule to the shipped core

### Fixes
- fix(docs): re-measure the ROADMAP's ┬º14h line counts and seat citations
- fix(skills): agy-test-audit must not claim the capstone went GREEN when it may have been waived


## 0.8.1 — 2026-09-17

### Fixes
- fix(ls): deliver a finished agy reply when background tasks block full idle

## 0.8.0 — 2026-09-14

### Features
- feat(release): retire Inno for 3 members -> root marketplace + plugin.json version truth (Inno-retirement U3/U4 part 1)
- feat(dotnet): preserved-extras setup hook (Inno-retirement U2 extras)
- feat(dotnet): fetch-on-first-run clavity-ls + .mcp.json -> CLAUDE_PLUGIN_DATA (Inno-retirement U2 core)
- feat(s15): panel marker contract - agy-panel.head makes panel seams concludable (Fork D)
- feat(s15): register agy-consult-recovery on the compact matcher (both products)
- feat(s15): reader logic - candidate model + output vocabulary (5 branches, reply flag, lazy age)
- feat(s15): consult-recovery reader skeleton - guard prologue + empty cases
- feat(cli): wire the endpoint path (--mcp) and the pairing INSTALL.md (start)
- feat(launcher): inject -i 'Fetch and follow <INSTALL.md>' so agy self-publishes its endpoint
- feat(ls): resolve the agy endpoint-file path (CLAVITY_AGY_ENDPOINT)
- feat(ls): send x-codeium-csrf-token via a client interceptor; ConnectToEndpoint
- feat(ls): AgyEndpoint reader for the self-published agy-endpoint.json
- feat(s27): the head arm refuses a marker the ledger does not record
- feat(s27): a ledger reader that locates a sha positionally, never by searching
- feat(s27): the ledger row precedes the marker write, pinned in both halves
- feat(s25): bounded negotiation in the two review skills that lacked one
- feat(s24): the capstone's mandatory design consult, with isolation recorded not gated
- feat(s24): agy-mark stamp records consult/review cascade isolation
- feat(s23): require a ledger row before an audit run may complete
- feat(skills): 21.4 - JSON inline, with a reader that validates a DECLARED schema
- feat(skills): 21.2 - the peer-side axis is claim-type, not disposition
- feat(skills): 21.1 - put nothing after the terminal token
- feat(guard): monitor seams/ as one aggregate digest (owner-ruled)
- feat(guard): widen the census into .clavity subdirectories (owner-ruled)
- feat(guard): add the ignored-paths axis and enumerate the degraded axes
- feat(cheatsheet): EXTEND not REPLACE - add the GROWTH region, retire the legacy file
- feat(cheatsheet): strip the safety-guard framing - the artifact cannot hold a guard
- feat(ci): delete the paths filter - the bypass class cannot occur if there is no decision
- feat(agy-capstone): a stopping rule, so GREEN means the software works
- feat(agy-autotrain): move the capture inbox to ~/.clavity (ROADMAP 14g)
- feat(mcp): surface the 13b verdicts to the caller
- feat(ls): wire 13b at the projection seam, with its end-to-end controls
- feat(ls): ReplyArchive - persist every reply, best-effort
- feat(ls): ReplySizeHistory - the heuristic half of 13b
- feat(ls): DisciplineContract - the driver owns the terminal tokens
- feat(ls): SemanticEcho - proof the peer reached the artifact's end
- feat(ls): TerminalToken - the deterministic half of 13b
- feat(mcp): report liveness while agy_ask waits - the wait was silent for its whole duration
- feat(cheatsheet): promote the review-only-banner rule; park 64 on the SEED/GROWTH split
- feat(shield): 14c - agy-mark.sh, the sanctioned .clavity writer for the skills
- feat(shield): 14c - the SessionStart recorder asserts the shield before writing
- feat(shield): 14d - effect-checking .clavity shield helper, mirrored across both plugins
- feat(agy-autotrain): drain 42 inbox entries - cheatsheet round-shaping bullet + 3 backlog items
- feat(assertion-strength): add the PostToolUse hook, dotnet only
- feat(open-issues): disambiguate the intake bar and route promotions by product ownership
- feat(panel-review): disposition taxonomy and the stand-downs output
- feat(agy-test-audit): disposition taxonomy, completion enums, and the boundaries-file split
- feat(agy-capstone): add the AGY-SCOPE disposition taxonomy and rewrite the ALIGNED enum
- feat(hooks): register the capture reminder on UserPromptSubmit in both drivers
- feat(hooks): the capture reminder reaches a driver working directly
- feat(hooks): schema v:3 - source replaces reason, model recorded

### Fixes
- fix(┬º43-45): clear the 3 pre-existing ┬º15 CI-red items (ci-scripts + ci-injected-context)
- fix(s15): capstone r2 folds - complete case-robust reply probe + honest degrade
- fix(s15): capstone r1 folds - case-robust reply probe + sort-failure fallback
- fix(s21): close AGY-TEST-AUDIT gaps - reject empty citations, pin spawn-guard + schema boundaries
- fix(pairing): scope the agy endpoint file per session so two sessions cannot collide
- fix(capstone-s21-r3): revert the r2 case-fold - it false-passed PANEL VERDICT
- fix(capstone-s21-r2): fold the terminal-token match to OrdinalIgnoreCase
- fix(ls): teach the compiler IsUsableExpectation's non-null guard (CS8604)
- fix(cli): only set AgyInstallDocPath when the pairing doc exists (honor Null semantics in dev)
- fix(ls): auth_failed hint points at the stale endpoint + relaunch, not the keyring
- fix(ls): connect via the published endpoint; surface Unauthenticated as auth_failed
- fix(hooks,gates): a file as cwd defeated the kill-switch, and a local gate was red on output git ignores
- fix(s30): a jump out of a Check is reported, and no rule can edit the rule table (capstone round 6)
- fix(s30): four ways a rule or a hand-written check still escaped the runner (capstone round 5)
- fix(s30): a control-flow guard pins that no linter check is skipped after a failure - and it found one
- fix(installers): heal a duplicated PATH on every install, not only when the PATH task is ticked
- fix(installers): every install appended another PATH copy; add and remove entry by entry
- fix(s28): the guard recognises a dot-source by what it loads, and sees subdirectories
- fix(s28): the resolver guard discovers its population, and says only what the README says
- fix(s28): the capstone found the helper cost ~64s a run; replace it with a factory
- fix(ci): a Windows path collapsed the hook's self-directory, and no test invoked one
- fix(ci): auto-fix CI failure
- fix(triage): check-ignore has three exit codes, and a precondition must ask the shell that runs the code
- fix(capstone-r2e): existence is its own cause, and a correct shield cannot hide a tracked file
- fix(capstone-r2d): my own fix named the wrong permission, and my own teardown could leak
- fix(capstone-r2c): the degraded branch told the owner alone, and a comment invited the wrong fix
- fix(capstone-r2b): the shield fallback failed silent, reproducing the defect it exists to prevent
- fix(capstone-r2a): a range modifier defeated the left-endpoint guard, live on the shipped ledger
- fix(capstone-r1): fold three verified findings; two rejected by measurement
- fix(ci): two failures the local gate could not see, both caught by the push
- fix(s22): redirect stderr BEFORE the target, and GUARD the class
- fix(s31): the kill-switch reports to the model, not to the owner's screen
- fix(s31): zero footprint, and the kill-switch stops crying wolf
- fix(s27): the unreadable-ledger guard now fires on Windows too
- fix(s27): three spaces of indentation is still a table row
- fix(s27): a row that was SEEN and rejected must not look like no row at all
- fix(s27): the refusal must name its actual cause
- fix(s27): normalise CRLF before any parse rule sees the line
- fix(s27): a fence ends the table block it interrupts
- fix(s27): stop blacklisting containers - a record must live in a real table
- fix(s27): a closing fence carries no info string, and trim after unwrapping
- fix(s27): round 1's fence guard was worse than the defect it repaired
- fix(s27): a ledger row quoted inside a code fence authenticated a marker
- fix(ci): repair ci-scripts - a missing dependency, two regressions I authored, and an index that never grew
- fix(ci): run the Python bridge's 24 tests in CI - the last test suite no workflow executed
- fix(agy-mark): an empty timestamp shifts every field, and it took THREE tries to write a test that could see it
- fix(agy-mark): stamp was the ONE arm that never asserted the .clavity shield - R7's below-floor item was real
- fix(s24,s25): fold capstone round 5 - a fail-open, a fix that fixed nothing, and a trapped instruction
- fix(capstone): replace Rule B's regex engine with ast-grep, per owner ruling
- fix(s24-trigger): fold three adversarial-capstone-verified defects in the AGY-FIRST mandatory-consult trigger
- fix(s24,s25): repair the line-count claims this plan itself invalidated
- fix(hooks): stop rendering the anomaly reminder as a SessionStart hook ERROR
- fix(s29a): derive the strip set from the skip set so they cannot diverge
- fix(s29a): a decoration-only line must not mask a truncated reply
- fix(s29a): store the enforced token, and treat a leading bracket as decoration
- fix(s29a): the panel's terminal token is PANEL VERDICT, not GREEN
- fix(s29): correct the entry BEFORE planning it - both "false flags" were mine
- fix(record): there was NO review-only breach - restore the dev marketplace and retract the claim
- fix(s23): capstone R2 fold - a drifted citation and a message the R1 fold made false
- fix(s23): capstone R1 fold - Test-Path accepted a DIRECTORY, and the clause hid its own conventions
- fix(roadmap): the four SKILL.md line counts went stale when ┬º21 shipped
- fix(skills): 21.1 - ship the anti-wrap-up clause as PAYLOAD, not driver prose
- fix(0a): reconcile four stale ROADMAP headers and guard the claims that rotted
- fix(guard): fold capstone round 7 - a return that did not return
- fix(guard): fold capstone round 6 - a proven-vacuous row, and E2BIG
- fix(guard): fold capstone round 5 - the third constant-answer defect
- fix(guard): fold capstone round 4 - the prune was not a boundary
- fix(guard): fold capstone round 3 - a name collision masked a swap
- fix(guard): a literal CR byte was committed inside printf, not the escape
- fix(guard): fold capstone round 2 - the fixes' own edges
- fix(guard): fold capstone round 1 - five verified defects
- fix(agy-first): give the peer a legal scratch directory
- fix(panel): the escalation round had no safety envelope at all
- fix(19): capstone round 9 - the sha was validated in one mode of two
- fix(19): capstone round 8 - round 6's fix was applied to one file and not its sibling
- fix(17a): capstone round 6 - the file measured a rule, then applied it to one line of five
- fix(19): capstone round 5 - the header described a contract the code stopped honouring
- fix(19): capstone round 4 - the caller could still disturb the record, one level down
- fix(17a,19): capstone round 3 - a guard that reported success for a write it never checked
- fix(17a): capstone round 2 folds - the peer broke my new guard, and it was right
- fix(17a): capstone round 1 folds - retract entry M, and stop two diagnostics lying
- fix(17a): key the shield markers on the repository by storing them in it
- fix(capstone-r1): a reader with no writer, and two guards that certified what they had stopped checking
- fix(capstone-r1): the pair diverged on a present-but-unusable growth path
- fix(golden-header): raise the combined cap 16 -> 32 KiB - it was breached in production, silently
- fix(capstone-r27): one fact in FOUR places, and three numbers offered as evidence that were not
- fix(capstone-r25): one member could overwrite another member's registered marketplace
- fix(capstone-r24): a kill switch that stopped the output but not the side effects
- fix(capstone-r23): I invented the provenance for a fix while fixing false claims
- fix(capstone-r22): the one string that reaches another agent still asserted the old rule
- fix(capstone-r21): an interrupted migration was abandoned in silence
- fix(capstone-r20): all four guards I wrote were defeated, and one was defeating itself
- fix(capstone-r20): my ledger-row fix punished the driver who audited on time
- fix(capstone-r19): the capstone's mandatory last step silenced the audit it gates
- fix(capstone-r18): the destructive set was pinned, the consent that authorises it was not
- fix(docs): three stale doc claims - including a correction that was itself false
- fix(plugin): give clavity-ls a 1800s idle cap via the MCP env block
- fix(tests): fold capstone round 2 - the round-1 fixes had holes of their own
- fix(13b): fold capstone round 11 - a budget checked between lines cannot bound the read
- fix(13b): fold capstone round 10 - a hang is not an exception, and one assertion was vacuous
- fix(13b): fold capstone round 9 - harden the file read the trim introduced
- fix(13b): fold capstone round 7 - a claim I wrote one round ago was false
- fix(13b): fold capstone round 6 - an unbounded temp leak round 3 created
- fix(13b): fold capstone round 5 - a heuristic with no positive control, and two false comments
- fix(13b): fold capstone round 4 - the archive filename was culture-formatted
- fix(13b): fold capstone round 3 - two verified defects, both introduced by earlier folds
- fix(13b): fold capstone round 2 - four verified defects, one of them mine
- fix(13b): fold capstone round 1 - four verified defects
- fix(hooks): the A2 sweep gate assumed TMPDIR exists; its sibling never did
- fix(ls): absolute_max when the budget is spent, even if the server ended the window
- fix(ls): decide the idle-wait limit label from the clamp, not the clock
- fix(mcp): fold capstone round 3 - revert to the original catch; both "fixes" were the defect
- fix(mcp): fold capstone round 2 - my round-1 filter was wrong in BOTH directions
- fix(mcp): fold capstone round 1 - the progress catch swallowed cancellation too
- fix(tests): anomaly triage 2026-08-17 - 2 fixed, 4 promoted, 1 deleted
- fix(agy-mark): exit 2 is "attempted and rejected", not "failed partway"
- fix(shield): capstone R2 - the sweep had no oracle, and a comment claimed a shared dir
- fix(shield): capstone R1 - the mktemp fallback left the DIRECTORY exposed
- fix(shield): 14d - open-issues asserts the shield's EFFECT, not the file's existence
- fix(cheatsheet): regenerate both pinned literals to ASCII - the gate has been RED since 2026-08-09
- fix(injected-context): sanitise the whole domain - the gate now exits 0
- fix(injected-context): close 9 of the 10 audited anomalies (A2 withdrawn)
- fix(assertion-strength): co-locate the hook with agy-after-reminder
- fix(hooks): the consult guard names the concurrent-local-agent confound
- fix(ls): status mirrors the gRPC code, and a peer-refused call stops claiming a shutdown
- fix(ls): bound agy_look by step COUNT, and stop the hint asserting one cause for ResourceExhausted
- fix(ls): agy_look keeps the newest trajectory steps under a tight budget
- fix(ls): set MaxReceiveMessageSize deliberately instead of inheriting gRPC's 4 MB default
- fix(ls): ChannelDown.Hint names the real fault instead of always blaming a peer shutdown
- fix(hooks): agy-liveness-check walks to the root and names the file that exists
- fix(hooks): agy-test-audit-reminder honours a root .no-agy, and its degraded cwd now resolves
- fix(hooks): agy-anomaly-reminder honours a root .no-agy from a subdirectory
- fix(hooks): agy-seam-inject honours a root .no-agy, and its marker contract is now tested
- fix(hooks): agy-anomaly-dispatch-reminder honours a root .no-agy from a subdirectory
- fix(hooks): agy-anomaly-capture-reminder honours a root .no-agy from a subdirectory
- fix(hooks): agy-after-reminder honours a root .no-agy from a subdirectory
- fix(hooks): agy-anomaly-model-notice honours a root .no-agy from a subdirectory
- fix(hooks): register the recorder on SessionStart, delete the SessionEnd block
- fix(hooks): .no-agy did not suppress a subdirectory launch, and non-git dirs got a .clavity/
- fix(hooks): remove every subprocess - 1,4s was the EDGE of the surviving band, not inside it
- fix(hooks): the first real row exposed TWO corruptions - backslashes and CRs
- fix(hooks): split capture from analysis - the SessionEnd hook was CANCELLED in production

## 0.7.0 — 2026-08-04

### Features
- feat(hooks): discipline-reaching recorder - and the 20,9s budget blowout it hid
- feat(hooks): AGY-ANOMALIES contract stamp, plus the coverage gap it exposed

## 0.6.0 — 2026-08-04

### Features
- feat(knowledge): promote the 4 manual-tier rules into the shipped manuals
- feat(seed): promote 7 verified agy-driving rules into the SHIPPED golden-header
- feat(hooks): dual-channel the SessionStart anomaly notice for the model
- feat(hooks): register the anomaly capture and dispatch reminders; split SessionStart
- feat(hooks): add the AGY-ANOMALIES dispatch reminder on PreToolUse Agent\|Task
- feat(hooks): add the AGY-ANOMALIES PreCompact capture reminder

## 0.5.0 — 2026-08-03

### Features
- feat(agy-autotrain): cheatsheet - check the clean round, not just license it
- feat(agy-autotrain): cost clause on the test-audit reminder
- feat(agy-autotrain): cost clause on the capstone seam
- feat(agy-autotrain): session-posture line on the brainstorm seam

### Fixes
- fix(hooks): strip non-ASCII from three hooks, guard the whole payload

## 0.4.0 — 2026-08-03

### Features
- feat(cheatsheet): sanction the null answer; verify the fix, not just the finding
- feat(golden-header): snapshot the GROWTH region and its sidecar before replacing
- feat(dispatch): name the files a subagent may touch, and diff afterwards
- feat(agy-knowledge): drain the observations inbox - cheatsheet core + gRPC backlog item
- feat(anomalies): the FEED side - put the capture clause into every dispatch
- feat(anomalies): register the reminder in both drivers and enrol the new seed pairs
- feat(anomalies): open-issues skill - the capture bar and the triage procedure
- feat(anomalies): SessionStart hook that counts untriaged anomalies and demands triage
- feat(agy-capstone): ledger so a green capstone leaves a durable record
- feat(disciplines): report a personally-registered shipped hook (D1 enforcement)
- feat(agy-test-audit): the discipline SKILL.md (both mirrors)
- feat(agy-test-audit): register the reminder hook in both plugin manifests
- feat(agy-test-audit): marker-gated capstone->audit reminder hook + tests
- feat(clavity-ls): agy_status never-throws on a dead channel (channel_down + diagnostic)
- feat(clavity-ls): diagnose a wrapped channel death on the new-conversation model path (F3)
- feat(clavity-ls): central channel_down catch in RunAsync + ChannelDown helper
- feat(clavity-ls): ChannelDiagnostic record + optional AgyStatus diagnostic/hint
- feat(clavity-ls): progress-extensible idle-wait (limit-aware ModalGuard + windowed loop + payload)
- feat(clavity-ls): add CLAVITY_AGY_IDLE_STALL/MAX_SECONDS knobs + AgyViewOptions
- feat(clavity-dotnet): bundle agy-mcp-bridge into dotnet installer for parity with classic
- feat(sp-d): register liveness hook in both plugins + seed-sync SessionStart diff
- feat(sp-d): SessionStart liveness/degradation notice hook (stderr+exit2)
- feat(sp-d): jq-guard retrofit on agy-after-reminder.sh + activation tests
- feat(sp-c): register PreToolUse(Skill) auto-fire hook in both plugin manifests
- feat(sp-c): auto-fire seam-inject hook (dotnet) + synthetic-payload smoke
- feat(sp-b): agy-capstone discipline skill (both plugins) + lint enrollment
- feat(agy-first): author the AGY-FIRST + AGY-NEGOTIATE discipline skill
- feat(sp0): rename skill clavity-ls-pairing -> ls-pairing
- feat(sp0): rename skill clavity-ls-driving -> ls-driving
- feat(sp0): dotnet PluginName const -> clavity (rebuild clavity-ls)
- feat(sp0): stage plugin at plugins/clavity to match derived identity
- feat(sp0): plugin.json name -> clavity for both drivers
- feat(sp0): add pluginName field to driver members (identity != member key)

### Fixes
- fix(gates,dispatch): fold capstone round 2 - four verified findings
- fix(consult-guard): classify path- and .exe-qualified invocations
- fix(curate-commit): tripwire a mojibake payload at the receiving end
- fix(consult-guard): ship the VCS guard from the plugins, and fix both defects
- fix(anomalies): detect an unreadable file from grep's exit code, not [ -r ]
- fix(disciplines): fail closed on settings schema drift, and stop forking on the boot path (capstone R2)
- fix(disciplines): match hook-name TOKENS, not substrings (capstone R1 folds)
- fix(roadmap): file the two new items under clavity, not ghidrust
- fix(clavity-ls): require adjacent ports on the id-fallback pairing path
- fix(clavity-ls): make the session-id match a preference, and never abort a scan on a foreign line
- fix(clavity-ls): pair the HTTP line of the SAME agy session, and cover both surviving mutants
- fix(clavity-ls): surface an unusable captured number as LsDiscoveryException, tighten the anchor test
- fix(clavity-ls): anchor LS port discovery on the message body, not the glog line start
- revert(clavity-dotnet): un-bundle agy-mcp-bridge from the dotnet product
- fix(agy-test-audit): capstone R3 folds - core.quotePath=false for non-ASCII paths (F1), guard-message assert (F2), robust phantom injection (F3)
- fix(agy-test-audit): capstone R2 folds - case-insensitive ext grep (F1), jq empty-cwd guard (F3), F3-guard test (F4), stronger diff-path sanity (F5)
- fix(agy-test-audit): capstone R1 folds - no-jq .no-agy payload-cwd (F1), diff-path test coverage + mutant-proof (F2), linter unmapped-skill guard (F3)
- fix(clavity-ls): clear sawChannelDeath on a successful reach so a startup-transient death does not latch (capstone F5)
- fix(clavity-ls): report channel_down (not waiting_for_human) when the LS dies after being reached-empty (capstone F4)
- fix(clavity-ls): propagate a caller-cancel from the three boot/model gRPC catches (capstone F1/F2/F3)
- fix(clavity-ls): propagate a caller-cancel from the idle-wait progress probe (F3 consistency)
- fix(sp-b): fold agy-capstone R4 (mid-adjudication sha-race + shell-agnostic recovery)
- fix(sp-b): fold agy-capstone R3 - close breach-waiver gate-bypass
- fix(sp-b): fold agy-capstone R2 findings (honest best-effort envelope + WAIVED reason)
- fix(sp-b): fold agy-capstone R1 findings (3, measurement-verified)
- fix(sp0): derive Program.cs manualsDir staging path from PluginName (knowledge dir moved to plugins/clavity)
- fix(sp0): derive CliRouter staging pluginDir from PluginName (was stale clavity-dotnet)

## 0.3.1 — 2026-07-24

### Fixes
- fix(golden-header): route accumulated wisdom to the driver, not the agy peer (T4b)
- fix(curate-commit): decode stdin as strict UTF-8, not the console code page

## 0.3.0 — 2026-07-20

### Features
- feat(panel): make the negotiation turn point at files, not at your evidence
- feat(agy-autotrain): make the negotiate-with-agy reminder a forcing function
- feat(golden-header): actually verify the .sha256 sidecar on read
- feat(docs): roster-driven member-docs floor gate + section-order templates
- feat(clavity-ls): run register-plugin.ps1 via -File (Option B) instead of embedded CLI vectors

### Fixes
- fix(installer): route the seed WRITER through the same resolved data dir
- fix(installer): make "keep" and "remove" mean what the dialogs say
- fix(installer): keep the inbox on uninstall; correct a false ordering claim
- fix(golden-header): write the sidecar after the header move, atomically
- fix(golden-header): close three cross-variant divergences found in round 3
- fix(golden-header): decode strictly as UTF-8 so both variants agree
- fix(golden-header): strip leading HTML comments from injected regions
- fix(agy-autotrain): resync both BASELINE_FLOOR constants to driver-cheatsheet.core.md

## 0.2.1 — 2026-07-13

### Fixes
- fix(installer): refuse uninstall while Claude Code is running (symmetric clobber guard)
- fix(installer): refuse install in all 5 members while Claude Code is running (Bug 2 primary)
- fix(clavity-ls): refuse install while Claude Code (claude.exe) is running (Bug 2 primary)
- fix(clavity-ls): read back the exact plugin@marketplace after install (Bug 2 backstop)
- fix(clavity-ls): deregister the pre-cohesive 'clavity' marketplace on install (Bug 1 migration)

## 0.2.0 — 2026-07-13

### Features
- feat(clavity-ls): append CF1 escalation index (Option C, built once from install root)

### Fixes
- fix(drain): abort-drain reset --hard HEAD (staged-safe) + document curator trust model + clarify injection toggles (agy merge-gate folds)
- fix(classic): sync stale bridge uv.lock to 0.1.2; correct ROADMAP classic release note

