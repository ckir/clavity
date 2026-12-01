# clavity monorepo — top-level dev tasks. Run `just` to list.
# Two-tier: this root delegates to each tool's own justfile via `mod`. Submodule recipes run with the
# working directory set to the tool folder, so `cargo`/`dotnet` resolve correctly.
# One tool: `just classic::test`. All tools: `just test`.

# ghidrust was fully retired 2026-09-14 (superseded by re-ghidra-mcp-cc in ckir/aiplugins).
mod dotnet 'clavity-dotnet/justfile'
mod classic 'clavity-classic/justfile'

default:
    @just --list

# Aggregate lint across every tool (each recipe mirrors that tool's CI gate).
lint: dotnet::lint classic::lint

# Aggregate tests across every tool.
test: dotnet::test classic::test

# Aggregate build across every tool.
build: dotnet::build classic::build

# Aggregate format across every tool (mutating).
fmt: dotnet::fmt classic::fmt

# Verify the seed agent artifacts are byte-identical across the two driver plugins
seed-sync-check:
    bash scripts/check-seed-artifacts-synced.sh

# Lint the shipped agy-driving discipline skills (frontmatter, [VERDICT] grammar, transports, marker)
check-agy-skills:
    pwsh -NoProfile -Command "./scripts/check-agy-discipline-skills.ps1"

# Verify docs reduced to pointer stubs have not been re-fattened into duplicate content
check-doc-stubs:
    pwsh -NoProfile -File scripts/check-doc-stubs.ps1

# Fail if an agent rule file the agy peer loads references a path .antigravityignore hides.
check-agent-rules-ignore:
    pwsh -NoProfile -File scripts/check-agent-rules-ignore.ps1

# The tracker-format excerpt in docs/tracker-format.md must equal the copy in the three promote-step skills of BOTH plugins.
check-tracker-format-excerpt:
    pwsh -NoProfile -File scripts/check-tracker-format-excerpt.ps1

# Tracker entry format gate (docs/tracker-format.md): every ROADMAP section, backlog stub, fix-the-tool entry and the two other
# ROADMAPs has one valid status line with its evidence. `-List` prints the open items.
check-tracker-status:
    pwsh -NoProfile -File scripts/check-tracker-status.ps1

# Verify every member has its required user-facing docs and a release-injectable CHANGELOG
check-member-docs:
    pwsh -NoProfile -File scripts/check-member-docs.ps1

# Verify docs/user-facing-docs.txt lists only existing, non-do-not-touch, voiced docs (docs-rationalize target).
check-user-facing-docs:
    pwsh -NoProfile -File scripts/check-user-facing-docs.ps1

# Licence consistency: LICENSE copies identical, PolyForm text pinned, file headers match header.txt,
# LICENSING.md and the two licence templates present.
check-licensing:
    pwsh -NoProfile -File scripts/check-licensing-consistent.ps1

# Verify every relative link in the product docs resolves (becheran/mlc; config in .mlc.toml).
# Not wired into lefthook: it reports a KNOWN error -- the GitHub-relative release link in
# README.md, which is correct under GitHub rendering but unresolvable to an offline filesystem check.
# Anything beyond that is a real defect. Read .mlc.toml first.
check-links:
    mlc

# Bump every version source for a member to <version>, then self-verify (dotnet/classic/agy-autotrain/commonmemory/review-relay).
bump member version:
    pwsh -NoProfile -File scripts/bump-version.ps1 {{member}} {{version}}

# Check a member's version sources agree (dev-time gate mirror of CI).
check-versions member:
    pwsh -NoProfile -File scripts/check-versions.ps1 {{member}}

# Drain machine-local agy-learn captures into a REVIEWABLE GROWTH proposal (docs/agy-golden-header.growth.md) +
# docs side-artifacts via a headless claude curator (EXTEND model — the runtime golden-header is published later by
# `just accept-drain`; the drain never edits the SEED, the 4 manuals, or driver-cheatsheet.core.md). NO commit and
# NO runtime write — review `git status`/`git diff` then `just accept-drain` or `just abort-drain`. `*args` forwards
# flags such as `-WhatIf` (dry-run) and `-InboxPath <path>` (AB1: without `*args`, `just` rejects extra args).
drain-knowledge *args:
    pwsh -NoProfile -File scripts/drain-knowledge.ps1 {{args}}

