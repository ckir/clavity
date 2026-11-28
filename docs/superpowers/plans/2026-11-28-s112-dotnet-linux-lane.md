# Dotnet Linux CI lane (ROADMAP section 112, PR 1) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Run the dotnet test suites (`Clavity.Ls.Tests`, `Clavity.Integration.Tests`) on `ubuntu-latest` in CI, so the POSIX-guarded tests that return early on Windows are no longer vacuous.

**Architecture:** Add a SEPARATE job `test-linux` to the reusable workflow `.github/workflows/ci-dotnet.yml` (not a matrix leg of `test`). It is a non-canonical job: gated `if: ${{ !inputs.canonical_only }}`, emits no test count, and is skipped by the main-only `test-count.yml` snapshot. That needs a new `canonical_only` input on `ci-dotnet.yml` and `with: canonical_only: true` in `test-count.yml`'s `dotnet` call, mirroring how `ci-classic.yml` is wired. `just` is not on `ubuntu-latest`, so the job installs a pinned release with a SHA-256 check and a `just --version` oracle.

**Tech Stack:** GitHub Actions YAML, PowerShell/Pester (`scripts/tests/test-count-wiring.Tests.ps1`), `just`, `actionlint`.

**Spec:** `docs/superpowers/specs/2026-11-28-roadmap-reconcile-and-prerelease-fixes-design.md` ("PR 1"), and ROADMAP section 112 (rewritten by PR 0, #148).

## Global Constraints

- Branch `ci/s112-dotnet-linux-lane` from a fresh `main`. PR 0 (#148) rewrites the section 112 text, so Task 6 (the ROADMAP flip) needs #148 merged; Tasks 1-5 do not.
- Commit types `ci` and `docs` only: only the already-present `feat(dotnet)` macOS commit sets the 0.21.0 bump. If the first Linux run forces a test or product fix, that commit uses `test` or `fix` and may change the release derivation: tell the owner before pushing it and re-check with `scripts/compute-release.ps1`.
- The new job: `runs-on: ubuntu-latest`, `timeout-minutes: 30` (the precedent is the Linux Pester job, `ci-scripts.yml:594`), `if: ${{ !inputs.canonical_only }}`, NO `emit-test-count.ps1` step, no `Tee-Object` (the wiring test allows exactly one emitter per suite, and it must stay the Windows `test` job).
- Actions are pinned by TAG in this repo (`actions/checkout@v7`, `actions/setup-dotnet@v6`; measured: no workflow in `.github/workflows` pins a 40-hex SHA), so the new job uses the same tags as the Windows job. The design's phrase "pin actions by SHA" did not match the repo; this plan follows the repo.
- `just` install: version `1.59.0` (published 2026-10-15), asset `just-1.59.0-x86_64-unknown-linux-musl.tar.gz`, SHA-256 `409044617b6f06517c1035e55ca38c8c856ff8b650e41bc2aa1ef82d5903a23e` (checked two ways on 2026-11-28: the release's `SHA256SUMS` line and `sha256sum` of the downloaded file agree). Oracle: `just --version` must equal `just 1.59.0`. The archive holds `just` at its root (`tar -tzf` listing).
- The workflow file keeps its licence header; `just check-licensing` must stay green.
- The first CI run of the PR must be green before merge. An environment-specific red is fixed in the PR, never waived. A deliberately broken mutant is never pushed (pushes are owner-gated and a red PR trips `merge-gate.yml`).
- Pushes and PR creation are owner-gated. Never run `just release`, never push a `clavity-v*` tag.

## Review Focus

- `inputs.canonical_only` is undefined on `push` and `pull_request` events: `!inputs.canonical_only` must evaluate true there, or the Linux job would never run on a PR. (`ci-classic.yml` relies on the same; Task 3 and the Task 2 row verify the expression text, and the PR's first run proves it.)
- A job added to a workflow that declares no `canonical_only` input would look gated while skipping nothing: the wiring test already forbids it, which is why the input is added in the same commit.
- A tampered or truncated download: the SHA-256 check must FAIL the step (proved by a wrong-digest mutant in Task 4, not assumed).
- A `just` that installs but is the wrong version: the `just --version` oracle compares the whole string.
- The Linux job accidentally becoming the badge source: `Get-Emitter` must still find exactly one emitter per suite, in job `test`.
- A hung test holding a runner for the 6 h default: `timeout-minutes: 30`.
- Linux-only red in tests that "pass" on Windows because they early-return (about 40 test cases): the first CI run is the oracle; Task 7 states what to do on red.

---

### Task 1: Preflight (no edits)

**Files:** none modified.

- [ ] **Step 1: Branch and tree.** `git fetch origin main && git switch -c ci/s112-dotnet-linux-lane origin/main`. Expected: clean tree on the new branch. If #148 is not merged yet, say so in the ledger: Task 6 waits.
- [ ] **Step 2: Baseline of the oracle suites.** From `clavity-dotnet/`, `just test` (run it in the background, redirect to `/tmp/s112-baseline.log`, read its tail). Expected: both projects pass (930 and 249 tests at plan time); record the counts and the wall time (a warm figure; two runs if you quote a time, and make no other tool calls while it runs).
- [ ] **Step 3: Baseline of the wiring suite.** `pwsh -NoProfile -Command "$r = Invoke-Pester scripts/tests/test-count-wiring.Tests.ps1 -Output Minimal -PassThru; 'passed=' + $r.PassedCount + ' failed=' + $r.FailedCount"`. Expected: `failed=0` (128 tests at plan time). Always read `failed=` from `-PassThru`: `Invoke-Pester -Output Minimal` alone exits 0 even with failures (measured by the panel), so an exit code proves nothing here. Record the count: Task 3 updates `scripts/tests/_partition.md` (the `test-count-wiring.Tests.ps1` row near line 604) to the new count.
- [ ] **Step 4: Baseline of `actionlint`.** `actionlint .github/workflows/ci-dotnet.yml .github/workflows/test-count.yml`. Expected: no output (it is on this box at `~/.local/bin/actionlint`). If it reports something already, record it as pre-existing.
- [ ] **Step 5: Re-measure the early-return count.** `grep -rn --include=*.cs -F 'OperatingSystem.IsWindows()) return;' clavity-dotnet/tests | wc -l` (42 at plan time; this is the figure ROADMAP section 112 quotes. A looser regex gives 48 because it also matches Windows-only tests that return when NOT on Windows, so do not use it). The number goes in the PR description, not in code.

### Task 2: Pin the new wiring first (RED)

**Files:** Modify `scripts/tests/test-count-wiring.Tests.ps1` (the `Context 'inputs'` rows near lines 249-278, and the non-canonical-job rows near lines 380-396 stay as they are).

**Interfaces:** Produces the expected shape of `ci-dotnet.yml` and `test-count.yml` that Task 3 satisfies.

- [ ] **Step 1: Replace the row `ci-dotnet.yml is callable and declares no inputs`** with `ci-dotnet.yml declares only canonical_only (boolean, default false)`, asserting the same four facts the `ci-classic.yml` row asserts (workflow is callable; the inputs keys are exactly `@('canonical_only')`; `type` is `boolean`; `default` is a `[bool]` `$false`). Copy the shape of the `ci-classic.yml` row, changing only the workflow name.
- [ ] **Step 2: Replace the row `test-count.yml calls dotnet with no inputs`** with `test-count.yml calls dotnet with exactly canonical_only: true`, mirroring the existing `classic` row (keys exactly `@('canonical_only')`, value is a `[bool]` `$true`).
- [ ] **Step 3: Add the rows that pin the new job** in the same file, in the context that holds the other per-job rows (find it with `grep -n "canonical job" scripts/tests/test-count-wiring.Tests.ps1`). The parser is `ConvertFrom-Json -AsHashtable` over yq output (measured: integers arrive as `[long]`), so assert on values, not on `[int]`. Every assertion about the install step reads its `run` text with COMMENT LINES REMOVED (lines whose first non-space character is `#`), because a commented-out `sha256sum` line must not satisfy a row. Name and assert:
  - `ci-dotnet.yml test-linux is a bounded ubuntu job`: `runs-on` is exactly `ubuntu-latest`; `timeout-minutes` is a `[long]` or `[int]` with `1 <= value <= 45` (45 is `merge-gate.yml`'s wait budget: a longer timeout could outlive the gate); the job has no `continue-on-error`; its `if` is exactly `Expr '!inputs.canonical_only'`; `defaults.run.working-directory` is exactly `clavity-dotnet` (without it `just` would run the root `justfile`).
  - `ci-dotnet.yml test-linux verifies the just archive before unpacking it`: the step named `Install just` has `shell` exactly `bash`, no `if`, no `continue-on-error`; its active lines include `set -euo pipefail`; `env.JUST_SHA256` matches `^[0-9a-f]{64}$` and `env.JUST_VERSION` is non-empty; exactly one active line is the check `echo "${JUST_SHA256}  $RUNNER_TEMP/$archive" | sha256sum --check --strict -` with nothing after the final `-` (so no `|| true`, `&&` or `;`); the `curl` line writes to that same `"$RUNNER_TEMP/$archive"`; the check line EXISTS and comes before the active `tar -xzf` line (assert existence first: a missing line must fail, not compare `-1`); an active line compares the whole `--version` output with `"just ${JUST_VERSION}"` and exits 1 on mismatch.
  - `ci-dotnet.yml test-linux runs the same recipe as the Windows job`: after the `Install just` step there is a step whose `run` is exactly `just test`, with no `if` and no `continue-on-error`.
  Do NOT add a row that duplicates `runs no job on a canonical_only snapshot except its canonical jobs`: it already requires the `if:` on `test-linux` and the input.
- [ ] **Step 4: Run it and watch it fail.** The same `-PassThru` command as Task 1 Step 3. Expected: `failed=5` (the two rewritten rows and the three new ones, and nothing else). If another row fails, read it: the plan missed a coupling, ledger a ruling.
- [ ] **Step 5: Commit nothing yet** (a red tree is not committed); continue to Task 3.

### Task 3: The workflow change (GREEN)

**Files:** Modify `.github/workflows/ci-dotnet.yml`, `.github/workflows/test-count.yml`, `scripts/tests/_partition.md`.

- [ ] **Step 1: `ci-dotnet.yml` input.** Under `on: workflow_call:` add, before `outputs:`, an `inputs:` block with `canonical_only` exactly like `ci-classic.yml:22-27`: description `'Run only the canonical (windows) test job; skip the extra Linux lane'`, `type: boolean`, `required: false`, `default: false`. Update the header comment of the workflow to say the Linux lane exists and why (ROADMAP section 112).
- [ ] **Step 2: `ci-dotnet.yml` job.** Add job `test-linux` after `test`, exactly:

```yaml
  # The dotnet tests that begin `if (OperatingSystem.IsWindows()) return;` pass vacuously on the Windows job above; this lane runs them
  # (ROADMAP section 112). It is NOT canonical: it emits no test count (the badge stays the single Windows job) and is skipped on the
  # main-only test-count snapshot (scripts/tests/test-count-wiring.Tests.ps1 requires that gate for every non-canonical job).
  test-linux:
    if: ${{ !inputs.canonical_only }}
    runs-on: ubuntu-latest
    timeout-minutes: 30
    defaults:
      run:
        working-directory: clavity-dotnet
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with:
          dotnet-version: '10.0.x'
      - run: dotnet build
      - name: Install just
        shell: bash
        # `just` is not preinstalled on ubuntu-latest and there is no choco. A pinned release archive, its SHA-256 checked BEFORE it is
        # unpacked, and `just --version` as the oracle (same idea as the Windows job's step, with an integrity check instead of a feed).
        env:
          JUST_VERSION: '1.59.0'
          JUST_SHA256: '409044617b6f06517c1035e55ca38c8c856ff8b650e41bc2aa1ef82d5903a23e'
        run: |
          set -euo pipefail
          archive="just-${JUST_VERSION}-x86_64-unknown-linux-musl.tar.gz"
          dest="$RUNNER_TEMP/just-bin"
          mkdir -p "$dest"
          curl --fail --silent --show-error --location --retry 3 --retry-delay 5 \
            -o "$RUNNER_TEMP/$archive" "https://github.com/casey/just/releases/download/${JUST_VERSION}/${archive}"
          echo "${JUST_SHA256}  $RUNNER_TEMP/$archive" | sha256sum --check --strict -
          tar -xzf "$RUNNER_TEMP/$archive" -C "$dest" just
          echo "$dest" >> "$GITHUB_PATH"
          v="$("$dest/just" --version)"
          [ "$v" = "just ${JUST_VERSION}" ] || { echo "just install failed: got '$v'"; exit 1; }
          echo "$v"
      - run: just test
```
- [ ] **Step 3: `test-count.yml`.** Give the `dotnet` job a `with:` block: `canonical_only: true` (same shape as the `classic` job's).
- [ ] **Step 4: Lint and wiring.** `actionlint .github/workflows/ci-dotnet.yml .github/workflows/test-count.yml` (expected: no output; note `actionlint` does NOT check that a `with:` key matches the called workflow's inputs, which is why the Task 2 row on `test-count.yml` exists) and the `-PassThru` command (expected: `failed=0`). Record the new test count.
- [ ] **Step 5: `_partition.md`.** Set the `test-count-wiring.Tests.ps1` row's test count (near line 604) to the measured number from Step 4. Then run the same `-PassThru` form on `scripts/tests/test-suite-registration.Tests.ps1`. Expected: `failed=0` (the registration oracle compares the stated count with what discovery reports; a stale count is the failure it exists for).

### Task 4: Prove the install step and the new rows are not vacuous

**Files:** none committed (scratch under `/tmp/s112-proof/`).

- [ ] **Step 1: Run the real install snippet locally.** Extract the `run:` text with `yq '.jobs.test-linux.steps[] | select(.name == "Install just") | .run' .github/workflows/ci-dotnet.yml` (yq v4 is on this box; `ConvertFrom-Yaml` is not) and the two `env:` values the same way, into `/tmp/s112-proof/install.sh`. Every run below uses a FRESH `RUNNER_TEMP=$(mktemp -d)` and a fresh `GITHUB_PATH` file, so one run cannot leave a `just` behind for the next. Run with `bash`. Expected: prints `just 1.59.0`, exit 0, the `just-bin` directory is in the `GITHUB_PATH` file.
- [ ] **Step 2: Mutant 1, wrong digest.** Fresh dirs, `JUST_SHA256` with its last hex digit changed. Expected: non-zero exit at `sha256sum --check`, AND no `just-bin/just` file exists in that fresh `RUNNER_TEMP` (so `tar` never ran).
- [ ] **Step 3: Mutant 2, the oracle can fail.** The digest passes only for the real archive, so mutate the snippet instead: in a copy of `install.sh` change the expected string in the oracle line from `just ${JUST_VERSION}` to `just 0.0.0`. Expected: non-zero exit with the message `just install failed: got 'just 1.59.0'` (this proves the `--version` line itself can fail, which a wrong-version environment variable cannot reach because the digest check aborts first).
- [ ] **Step 4: Mutants of the workflow and the rows.** Apply each mutation to a copy of the workflow (or a reverted edit), run the wiring suite with `-PassThru`, and record the exact row names that went red. Each must turn at least its named row red and nothing unexplained: M1 remove the job's `if:`; M2 remove `timeout-minutes`; M3 set `timeout-minutes: 360`; M4 delete the `canonical_only` input (expect TWO rows: the inputs row and `runs no job on a canonical_only snapshot ...`); M5 remove `with:` from `test-count.yml`'s `dotnet` job; M6 move `tar -xzf` above the `sha256sum` line; M7 comment out the `sha256sum` line; M8 append `|| true` to it; M9 delete `JUST_SHA256` from `env`; M10 delete `defaults.run.working-directory`; M11 put `continue-on-error: true` on the `just test` step; M12 change that step to `just --version`. A mutant that leaves the suite green means a row is vacuous: fix the row, not the mutant. Restore after each (`git diff` must show only the Task 3 change).


### Task 5: Commit the lane

**Files:** the files of Tasks 2 and 3.

- [ ] **Step 1: Gates.** `just check-control-bytes`, `just check-licensing`, `pwsh -NoProfile -File scripts/check-roadmap-claims.ps1` (unchanged ROADMAP, expected green), and the two Pester suites from Task 3. Expected: all green.
- [ ] **Step 2: Commit.** `git add .github/workflows/ci-dotnet.yml .github/workflows/test-count.yml scripts/tests/test-count-wiring.Tests.ps1 scripts/tests/_partition.md && git commit -m "ci(dotnet): run the dotnet suites on ubuntu-latest too (ROADMAP section 112)"` with the session's attribution trailer.

### Task 6: Mark section 112 IMPLEMENTED (needs #148 merged)

**Files:** Modify `clavity-dotnet/ROADMAP.md` (`### §112`).

- [ ] **Step 1: Rebase on `main` once #148 is merged** (`git fetch origin main && git rebase origin/main`); if it is not merged, stop here and report that Task 6 waits.
- [ ] **Step 2: Flip the status.** Replace the status line with `**Status:** IMPLEMENTED 2026-11-28 - built on branch ci/s112-dotnet-linux-lane (`<sha of the Task 5 commit>`), awaiting merge; the first CI run on the PR is the oracle.` and keep the old line as `> **Previous status:** ...`. Replace the "Decided 2026-11-28 ..." paragraph's future tense with what was built (job name, input, pins, `just` install), and state what was NOT measured: CI minutes are "not yet measured" here; PR 6 records the wall time from the merged run (this PR never edits `clavity-dotnet/ROADMAP.md` after its first CI run, because that edit would re-trigger the full CI for a number). Do not claim SHIPPED or add `**Released:**` (PR 6 flips it after the merge).
- [ ] **Step 3: Gates and commit.** `just check-tracker-status`, `just check-control-bytes`, `just check-licensing`, `check-roadmap-claims.ps1`; commit `docs(dotnet): mark ROADMAP section 112 implemented`.

### Task 7: Review, push, first CI run (owner-gated)

- [ ] **Step 1: AGY-CAPSTONE** on the committed range (`origin/main..HEAD`): this changes executable CI config and its tests, so run the discipline (brief with the diff, mutants from Task 4, adversarial seats, rounds until GREEN or the owner waives). Verify every peer claim by measurement before folding.
- [ ] **Step 2: Hand to the owner.** Report: commits, the Task 4 mutant table, the counts, and the capstone verdict. Do not push; ask for the push-and-PR decision.
- [ ] **Step 3: After the owner pushes, read the first run** (`gh run list`/`gh pr checks`): `test-linux` must be green, and `test` (Windows) still green. If `test-linux` is red because of a Linux-only test failure, it is a real finding: reproduce locally on Linux if possible, fix in this PR (a test or product fix is a separate commit with its own failing-test-first proof), never skip the test to get green. Record the job's wall time in the PR description (and in PR 6's flip of section 112), not in a new commit to this PR. A fix commit made after the capstone gets its own capstone round on that range. If a red is an image or network problem (the `just` download), fix the step, not the digest.
- [ ] **Step 4: After the owner merges, read the first `test-count` run on `main`** (`gh run list --workflow test-count.yml --limit 1`, then `gh run view`): that workflow never runs on a PR, so this is the only check that its `dotnet` call accepts `canonical_only: true` (`actionlint` does not cross-check it). Expected: the `dotnet / test-linux` job is skipped, `dotnet / test` still emits the counts, and the badge numbers equal the previous snapshot's dotnet counts. If the run fails, fix it in a new PR at once.
- [ ] **Step 5: Update the memory index** with the PR number, the first-run result and the resume point (next: PR 2, test hygiene).
