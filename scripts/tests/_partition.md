# Test suite partition

**Why the split exists (the state that forced it, 2026-08-01).** `just test-scripts` then ran 358 tests in
a single Pester invocation, measured at 917s, 650s, 586s and 590s on four consecutive runs against a 600s
foreground tool cap. It STRADDLED the cap: it worked until it did not. Those figures are history — the
current, re-measured numbers are further down.

The split is decided by measuring the RECIPE as one batch, not by thresholding per-file numbers.

**Per-file runtime here is not a stable quantity, so it cannot be a rule.** Measured three times on one
commit and machine, the same suite swings up to 5.9x purely on its position in the run, because whichever
suite executes first absorbs pwsh + Pester cold-start for the whole run: `agy-after-reminder` measured
48.9s first and 8.3s last; `release-lib` measured 25.7s first and 4.8s last. Eight of twelve suites were
stable within 15%; four were not. A ">= 20s means SLOW" rule classifies those four differently depending
only on sort order, so it is not reproducible and is not used.

**Batching is not a saving.** The fast half as it stood on 2026-08-02 — 13 suites then, **28 as of 2026-09-23** (counted from the recipe; it said 25 while the recipe listed 27) — run as
one `Invoke-Pester` process measured 94.2s / 75.1s / 73.7s, against a 65.8s warm per-file sum. One process saves repeated pwsh startup but pays cold module
load once and accumulates across files.

- `just test-scripts-fast` — the agent inner-loop gate. **LAST MEASURED 2026-09-09 at `b2f4955`: 494 passed /
  0 failed / 1 skipped in 480,5s** (the section 28 closing sweep, contended - an upper bound). THIRTY-EIGHT rows
  added since, NOT re-measured: seven in `path-lib.Tests.ps1` (five `New-RootRelativePathResolver` rows
  `bb64f73`, one case-insensitivity row from AGY-CAPSTONE round 6, one PSDrive row from AGY-TEST-AUDIT section
  28), all sub-second and in-process; four in `check-agy-discipline-skills.Tests.ps1` and the whole 11-row
  `rule-runner.Tests.ps1` (ROADMAP section 30, whose `exit` row starts two child pwsh processes); and 16 more in
  `check-agy-discipline-skills.Tests.ps1` (AGY-TEST-AUDIT section 30, rounds 1 and 2), each one in-process linter
  run. This line said "seven" until 2026-09-12 - section 30's fifteen had never been added to it. **Re-measure
  before adding more.** (This line used to read
  "26 suites, 423 tests", derived as 411 measured 2026-08-26 by
  running the recipe, plus the one row the consent-dialog pin added that day, plus the 11 rows
  `path-lib.Tests.ps1` brought on 2026-09-08 - a derived count that went stale with the next row; the 492,9s warm / 550,4s cold
  runtime still stands from the 407-test measurement of 2026-08-25 and was NOT re-measured for any of the
  three additions. **`path-lib` alone measured 9,5s warm / 27,1s cold as a solo run**, so the cold half is
  now plausibly near 577s against a 600s cap — the closest it has been. Re-measure before adding a fourth.)
  (counts AND runtime measured 2026-08-25, backgrounded, two consecutive runs with a 240s idle lead-in and
  the orchestrator issuing no tool call for the duration; 407 passed / 0 failed both times).
  🔴 **Quote the RANGE 493-550s, not one number** - and note the cold run is 92% of the 600s
  foreground cap, so this half is cap-ADJACENT again. See the 2026-08-25 (measured) entry under
  ## Measured runtimes. Previously
  **29 suites, 605 tests, 461,95s** (2026-08-16,
  measured by running the recipe's own suite list and reading its `Tests Passed:` line; **`-NoProfile`,
  for the reason in the operator-environment note below**). The previous line read
  **29 suites, 581 tests, 680,47s** (2026-08-12) — same suite count, 24 more tests.
  **That 680,47s duration was CONTENDED and must not be quoted as a clean figure:** the driver was editing
  files and running greps throughout, and this box has measured 2,23x contention. The count is firm; the
  time is an upper bound.
  `check-curate-in-progress.Tests.ps1` reached **20 rows** here — it joined at 11, took 5 more across the
  capstone folds, and gained 4 in the test-audit closure (a behavioural lefthook-wiring row, a glob
  set-equality row, a conditional-key row, and a marker-coupling row). **The behavioural row runs the real
  `lefthook` binary and cost 13,5s of that**, nearly all of it lefthook plus pwsh cold start — expensive
  for one row, though this file has no per-row census to call it the most expensive and does not claim
  one. It THROWS rather than skipping when lefthook is absent, so this half now has a hard dependency on
  `lefthook` being on PATH (CI installs it — see `.github/workflows/ci-scripts.yml`).
  Earlier lines read `29 suites, 572 tests` (no duration — that run was backgrounded without a timer) and
  before it `28 suites, 554 tests`, with
  two samples on 2026-08-11 reading 410,05s and 913,08s. The previous line here read
  `25 suites, 328 tests, 429,46s solo` (2026-08-06;
  that 429,46s was taken at 327 tests — see the count-correction entry below). **The counts are firm; the
  time is not.** Samples across this recipe now span **255 / 410 / 429 / 738 / 913s**, and no sample in
  this file was taken with machine load actually measured — "solo" here has only ever meant "the driver
  believed nothing else was running", and **the driver shares a CPU with the suite, so a driver that works
  during a run slows it down by construction** (see the contention entries below). **Do not quote any
  single figure here as the recipe's runtime**, do not read the fast half as cap-safe on the strength of
  one sample, and background it rather than assuming it fits the 600s foreground cap.
- `just test-scripts-slow` — everything else. **The recipe names the files; the test count is NOT recorded
  here, deliberately.** It said **24 suites, 644 tests**, then **25 suites, 633 tests** (recomputed
  2026-08-27), and the second figure was stale within a day: the 2026-08-28 capstone rounds added roughly
  two dozen tests across two SLOW suites and neither number moved with them.
  🔴 **That is the same decay recorded five times below, and correcting it a sixth time is the mistake -
  so the aggregate is deleted here too.** It was deleted once already further down this file, and this
  bullet was missed in the same edit, which is the incomplete-fold shape this repo pays for repeatedly:
  the fact lived in TWO places and only one was obvious. Join the `## Measured runtimes` table against the
  recipe if you need a current number; the per-row figures ARE enforced by
  `test-suite-registration.Tests.ps1`, and nothing enforces a total.
  **`clavity-install.Tests.ps1` HAS NO ROW IN THAT TABLE**, which is why the suite count and the test count
  disagree about what "the slow half" means. It is the one entry the recipe names from outside
  `scripts/tests`, and `test-suite-registration.Tests.ps1` pins rows for the directory it globs, so this
  suite sits in a gate and outside the guard that would notice it missing. The only figure for it anywhere
  is the prose "12" further down this file, which nothing enforces.
  (The previous text carried an ORPHANED SENTENCE FRAGMENT here - a lower-case clause beginning "the recipe
  backgrounded" spliced under a paragraph that had already ended in a full stop, still arguing about a 626
  that no line claimed any more. It was residue of an in-place edit, and it is deleted rather than repaired
  because no reader could tell which derivation it belonged to. The runtime below predates the
  `agy-curate-nudge` / `check-injected-context` move.) Previously **19 suites, 382 tests, measured 1346,49s solo** (2026-08-17,
  after the capstone added `check-ci-filter-coverage` to this half and none to fast; the anomaly hot-fix
  batch before it had added five, also all to this half). **ALWAYS MEASURE, EVEN THOUGH DERIVING IS OFTEN
  RIGHT** — and both outcomes are on record here. Deriving 364 + 13 predicted 377 when the truth was 379
  (two tests had drifted in between, unnoticed); one round later, deriving 379 + 7 predicted 386 and the
  measurement agreed exactly. The point is not that arithmetic fails, it is that a derived total inherits
  every change since the last measurement WITHOUT SAYING SO, and you cannot tell the two cases apart
  without running it.
  NOT on any git hook; it is **well past the 600s foreground tool cap** — 653,5s, 761,28s, 819,2s, 1300,19s,
  1274,72s, 1386,48s, 1437,60s, 1439,52s, 1476,67s, 1402,44s, 1352,36s, now 1346,49s —
  and must be BACKGROUNDED by an agent, blocked on by reading its own `Tests completed` line, never by
  watching a process count. **A backgrounded run can also be STOPPED before it finishes** (one was, at 9
  of 13 suites, on 2026-08-06): a log with no `Tests Passed:` line is an ABORTED run, not a passing one,
  and its zero failures mean only that nothing had failed YET.
- `just test-scripts` — every suite UNDER `scripts/tests`, which is not quite everything: it globs a
  directory, so it cannot reach `clavity-dotnet/install/clavity-install.Tests.ps1`, which the slow half
  names explicitly. Called "still every test" here until 2026-08-26 - the `justfile` copy of that same
  claim was corrected a commit earlier and this one was not.
  Since 2026-10-13 it runs through `scripts/run-pester-parallel.ps1` (one pwsh per file, 4 at once) and
  gates on approved skips (a closed tag vocabulary or `APPROVED:<tag>:` reason in the test itself) plus the
  generated per-OS inventory `scripts/tests/_skip-inventory.md`; an OS with no section there fails closed.

**The runtime target is ~120s, and it is a TARGET, not an enforceable invariant.** Do not gate anything on
it. Day-to-day variance on this machine exceeds the margin it would police: the SAME 162-test fast half
measured ~95s on 2026-08-01 and 125.6-128.5s on 2026-08-02 (a 33% swing on identical code), and the slow
half measured 1192.6s on 2026-08-01 and 469.5s / 503.6s on 2026-08-02 (a factor of 2.5). The dominant
variable is what else the machine is doing, including the driving agent's own tool calls — the same CPU
runs the tests and the agent. Two consequences, both learned the hard way:

1. **Never conclude from one sample.** Take at least two, as the sole command in their message.
2. **Never predict a partition change by SUBTRACTION.** Moving the 78.4s `agy-consult-guard` suite out of
   the fast half was predicted (twice, independently) to land it at ~113s. It measured ~127s. Whichever
   suite runs first absorbs pwsh + Pester cold-start for the whole batch, so removing a suite does not
   remove its share of that cost — it redistributes it. Measure the recipe after the move, every time.

**Neither recipe is wired to `lefthook.yml`, deliberately.** The full suite used to run on pre-push and
was removed because git opens the SSH connection before the hook and the idle time made GitHub hang up
mid-push (`lefthook.yml:11-18`). This split exists to solve the 600s *foreground tool cap* an agent hits,
which is a justfile concern only.

**Every test remains reachable from some recipe. The invariant is STRUCTURAL, not numeric:** every
`*.Tests.ps1` in this directory appears in exactly one of the two halves. The oracle is

```bash
diff <(ls scripts/tests/*.Tests.ps1 | xargs -n1 basename | sort) \
     <(grep -oE "scripts/tests/[A-Za-z0-9._-]+\.Tests\.ps1" justfile | xargs -n1 basename | sort -u)
```

which exits 0 when clean and names the orphan when a suite is unreachable. **Do not pin a test COUNT as
the invariant** — 358 was pinned once and was wrong by the next task, because every milestone that adds a
test raises it. **The count today is not written here on purpose, as of 2026-08-27.** Read it off the
`## Measured runtimes` table - that table is the only enforced oracle in this file, and joining it against
the two recipes is a mechanical step anyone can repeat.

This sentence used to name one. It said fast **407** and slow **626** and then derived
`407 + 626 = 1033` - the exact arithmetic the paragraph immediately above forbids - while the two bullets
at the top of this file said 412 and 644. So all three of the old numbers were wrong, and they were wrong
in a sentence whose own subject is numbers going stale.

🔴 **AND SO WAS ITS REPLACEMENT - RECURRENCE SIX, ON 2026-08-28.** The correction written on 2026-08-27
named a fresh aggregate here in the present tense. One day later the capstone rounds added roughly two
dozen tests across two suites, and it was stale again - in the same sentence that had just finished
explaining why aggregates go stale, and four lines above the paragraph declaring the aggregate DELETED
rather than re-measured. The file contradicted itself.

**So the figures are gone rather than corrected, which is what the paragraph below already decided and
what this sentence failed to obey.** Anyone who wants the current numbers computes them from the
`## Measured runtimes` table, which IS enforced per-row by `test-suite-registration.Tests.ps1`. Do not
write the answer back here: a number nothing enforces, in a document about numbers nothing enforces, has
now decayed six recorded times. **Correcting it is the mistake. Deleting it is the fix.**

The four notes below record this same decay in 2026-08-06, twice on 2026-08-16, and again on 2026-08-24,
each time predicting the next recurrence. It recurred a FIFTH time. A number that decays through five
recorded corrections is not a fact that keeps going stale, it is the wrong thing to write down: the
per-row figures are enforced by `test-suite-registration.Tests.ps1` and the aggregate is not, so the
aggregate is deleted rather than re-measured. Nothing downstream reads it.
🔴 **And it decayed a THIRD time, within hours, exactly as the paragraph below predicts.** The
figures were 399/1025 for two commits because they were computed by ARITHMETIC before `ba4fa4f` added
one test to `agy-autotrain-installer` - a FAST suite. The count guard caught the per-row drift (its row
still said 7) and redded; the aggregate prose here is outside what that guard checks, so it went stale
in the same commit that fixed the row. **Add a test, and THREE numbers here move: the half, the total,
and the sum. Only the per-row one is enforced.**
🔴 **This sentence decayed AGAIN.** It was corrected on 2026-08-16 for exactly this reason and went
stale once more when two suites changed halves on 2026-08-24. The count guard in
`test-suite-registration.Tests.ps1` pins the PER-ROW numbers but not this prose, so it will keep
decaying unless whoever moves a suite edits here too. It is a
fact, not a contract, and it was 358 / 363 / 368 / 372 earlier — and this very sentence said
"fast 177 and slow 238" until 2026-08-06, having decayed through five intervening entries below that each
recorded a new number without updating it. **It was updated in place on 2026-08-16 for exactly that
reason** — both halves were re-measured that day and this sentence is where the previous decay was
recorded, so leaving it would have repeated the failure it documents.

🔴 **AND THE FIRST 2026-08-16 EDIT GOT THE FAST NUMBER WRONG, WHICH IS THE LESSON.** It marked fast as
"328 (STALE), stale by a known amount" — reasoning that the hot-fix batch added four rows and no suites,
so the figure was "off by four" and would be 332. **Measured hours later: 605.** The 328 was not four
stale, it was **277** stale, having decayed since 2026-08-06 through changes that had nothing to do with
that batch. **Estimating the size of a drift you have not measured is the same error as quoting the
decayed number** — it manufactures false precision about an unknown. If you have not measured it, say
only that it is stale.