# Reject a pending drain: restore all outputs and re-queue the staged observations into the inbox.
abort-drain *args:
    pwsh -NoProfile -File scripts/abort-drain.ps1 {{args}}

# Accept a committed drain: prove the run-ID is committed + the tree is clean, publish the reviewed GROWTH proposal
# to the runtime header via curate-commit, then delete the staging snapshot.
accept-drain *args:
    pwsh -NoProfile -File scripts/accept-drain.ps1 {{args}}

# Stage-1 docs-rationalize AUDIT: read-only `claude -p` doc-vs-code accuracy audit over docs/user-facing-docs.txt,
# emitting a per-doc punch-list (docs/docs-audit-findings.md) + append-only log (docs/docs-audit-log.md). Makes NO
# doc edits and NO commit. RUN ON DEMAND / BACKGROUNDED ONLY — never a gate, never in lefthook. `*args` forwards
# flags: `-Only a.md,b.md` (narrow to a subset, skips the link-check — COMMAS, NO SPACES: under `pwsh -File` a
# space-separated 2nd value silently binds to the next positional parameter), `-WhatIf` (dry-run preview — no
# lock, no claude -p, no writes), `-RepoRoot <path>`. Main thread picks up the punch-list for Stage 2.
docs-audit *args:
    pwsh -NoProfile -File scripts/docs-audit.ps1 {{args}}

# Reads the SessionStart recorder's rows (ROADMAP section 0 step 1a). Read-only.
# `just discipline-report --Last 20` bounds the window. NOTE: just shows the LAST comment line as the
# description in `just --list`, so keep the one-liner below directly above the recipe.
# Is the AGY-ANOMALIES dispatch relay actually reaching a driver?
discipline-report *args:
    pwsh -NoProfile -File scripts/discipline-reaching-report.ps1 {{args}}

# Fast script gate: the agent inner-loop recipe. NOT on any git hook - see scripts/tests/_partition.md.
# The set was chosen by measuring THIS RECIPE as one batch, not by thresholding per-file times, which
# swing up to 5.9x on run order. Every test is still reachable: fast + slow == the whole suite.
test-scripts-fast:
    pwsh -NoProfile -c "Invoke-Pester @('scripts/tests/generate-scoped-manifest.Tests.ps1', 'scripts/tests/clavity-dotnet-setup.Tests.ps1', 'scripts/tests/plugin-hooks-twin-parity.Tests.ps1', 'scripts/tests/release-workflow-refs.Tests.ps1', 'scripts/tests/BashHookHelpers.Tests.ps1', 'scripts/tests/check-member-docs.Tests.ps1', 'scripts/tests/check-user-facing-docs.Tests.ps1', 'scripts/tests/check-seed-artifacts-synced.Tests.ps1', 'scripts/tests/check-roster.Tests.ps1', 'scripts/tests/check-seed-budget.Tests.ps1', 'scripts/tests/check-agy-discipline-skills.Tests.ps1', 'scripts/tests/drain-lib.Tests.ps1', 'scripts/tests/release-lib.Tests.ps1', 'scripts/tests/register-plugin.Tests.ps1', 'scripts/tests/agy-after-reminder.Tests.ps1', 'scripts/tests/check-growth-budget.Tests.ps1', 'scripts/tests/plugin-hooks-payload.Tests.ps1', 'scripts/tests/plugin-hooks-registration.Tests.ps1', 'scripts/tests/agy-anomaly-capture-reminder.Tests.ps1', 'scripts/tests/agy-anomaly-dispatch-reminder.Tests.ps1', 'scripts/tests/agy-anomaly-model-notice.Tests.ps1', 'scripts/tests/agy-anomaly-contract-stamp.Tests.ps1', 'scripts/tests/agy-discipline-reaching.Tests.ps1', 'scripts/tests/discipline-reaching-report.Tests.ps1', 'scripts/tests/agy-drive-session-reset.Tests.ps1', 'scripts/tests/test-suite-registration.Tests.ps1', 'scripts/tests/scripts-readme-inventory.Tests.ps1', 'scripts/tests/gitignore-policy.Tests.ps1', 'scripts/tests/path-lib.Tests.ps1', 'scripts/tests/rule-runner.Tests.ps1', 'scripts/tests/check-skill-frontmatter.Tests.ps1', 'scripts/tests/review-relay-lib.Tests.ps1', 'scripts/tests/marketplace-manifest.Tests.ps1', 'scripts/tests/TestTemp.Tests.ps1', 'scripts/tests/test-temp-discipline.Tests.ps1', 'scripts/tests/scripts-strictmode.Tests.ps1', 'scripts/tests/check-agent-rules-ignore.Tests.ps1', 'scripts/tests/check-licensing-consistent.Tests.ps1', 'scripts/tests/test-count-lib.Tests.ps1', 'scripts/tests/test-count-wiring.Tests.ps1', 'scripts/tests/check-versions-mcpjson.Tests.ps1') -Output Detailed -CI"