**Since 2026-08-06 the structural invariant is ENFORCED, not just documented.**
`scripts/tests/test-suite-registration.Tests.ps1` runs that `diff` as a test: every suite on disk is in
exactly one half, no recipe names a file that is gone, and no suite sits in both. Before that it was a
command in this file that nothing invoked — and `just test-scripts` globs the directory, so an
unregistered suite ran there and reported green while appearing in NEITHER gate anyone uses.

Fast was re-measured five times on 2026-08-03, every time by running the recipe: **166 / 143,9s** when
`agy-curate-nudge.Tests.ps1` was added at 4 tests, **169 / 145,3s** after capstone round 1 added 3 more,
then **171 / 132,3s** after capstone round 2 added 2 more, and **173 passed / 0 failed in 145,9s**
after capstone round 3 added 2 more. A fifth run, after the cost-clause work added 2 tests to
`agy-after-reminder`, measured **175 passed / 0 failed in 150,6s**. A sixth, after
`plugin-hooks-payload.Tests.ps1` was added as a NEW 15th fast suite at 2 tests, measured
**177 passed / 0 failed in 124,6s** — note the run got FASTER while gaining a suite, which is the
run-order/cold-start effect this file warns about, not a speed-up.

Slow WAS re-measured on 2026-08-03, at the same time, as the sole command on the machine:
**238 passed / 0 failed in 653,5s**. Note what that number exposes — the previously recorded slow
count was **210**, and the cost-clause work added only 6 tests to that half. The other ~22 arrived
from intervening epics that never re-measured this half. **A count in this file decays silently
whenever a suite in the OTHER half is edited; treat any figure here as stale until you re-run the
recipe.** Do not reconcile a surprise like that by arithmetic — the measurement is the fact.

**2026-08-04 — the AGY-ANOMALIES capture-gap change.** Four NEW fast suites landed together
(`plugin-hooks-registration`, `agy-anomaly-capture-reminder`, `agy-anomaly-dispatch-reminder`,
`agy-anomaly-model-notice`), and `check-seed-artifacts-synced` gained 3 tests. Fast went 15 suites / 177
tests to **19 suites / 234 tests**, measured **251,8s then 244,0s** — the first two-sample fast entry in
this file. Slow was measured in the same pass, backgrounded and alone: **238 passed / 0 failed in
761,28s**, its test count unchanged at 238 while its time rose from 653,5s.

**2026-08-04 (later) — the AGY-ANOMALIES contract stamp.** One NEW fast suite
(`agy-anomaly-contract-stamp`, 14 tests) covering the stamp across all three model-addressed hooks and
BOTH drivers, plus **+1 test in `agy-anomaly-model-notice`** pinning its triage directive WHOLE (it was
the only one of the three whose message text was asserted NOWHERE; a mutation proved the pre-existing
bookend assertions all PASSED against a gutted directive). Fast went 19 suites / 234 tests to **20 suites / 249 tests**, measured **231,18s then 220,0s** — faster
than either prior sample despite +14 tests, which is the run-order swing this file already warns about and
NOT evidence the new suite is free. Slow was not re-run in this pass; its 238 / 761,28s entry above is
therefore the newest slow figure and is now one change stale.

**2026-08-04 (later still) — the discipline-reaching recorder.** One NEW fast suite
(`agy-discipline-reaching`, 16 tests). Fast went 20 suites / 249 tests to **21 suites / 265 tests**,
measured **279,58s**. At 69,1s the new suite is now the SECOND-largest in the fast half after
`check-seed-artifacts-synced`; each of its cases spawns a bash hook against a synthetic transcript, so the
cost is real rather than cold-start. It is still fast-half by measurement, but the fast half is now the
first place to look if that recipe starts straddling a cap again.
**↳ SUPERSEDED as of 2026-08-05: that suite is now 15,2s and FIFTH, because `6b87f1f` moved the transcript
scan out of the hook. The paragraph above is kept as the record of what was true when it was written.**

**2026-08-04 (last) — the reaching REPORT (the consumer).** One NEW fast suite
(`discipline-reaching-report`, 11 tests, 8,1s - it invokes a PowerShell script rather than spawning bash
hooks, which is why it is an order of magnitude cheaper than the recorder suite next to it). Fast went
21 suites / 265 tests to **22 suites / 276 tests**, measured **290,53s**.

**2026-08-04 (final) — the scripts/README inventory guard.** One NEW fast suite
(`scripts-readme-inventory`, 3 tests, 4,2s). Fast went 22 suites / 276 tests to **23 suites / 279 tests**,
measured **346,4s**. Added because `scripts/README.md` is an inventory index
(`check-user-facing-docs.ps1:62` names it as one) and nothing verified it was complete — it drifted the
same day, when a new script was added and the index was not updated.

**2026-08-05 — the recorder moves to SessionStart.** NO new suite; the fast half stays **23 suites**. Three
existing suites grew: `discipline-reaching-report` 11 → 22, `plugin-hooks-registration` 18 → 22, and
`agy-discipline-reaching` 13 → 16. Fast went 279 recorded tests to **294 tests**, measured **520,16s then
292,09s**.

🔴 **THAT 1,78x SPREAD IS THE MOST USEFUL NUMBER IN THIS ENTRY, and it is on IDENTICAL code** — same
commit, same machine, back-to-back, 294/294 green both times. It is hard evidence for the rule this file
already states: day-to-day variance here exceeds any margin a time-based partition rule could police. The
first sample was taken immediately after a long editing session and the second was not; that is a
plausible cause (cold cache, or an antivirus pass over freshly-written files) and it is NOT measured, so
do not repeat it as fact. **The operational lesson: one sample of this recipe is not a measurement. Two
disagreeing samples are.** A single slow reading is not evidence of a regression - it very nearly sent a
reader hunting one here.

**2026-08-05 (later) — the AGY-CAPSTONE folds.** Still **23 suites**; no suite added. The capstone put
**9 more tests** into `discipline-reaching-report` (22 -> 31) across three fold commits. Fast went 294 to
**303 tests**, measured **366,46s** — a third sample of this recipe, and it lands between the two taken
earlier the same day (520,16s and 292,09s) on code that differed by nine tests. **Three samples now
bracket 292-520s. Treat any single figure from this recipe as an anecdote.**

**2026-08-05/06 — the pre-release defect sweep (the `.no-agy` repo-root walk).** TWO new fast suites:
`agy-drive-session-reset` (6 tests — the only hook in the agy set that DELETES rather than prints, and it
had never had a suite) and `test-suite-registration` (4 tests). Six existing suites grew, four of them in
the slow half. Fast went 23 suites / 303 tests to **25 suites / 327 tests**; slow stays **13 suites** and
went 238 to **257 tests**.

Fast measured **429,46s solo**, then **665,4s** on a second sample — but read the next paragraph before
comparing them.

🔴 **THE SECOND FAST SAMPLE IS CONTENDED AND IS NOT COMPARABLE TO THE FIRST.** It was launched while
`test-scripts-slow` was still running on the same machine, which is precisely the dominant variable this
file warns about, and it is a measurement error rather than a finding. It is recorded instead of discarded
because of what it shows: **under contention the FAST half took 665,4s and blew the 600s foreground tool
cap**, getting moved to the background by the harness. The fast half is the agent inner-loop recipe; it is
supposed to be the one that never straddles the cap. It does not straddle it solo — 429,46s — but it has
no headroom left for a machine that is doing anything else. **Do not run the two halves concurrently, and
treat the fast half as cap-adjacent, not cap-safe.**

🔴 **2026-08-06 (count correction) — THE FAST COUNT IS 328, AND THIS FILE SAID 327 FOR THREE COMMITS.**
Re-measured by running the recipe: **328 passed / 0 failed**, and the per-suite breakdown of that same run
sums to 328 independently. The 327 above was **not a miscount — it was true when written and then
decayed in 40 minutes**: `c58056a` (01:49) re-measured the partition after the defect sweep and correctly
recorded 327; `413c617` (02:29) added a third test to `plugin-hooks-payload.Tests.ps1` — *"gates every
repo-root walk on one stat, and stops at the UNC volume root"* — and did not re-measure this file. The
suite's row said `2 tests`; it has three. **That is the third row in this file to decay exactly this way**
(`agy-discipline-reaching`, `abort-drain`, now `plugin-hooks-payload`), and the first where the total and
the row were wrong *consistently*, which is the dangerous shape: adding the rows up reproduces the wrong
total and reads as corroboration. This file already forbids that arithmetic — **"both measured, not added
up"** — and this is why.

**How it surfaced is the reusable part:** a plan pinned 328 from its own measurement, this file said 327,
and the disagreement sat unresolved as a known-open question rather than being measured. Resolving it cost
one recipe run. **Two artifacts disagreeing about a measured number is not a tie — it is an unrun
measurement.**

**A fourth data point for the contention rule, and the most extreme yet: 737,5s.** That run was launched
backgrounded while the driving agent kept working — greps, `git commit` with lefthook, file edits — on the
same machine. Nothing else was running; no slow half. **1,72x the 429,46s solo figure, from the agent's own
tool calls alone**, and 137s past the 600s foreground cap. The file already warns that the driving agent's
own work is part of the dominant variable; this measures it. It is **not** comparable to any solo sample
and must not be read as a regression. Operationally: if you need the fast half's *time*, run it as the sole
command; if you only need its *count*, background it and keep working — the count is unaffected.

**And a SECOND solo sample the same day: 254,74s** — same commit range, same machine, deliberately run with
the driver idle, 328/328 green. **That is 1,69x apart from the 429,46s figure recorded above, and both are
"solo".** Three samples now bracket this recipe at **255 / 429 / 738s**. Two consequences:

- **The "cap-adjacent, not cap-safe" reading rests on the 429,46s sample, and 254,74s does not support it.**
  Do not treat either as the recipe's time. The honest statement is that the fast half runs somewhere in the
  250-430s band when nothing else is competing, and blows the 600s cap when something is.
- It is the same lesson this file already states twice (a 1,78x spread on identical code, and
  "one sample of this recipe is not a measurement"), now confirmed a third time. **Stop quoting a single
  figure from this file as if it were the runtime.**

🔴 **`agy-discipline-reaching`'s ROW HAD BEEN WRONG IN BOTH COLUMNS AND NOTHING CAUGHT IT.** The count said
16 while the suite really held 13, and the time said 69,1s while it really ran in ~15s. The figures were
right when written (`d2b8649`); then `6b87f1f` and `872498f` each changed the suite without re-measuring.
The count is only correct today by coincidence - this change added exactly the three tests the row had
been over-claiming. **A file whose job is to be the measured oracle carried a wrong number for two
commits, and the spec and plan for this epic both inherited it.** Nothing enforces this table; re-measuring
after touching a suite is a discipline, not a gate.

Two things that pass are worth recording, because both are the kind of number this file exists to stop
people guessing at:

- **`check-seed-artifacts-synced` is now the largest suite in the fast half at 77,2s.** Its 3 new tests
  each invoke the whole gate, so it absorbed ~21s. It is still fast-half by measurement, but it is the
  first candidate if that half ever needs trimming.
- **The `_partition.md` update was deliberately deferred until every suite had landed.** Registering three
  suites and then measuring, when a fourth was known to be coming, would have written a figure that the
  very next commit falsified — which is precisely how the counts here decayed before.

If you move a file between halves, re-measure BOTH halves and update this file; do not edit it from
memory, and do not compute the new number by subtraction (see above).

**THE SUITE COUNT IS A COUNT TOO — and it decayed silently for longer than the test count did.** On
2026-08-03 this file claimed 13 fast and 12 slow suites while the recipes actually listed 15 and 13.
It went wrong the way the rest of this file warns about: someone adding a suite **incremented the
printed number instead of counting the recipe**, and the error then survived every later edit because
each subsequent editor incremented the already-wrong figure in turn. Do not add one. Count:

```bash
for r in fast slow; do
  printf '%s %s\n' "$r" "$(sed -n "/^test-scripts-$r:/,/^$/p" justfile \
    | grep -oE 'scripts/tests/[A-Za-z0-9._-]+\.Tests\.ps1' | sort -u | wc -l)"
done
```

The `## Measured runtimes` table below is also NOT self-maintaining: `agy-inbox-snapshot.Tests.ps1`
was in `test-scripts-slow` and absent from the table entirely. To find that class of omission,
diff the recipe membership against the table rather than reading down it.

**2026-08-11 — the Stage 2 fix batch.** ONE new fast suite: `check-cheatsheet-budget` (6 tests), the
enforcement half of the driver-cheatsheet budget. Fast went 27 suites / 548 tests to **28 suites /
554 tests**, measured **410,05s**.

**2026-08-12 — that suite DOUBLED, 21,7s -> 43,1s, on a capstone fix.** No test was added; the row count
is still 6. A capstone round defeated the default-pinning assertion twice (once through a `#` comment,
then through a `<#  #>` block comment), so it was rewritten to stop matching source text and instead
INVOKE the script at the byte boundary. That replaced an in-memory string match with two more `pwsh`
spawns - the suite went from 5 to 7 - and process cold-start is what the extra ~21s buys.

🔴 **The correctness of that guard is not in question; the accounting is the point.** The peer flagged the
cost and called it "massive"; the driver dismissed it and estimated "+2-4s" from an assumed 1-2s per cold
start. **Measured solo, it is +21,4s - the peer was closer.** A guard that runs the real thing costs real
process time, and a suite half this file already describes as sitting near a 600s cap has that much less
headroom. Recorded here rather than absorbed silently, because absorbing it silently is exactly the decay
this file exists to catch.

🔴 **THE DRIVING AGENT AND THIS SUITE SHARE ONE CPU. Driver activity during a run is contention BY
CONSTRUCTION, not bad luck.** The agent's harness process, every tool subprocess it spawns (`pwsh`,
`python3`, `rg`, `git`), and the lefthook/rtk hooks that fire on each command all compete with the suite
for the same cores. This is the mechanism behind every "contended" figure in this file, and it is
structural — there is no configuration in which an agent works during a run and does not slow it down.

**Measured 2026-08-11, same commit, same 554 tests, minutes apart: 913,08s with the driver working
(`python3` edits, `rg`/`awk` greps, `wc`, file writes) against 410,05s with the driver idle — 2,23x**, and
the working sample sat 313s past the 600s foreground cap. Caveat on all five samples: **machine load has
never actually been instrumented for any figure in this file.** "Solo" has only ever meant "the driver
believed nothing else was running," so treat the ratio as the expected size of the effect, not as a
controlled measurement.

Recorded for the near-miss it produced: the 913,08s figure was about to be written into the summary line
above as if it were solo, which would have made it the fourth decayed number in a file that documents its
own decay three times. **Two samples disagreeing is not a tie — it is an unrun measurement**, the same
lesson this file already draws from the 327/328 count dispute. Operationally: if you need this recipe's
*time*, run it as the sole command and stay idle; if you only need its *count*, background it and keep
working — the count is unaffected.

**2026-08-16 — the anomaly hot-fix batch moved the slow half by 59%.** Slow went **13 suites / 257 tests /
819,2s** to **18 suites / 364 tests / 1274,72s**, backgrounded and blocked on its own `Tests completed`
line (it now exceeds the foreground cap by more than a factor of two). Five suites joined, all deliberately
routed to SLOW and none to fast: `agy-shield-lib` (34 tests, ~409s on its own), `agy-mark` (26),
`check-cheatsheet-parity` (16, ~136s), `generate-cheatsheet-literals` (12, ~42s) and the previously
ungated `clavity-install` (12). **Four of those five are that batch's new suites; the fifth is an orphan
that ran in no gate at all** — ROADMAP 14b.

🔴 **The routing was a decision, argued once the wrong way and re-affirmed.** `generate-cheatsheet-literals`
is a pure file transform and genuinely quick, and a first draft put it in FAST on that basis. Speed is not
the binding constraint: the fast half is the agent inner-loop recipe and this file already calls it
**cap-adjacent, not cap-safe**. The slow half is backgrounded and already past the cap, so it absorbs new
work at no cost to the loop.

✅ **The fast half WAS re-measured, a few hours later in the same session: 29 suites, 605 tests, 461,95s,
0 failed.** The recorded 328 had decayed by **277**, not by the four this batch added — see the correction
in the count paragraph above.

🔴 **THE RECIPES NOW PASS `-NoProfile` THEMSELVES - this is no longer something to remember.** The recipe USED to invoke plain `pwsh`, which
loads the operator's PowerShell profile. MEASURED 2026-08-16 on this machine: a profile hook around
`Push-Location` raised `The variable '$Script:CPPrevLocationAction' cannot be retrieved because it has
not been set` (`claude-profile-init.ps1:323`), reddening **5 rows in `release-lib.Tests.ps1`** that pass
23/0 in isolation. Two-way control: with the profile it fails, with `-NoProfile` the identical list is
**605/0**. **This is an operator-environment artifact, not a repo defect, and it cannot occur in CI** -
but it cost three wrong bisections here, because every probe used `-NoProfile` while the recipe did not.
**When a suite fails only inside the recipe, check whether your probe and the recipe load the same
profile before hunting cross-suite contamination.**

✅ **CLOSED 2026-08-17 - and the gap between the diagnosis and the fix is the lesson.** The 2026-08-16
discovery produced THIS NOTE and nothing else: it told the operator to type `-NoProfile`, and changed no invocation.
**A rule with no implementation is worse than no rule** - it reads as handled. Twenty-four hours later the same
fault blocked a push through `lefthook`'s `check-versions-all` job, and cost THREE more wrong hypotheses (a
`$PSDefaultParameterValues` entry, an imported module, a profile-defined wrapper) before a `grep -rn CPPrevLocationAction`
found this very paragraph in one command. The note predicted the exact trap it then failed to prevent.

**22 invocations across `lefthook.yml` and `justfile` now carry `-NoProfile`** (3 pre-push gates, the three `test-scripts*`
recipes, and every other `pwsh` call in both files). Prose mentions of `pwsh -File` were deliberately left alone.
**The prior ruling - 'an operator-environment artifact, not a repo defect' - was right about the CAUSE and wrong about
the REMEDY:** the artifact is external, but a runner that inherits an arbitrary operator profile is a repo defect, and
hermetic invocation is the repo's job. ⚠ **`.worktrees/python-gate/` has its own `justfile` and `lefthook.yml` and was
NOT touched** - it is a separate branch with parked work; it needs the same fix on its own terms.

## Measured runtimes

These are per-file numbers taken in one sweep and are INDICATIVE ONLY — the section above explains why a
per-file time is not a stable quantity and is not used as the partition rule. `agy-consult-guard` was
measured separately (2026-08-02) in isolation, as the sole command on a quiet machine.

**2026-08-24 - two suites MOVED from fast to slow, on a measurement.** The AGY-TEST-AUDIT gap closure
added tests to four fast suites, and the fast half was then measured BACKGROUNDED on an idle CPU as ONE
batch at **576,0s against the 600s foreground tool cap** - about 4% headroom, on the recipe that had
already blown that cap once at 665,4s under contention. The closure itself accounts for only ~38s of
that (`agy-curate-nudge` +31s, `plugin-hooks-payload` +4,5s, `drain-lib` +0,8s, the new
`agy-autotrain-installer` +1,3s); the half was already near 538s before it.

Moved: **`agy-curate-nudge`** (48,1s - the suite this work grew) and **`check-injected-context`**
(91,5s - the single largest in the half).

🔴 **THAT PROJECTION WAS WRONG, AND THE MEASUREMENT IS THE POINT OF THIS NOTE.** It predicted
"roughly 435s" and was never run. MEASURED afterwards, backgrounded on an idle CPU, 28 suites as one
batch, THREE consecutive runs: **588,6s / 554,1s / 496,5s** - 462 tests, 0 failed every time.
Mean **546s**, spread **92s (17%)**, trending down across the three, which is the usual warming.

Read it against the 600s foreground cap by the WORST case, not the mean or the warm figure: the cap
bites on a slow run, and the slowest idle sample leaves **11,4s of headroom (1,9%)**. The half is
cap-ADJACENT on this evidence, as it was before the move.

🔴 **A retraction, recorded because the mistake is instructive.** On the strength of the FIRST
sample alone (588,6s) this note briefly claimed the rebalance had made the half WORSE than the 576,0s
measured before it. That claim was not supportable: 576,0s is itself a SINGLE sample, and it sits
comfortably inside the 496-589s range these three runs describe. **One sample cannot be compared to one
sample across a 17% spread.** Whether the move helped, hurt, or did nothing is not resolved by this
data, and saying otherwise repeated - in the act of correcting it - the same derive-rather-than-measure
error the projection made.

**2026-08-25 - a SECOND move, on the owner's ruling, because one move was not enough.** Three more
suites left the fast half: `check-curate-in-progress` (69,5s), `assertion-strength-reminder` (54,9s) and
`check-cheatsheet-budget` (43,1s) - 167,5s by the recorded rows. MEASURED afterwards, backgrounded, 25 suites as one
batch, two consecutive runs: **468,0s then 418,5s** - 400 tests, 0 failed both times.

🔴 **Take 418,5s, and discard 468,0s: run 1 was CONTAMINATED BY THE AGENT.** The orchestrator wrote a
file in the first minutes of that run instead of going idle immediately, and the 49,5s gap between the
two runs is that work. The rule this cost: **a measurement run needs a settle margin at the START, and
the agent must be idle before the clock matters** - launching backgrounded is not the same as being
idle, because preparing the next piece of work is still work. (owner, 2026-08-25)

So the half sat near **420s against the 600s cap** on that pair - roughly 30% headroom, against 1,9% at
the worst of the pre-move samples. That was the first figure in this saga measured rather than predicted.
🔴 **THAT HEADROOM IS GONE - read this paragraph as HISTORY, not as the current state.** The
same half re-measured at **493-550s** seven tests later; see the 2026-08-25 (later) entry below. This
sentence stood in the PRESENT TENSE for one commit after the number that falsified it landed 26 lines
away, which is the whole shape of an incomplete fold: both halves locally correct, the contradiction
visible only from outside the paragraph.

🔴 **`check-seed-artifacts-synced` (71,9s) STAYED, and it is the largest suite in the half.** It was
the obvious thing to move on runtime alone. It is a required gate for any byte-identical-pair change -
the standing project rule names it explicitly alongside `plugin-hooks-payload` - so it earns its place
in the inner loop on COVERAGE, not on cost. Partition by what a change needs caught early, then by
seconds; ordering those the other way is how a fast half stops being worth running.

Subtracting 139,6s of moved suites from 576,0s and adding ~21s for the count guard predicts ~457s. Even
the fastest run is 40s above that, and the slowest 131s above. The arithmetic is not the recipe: this
file says so under "Batching is not a saving" and in the derived-total warning above, and the projection
was written as if neither applied. **A projected partition figure is not a measurement: run the half,
more than once, and quote the range.**

Two things about this move are worth keeping. First, the decision was made on the MEASURED batch figure,
not on the sum of the per-file rows - those sum to 531,1s, and the section above explains why a derived
total is not the recipe's runtime. Second, the growth was mostly NOT the new tests: attributing it to
them and moving only those would have left the half at 528s and solved nothing.

**2026-08-25 (later) - the half RE-MEASURED clean, and the headroom the move bought is already gone.**
Two consecutive backgrounded runs, 25 suites, 407 tests, 0 failed both times: **550,4s then 492,9s**.
The 57,5s spread between them is cold module load, so **492,9s is the warm figure and 493-550s is the
range**. This is the first sample in this file taken under a protocol that actually enforces idleness: a
240s lead-in before the clock starts, and the orchestrator made no tool call from launch to completion.

🔴 **THE BACKGROUND LOAD WAS NOT CONTROLLED, AND ON THIS BOX IT CANNOT BE - "idle" in this file
has never meant an idle MACHINE.** MEASURED 2026-08-25 over a 30s window with no subagent arms and no
orchestrator work in flight: an unidentifiable elevated process at **99% of one core** (running since
2026-08-20, its path and command line unreadable at normal integrity), the agent host at **111%**, the
peer tool at **36%**, a profiler at **11%** - roughly **2,6 of 4 cores gone before any suite starts**,
with `\Processor(_Total)\% Processor Time` reading 80,4 / 94 / 100.
⚠ **2,6 cores is a FLOOR, not the total: that control silently omitted the antivirus.**
`Get-Process`/`Win32_Process` report `MsMpEng` at **0,00 CPU-seconds** - byte-identical to a process that
is not running - while `Get-Counter '\Process(MsMpEng)\% Processor Time'` reads it at **3,88-5,43% of a
core** with real-time protection ON. The control that proves the method rather than the machine: the same
counter reads the agent host at 96-98%, matching its `Get-Process` figure.
**So every runtime in this file, this entry included, is a figure against that floor.** Do not compare one
to a number from a different machine, and never certify "the machine was quiet" from a census that has no
control showing it can SEE a known-busy process.

🔴 **AT 550,4s COLD THE FAST HALF IS BACK TO 92% OF THE 600s CAP.** The second move above
was measured at 418,5s / 400 tests and read as "roughly 30% headroom". Seven tests later the same half
measures 74s slower. Two readings are available and this file does not have the evidence to choose
between them: the seven new tests are unusually expensive (the gap closure added a whole new suite,
`agy-autotrain-installer`, plus rows to `drain-lib` and `test-suite-registration`), or the 418,5s sample
was itself optimistic. 🔴 **What is NOT available is the reading that the half is comfortable
- both samples agree it is not.** A third move needs a per-suite census first, since the last two were
decided on batch figures and the half grew back both times.

🔴 **THE MEASUREMENT PROTOCOL IS NOW THE FINDING, NOT A FOOTNOTE.** Three attempts were
DISCARDED before this one: one where the orchestrator kept working through the run, one that ran
concurrently with a stale measurement left over from the previous session, and one whose lead-in was
eaten by the orchestrator's own diagnostic tool calls while it hunted for that stale process. Each looked
like a valid run while it was happening. The protocol that finally worked: **kill every other Pester-shaped
process first and VERIFY none remain, launch backgrounded, then issue no tool call at all until the
completion notification.** A settle margin in the script does not help if the agent spends it working.
(owner caught all three, 2026-08-25)