# PROTOTYPE: the SAME suite list as test-scripts-fast, one pwsh process per file, 4 at once (override: -ThrottleLimit 8).
# Reads the list from test-scripts-fast, so there is one list. Measured 2026-10-12 on Linux/8 cores: ~1.6x (4) to ~1.9x
# (8) faster than the single-process recipe, same pass/fail census; Windows/CI UNMEASURED. See scripts/run-pester-parallel.ps1.
test-scripts-fast-parallel *args:
    pwsh -NoProfile -File scripts/run-pester-parallel.ps1 -Recipe test-scripts-fast {{args}}

# PROTOTYPE: the SAME suite list as test-scripts-slow (hook-spawn-budget included), one pwsh process per file, 4 at once.
# hook-spawn-budget was left out of this lane until 2026-11-28 because its real measurement is a Windows Job Object harness that
# had not been run under parallel load; it has since passed 169 of 169 in seven CI parallel runs (ci-scripts.yml) and in two local
# parallel sweeps at -ThrottleLimit 4 (ROADMAP section 82), and its Job Object rows are WindowsOnly skips off Windows (7e5ed74d), so
# it runs on Linux too. It costs about 2.0-2.1x its serial time under parallel load, so this lane is longer than it was. Measured
# 2026-10-12 on Linux/8 cores (49 files, including that suite): single process 973/925s, 4 at once 345/322s, 8 at once 295/268s;
# Windows local wall time for the full list UNMEASURED.
# Add `-ShowMessages` (just test-scripts-slow-parallel -ShowMessages) to print each failing row's message, so a one-off flake can be
# diagnosed from the run that failed.
test-scripts-slow-parallel *args:
    pwsh -NoProfile -File scripts/run-pester-parallel.ps1 -Recipe test-scripts-slow {{args}}