```
abort-drain.Tests.ps1                            72,9s   13 tests   <- SLOW, re-measured 2026-08-06. The
                                                                      row said 261,3s: a 3,6x over-claim on
                                                                      an UNCHANGED suite. Nothing edited it;
                                                                      the old figure simply decayed. This is
                                                                      the same failure as agy-discipline-
                                                                      reaching's below, in the other half.
agy-consult-guard.Tests.ps1                     134,4s   104 tests   <- 83 -> 104 2026-10-27 (ROADMAP 85, 87, 90, 91: CLI backgrounded rows, the unfinished-sentinel context, symlinked hooks, the 120000 boundary; time not re-measured); SLOW, moved 2026-08-02; re-measured; 44 -> 46 2026-10-06 (Branch 20: +2 case-insensitive anchor rows), time not re-measured; 46 -> 47 2026-10-06 (Branch 20 capstone R1: +1 bash 3.2 fallback row), time not re-measured; 47 -> 59 2026-10-06 (Branch 20 capstone R3+R4: +12 missing-jq classification rows), time not re-measured; 59 -> 72 2026-10-12 (section 78, Task 1: +13 inconclusive-return rows), time NOT re-measured; 72 -> 74 2026-10-12 (section 70: +2 rows), time NOT re-measured; 74 -> 78 2026-10-12 (section 70: +4 rows), time NOT re-measured; 78 -> 80 2026-10-12 (section 70: +2 rows), time NOT re-measured; 80 -> 83 2026-10-12 (Branch H test-audit: +3 gitmeta config/exclude rows), time NOT re-measured
                                                                      2026-08-06 (+2 tests: the cross-driver
                                                                      byte-identity check now covers lib.sh
                                                                      too, and the deliberate .no-agy
                                                                      omission is pinned). Now the LARGEST
                                                                      suite in the slow half, past docs-audit.
                                                                      COUNT 11 -> 44 on 2026-08-31: the row
                                                                      had decayed by 33 across the
                                                                      review-only envelope epic and was
                                                                      RED at HEAD before this commit
                                                                      touched anything. The TIME was NOT
                                                                      re-measured - a count is a claim the
                                                                      registration oracle can settle, a
                                                                      time is not.
accept-drain.Tests.ps1                           42,4s   10 tests   <- SLOW, re-measured 2026-08-06
advance-release-channel.Tests.ps1                68,3s  10 tests   <- SLOW, NEW 2026-10-02 (Branch 17, ROADMAP section 61; one run, box load uncontrolled; +2 rows at the test audit, time NOT re-measured)
agy-after-reminder.Tests.ps1                      9,7s   19 tests   <- COUNT 2026-08-06 (+4: root-walk
                                                                      silence + control, jq and no-jq).
                                                                      TIME is the 2026-08-05 solo figure.
                                                                      14 -> 19 2026-10-06 (Branch 20 test-audit R2
                                                                      DH1/DH1b: +5 no-jq .md boundary rows).
agy-anomaly-reminder.Tests.ps1                   26,8s   40 tests   <- SLOW, re-measured 2026-08-06 (+4); 37 -> 39 2026-10-07 (Branch 21 Task 4: the jq-fallback cwd row + the oldest-date field row), 39 -> 40 2026-11-06 (the host-repo tracker wording row), time not re-measured
agy-anomaly-capture-reminder.Tests.ps1            8,4s   26 tests   <- COUNT 2026-08-06 (+4)
agy-anomaly-dispatch-reminder.Tests.ps1          12,7s   23 tests   <- 22 -> 23 2026-10-08 (Branch 21 Task 10: +1 empty-PATH stderr row, s59); COUNT 2026-08-06 (+4)
agy-anomaly-model-notice.Tests.ps1               16,7s   12 tests   <- 11 -> 12 2026-10-08 (Branch 21 Task 10: +1 empty-PATH stderr row, s59); COUNT 2026-08-06 (+2)
agy-drive-session-reset.Tests.ps1                   ?    6 tests   <- FAST, NEW 2026-08-06. NO SOLO TIME
                                                                      YET: its only sweep was the contended
                                                                      one (42,0s there, inflated ~1,55x by
                                                                      the concurrent slow half). Measured
                                                                      26,4s alone as a single suite, which
                                                                      is a different mode again. Re-measure
                                                                      in the next solo fast sweep rather
                                                                      than copying either figure.
test-suite-registration.Tests.ps1                21,9s    9 tests   <- FAST. MEASURED 2026-08-24 WARM on an
                                                                      COUNT 8 -> 9 on 2026-08-31: the
                                                                      self-guarding row (0b) that pins
                                                                      CI naming this very suite. NOTE
                                                                      THIS SUITE COUNTS ITSELF - adding
                                                                      the row made its own count-guard
                                                                      red until this figure moved, which
                                                                      is the mechanism working, not a
                                                                      defect. TIME not re-measured.
  idle CPU (cold 34,5s); the time field was `?` until then. The single count-guard It is 20,9s of that
  21,9s - about 95% - because it spawns a child pwsh and runs Pester DISCOVERY over every tracked
  suite (49 when measured; 53 on 2026-09-01 - the population is EVERY TRACKED SUITE IN THE REPOSITORY,
  which is 52 under scripts/tests PLUS clavity-dotnet/install/clavity-install.Tests.ps1; the COUNT
  is checked mechanically by this very suite, so trust that, not this sentence).
  🔴 The previous note here read "0,7s in the contended sweep... does no I/O beyond reading justfile,
  so it is genuinely near-free". All three clauses were false once the count guard landed, and the guard
  this fold added checks the NUMBER in a row, never its prose - so nothing caught it.
agy-anomaly-contract-stamp.Tests.ps1              5,5s   14 tests   <- FAST, re-measured 2026-08-05
check-licensing-consistent.Tests.ps1                 ?    54 tests   <- FAST, NEW 2026-11-19. NO SOLO TIME
test-count-lib.Tests.ps1                          17,4s  112 tests   <- FAST, NEW 2026-11-20 (test-count badge, tasks 1-2). Pester's own
                                                                      duration, solo, two runs 18,1s then 17,4s (warm figure named); background
                                                                      load was NOT controlled.
test-count-wiring.Tests.ps1                       5,7s  137 tests   <- FAST, NEW 2026-11-20 (test-count badge, task 3). Pester's own
                                                                      duration, solo, two runs 5,7s then 6,7s; background load was NOT controlled.
agy-discipline-reaching.Tests.ps1                15,2s   28 tests   <- FAST. The row said 69,1s and it had
                                                                      been WRONG since 6b87f1f split capture
                                                                      from analysis: that figure was measured
                                                                      while the hook still scanned the
                                                                      transcript inline. Its COUNT was stale
                                                                      too - 13 real against 16 recorded -
                                                                      until this change happened to land on
                                                                      16. Two commits changed the suite and
                                                                      neither re-measured. Re-measured
                                                                      2026-08-05.
discipline-reaching-report.Tests.ps1              6,2s   31 tests   <- FAST. Was 8,1s / 11 tests before the
                                                                      SessionStart move; 22 after it; 31
                                                                      after the capstone. It invokes a
                                                                      PowerShell script rather than spawning
                                                                      bash hooks, so it TRIPLED its test
                                                                      count and still got cheaper. The 6,2s
                                                                      figure was taken at 22 tests - the 9
                                                                      capstone tests are not in it.
scripts-readme-inventory.Tests.ps1                0,1s    3 tests   <- FAST, re-measured 2026-08-05
gitignore-policy.Tests.ps1                        6,6s    4 tests   <- FAST, added 2026-09-02
scripts-strictmode.Tests.ps1                         ?    3 tests   <- FAST, added 2026-11-04. RUNTIME NOT MEASURED; in-process, reads each top-level script once.
check-skill-frontmatter.Tests.ps1                   ?   31 tests   <- FAST, added 2026-09-23; REWRITTEN 2026-09-24 for the yq-based lint (34 -> 25 -> 26 -> 27 after capstone R1-R2: the byte-bound and hand-rolled-YAML rows went with the code they tested; -> 31 after the test audit: list/number name, frontmatter not on line 1, no trailing newline, a mikefarah-v5 version case). RUNTIME NOT MEASURED under the timing discipline; one
                                                                      contended solo run put every row at 0,3-3,4s. Each
                                                                      row builds a throwaway git repo and runs the linter
                                                                      IN-PROCESS - no child pwsh.
review-relay-lib.Tests.ps1                           ?   76 tests   <- FAST, ADDED 2026-09-28 (review-relay). COUNT 39 -> 49: the verified-fix batch (round tag, unreadable-capture refusal, UNKNOWN column, placeholder validation, S1 last-line rule, S3 dash-explanation verdict). COUNT 49 -> 50: F5, Get-RelayReadProof collapses whitespace runs on both sides before comparing the expected last line (chat-rendered spacing). COUNT 50 -> 53: H2 (a genuine turn heading needs its own label's first-occurrence or a preceding "---" blank-line separator, so a stray "## Assistant"-looking line inside a reply is content, not a boundary; a two-exchange capture regression guard), H4 (a placeholder split across lines is still caught). COUNT 53 -> 58: aisave-dev/1 marker path (Read-AiSaveCapture reads the format/nonce frontmatter and an unambiguous per-turn HTML-comment marker instead of H2 heuristics when present) - real-fixture read + Format/Tag/verdict/findings, a cross-check that the marker-path reply equals the H2-path reply of the same conversation modulo whitespace, embedded fake "## Human"/"## Assistant" headings surviving verbatim inside the reply, and two fallback-to-H2 cases (malformed nonce; valid nonce with no end marker). COUNT 58 -> 63: K1 (the review-relay tag is read only from the CURRENT exchange's Human part - bounded to the last Human turn marker/heading before the selected Assistant turn - so a chat reused across rounds no longer reports the FIRST round's tag; heading path, marker path, and a null-Tag control where only an earlier exchange carried a tag), S6 (a finding's severity word may itself be bolded inside the brackets, e.g. "[**BLOCKING**]", plus a prose control that stays uncounted). COUNT 63 -> 64: R6-1 (a separator-preceded "## Assistant" inside an AiSave reply does not cut it; the reply runs to the end of the file - R7-1 removed a dead "later Human turn" cut that could never fire). COUNT 64 -> 68 (AGY-TEST-AUDIT 2026-09-29): G1 (a finding shape inside a CLOSED code fence is not counted; a fence closes only on the same character at least as long; an unclosed fence masks nothing, fail safe), G2 accepted limit (a plain AiSave reply quoting "---" + "## Human" yields no reply, format aisave - owner ruling). COUNT 68 -> 71 (2026-09-29): the aisave-dev/1 golden capture that the bundled extension's node test pins byte for byte - marker path, whole last-exchange reply with its quoted "## Human", tag, verdict and findings by identity. COUNT 71 -> 72 (AGY-TEST-AUDIT 2026-09-29, AiSaveDev shipping): the marker path ends the reply at a turn marker of ANY [a-z]+ role (a Playground tool turn with its own VERDICT line stays out of the reply). NO SOLO TIME - NOT MEASURED. In-process library calls only.; 72 -> 74 2026-10-13 (Branch RR R1: +2 DeclaredFormat rows); 74 -> 75 2026-10-13 (Branch RR capstone R1: DeclaredFormat rows reshaped, +1 NoRoleMarkers row); 75 -> 76 2026-10-13 (Branch RR test-audit: +1 boundary row)
review-relay-scripts.Tests.ps1                      186,6s   38 tests   <- SLOW, moved 2026-09-28 (owner ruling). Measured top-level, tool-idle, twice at 2e6947bb: 200,4s and 186,6s (warm ~187s, spread ~14s; OS background load uncontrolled). Too heavy for the cap-adjacent fast half: each row starts a child pwsh.; 33 -> 34 2026-10-13 (Branch RR R1: +1 collect hint row), time NOT re-measured; 34 -> 36 2026-10-13 (Branch RR capstone R1: +2 collect rows), time NOT re-measured; 36 -> 38 2026-10-13 (Branch RR test-audit: +2 malformed-skeleton collect rows)
review-relay-install.Tests.ps1                       53,7s   14 tests   <- SLOW, ADDED 2026-09-29 (AiSaveDev shipping). Each row starts a child pwsh. Measured top-level, tool-idle, twice at 9c5ca77a: 56,3s and 53,7s (warm ~54s, spread ~3s); OS background load uncontrolled. COUNT 10 -> 11 (AGY-TEST-AUDIT 2026-09-29): a leftover dest.old that cannot be cleared refuses the swap and keeps the live install (Windows only). The time above was measured at 10 tests and NOT re-measured. [11 -> 14 2026-11-06: the default-destination rows (XDG/HOME); time not re-measured]
check-peer-reply-citations.Tests.ps1             49,2s   39 tests   <- SLOW, added 2026-09-02 (34 -> 39 on 2026-09-13, §21 citation-checker gaps: empty-quote, NUL-in-file, schema-boundary rows)
  COUNT RAISED 2026-09-02 by AGY-CAPSTONE R8, 32 -> 34, the last round. The dash pin added one commit
  earlier was itself fooled by a docstring decoy - MEASURED, it passed while certifying a broken
  runtime value - so it now counts the assignments and refuses to guess, the same answer the owner
  ruled for the linter. Two BEHAVIOURAL rows were added for the en dash and the minus sign: neutering
  either reddened ONLY the codepoint pin before, so two thirds of norm()'s folding was pinned by a
  source-text assertion and by nothing that ever ran it. The dash goes in the CITATION, so no tracked
  file needs to contain one.
  COUNT RAISED 2026-09-02 by AGY-CAPSTONE R7, 31 -> 32, and one existing row was rewritten. The three
  dash literals are now \u ESCAPES, so the checker is PURE ASCII and the corruption vector its own
  comment records is removed rather than merely detected. The pin moved with them: it evaluates the
  DASHES line with ast.literal_eval and asserts the codepoints of the VALUE, because a pin on the
  source BYTES would have gone red on exactly that improvement. The new row asserts the file contains
  no byte above 0x7F - the property the four SKILL.md files are linted for and this one was not.
  COUNT RAISED 2026-09-02 by AGY-CAPSTONE R6, 30 -> 31, and the OTHER change to this suite matters
  more than the count. Seven of its thirty rows piped stdout to Out-Null and asserted only exit 0;
  MEASURED, they all stayed GREEN against a checker replaced by nothing but sys.exit(0). Every
  success path now also asserts the summary line, and the same mutant reddens 30 of 30. The new row
  pins a class-4 False Safety Promise: the module claimed EVERY message wraps peer text in ascii()
  while row["file"] went in raw, and a path carrying U+2212 under PYTHONIOENCODING=cp1252 died with
  UnicodeEncodeError and printed no problem list.
  COUNT RAISED 2026-09-02 by AGY-CAPSTONE R2, 29 -> 30. A citation to a BINARY file killed this
  checker in a way none of the four earlier guards could reach: strict utf-8 decoding of git
  show's output raised inside subprocess's reader THREAD, r.stdout came back None, and the main
  thread died on None.splitlines(). Two tracebacks, exit 1, problem list never printed.
  COUNT RAISED 2026-09-02 by the AGY-CAPSTONE over the audit's own fold, 27 -> 29. Two rows for
  the FOURTH layer of one disguised-crash class in this file: the three guards already here all
  sit behind json.load, and io.open runs first. A reply path that does not exist printed a raw
  FileNotFoundError traceback; a path naming a directory printed a PermissionError one.
  COUNT RAISED AGAIN 2026-09-02 by AGY-TEST-AUDIT, 18 -> 27. Nine rows for five MEASURED coverage
  gaps: a missing required key, an unreadable file, malformed JSON SYNTAX (which was a SOURCE
  defect - a raw traceback - not merely an untested branch), and the agy-first and
  adversarial-panel-review schemas, two of the four declared, which no row had ever invoked.
  38,6s is one warm solo run on a box whose background load I do not control; the earlier 28,1s
  was taken at 18 rows. Each row spawns a python process, so the figure tracks the count.
  COUNTS RAISED TWICE MORE 2026-09-02 by capstone rounds 1 and 2: 52 -> 57 -> 59, and 10 -> 15 -> 18.
  Round 1's folds added five key-list drift rows
  and 10 -> 15 (the leading-whitespace and JSON-root rows). Third correction to these two rows in one
  day - the count is mechanically enforced and the DURATION is not, so neither seconds figure is
  re-measured here.
  TWO RUNS, RANGE QUOTED: 31,1s cold then 28,1s warm, solo, on a box whose background load I do not
  control. The WARM figure is the row; the spread is the honest uncertainty. It went to the SLOW half
  deliberately - the fast half measured 493-550s against a 600s foreground cap and had already taken
  gitignore-policy.Tests.ps1 the same day, so a 28s addition there is two additions to a half at 92% of
  a hard cap. The slow half is backgrounded and past its cap already, so it absorbs the cost.
  THE FIRST SUITE IN scripts/tests TO INVOKE PYTHON. Nearly the whole figure is process launch: ten rows
  x (one python start + one `git show`). It SKIPS VISIBLY where python is absent rather than failing, and
  it probes by RUNNING python, not by resolving it - `Get-Command python` returns the WindowsApps stub on
  this box, which on a machine without python launches the Microsoft Store instead.
  ONE SAMPLE, NOT A MEASUREMENT, and recorded that way on purpose: 6,6s is the per-file figure from a
  single solo run (16,6s wall including Pester cold start) on a box whose background load I do not
  control. The discipline here wants two runs and a range; this row has neither, so treat 6,6s as
  indicative and re-measure it with the half. Added by AGY-TEST-AUDIT 2026-09-02 to close the gap that
  `.gitignore`'s `.claude/*.local.md` privacy rule had no coverage anywhere in the repository. Every
  row is four `git check-ignore` / `git ls-files` calls, so nearly all of the figure is process launch.
  ⚠ It joins the FAST half, which measured 493-550s against the 600s foreground cap and is
  cap-ADJACENT - this adds ~6s to a half that has no headroom left to spend.
agy-curate-nudge.Tests.ps1                       48,1s   51 tests   <- 50 -> 51 2026-10-27 (test audit: empty CLAUDE_PLUGIN_ROOT row); 41 -> 50 2026-10-27 (unprojected-store rows, time not re-measured); 38 -> 41 2026-10-12 (section 75: +3 rows), time NOT re-measured; 29 -> 38 2026-10-08 (capstone R1: +5 days past the end of their month, +4 real last-days-of-month controls); 20 -> 29 2026-10-08 (Branch 21 Task 11, section 73: +40-day fires/no `date -d`, +20-day silent, +exact 30/29-day boundary under a frozen clock, +days_from_civil vs GNU date -f oracle, +4 impossible dates, +zero-padded year; time not re-measured); SLOW as of 2026-08-24; was FAST.
  MOVED with check-injected-context because the FAST half measured 576,0s against the 600s foreground
  cap - see the note under ## Measured runtimes. Re-measured 2026-08-24 WARM on an
  idle CPU (cold 53,6s) after the test-audit closure added 6 tests. The count row had ALSO been stale
  since before that: it said 11 when the file held 14.
agy-inbox-snapshot.Tests.ps1                    120,1s   44 tests   <- 41 -> 44 2026-10-12 (section 75: +3 rows), time NOT re-measured; 38 -> 41 2026-10-08 (test-audit B21 R1, BS-1: +3 CRLF rows - positive, "Pending items" distractor, later-heading distractor); 37 -> 38 2026-10-08 (capstone R4: +"## Pending items" is not the Pending region); 36 -> 37 (capstone R3: +a bullet under a LATER heading buys no snapshot); SLOW, re-measured 2026-08-24 WARM; 32 -> 36 2026-10-07 (Branch 21 Task 1: KEEP=08, same-second KEEP=1, real-tab and literal-t heading rows), time not re-measured
  (cold 119,5s - this suite is I/O bound, so warm and cold agree). The test-audit closure added 3 It
  blocks; Pester expands them to 31 because two use -ForEach. The old row said 22. Before 2026-08-03 this
  suite was MISSING from this table entirely.
agy-autotrain-migrate-inbox.Tests.ps1            16,0s   16 tests   <- 15 -> 16 2026-10-08 (test-audit B21 R3, ca-1: +the destination folder cannot be created, stops before claiming the source, one message); 9 -> 15 2026-10-08 (Branch 21 Task 9: +directory dest, +ACL-denied dest, +ACL-denied sidecar, +non-empty dest left alone, +empty dest treated as absent, +recovery into an empty dest; time not re-measured); SLOW, NEW 2026-09-14 (Inno-retirement:
  the .iss MigrateInboxToUserState was ported to a bash SessionStart hook). REPLACES the retired
  agy-autotrain-installer.Tests.ps1 (17 tests, FAST, .iss line-inspection) — that .iss is deleted, and the
  migration is now RUN against real fixtures, so this is behavioural (bash + process launches per It, hence
  SLOW, spawn-latency-dominated on this AV-scanning box) where the old suite was pure file parsing.
agy-learn-reminder.Tests.ps1                      6,4s    5 tests   <- SLOW, new 2026-08-24. 6,4s WARM on an
                                                                      idle CPU; 11,1s cold. It will not be the
                                                                      cold-start absorber in this half
agy-consult-recovery.Tests.ps1                  280,0s   45 tests   <- SLOW, ADDED 2026-09-13 (section 15 consult-recovery). Time is spawn-latency-dominated (~6s/hook: this box AV-scans each bash/git/date) and MEASURED ONLY UNDER CONTENTION - NOT a clean idle figure; re-measure idle before trusting it. Count 30->37 by the section-15 AGY-TEST-AUDIT (this row lagged at 29 from the suite's initial state; corrected 2026-09-14). Slow-half by design: cannot fit the fast cap at this per-call cost.; 38 -> 40 2026-10-06 (Branch 20: +2 keyword-classifier rows), time not re-measured; 40 -> 41 2026-10-06 (Branch 20 capstone R1: +1 loud bash < 4.3 row), time not re-measured
agy-liveness-check.Tests.ps1                     56,4s   43 tests   <- SLOW, re-measured 2026-08-06 (+4); 40 -> 41 2026-10-06 (Branch 20: +1 multi-document settings row), time not re-measured; 41 -> 43 2026-10-12 (section 80: +2 rows), time NOT re-measured
  33 -> 38 on 2026-09-30 (sweep Branch 2): the .clavity/ wiring check - two REPORTS rows and three near-miss
  rows. Runtime NOT re-measured.
  32 -> 33 on 2026-09-12 (anomaly triage): one row proving the hook stays SILENT on stderr when PATH holds
  no external tools. It drives the RAW msys shell through a generated .sh - Git\bin\bash.exe restores its
  own /usr/bin, so a row driven through the usual wrapper cannot see the defect. SKIPS where that shell is
  absent. Runtime NOT re-measured; one more child process on an already-SLOW suite.
agy-mark.Tests.ps1                               93,0s   50 tests   <- SLOW, NEW 2026-08-16. Task 6 (14c):
  47 -> 49 on 2026-09-30 (sweep Branch 2, ROADMAP section 51): a nonexistent sha is refused inside a repository,
  written unchecked outside one. Runtime NOT re-measured.
                                                                      agy-mark.sh, the sanctioned .clavity writer for the
                                                                      skills. Bash + git subprocess spawns across 26 Its; the
                                                                      FORWARDS $AGY_SESSION_ID row alone costs ~33,5s (three
                                                                      chained head calls proving the debounce breaks on a
                                                                      different session id, one against a git-tracked marker
                                                                      needing git rm --cached).
agy-mark-stamp.Tests.ps1                         24,4s  12 tests    <- SLOW, NEW 2026-09-04 (+1 2026-10-02: Branch 14 test audit, discipline-whitespace row). Task 3 (2026-09-04-phase-2-conduct-s24-s25
                                                                      plan): the new `stamp` subcommand on agy-mark.sh that records
                                                                      consult/review cascade isolation (SHARED-CONTEXT vs ISOLATED).
                                                                      Two runs at the top level: 27,4s cold / 24,4s warm. Background
                                                                      load uncontrolled - four long-lived pwsh processes were present
                                                                      and are not this session's to stop.
agy-seam-inject.Tests.ps1                        39,4s   36 tests   <- SLOW, re-measured 2026-08-06 (+5:
  24 -> 28 on 2026-09-12 (anomaly triage): a cwd that is a FILE defeated the .no-agy kill-switch on BOTH
  transports, so each path gets a silence row and its own positive control - four rows, each one hook run.
  Runtime NOT re-measured. (the original note follows)
                                                                      four root-walk cases plus the marker
                                                                      cwd-relative contract, which had
                                                                      been comment-only). Time had said
                                                                      18,0s and was "count 2026-08-03,
                                                                      time older" - now both are current.
agy-shield-lib.Tests.ps1                        409,1s   57 tests   <- 56 -> 57 2026-10-08 (test-audit B21 R3, MG-1: +the prepend temp is created INSIDE .clavity, BASH_ENV mktemp shim); 55 -> 56 2026-10-08 (capstone R4: +CRLF `*` shield left byte-identical, bash + dash); 54 -> 55 (capstone R3: +the 30-day sweep age pinned at both find sites); SLOW, NEW 2026-08-16; 45 -> 47 2026-10-07 (Branch 21 Task 2: the ordering row became two, +1 deferred-prune row); 47 -> 54 (phase-1 capstone: +7 rows that run the helper under dash); time not re-measured. Fixture-
                                                                      heavy: many git + bash subprocess spawns per
                                                                      row across 17 Its. Measured solo, two
                                                                      consecutive runs immediately back to back:
                                                                      409,06s and 410,59s, 34/34 BOTH times - the
                                                                      second run is the re-run control the drafted
                                                                      suite could not have produced before the
                                                                      per-invocation debounce-key isolation was
                                                                      added to Invoke-Shield (see that function's
                                                                      comment).
                                                                      COUNT 40 -> 41 on 2026-08-29 (roadmap 17a
                                                                      capstone round 1 added the sweep-ordering
                                                                      row that retired accepted-boundary entry M).
                                                                      THE TIME IS NOT RE-MEASURED and deliberately
                                                                      so: this box was running a capstone when the
                                                                      row landed, and the timing discipline forbids
                                                                      quoting a wall-clock figure taken off a
                                                                      machine the agent is working on. The 409,1s
                                                                      is the last figure measured under the stated
                                                                      conditions and is now one row short.
agy-ledger-lib.Tests.ps1                        105,0s   34 tests   <- SLOW. RUNTIME NOT RE-MEASURED since the awk parser was replaced by a regex 2026-09-07; the count is current (32 after capstone round 2a added 7 range-modifier rows; 34 after sweep Branch 2 pinned the 7-character row-token edge, ROADMAP section 40), the seconds are not. ROADMAP
                                                                      section 27: the ledger reader behind the
                                                                      marker-write gate. Fixture-heavy like its
                                                                      agy-shield-lib sibling - every row builds a
                                                                      throwaway git repo with TWO commits and
                                                                      spawns bash, so ~7-20s per row.
agy-test-audit-reminder.Tests.ps1                50,8s   36 tests   <- SLOW, re-measured 2026-08-06 (+4); 29 -> 35 2026-10-06 (Branch 20: +6 debounce rows), time not re-measured; 35 -> 36 2026-10-06 (Branch 20 test-audit R2 FPA1: no-jq closed-gate row), time not re-measured
agy-verify-reminder.Tests.ps1                    12,0s   10 tests   <- SLOW, NEW 2026-10-07 (Branch 21 Task 6: the hook had no suite; one run, box load uncontrolled); 8 -> 10 2026-10-12 (section 75: +2 rows), time NOT re-measured
assertion-strength-reminder.Tests.ps1            54,9s   42 tests   <- 37 -> 42 2026-10-07 (Branch 21 Task 5: +2 empty-PATH stderr rows, +1 test-audit debounce sweep, +2 BASH3 day-key rows); SLOW as of 2026-08-25; was FAST, measured 2026-08-12 with the driver
                                                                      resident - the same CPU runs the
                                                                      tests and the agent, as this file
                                                                      already warns above.
BashHookHelpers.Tests.ps1                         1,7s   23 tests   <- 22 -> 23 2026-10-27 (ROADMAP 93 item 8: New-NoJqPath cleanup row, time not re-measured); FAST, re-measured 2026-08-05; +4 Job Object counter rows 2026-10-05 (Branch 20), time not re-measured; 12 -> 13 2026-10-06 (Branch 20 test-audit MG2: background-work counter row), time not re-measured; 13 -> 14 2026-10-06 (Branch 20 capstone R6 HB1: fsmonitor row), time not re-measured; 14 -> 15 2026-10-06 (Branch 20 capstone R7: caller GIT_CONFIG row), time not re-measured
check-agent-rules-ignore.Tests.ps1               32,5s   74 tests   <- FAST, NEW 2026-11-14. Two runs 36,7s / 32,5s (Pester-reported; wall 41,6s / 36,5s), load average ~1,9, background load uncontrolled; 71 tests after review folds 2026-11-14, time not re-measured; 74 tests after the test audit 2026-11-14, time not re-measured
check-agy-discipline-skills.Tests.ps1            40,8s  158 tests   <- 118 -> 158 2026-11-06 (reply-cap rule 21.2: +40 rows; two runs 38,5s and 40,8s on an idle box, OS background load uncontrolled; was 43,2s); 116 -> 118 2026-10-27 (panel terminal-token rows); FAST, re-measured 2026-09-13 (+2, section-15 panel-marker rows; was 110); 112 -> 116 2026-10-12 (section 78, Task 3: +4 rows), time NOT re-measured
  94 -> 107 on 2026-09-12 (AGY-TEST-AUDIT section 30 round 1): the transport/marker row now plants every
  skill the rules admit (3 -> 9), the checker-invocation row both directions (1 -> 2), an in-process
  AGY-NEGOTIATE heading row for all four disciplines (+4), a round-cap row (+1) and one exact-set row for
  the verdict forms and envelope steps (+1).
  107 -> 110 the same day (round 2, auditing that fold): the round-cap row went to all four disciplines,
  because planted in one it stayed green when the branch was narrowed to skip another. Every added row is
  ONE in-process linter run (~0,5s); nothing spawns a child pwsh. Runtime NOT re-measured: roughly +8s on
  the fast half, which sits near its 600s cap.
  90 -> 92 on 2026-09-11 (ROADMAP section 30): the roster-derivation row (in-process, an AST read of the
  linter source) and the two-skill row (ONE scratch root, ONE in-process linter run). The ledger rows
  stayed at six - their roster is now DERIVED, not restated. Runtime NOT re-measured, and this is the
  fast half, which sits near its 600s cap: the two rows add roughly one row's worth of existing cost.
  92 -> 94 the same day (AGY-CAPSTONE section 30 round 3): a control-flow guard and its fixture row.
  Round 4 RETIRED that guard when the owner had the linter rebuilt as rules + one runner; its two rows
  were REPLACED by the architecture guard and its fixture row, so the count stayed 94. Both are a single
  in-process parse - milliseconds, no linter run. The runner's own property lives in rule-runner below.
  Re-measured 2026-09-03 for ROADMAP section 23, count 75 -> 82 (five section-23 ledger pins, then two
  more from the AGY-CAPSTONE R1 fold that pinned -PathType Leaf). RUNTIME IS UNRELIABLE HERE: THREE
  observations the same afternoon gave 43,2s, 76,8s and 143,4s - a 3,3x spread - with at most two rows
  added across the whole span. The box was NOT verified idle: the agent and the suite share one CPU, and
  pushes, CI polling and peer consults overlapped the later runs. The COUNT is mechanically gated and
  trustworthy; the seconds are not. Quote the range, never a point, and never read a change here as a
  regression without a controlled re-measurement.
  RUNTIME MORE THAN HALVED 2026-09-02 by AGY-CAPSTONE R5, 86,6s -> 40,5s, with the row count and
  every result unchanged at 75/0. Ten sites were spawning a child pwsh per row to run a staged copy
  of the linter; MEASURED, `& $tmpLint` runs it in-process, $PSScriptRoot still resolves to the
  staged directory, and `exit` sets $LASTEXITCODE without touching the host runspace. Two warm solo
  runs: 40,49s and 40,42s. The box was NOT idle and the spread is indicative, not a controlled
  figure. The earlier 86,6s was one warm run under the same uncontrolled conditions.
  DISCRIMINATION WAS RE-VERIFIED, not assumed: the uniqueness mutant still reddens exactly its own
  row in-process, and that row went 4,63s -> 1,04s. The FAST-half question stands but is no longer
  urgent - the suite costs roughly what it did at 43 tests.
  COUNT RAISED 2026-09-02 by AGY-CAPSTONE R4, 72 -> 75: a decoy 'SCHEMAS = {' BLOCK in the module
  docstring was read as the registry (the R3 smuggle one level up), and two strict anchors produced
  LOUD FALSE REDS on valid input - a quoted YAML name and an indented markdown blockquote.
  ** THE FAST-HALF FLAG IS NOW THE LOUDEST THING ON THIS ROW. ** 6,6s at 43 tests on 2026-08-05;
  86,6s at 75 today, one warm solo run. Thirteen-fold. Most of it is child-pwsh spawning: the rows
  added across this capstone each launch one. The fast half measured 445/0 in 413,03s at d528328
  against a 600s foreground tool cap, and this suite is inside it. THE MARGIN IS THE OWNER'S CALL
  AND IT IS NARROWING; the box was not idle and I claim no more than the figure.
  COUNT RAISED 2026-09-02 by AGY-CAPSTONE R3, 70 -> 72. R2 bounded the ROSTER scan to the SCHEMAS
  block and left the PER-SKILL key-list lookup scanning the whole file, so the same defect class
  survived one line away from its own fix. Both readers now go through one Get-SchemasBlock helper.
  COUNT RAISED 2026-09-02 by AGY-CAPSTONE R2, 68 -> 70. The roster reconciliation added in R1
  FAILED OPEN in its first form: it scanned the whole .py for a four-space-indented key, so a
  phantom discipline named in the module DOCSTRING reconciled clean and the gate exited 0. Only
  the docstring body smuggles - both comment forms fail the anchor - and the scan is now bounded
  to the 'SCHEMAS = {' block, with a third row for the block-not-found branch that fails closed.
  THE DURATION FLAG STANDS AND GREW AGAIN: 60,2s at 70 tests in one warm solo run, against the
  6,6s this row carried from 2026-08-05 at 43 tests. The box was NOT idle. A ~60s suite in the
  cap-adjacent FAST half is an owner partition call; the fast half measured 445/0 in 413,03s at
  d528328 and every row added since spawns a child pwsh.
  COUNT RAISED 2026-09-02 by the AGY-CAPSTONE, 66 -> 68: nothing reconciled the ROSTER itself.
  Every guard asked whether a LISTED discipline is well-formed; none asked whether the list was
  complete, and the mutant method could not surface it because there was no branch to neuter.
  THE DURATION FLAG BELOW IS NOW SHARPER, NOT RESOLVED. This row read 6,6s at 43 tests on
  2026-08-05; one warm solo run today gave 58,6s at 68, against 35,0-41,9s across five runs at
  66. The two rows added here each spawn a child pwsh, which is the bulk of the delta. The box
  was NOT idle and I claim no more than the figure. A ~59s suite in the FAST half is an owner
  partition call, and the fast half is cap-adjacent - it measured 445/0 in 413,03s at d528328.
  COUNT RAISED 2026-09-02 by AGY-TEST-AUDIT, 59 -> 66: four Fail branches had NO reddening row
  (the sanctioned-scratch guard, the strictness line, the checker-absent branch and the
  registry-entry branch), each confirmed by neutering it and seeing the suite stay at 59/0.
  THE DURATION IS THE FINDING HERE, and it is flagged rather than acted on. The 6,6s this row
  carried was taken 2026-08-05 at 43 tests, BEFORE the F3 guard row began spawning a child pwsh.
  Five solo runs on 2026-09-02 gave 35,0s 38,9s 38,9s 40,5s 41,9s - roughly SIX TIMES the
  recorded figure, and that was already true before this audit; two of the rows added here spawn
  a child pwsh as well. The box was NOT idle and I make no claim that it was, so treat the spread
  as indicative. Whether a ~40s suite still belongs in the FAST half is a partition decision for
  the owner, not something an audit should quietly re-file: the fast half is cap-adjacent.
  COUNT CORRECTED 2026-09-02, 43 -> 52, and the correction is a finding in its own right. Phase 1 grew
  this suite three times - 43 -> 47 (the anti-wrap-up rows), -> 49 (the claim-type rows), -> 52 (the JSON
  contract rows) - and the FIRST TWO WERE COMMITTED WITH THIS ROW STALE. Nothing local objected, because
  lefthook's pre-push does not run this suite; only CI does, and nothing had been pushed. The 6,6s figure
  is from 2026-08-05 at 43 tests and is NOT re-measured here - the row's COUNT is mechanically enforced
  by test-suite-registration.Tests.ps1, its DURATION is not, so treat the seconds as indicative.
                                                                      COUNT 39 -> 43 on 2026-08-31, same
                                                                      pre-existing red as agy-consult-guard
                                                                      above. TIME not re-measured.
check-cheatsheet-budget.Tests.ps1                43,1s   13 tests   <- SLOW as of 2026-08-25; was FAST, re-measured 2026-08-12.
                                                                      COUNT 7 -> 13 on 2026-08-28 (AGY-TEST-AUDIT
                                                                      covered -CheckCombined, which had none).
                                                                      The TIMING above predates those 6 rows and
                                                                      is due a re-measure.
check-cheatsheet-parity.Tests.ps1               135,9s   16 tests   <- SLOW, NEW 2026-08-16 (14e): the
                                                                      pre-commit parity gate's own suite.
                                                                      Every row builds a throwaway git repo,
                                                                      which is why it is expensive despite a
                                                                      modest test count. Measured solo as the
                                                                      sole command: "Tests completed in
                                                                      135,92s", 16 passed / 0 failed.
check-capstone-new-code.Tests.ps1               107,0s   35 tests   <- SLOW, NEW 2026-09-04 (ROADMAP s24 trigger). Two runs on an idle machine, 108,2s cold / 107,0s warm; background load uncontrolled.
                                                                      COUNT 22 -> 25 on 2026-09-05 (Rule B's regex
                                                                      engine replaced with ast-grep, owner ruling;
                                                                      3 rows added for Python `async def`, the
                                                                      RULE-B-SKIPPED gap line, and ast-grep absent).
                                                                      TIME not re-measured - timing is top-level-only.
check-core-integrity.Tests.ps1                   27,0s    7 tests   <- SLOW, re-measured 2026-08-06
check-curate-in-progress.Tests.ps1               69,5s   20 tests   <- SLOW as of 2026-08-25; was FAST, measured 2026-08-12 with the driver
                                                                      resident - the same CPU runs the
                                                                      tests and the agent, as this file
                                                                      already warns above.
check-versions-mcpjson.Tests.ps1               ~12s    10 tests   <- 8 -> 10 2026-12-01 (issue #156 test audit: +anchored-command distractors, +-Coverage on an unregistered .mcp.json, time not re-measured); FAST, NEW 2026-11-30 (issue #156 capstone r1: .mcp.json version gate); time not re-measured.
check-growth-budget.Tests.ps1                    15,3s   15 tests   <- FAST, re-measured 2026-08-05
check-injected-context.Tests.ps1                 91,5s  179 tests   <- 170 -> 179 2026-10-27 (ROADMAP 98: ellipsis leaf rows, time not re-measured); SLOW as of 2026-08-24; was FAST -
  169 -> 170 on 2026-09-30 (Branch 1 AGY-TEST-AUDIT): a corrupt-index fallback row. Runtime NOT re-measured.
  157 -> 169 on 2026-09-30 (ROADMAP sweep Branch 1): 3 rows for §42 (drive-root repo root) and 9 for §54
  (resolution against the git index); the 91,5s runtime was NOT re-measured with them.
  155 -> 157 on 2026-09-29 (AiSaveDev shipping): the review-relay/extension/** exclusion - a subtracts row for
  review-relay/extension/aisavedev/content.js plus a control that review-relay's own SKILL.md is still audited.
  Runtime NOT re-measured.
  154 -> 155 on 2026-09-12 (anomaly triage): one row pinning that build output GIT ignores is not reported,
  with the not-ignored control in the same row. It stages a real `git init` fixture and runs the gate twice.
  Runtime NOT re-measured. (the original note follows)
check-knowledge-store.Tests.ps1              163-252s  22 tests   <- SLOW. Each case builds a THROWAWAY
                                                                      GIT REPO: the deletion check compares
                                                                      against the ref's HISTORY and cannot be
                                                                      exercised without one. 8 -> 12 tests on
                                                                      2026-08-28, adding the committed-
                                                                      deletion and content-obliteration rows
                                                                      a capstone round found missing.
                                                                      8 -> 22 -> 21 across capstone
                                                                      rounds 1-7; round 7 DELETED a row
                                                                      whose comment described a mechanism
                                                                      round 4 had removed.
                                                                      Two rows were added because a
                                                                      MUTATION AUDIT proved a guard had NO
                                                                      test and another passed for the wrong
                                                                      reason.
                                                                      RANGE, NOT A POINT: 163,0s and 252,2s
                                                                      on the same commit minutes apart. The
                                                                      spread is real and UNCONTROLLED - this
                                                                      box is never idle, and two rows CLONE
                                                                      the repo. Size the slow half against
                                                                      the UPPER figure.
                                                                      Two rows CLONE (shallow + full), which
                                                                      is the bulk of the cost.
                                                                      RE-MEASURED 2026-08-28.
check-dangling-consumers.Tests.ps1                58,4s  18 tests   <- SLOW. Each case builds a THROWAWAY
                                                                      SOURCE TREE, and one row walks the REAL
                                                                      repository, so the cost is a full
                                                                      recursive read per case. MEASURED
                                                                      2026-08-28: 58,4s to 91,9s across
                                                                      six runs - quote the range, never a
                                                                      point. Rose 8 -> 13 across capstone
                                                                      rounds 2-4, then FELL to 9 in round 5
                                                                      when the gate was redesigned around an
                                                                      explicit producer marker and four
                                                                      heuristic rows were deleted WITH the
                                                                      heuristics they tested. 15 -> 18 on
                                                                      2026-09-11 (AGY-TEST-AUDIT section 28):
                                                                      three fixture rows for the section 28
                                                                      guards, parsed IN-PROCESS - no child
                                                                      pwsh, milliseconds each. The 58,4s
                                                                      figure predates them and was NOT re-
                                                                      measured.
  the single largest suite in that half, moved to buy back cap headroom. Figure measured 2026-08-12 with the driver
                                                                      resident - the same CPU runs the
                                                                      tests and the agent, as this file
                                                                      already warns above.
check-member-docs.Tests.ps1                       7,3s   35 tests   <- FAST, re-measured 2026-08-05
check-plugin-drift.Tests.ps1                    56-80s   43 tests   <- SLOW, NEW 2026-08-31. Two runs, [18 -> 35 2026-11-06: the Linux/macOS install lookup rows + the .in_use rows; time not re-measured; 35 -> 37 2026-11-06: the optional-version rows; 37 -> 43 2026-11-06: precedence, HOME fallback, managed/project scope and non-string rows from the test audit]
                                                                      backgrounded on an idle box: 45,3s
                                                                      cold / 39,2s warm at 8 rows. RE-
                                                                      MEASURED 2026-09-01 at 11 rows,
                                                                      after AGY-CAPSTONE grew it: 79,6s
                                                                      cold / 55,9s warm, 11/11 both. The
                                                                      row above carries the NEW figure.
                                                                      An earlier solo figure of 74,8s was
                                                                      CONTENDED by an orphaned
                                                                      Invoke-Pester and is NOT quoted.
                                                                      Each row spawns its own
                                                                      child pwsh - the script under test
                                                                      calls exit - over a throwaway git
                                                                      repo + fake install under
                                                                      $TestDrive, so the cost is 8
                                                                      process launches and does NOT
                                                                      amortize in a batch. SLOW although
                                                                      the plan said FAST: the fast half
                                                                      was already 492,9s warm / 550,4s
                                                                      cold against the 600s cap, and this
                                                                      suite would have taken it to ~98%.
                                                                      COUNT 8 -> 11 at AGY-CAPSTONE
                                                                      round 3: a LOCKED-file row (an
                                                                      exclusive lock threw an unhandled
                                                                      IOException and killed the scan
                                                                      mid-way), a directory-in-place-of-a
                                                                      file row, and a row pinning that the
                                                                      report tells the operator an EXTRA
                                                                      file survives a reinstall. TIME not
                                                                      re-measured.
                                                                      COUNT 11 -> 12 at AGY-CAPSTONE
                                                                      round 6: a FILE passed the bare
                                                                      installed-root Test-Path and the
                                                                      run reported all 30 payload files
                                                                      MISSING. TIME not re-measured.
                                                                      COUNT 12 -> 14 at AGY-CAPSTONE
                                                                      round 8: a HIDDEN stray (invisible
                                                                      to Get-ChildItem without -Force) and
                                                                      a '..' segment in the installed root
                                                                      (raw string-prefix arithmetic threw).
                                                                      TIME not re-measured.
                                                                      COUNT 14 -> 16 at AGY-CAPSTONE
                                                                      round 9: a PSDrive-addressed root
                                                                      (round 8's own Resolve-Path fix took
                                                                      the PROVIDER-qualified .Path, so a
                                                                      CLEAN install reported EXTRA and told
                                                                      the operator to delete real payload
                                                                      files) and an unset LOCALAPPDATA.
                                                                      TIME not re-measured.
                                                                      COUNT 16 -> 17 at AGY-CAPSTONE
                                                                      round 10: a repo path containing [ ]
                                                                      - Resolve-Path's DEFAULT parameter
                                                                      set is the WILDCARD one, so the
                                                                      checker globbed for its own root and
                                                                      could adopt the wrong repository.
                                                                      TIME not re-measured.
                                                                      COUNT 17 -> 18 on 2026-09-01: an 8.3
                                                                      SHORT installed root. THE FIRST CI RUN
                                                                      FOUND THIS AND TWELVE CAPSTONE ROUNDS
                                                                      DID NOT - Resolve-Path keeps the short
                                                                      form, Get-ChildItem returns the long
                                                                      one, and the prefix arithmetic between
                                                                      them misaligned. TIME not re-measured.
check-plugin-namespace.Tests.ps1                 27,2s    8 tests   <- SLOW, re-measured 2026-08-06
check-roadmap-claims.Tests.ps1                  54-55s   42 tests   <- SLOW, NEW 2026-08-31. Two runs,
                                                                      backgrounded on an idle box: 51,0s
                                                                      cold / 38,4s warm at 8 rows. RE-
                                                                      MEASURED 2026-09-01 at 12 rows:
                                                                      55,4s cold / 54,1s warm, 12/12
                                                                      both. The row above is the NEW
                                                                      figure.
                                                                      Same shape as check-plugin-drift
                                                                      above - each row spawning its
                                                                      own child pwsh because the script
                                                                      under test calls exit, over a
                                                                      throwaway git repo under $TestDrive.
                                                                      SLOW although the plan said FAST:
                                                                      the fast half was already 492,9s
                                                                      warm / 550,4s cold against a 600s
                                                                      cap, and BOTH new suites in FAST
                                                                      would put the cold run at ~647s.
                                                                      RE-MEASURED 2026-09-01 after the
                                                                      capstone grew both suites: ~679s.
                                                                      One row exercises the REAL ROADMAP
                                                                      and is the oracle that Task 4's
                                                                      reconcile actually happened.
                                                                      COUNT 8 -> 10 at AGY-CAPSTONE
                                                                      round 1: an UNREADABLE row (a
                                                                      TRACKED file absent from the
                                                                      worktree used to throw an unhandled
                                                                      FileNotFoundException and exit 1 -
                                                                      the 'claim is FALSE' code) and a
                                                                      non-whitelisted-extension row. TIME
                                                                      not re-measured.
                                                                      COUNT 10 -> 12 at AGY-CAPSTONE
                                                                      round 2: a DIRECTORY-in-place-of-a
                                                                      file row (round 1's own fix used a
                                                                      bare Test-Path, TRUE for a dir) and
                                                                      an unparseable-claim row. TIME not
                                                                      re-measured.
                                                                      COUNT 12 -> 14 at AGY-CAPSTONE
                                                                      round 6: a DIRECTORY as the ROADMAP
                                                                      path (the SIBLING round 2's fix
                                                                      missed) and a lowercase closure word
                                                                      whose sha was never checked.
                                                                      TIME not re-measured.
                                                                      COUNT 14 -> 16 at AGY-CAPSTONE
                                                                      round 7: a LOCKED claimed file (the
                                                                      guard the drift detector got in
                                                                      round 3 and this one did not) and an
                                                                      uppercase unit word. TIME not
                                                                      re-measured.
                                                                      COUNT 16 -> 20 at AGY-CAPSTONE
                                                                      round 8: a sha RANGE (a LIVE miss -
                                                                      6 shas in the committed ROADMAP
                                                                      were never checked), its real-sha
                                                                      control, an UPPERCASE sha, and a
                                                                      SHALLOW clone (CI checks out
                                                                      shallow by default). TIME not
                                                                      re-measured.
                                                                      COUNT 20 -> 21 at AGY-CAPSTONE
                                                                      round 9: the SHALLOW message counted
                                                                      regex MATCHES, and a range is one
                                                                      match carrying two shas.
                                                                      TIME not re-measured.
                                                                      COUNT 21 -> 26 at AGY-CAPSTONE
                                                                      round 10: a file with NO final
                                                                      newline (wc -l semantics accused a
                                                                      TRUE claim), its STALE control, the
                                                                      'false claim' vs 'could not be
                                                                      checked' summary and its control, and
                                                                      a SHALLOW de-dup row. TIME not
                                                                      re-measured.
                                                                      COUNT 26 -> 28 at AGY-CAPSTONE
                                                                      round 11: a PHANTOM sha is a FALSE
                                                                      claim, not an uncheckable one (round
                                                                      10's own summary fix split on
                                                                      'STALE*' and mis-bucketed it), and a
                                                                      bracketed-repo-root row this suite
                                                                      lacked while its twin had one.
                                                                      TIME not re-measured.
check-roster.Tests.ps1                            4,2s    5 tests   <- FAST, re-measured 2026-08-05
check-seed-artifacts-synced.Tests.ps1            74,0s   12 tests   <- re-measured 2026-08-04, again
                                                                      said 4,1s / 2 tests; the suite had
                                                                      SEVEN tests before this change even
                                                                      touched it, so this figure had
                                                                      decayed silently through at least
                                                                      two prior edits. It is now the
                                                                      LARGEST suite in the fast half -
                                                                      each of its tests invokes the whole
                                                                      gate - and the first candidate if
                                                                      that half ever needs trimming.
check-seed-budget.Tests.ps1                       8,4s    4 tests   <- FAST, re-measured 2026-08-05
check-user-facing-docs.Tests.ps1                 10,4s   15 tests   <- FAST, re-measured 2026-08-05
compute-release.Tests.ps1                        25,0s   11 tests   <- SLOW, re-measured 2026-08-06
check-control-bytes.Tests.ps1                    42,7s    13 tests  <- SLOW, NEW 2026-09-30 (ROADMAP §49, sweep Branch 1); 8 -> 9 the same day (AGY-TEST-AUDIT: the C0 range bound), runtime NOT re-measured; 9 -> 10 2026-10-27 (hygiene branch: +tracked *.ps1 is scanned, ROADMAP 93.9); 10 -> 11 2026-11-18 (the pre-push hook glob row), 11 -> 13 the same day (AGY-TEST-AUDIT: the hook's placement and arming, and its globs against the script and CI), runtime NOT re-measured.
  MEASURED at top level, two sequential runs, each its own pwsh + Pester cold start: 42,7s and 50,6s; background
  load not controlled. SLOW because the fast recipe was last measured at 480,5s against the 600s cap, so ~45s
  more would crowd it; rows 6-7 start child pwsh processes and row 8 scans every tracked *.md and *.ps1.
docs-audit-reminder.Tests.ps1                    28,3s   13 tests   <- 11 -> 12 2026-10-08 (capstone R3: +hyphen near-miss header is not an unconfirmed doc); 7 -> 11 2026-10-07 (Branch 21 Task 7: +CRLF, +unterminated last line, +bullet near-misses, +unreadable view); SLOW, NEW 2026-09-30 (docs-audit nudge, sweep
  Branch 1). MEASURED at top level, two sequential runs: 28,3s and 29,4s (each a cold start; background load not
  controlled). SLOW for the same fast-recipe headroom reason; every row drives Git Bash. 5 -> 7 the same day (AGY-TEST-AUDIT: the AUDIT-* count and the JSON envelope), runtime NOT re-measured.
docs-audit.Tests.ps1                            130,0s   95 tests   <- SLOW, re-measured 2026-08-06; 85 -> 88 on
  2026-09-30 (ROADMAP §47: the roster filter and Get-FindingsSummary), 88 -> 90 the same day (AGY-TEST-AUDIT: every non-confirming outcome; the -Only run keeps the full roster), runtime NOT re-measured.
drain-knowledge.Tests.ps1                        40,5s    8 tests   <- SLOW, re-measured 2026-08-06
drain-lib.Tests.ps1                               4,2s   42 tests   <- FAST, re-measured 2026-08-24 WARM.
                                                                      COUNT 29 -> 36 on 2026-08-28 (AGY-TEST-AUDIT
                                                                      covered the output-manifest producer).
  (cold 6,1s) after the test-audit closure added 2 tests and strengthened 3.
fetch-clavity-ls.Tests.ps1                       47,9s  158 tests   <- 157 -> 158 2026-12-02 (issue #156 review folds, audit item D1: +1 row for a resume with no record leaving stderr empty; time not re-measured); 135 -> 157 2026-12-02 (issue #156 review folds, test audit: +22 rows - the version-token alphabet and its locale, the record shapes that are not a record, the mismatch exit, a concurrent run's record, the replace of a leftover record, the stale record staging file, a newer active version, a failing chmod; time not re-measured); 130 -> 135 2026-12-01 (issue #156 review folds, test audit: the steady-state repair pinned by four distractors, a chmod-counting row and a 0775 fixture; the placement row under both strategies; a probe of the mode at the link rename; time not re-measured); 127 -> 130 2026-12-01 (issue #156 review folds, capstone r4: +3 rows for the steady-state repair of a writable binary behind the stable link and its two distractors); 124 -> 127 2026-12-01 (issue #156 review folds, capstone r3: +3 rows for a binary placed read-only when a stable link already waits, the lock-held case under the copy strategy, an over-long digest from the tool); 120 -> 124 2026-12-01 (issue #156 review folds, capstone r2: +4 rows for a concurrent run finishing during the hash, the lock held at activation, the unreadable binary under shasum, an over-long hex record); 118 -> 120 2026-12-01 (issue #156 review folds: +2 rows from a mutation run - a short digest from the tool, and a non-hex digest not recorded at install); 109 -> 118 2026-12-01 (issue #156 review folds, capstone r1: +9 rows for an unreadable binary, a stale record, a record that cannot be renamed, the shasum arm, two locale rows, a short-hex and a CRLF record, a CRLF mismatch; time not re-measured); 102 -> 109 2026-12-01 (issue #156 review fold I1, root case: +7 rows for the sha256 record written at install, a mismatch reported and not activated, four states that must not be reported, and the control for the no-tool one; time not re-measured); 99 -> 102 2026-12-01 (issue #156 review fold I1: +3 rows for the read-only versioned binary - a pre-versioned hook copying over the stable link, a binary the hook did not place, the copy strategy left writable; time not re-measured); 90 -> 99 2026-12-01 (issue #156 review fold: +8 rows refusing a manifest version that is not a plain version token, +1 accepting a prerelease and build suffix; time not re-measured); 82 -> 90 2026-12-01 (issue #156 test audit: +8 rows for the age rule behind the keep list, the download directory removed, the copy fallback, the post-copy placement race, the resume stamp failure, a retry lost to a contender, the three-minute boundary, a space in the data path; two retry rows strengthened, time not re-measured); 80 -> 82 2026-11-30 (issue #156 capstone r4: +2 rows for a lock or reclaim marker whose first mkdir failed only because its holder had just finished); 72 -> 80 2026-11-30 (issue #156 capstone r3: +8 rows for the double-checked reclaim, the reclaim gap, a non-empty stale lock, an unwritable bin with a stale lock, a directory at the stable name in both guards, the reclaim marker released on TERM); 64 -> 72 2026-11-30 (issue #156 capstone r2: +8 rows for the reclaim mutex, TERM-released lock, epoch-validated sweep, fresh-stamp prune, directory entry, failing ls); 59 -> 64 2026-11-30 (issue #156 capstone r1 design consult: +5 rows for the epoch-named aside file, lock, re-read, strict stamp parse, three-newest retention); 47 -> 59 2026-11-30 (issue #156 capstone r1: +12 rows for the stale-version downgrade, concurrent stable-copy, atomic link and stamp, CRLF stamp, mutation holes); 44 -> 47 2026-11-30 (issue #156 hardening: +race, +staging-file, +unrefreshable-entry rows); 38 -> 44 2026-11-30 (issue #156: +6 versioned-install rows, time not re-measured); 32 -> 38 2026-11-10 (agent-install Task 2: +launcher rows, time not re-measured); 24 -> 27 2026-10-08 (test-audit B21 R3, pp-1: +win-x64 clavity-ls.exe member, +clavity-ls* glob RID suffix, +archive with no binary is refused; also fixes the glob matching the downloaded tarball); 23 -> 24 2026-10-08 (capstone R4: +version from the FIRST version line); 10 -> 23 2026-10-07 (Branch 21 Task 8: +mktemp s64, +sha-first URL, +7 OSTYPE rows, +unsupported platform, +pretty manifest, +stamp, +C0 strip; time not re-measured); SLOW, NEW 2026-10-02 (Branch 17, ROADMAP section 61; one run, box load uncontrolled; +3 rows at the test audit, time NOT re-measured)
generate-cheatsheet-literals.Tests.ps1           41,6s   18 tests   <- SLOW, NEW 2026-08-16 (14e): the
                                                                      cheatsheet-literal generator's pinning
                                                                      suite. Measured solo as the sole
                                                                      command: "Tests completed in 41,57s",
                                                                      12 passed / 0 failed.
generate-scoped-manifest.Tests.ps1                2,1s    2 tests   <- FAST, re-measured 2026-08-05
marketplace-manifest.Tests.ps1                    4,6s  10 tests   <- FAST, NEW 2026-10-02 (Branch 17, ROADMAP section 61; one run, box load uncontrolled)
pairing-doc.Tests.ps1                            22,2s   9 tests   <- SLOW, NEW 2026-10-03 (Branch 18, ROADMAP sections 60+62; warm run, cold first run 63,5s; box load uncontrolled)
hook-spawn-budget.Tests.ps1                     226,5s  169 tests   <- SLOW; 167 -> 169 2026-10-12 (section 78, Task 2: +1 row x row/compat), time NOT re-measured; 165 -> 167 2026-10-08 (capstone R3: +assertion-strength no-session_id day-key row x row/compat); 163 -> 165 (Task 9: +1 migrate-inbox row x row/compat; ALL 165 PASS - the debt list is empty and the debt row is green); 157 -> 163 (Task 8: +3 fetch-clavity-ls rows x row/compat; 162 pass, 1 red = the debt row, 1 entry left); 153 -> 157 (Task 7: +2 docs-audit-reminder rows x row/compat; 156 pass, 1 red = the debt row, 2 entries left); 149 -> 153 (Task 6: +2 agy-verify-reminder rows x row/compat; 152 pass, 1 red = the debt row, 3 entries left); 143 -> 149 (Task 5: +3 assertion-strength-reminder rows x row/compat; 148 pass, 1 red = the debt row, 4 entries left); 109 -> 121 2026-10-07 (Branch 21 Task 1: +6 inbox-snapshot rows x row/compat variants); 121 -> 139 2026-10-07 (Task 2: +9 discipline-reaching rows x row/compat variants); 139 -> 143 (Task 4: +2 anomaly-reminder rows x row/compat; 142 pass, 1 red = the debt row, 5 entries left), NEW 2026-10-06 (Branch 20 process budget; 1 row RED locally until Branch 21 - owner ruling; one run, box load uncontrolled; 55 -> 56 with the PreCompact re-arm row, Task 5; after Tasks 3-9 only the debt row is red, 168,6s); 56 -> 109 2026-10-06 (Branch 20 capstone R1: +53 bash 3.2 equivalence rows), time not re-measured
plugin-hooks-registration.Tests.ps1               0,6s   37 tests   <- FAST, re-measured 2026-09-13 (+2 2026-10-01: section 57 test-audit-reminder PostToolUse matcher row; +2 since; +1 for the section-15 consult-recovery registration row; was
                                                                      0,5s / 18 tests; +4 for the recorder's
                                                                      SessionStart registration, which this
                                                                      suite had never covered)
plugin-hooks-twin-parity.Tests.ps1              5,5s    5 tests   <- FAST, NEW 2026-11-04 (twin hooks byte-identical across clavity-dotnet and clavity-classic; one run, box load uncontrolled)
plugin-hooks-payload.Tests.ps1                    3,4s    5 tests   <- FAST. COUNT corrected 2026-08-06:
                                                                      the row said 2 and had been wrong
                                                                      since 413c617 added the repo-root
                                                                      walk case 40 min after the sweep
                                                                      re-measured this file. TIME is the
                                                                      2026-08-05 figure, taken at 2 tests.
register-plugin.Tests.ps1                         6,6s   20 tests   <- FAST, re-measured 2026-08-05
release-lib.Tests.ps1                             5,0s   48 tests   <- FAST, re-measured 2026-08-05; 47->48 on 2026-11-19 (3d4bbe1e added a row; count only, time not re-measured); 46->47 on 2026-11-10 (Get-PathBucket row for INSTALL.md/install.sh); 45->46 on 2026-10-29 (+site/ and header.txt in DevOnlyPaths); 23->20 on 2026-09-14 (ghidrust full retirement removed the Get-GhidrustChannel Describe); 20->21 on 2026-09-18 (Update-Changelog must emit a pure-ASCII section, so a release cannot re-break the injected-context gate); 21->36 on 2026-09-22 (the four -Resume functions: Get-DanglingReleaseCommits, Test-ResumeState, Get-DropConflictStatus, Invoke-DropReleaseCandidate); 36->37 on 2026-09-22 (AGY-CAPSTONE round 1 fold: merge topology must survive the candidate drop); 37->42 on 2026-09-22 (AGY-TEST-AUDIT round 1 fold: the fail-CLOSED pair for an unresolvable origin/main, the --basic-regexp guard under grep.patternType=extended, the tip-candidate-is-also-root short-circuit, and the catch arm under $PSNativeCommandUseErrorActionPreference); 42->43 on 2026-09-22 (AGY-CAPSTONE round 3 fold: the audit's own fix refused a VIRGIN repo's first release, so the range now WIDENS to HEAD when origin/main does not resolve - three rows pin both halves); 43->44 on 2026-09-22 (AGY-CAPSTONE round 4 fold: that widening was DESTRUCTIVE when the tracking ref was merely pruned - it offered a SHIPPED release for dropping - so the missing-ref case now asks the REMOTE and refuses when main exists there); 44->43 on 2026-09-22 (AGY-CAPSTONE round 5: every attempt to INFER the pushed set was measured destructive or wrong, so origin/main is now REQUIRED and anything else REFUSES - three inference rows collapse into two refusal rows); 43->44 on 2026-09-22 (AGY-CAPSTONE round 6: Test-ResumeState must REPORT the refusal as a Problem, not let the callee's throw escape and discard the problems already gathered); 44->45 on 2026-09-22 (AGY-CAPSTONE round 7: that catch must be TYPED, since a bare one was measured laundering a programming error into a polite refusal). The 5,0s time is the 2026-08-05 figure and was NOT re-measured when those 15 tests landed, so it now understates this row
release.Tests.ps1                                56,5s   12 tests   <- SLOW, ADDED 2026-09-22 with release.ps1 -Resume; 8->10 on 2026-10-29 (+2 .clavity/release.log rows). The FIRST suite release.ps1 has ever had. SLOW on a measured cadence judgement, not a threshold: at 56,5s it would have been the slowest member of the FAST half (whose largest was 43,2s, and that one carries 112 tests against these 6) and would have added ~75% to a ~75s inner loop. 9,4s per test is structural - each test spawns a pwsh running a COPY of release.ps1 in a throwaway repo with a real bare origin, because release.ps1 derives $RepoRoot from $PSScriptRoot and so always acts on the repo its own copy sits in. MEASURED decomposition: git setup ~3,4s/test, the irreducible pwsh+release.ps1 invocation ~3,9s/test, so amortising setup into BeforeAll would reach ~25-35s, NOT the "<5s" a reviewer predicted. The RESUME LOGIC is not gated here - it lives in release-lib.ps1 and its 46 tests stay FAST; this suite covers only the orchestrator wiring. `just test-scripts` globs the directory, so it runs in the release pre-flight regardless of this half
rule-runner.Tests.ps1                                ?   11 tests   <- FAST, ADDED 2026-09-11 (ROADMAP section 30b,
                                                                      AGY-CAPSTONE section 30 rounds 4-6). NO SOLO
                                                                      TIME - NOT MEASURED. Ten rows are pure
                                                                      in-process scriptblock calls: no file I/O,
                                                                      no linter run. The `exit` row spawns TWO child
                                                                      pwsh processes - `exit` ends the process it
                                                                      runs in, so it cannot be tested in-process.
                                                                      Those two process starts are the suite's
                                                                      whole cost, and they are NOT timed.
path-lib.Tests.ps1                                9,5s   18 tests   <- FAST, ADDED 2026-09-08 (section 28). This is
                                                                      the WARM figure; the cold first run
                                                                      measured 27,1s. THE FAST HALF WAS NOT
                                                                      RE-MEASURED for this addition, and its
                                                                      cold run already sits at 92% of the
                                                                      600s foreground cap - so this row is
                                                                      the first thing to revisit if that
                                                                      half starts straddling it again.
check-installer-ascii.Tests.ps1                   10,7s   4 tests   <- SLOW, ADDED 2026-09-08 (section 28).
register-hash-scripts.Tests.ps1                      11,4s   11 tests   <- 8 -> 11 2026-10-27 (test audit MG-1: 2 comment/other-define rows + a positive control); SLOW, ADDED 2026-10-27 (ROADMAP section 93 item 2; one run, box load uncontrolled): sync-register-hash.ps1 and check-register-hash-synced.ps1 in a copied tree.
project-store.Tests.ps1                            10,0s   24 tests   <- 19 -> 24 2026-10-27 (test audit: default-seed rows, byte contract, curate-commit seam, stdout-empty); SLOW, ADDED 2026-10-27 (backlog stub fresh-install-injects-seed-only; one run, box load uncontrolled): project-store.sh against throwaway stores, the cap boundary and the real store.
                                                                      2 -> 4 on 2026-09-11 (AGY-TEST-AUDIT
                                                                      section 28): two rows pinning that the
                                                                      gate FAILS, each spawning a child pwsh
                                                                      like the first two - so the 10,7s
                                                                      figure is now roughly half the cost and
                                                                      was NOT re-measured. SLOW is still right.
                                                                      THE PLAN SAID FAST; THIS ROW DEVIATES, and
                                                                      the reason is measurement. The plan argued
                                                                      FAST from "the gate runs in ~6s", but the
                                                                      SUITE measures 10,7s because BOTH rows spawn
                                                                      a child pwsh - the control runs the whole
                                                                      gate, the short-root row runs it again. That
                                                                      is the same shape as clavity-install above
                                                                      (7,9s, child-spawning, SLOW). The fast half
                                                                      was already at 92% of the 600s cap before
                                                                      path-lib joined it the same day; a second
                                                                      ~10s addition would have taken it to ~95%,
                                                                      and straddling that cap is the exact failure
                                                                      this whole split exists to prevent.
installer-user-path.Tests.ps1                        ?    7 tests   <- SLOW, ADDED 2026-09-11 (installer
                                                                      PATH duplication fix). NO SOLO TIME -
                                                                      NOT MEASURED, and not to be derived. Its
                                                                      cost is ONE ISCC compile of a probe
                                                                      installer plus ONE silent run of it, on
                                                                      top of pwsh startup; that shape, not a
                                                                      number, is why it is SLOW. Where ISCC is
                                                                      absent its four behavioural rows SKIP
                                                                      and the three structural rows still run.
clavity-install.Tests.ps1                         7,9s   12 tests   <- SLOW, ADDED 2026-08-27. The one
                                                                      suite `test-scripts-slow` names from
                                                                      OUTSIDE scripts/tests, so it sat
                                                                      outside this table's population until
                                                                      that population was widened to every
                                                                      TRACKED suite. It ran in a gate with no
                                                                      row for weeks and nothing noticed -
                                                                      found twice, independently, before the
                                                                      blind spot itself was closed.
check-tracker-status.Tests.ps1                UNMEASURED  36 tests   <- SLOW, NEW 2026-10-08 (a child pwsh per row, ~3.5s each: ~90-110s contended; SLOW on purpose - the fast half is cap-adjacent. The driver measures it idle at the Task 10 gates.)
check-tracker-format-excerpt.Tests.ps1       UNMEASURED  11 tests   <- SLOW, NEW 2026-10-08 (a child pwsh per row, ~2s each; the driver measures it idle at the Task 10 gates.) 9 -> 11 2026-11-06 (the canonical-lead row + the no-'tracked ROADMAP' pin; the two new rows read files, no child pwsh)
run-pester-parallel.Tests.ps1                   511,2s  58 tests   <- 57 -> 58 2026-11-29 (a row pinning that the parent pre-creates the Pester registry root before any child starts, the Windows first-launch TestRegistry race; time not re-measured); 56 -> 57 2026-11-29 (ROADMAP 82: a row pinning that the parallel slow lane has no -Exclude, time not re-measured); 53 -> 56 2026-11-27 (ROADMAP 93 item 10: three -ShowMessages failed-container rows, time not re-measured); 50 -> 53 2026-10-29 (ROADMAP 93 item 7: three non-ASCII row-name rows, added after the re-measure, time not re-measured); RE-MEASURED 2026-10-29 (ROADMAP 93 item 8, at 50 tests) on the owner's Windows box (Intel i3-2310M, 4 logical CPUs; pwsh 7.6.9): two solo runs, 50 passed / 0 failed, wall 526,9s and 515,5s, Pester duration 519,0s and 511,2s (this figure is the warm run), CPU 24 to 27 % just before each run, Defender and indexing uncontrolled; the 55,0s below is the 2026-10-12 to 13 prototype-runner figure (its own load note names xrdp/Xorg, so a Linux box, row count not recorded) and is about ten times below this Windows run; the Linux session of 2026-10-29 reported 240 to 270s, not re-measured here. 45 -> 50 2026-10-27 (ROADMAP 93 item 4: -MinTests and -RequireSuite rows); SLOW, NEW 2026-10-12 (+1 row 2026-10-13: the ci-scripts.yml Linux job text pin; prototype runner; +6 rows for -Exclude, +3 for -ShowMessages, +1 for error-preference parity, same day; a child pwsh per row, each starting its own children; two solo runs 56,9s and 53,1s, box load uncontrolled - xrdp/Xorg and other sessions)
TestTemp.Tests.ps1                         UNMEASURED  16 tests   <- FAST, NEW 2026-10-08 (in-process, sub-second rows: Remove-TestPath, the shared temp root, the sweep, its once-per-run flag, the killed-run backup restore)
test-temp-discipline.Tests.ps1             UNMEASURED  4 tests    <- FAST, NEW 2026-10-08 (in-process scan of ~76 suite files, a few seconds)
clavity-dotnet-setup.Tests.ps1             UNMEASURED  14 tests   <- FAST, NEW 2026-10-13 (ROADMAP section 68, Branch R: one bash child per row with a logging agy shim, ~0.7s each, 8,6s wall for the file solo on a loaded Linux box; the driver measures it idle with the Branch R gates)
release-workflow-refs.Tests.ps1             UNMEASURED  20 tests   <- FAST, NEW 2026-10-13 (ROADMAP section 63, Branch R; 6 -> 20 same day: section 92 generalises the rows over the five member builds, +the notes checkout, +republish-member's two jobs; before that 5 -> 6: +the dotnet --version stamp wiring row, stale-client item: in-process regex over three workflow files, sub-second rows; 2,2s for the file solo including pwsh start)
clavity-ls-launcher-lib.Tests.ps1          UNMEASURED  17 tests   <- SLOW, NEW 2026-11-10 (agent-driven install Task 1: one bash child per row, each starting the lib and its fake cygpath/powershell.exe; 1 row WindowsOnly)
install-sh.Tests.ps1                       UNMEASURED  29 tests   <- SLOW, NEW 2026-11-10 (agent-driven install Task 3: one bash child per run, each starting install.sh, the real launcher lib and the fake claude/agy/curl/cygpath/powershell.exe; 3 rows LinuxOnly)
```

Every FAST row above was re-measured in ONE sweep on 2026-08-05 (the 292,09s sample below). The SLOW rows
were not touched and carry their older figures. Test COUNTS were all correct except the three suites this
change edited — so what decays here is TIMES, which is exactly why the section header calls them indicative.

**2026-09-13 — `agy-consult-recovery.Tests.ps1` joined SLOW (section 15 consult-recovery).** 29 tests,
registered in `test-scripts-slow`. Its runtime is dominated by ~6s-per-hook-invocation process-spawn
latency (this box appears to AV-scan each spawned `bash`/`git`/`date`/`ls`), so a full run measured
~240-320s — but ONLY UNDER CONTENTION; per the timing discipline that is not a clean figure. Its table row
carries that contended number, explicitly flagged; replace it with a clean idle two-run measurement when
the box is idle. The COUNT (29) is reliable. It is in the
SLOW half deliberately: it can never join `test-scripts-fast` at this per-call cost without blowing the
~600s fast cap.