# CADENCE: on no git hook at all, and it exceeds the 600s foreground tool cap. Run it before any release, and after any
# change to a file listed as SLOW in scripts/tests/_partition.md. A recipe nobody runs is a retired test.
# Slow script gate. EXCEEDS the 600s foreground tool cap - an agent MUST background this and read the
# result from the task output file, never run it in the foreground.
test-scripts-slow:
    pwsh -NoProfile -c "Invoke-Pester @('scripts/tests/abort-drain.Tests.ps1', 'scripts/tests/accept-drain.Tests.ps1', 'scripts/tests/agy-anomaly-reminder.Tests.ps1', 'scripts/tests/agy-consult-guard.Tests.ps1', 'scripts/tests/agy-curate-nudge.Tests.ps1', 'scripts/tests/assertion-strength-reminder.Tests.ps1', 'scripts/tests/check-cheatsheet-budget.Tests.ps1', 'scripts/tests/check-curate-in-progress.Tests.ps1', 'scripts/tests/check-injected-context.Tests.ps1', 'scripts/tests/check-knowledge-store.Tests.ps1', 'scripts/tests/check-dangling-consumers.Tests.ps1', 'scripts/tests/agy-inbox-snapshot.Tests.ps1', 'scripts/tests/agy-autotrain-migrate-inbox.Tests.ps1', 'scripts/tests/agy-learn-reminder.Tests.ps1', 'scripts/tests/agy-liveness-check.Tests.ps1', 'scripts/tests/agy-consult-recovery.Tests.ps1', 'scripts/tests/agy-mark.Tests.ps1', 'scripts/tests/agy-mark-stamp.Tests.ps1', 'scripts/tests/agy-seam-inject.Tests.ps1', 'scripts/tests/agy-shield-lib.Tests.ps1', 'scripts/tests/agy-ledger-lib.Tests.ps1', 'scripts/tests/agy-test-audit-reminder.Tests.ps1', 'scripts/tests/check-cheatsheet-parity.Tests.ps1', 'scripts/tests/check-control-bytes.Tests.ps1', 'scripts/tests/check-core-integrity.Tests.ps1', 'scripts/tests/docs-audit-reminder.Tests.ps1', 'scripts/tests/check-plugin-drift.Tests.ps1', 'scripts/tests/check-plugin-namespace.Tests.ps1', 'scripts/tests/check-roadmap-claims.Tests.ps1', 'scripts/tests/compute-release.Tests.ps1', 'scripts/tests/docs-audit.Tests.ps1', 'scripts/tests/drain-knowledge.Tests.ps1', 'scripts/tests/generate-cheatsheet-literals.Tests.ps1', 'clavity-dotnet/install/clavity-install.Tests.ps1', 'scripts/tests/check-capstone-new-code.Tests.ps1', 'scripts/tests/check-peer-reply-citations.Tests.ps1', 'scripts/tests/check-installer-ascii.Tests.ps1', 'scripts/tests/installer-user-path.Tests.ps1', 'scripts/tests/release.Tests.ps1', 'scripts/tests/review-relay-scripts.Tests.ps1', 'scripts/tests/review-relay-install.Tests.ps1', 'scripts/tests/advance-release-channel.Tests.ps1', 'scripts/tests/fetch-clavity-ls.Tests.ps1', 'scripts/tests/pairing-doc.Tests.ps1', 'scripts/tests/agy-verify-reminder.Tests.ps1', 'scripts/tests/hook-spawn-budget.Tests.ps1', 'scripts/tests/check-tracker-status.Tests.ps1', 'scripts/tests/check-tracker-format-excerpt.Tests.ps1', 'scripts/tests/run-pester-parallel.Tests.ps1', 'scripts/tests/register-hash-scripts.Tests.ps1', 'scripts/tests/project-store.Tests.ps1', 'scripts/tests/clavity-ls-launcher-lib.Tests.ps1', 'scripts/tests/install-sh.Tests.ps1') -Output Detailed -CI"

# Every suite UNDER scripts/tests, which is not quite "everything": it globs a directory, so it cannot
# reach clavity-dotnet/install/clavity-install.Tests.ps1, which test-scripts-slow names explicitly and
# ci-scripts.yml gates separately. Runs ONE pwsh process per file, 4 at once, through
# scripts/run-pester-parallel.ps1, and enforces the approved-skip gate: every skipped row must be approved
# in the test itself, and the generated per-OS inventory scripts/tests/_skip-inventory.md must match. An OS
# with no section in that inventory FAILS CLOSED, printing the generator command. The parallel engine is
# MEASURED on Linux only (~651 s wall at throttle 4, 2026-10-13, background load uncontrolled) and
# UNMEASURED on Windows: `just test-scripts -ThrottleLimit 1` is the serial fallback. Called by
# scripts/release.ps1 with no args. Same cap warning as test-scripts-slow: background it.
test-scripts *args:
    pwsh -NoProfile -File scripts/run-pester-parallel.ps1 -Directory scripts/tests -SkipInventory scripts/tests/_skip-inventory.md -ShowMessages {{args}}

# Gate the Windows PowerShell 5.1 domain (the end-user installer surface) to pure ASCII.
# ~6s, and the ONLY local check that can catch a CP1252 mangling: pwsh 7 defaults to UTF-8, so a
# BOM-less non-ASCII .ps1 looks fine locally and only breaks on a stock 5.1 box.
check-installer-ascii:
    pwsh -NoProfile -File scripts/check-installer-ascii.ps1

# Audit every byte this repository injects into a user's agent context (spec 2026-08-08): encoding,
# plan-residue, tag-hygiene, namespace, payload-budget, and reference resolution. Discovery is
# SUBTRACTIVE - walk the domain roots and subtract scripts/injected-context-ignore.txt - because an
# additive role-matcher is an allowlist, which is the drift this gate exists to remove.
# DELIBERATELY NOT in the `lint` aggregate: that recipe delegates per-tool (dotnet/classic),
# and all seven repo-level check-* recipes sit outside it. The consequence is worth naming rather than
# hiding - a developer running `just lint` will not run this gate and will first see a violation in CI.
# That is true of all seven siblings, so it is a pre-existing repo-wide property, and changing it is a
# decision about the whole check-* family rather than something to smuggle in here.
check-injected-context:
    pwsh -NoProfile -Command "./scripts/check-injected-context.ps1"

check-control-bytes:
    pwsh -NoProfile -Command "./scripts/check-control-bytes.ps1"

# The knowledge store is the only copy of the earned driver corpus under version control.
check-knowledge-store:
    pwsh -NoProfile -File scripts/check-knowledge-store.ps1

# Fail when a binary reads a runtime filename that nothing in the repository writes.
check-dangling-consumers:
    pwsh -NoProfile -File scripts/check-dangling-consumers.ps1

# Fail if a SKILL.md frontmatter is not valid YAML - Claude Code then loads the skill but never ADVERTISES it.
check-skill-frontmatter:
    pwsh -NoProfile -File scripts/check-skill-frontmatter.ps1

# Regenerate the two compiled-in cheatsheet literals from agy-autotrain/knowledge/driver-cheatsheet.core.md.
# core.md is the single source of truth; the two literals are GENERATED OUTPUT and must never be hand-edited.
# The pre-commit parity hook compares what is STAGED, so stage all three together.
gen-cheatsheet-literals:
    pwsh -NoProfile -File scripts/generate-cheatsheet-literals.ps1

# Prepare + gate + push a live umbrella release (auto semver + CHANGELOG from conventional commits).
release:
    pwsh -NoProfile -File scripts/release.ps1

# Not write-free in the strict sense: it runs `git fetch --tags` and rewrites the gitignored
# .clavity/release.log. It refuses once an un-pushed `chore(release)` commit exists; use
# `release-resume-dry` then.
# Preview what `just release` would do — compute + notes; no tracked-file change, commit, tag or push.
release-dry:
    pwsh -NoProfile -File scripts/release.ps1 -WhatIf

# Recover a HALF-FINISHED release. `release` commits the bumps BEFORE it gates, so a failed pre-flight
# strands a `chore(release)` commit that then BLOCKS every further run. This drops that dead candidate
# (keeping any fix commits made on top of it) and re-prepares from scratch — it does NOT skip the
# pre-flight, because the tree changed when the fix landed and the earlier passes are stale.
release-resume:
    pwsh -NoProfile -File scripts/release.ps1 -Resume

# Like `release-dry`, it still runs `git fetch --tags` and rewrites the gitignored .clavity/release.log.
# Say what `release-resume` WOULD drop, and whether the replay is conflict-free. Drops nothing.
release-resume-dry:
    pwsh -NoProfile -File scripts/release.ps1 -Resume -WhatIf

# Regenerate the pinned SHA-256 of register-plugin.ps1 (uninstaller tamper check).
sync-register-hash:
    pwsh -NoProfile -File scripts/sync-register-hash.ps1

# Fail if register-plugin-hash.iss drifted from register-plugin.ps1 (pre-push gate).
check-register-hash:
    pwsh -NoProfile -File scripts/check-register-hash-synced.ps1

# Fixture-test the SessionStart verify gate (agy-autotrain/verify/testdata).
check-verify-hook:
    bash agy-autotrain/verify/testdata/run-hook-tests.sh
