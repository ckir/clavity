# clavity umbrella — ROADMAP

> **Superseded (2026-07-11):** the branch-per-tool / `plugins/<tool>/` model described below was
> replaced by the monorepo layout — see the root README.

> **Umbrella roadmap.** This repository is a **host for several independently-released tools** under the
> `clavity` brand. Each tool follows one pattern — code on its own branch; a plugin under
> `plugins/<tool>/` on `main`; an Inno-Setup installer; its own `<tool>-v<N>` release lineage — see
> [`docs/hosting-a-tool.md`](../docs/hosting-a-tool.md). This file carries an umbrella overview, a tool
> index, and one roadmap section per hosted tool.

## Hosted tools
| Tool | What it is | Release lineage |
|------|-----------|-----------------|
| [`clavity`](#clavity) | Pairs Claude with a live Antigravity (`agy`) peer (dotnet + classic variants). | `clavity-v<N>` |
| [`ghidrust`](#ghidrust) | Drives a persistent headless Ghidra JVM — 19 reverse-engineering tools over MCP (v1.0 attaches to an analyzed project). | `ghidrust-v<N>` |

*(New tools add a row here and a `# <tool>` section below during onboarding — see the playbook, Phase B.)*

---

# clavity

> **Live roadmap — reconciled 2026-06-30.** This file is the single forward-looking source of truth.
> It supersedes the original 2026-06-16 driving-session roadmap (now folded into **§ Shipped — history**
> below). **Entry format (since 2026-10-08):** every section below is written to [`docs/tracker-format.md`](../docs/tracker-format.md) -
> a title-only heading, then one `**Status:** <TOKEN> <date> - <line>` line; `just check-tracker-status` enforces it and `-List` prints the open items. Detail for each item lives in `docs/superpowers/specs/` + `docs/superpowers/plans/`; this file
> tracks **what is done** and **what is next, in order**.

---

## What clavity is now

clavity pairs **Claude** with a live **Antigravity (`agy`)** peer. It ships in **two variants**:

- **clavity-dotnet** — .NET 10, binary **`clavity-ls`**, drives agy over its **Language Server** (gRPC/h2c)
  via the `agy_look` / `agy_status` / `agy_ask` MCP tools. **SHIPPED**: one-command Windows installer
  (`clavity-dotnet-setup-<version>.exe`), Add/Remove-Programs uninstall, release CI.
- **clavity-classic** — Rust, binary **`clavity`**, drives agy over **psmux** + the **agentmemory signal bus**
  (`clavity ask` / `await-reply` / `ping`, `delegate_to_antigravity`). Source lives at `clavity-classic/` on
  `main` (monorepo). **SHIPPED**: one-command Windows installer (`clavity-classic-setup-<version>.exe` +
  `.sha256`), per-user, mutual-exclusion with dotnet, opt-in `agy-mcp-bridge` add-on, release CI.
  (Also buildable from source with `just build` in `clavity-classic/`.)

Under the cohesive distribution model, **agy-autotrain** (the agy-driving-perfection learning loop) and
**commonmemory** (shared Claude⇄agy notebook over agentmemory) are **not** dotnet installer checkboxes — each
ships as its own standalone, plugin-only `Setup.exe` (own AppId, own scoped marketplace), installed
independently of clavity-dotnet. Classic has no plugin tree, so its installer (Option A) ships **only** the
opt-in `agy-mcp-bridge` add-on.

The two variants are **mutually exclusive** on a machine (the installers refuse to co-install).

---

## ✅ Shipped

### clavity-dotnet — releases

> 🔴 **THIS LIST STOPS AT v0.1.9 AND THE PLUGIN IS AT 0.7.0** (checked 2026-08-06 against
> `clavity-dotnet/plugin/plugin.json`; umbrella tags run `clavity-v12`…`clavity-v17`). Everything from
> 0.2.0 to 0.7.0 is missing here. **`CHANGELOG.md` is the current record and is generated — read it, not
> this section, for what shipped when.** The list below is kept because its entries carry the *reasoning*
> behind each early release, which a generated changelog does not; it is history, not a status board.
> `clavity-dotnet/CLAUDE.md` claims both files "stay current" — for this one that has not been true since
> 0.1.9, and backfilling six minors from commit messages would manufacture recollection rather than record it.

- **v0.1.0–v0.1.4** — packaging: Inno installer + PowerShell chooser + release CI + silent install/uninstall
  CI smoke; mutual-exclusion guard; per-user (`%LOCALAPPDATA%` + HKCU), unsigned. (v0.1.1–v0.1.4 were
  installer-hang fixes culminating in a fully CI-green silent lifecycle — the lesson that birthed local-ISCC
  verification, now standard.)
- **v0.1.5** — agy-tab launch fix: `wt` split `;` in the inline pwsh script → base64 `pwsh -EncodedCommand`.
- **v0.1.6** — `agy_ask`/`agy_look` decode agy's **reply prose** (modeled `CascadeAssistantOutput`, trajectory
  field 20.1; `BoundedView` reads assistant text, not just user input).
- **v0.1.7** — `agy_ask` returns agy's **full reply**: differentiated view caps (LOOK keeps the 8 KB/1 KB glance;
  ASK uses 32 KB total / 16 KB per-step) + **newest-first fill** so a noisy delta can't re-truncate the answer.
  (Closed the 1 000-char/step `BoundedView` cap that truncated long design consults.)
- **v0.1.8** — agy always launches with `--dangerously-skip-permissions` (the paired agy is driven headless, so
  its interactive permission prompts would otherwise stall the bus round-trip).
- **v0.1.9** — dynamic send-model resolution: `agy_ask` drives with the conversation's **own last-used model**
  (read from the trajectory step-metadata) → agy's catalog **default** for a brand-new conversation → legacy `1037`
  fallback; a model deprecated out of the live catalog stops the drive with an actionable error, and the chosen
  model + source is surfaced on stderr. Ends the hard-coded-model silent-break (agy model renumbers no longer
  mis-drive the peer).

### clavity-classic — releases
- **v0.1.0** — first packaged release: no-Rust-toolchain Windows installer (`clavity-classic-setup.exe` +
  `.sha256`) + release CI. The **golden-header injection** epic (Spec A) + the **Option A installer** (Spec B),
  build order **7.3 → 7.8 → 7.1 → 7.2**, all shipped:
  - **7.3** golden-header injection in the Rust crate (`src/golden_header.rs`; `clavity curate-commit`; doctor status).
  - **7.8** shared build recipe (`scripts/build-classic-release.ps1`): `cargo build --release --locked` + staged
    bridge runtime whitelist, hard `.env`-leak assertion.
  - **7.1** Inno installer (`installer/clavity-classic.iss`, **Option A — minimal/honest**): binary→PATH, HKCU
    mutual-exclusion marker + bidirectional refuse vs dotnet, opt-in `agy-mcp-bridge` add-on (uv prereq, `.env`
    hard-excluded), responder-skill teardown, golden-header zombie rename, informed `.env` keep/purge,
    guided-manual wiring docs. Plan got a 4-lens AGY-AFTER (13 defects folded); the ISCC compile + a re-tag CI
    fix were caught by the local/CI gates, not review.
  - **7.2** release CI (`release-clavity-classic.yml`): 4-way version triangulation, tag-lineage guard, blocking
    timeout-bounded smokes (install/uninstall, mutual-exclusion, `.env`-exclusion), atomic publish.
  - **Bridge hardening** (`bd8ec8f`): `server.py` scrubs host AI keys from the delegated sub-agent's env
    (confused-deputy fix) and passes the Gemini key explicitly to the SDK. (Residual: the closed `localharness`
    re-export is inconclusive but mitigated — sub-agent `run_command` is blocked in the current headless posture.)

### clavity-dotnet — engineering increments (all merged to `main`)
- **.NET port, increment 1 (T1–T10)** — LS discovery, h2c framing (live-proven + CI-pinned), `LsClient`,
  the `agy_look`/`agy_status`/`agy_ask` MCP surface, live write path (model-id reverse-engineered).
- **Multi-session pairing** — N independent Claude⇄agy pairs in a shared agy tree; per-session `--log-file`→port
  discovery, identity via `CLAVITY_AGY_LOG`/`CLAVITY_SESSION_ID`, convId from the LS (ConversationLocator retired),
  log retention, ModalGuard. Live-proven with two concurrent agy instances.
- **Product-structure refactors** — golden-header injection moved skill→binary (`clavity-ls curate-commit` writes,
  the binary reads+prepends per ask); anti-misfire driving protocol merged into the core driving skills;
  `driving-agy` deleted; bundled `clavity-dotnet` plugin + marketplace entry.
- **RIGHT-TOOL tooling discipline** — declarative `.claude/recommended-tools.json` + SessionStart presence-check
  hook + remote-iteration circuit-breaker (ISCC declared; local installer verification is now standard).

---

## ▶ Forward backlog (in priority order)

### 0. DISCIPLINE EFFICACY — stop confirming presence and calling it proof

**Status:** SHIPPED 2026-08-07 - merged to main in `40f9eaa1`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ~~▶ TOP PRIORITY~~ → ~~**one defect fix (step 1b); owner ruling 2026-08-06**~~ → ✅ **ALL RATIFIED STEPS SHIPPED 2026-08-07 (2, 1a, 1b); the witness trial was KILLED, not deferred. Two coverage holes accepted — see item 1b.**

Numbered `0` deliberately: this list is priority-ordered, and renumbering 1-11 would invalidate every
existing citation to §7 and §8. Owner-directed 2026-08-04. **The deferral is DISCHARGED: it waited on the
AGY-ANOMALIES capture-gap build, because the instrumentation attaches to that code and had to be written
against it rather than against a description of it. That build shipped as `clavity-v16` (dotnet `0.6.0`),
verified installed 2026-08-04, so the code now exists to build upon.**

**The failure, stated exactly.** v15 shipped the AGY-ANOMALIES discipline. The install was faithful —
installed plugin `0.5.0` matches the `clavity-v15` tag file-for-file, verified 2026-08-04, so packaging
and delivery were never the bug. A session confirmed the hooks fire as designed. They did. And the
discipline still produced nothing, because the capture side did not exist: a driver working DIRECTLY, not
dispatching, got no push at any moment. The gap surfaced only when an agent in an unrelated project, two
tabs away, hit it while doing ordinary work.

**Every gate in this repo measures PRESENCE. None measures EFFICACY.** Byte-parity, pure-ASCII, mirrored
pairs, `seed-sync-check`, registration structure, "all 3 registered", "installs verified live" — all
answer *is the file there and wired up?*, and all were correct about v15. The unasked question is *did a
session that noticed a defect end up with an entry in `.clavity/local-anomalies.md`?* This is the same
class §6 already names for a different discipline — *"delivers knowledge without validating that driving
actually improved (delivery != outcome)"* — recorded there and never actioned. Two independent
disciplines have now hit it; treat it as the general defect it is.

**Why the confirming session was a worthless witness, and no amount of care fixes it:**
1. it was inside the build, holding the design in context, so "did it fire?" gets reconstructed rather
   than observed;
2. **silence and absence are indistinguishable** — this epic's own thesis, applied one level up to its
   own verification;
3. nothing the hooks emit identifies itself, so a stale install and a current one look identical.

**The exact code to build upon** (all three files EXIST as of `d0b4cb1` — cite these, do not invent):

| file (mirrored in `clavity-classic/plugin/hooks/`) | message defined | envelope emitted | jq-absent fallback |
|---|---|---|---|
| `clavity-dotnet/plugin/hooks/agy-anomaly-capture-reminder.sh` | `:31` | `:52` | `:39-43` |
| `clavity-dotnet/plugin/hooks/agy-anomaly-dispatch-reminder.sh` | `:43` | `:61` | `:48-52` |
| `clavity-dotnet/plugin/hooks/agy-anomaly-model-notice.sh` | `:44` | `:45` | `:19-21` (exits silently) |

Behaviour is pinned by `scripts/tests/agy-anomaly-{capture-reminder,dispatch-reminder,model-notice}.Tests.ps1`
and registration by `scripts/tests/plugin-hooks-registration.Tests.ps1`. **Any message change must hold
the byte ban** (no backtick, apostrophe, double quote, backslash — the last two break the hand-built
envelope on the jq-absent path, measured) **and keep the jq and no-jq paths byte-identical**, both
already asserted.

**PARITY IS A REQUIREMENT, NOT A FOLLOW-UP — and it is what makes mechanism 1 hard.** Whatever ships here
ships to **both drivers**, byte-identically: the three hooks above are mirrored in
`clavity-classic/plugin/hooks/` and verified `IDENTICAL` (2026-08-04). Two gates already enforce it and
will fail the moment a driver drifts — `scripts/tests/plugin-hooks-payload.Tests.ps1` (per-file byte
parity across the two hook dirs) and the whole-`.hooks` deny-list catch-all in
`scripts/check-seed-artifacts-synced.sh`, which compares every registered event by content.

That constraint bites mechanism 1 directly: **a byte-identical hook body cannot carry a per-driver
literal.** This is a solved problem in this repo, not a new one — `docs/agy-disciplines-marker-contract.md:13`
records the same collision for the discipline markers and its decision (**Option S**: a single
discipline-keyed name with no `<plugin-id>` prefix, justified there by exactly this byte-identity
constraint plus the fact that the two drivers are mutually exclusive). **Read that decision before
designing the stamp; the same reasoning and the same trap apply.** A stamp that differs per driver is not
a stamp, it is a parity break that both gates above will reject.

> ### 🔴 OWNER RULING 2026-08-06 — §0 IS SPLIT. Part one is a DEFECT; the trial is KILLED.
>
> **The Phase-2 gate asked whether to override the bar for §0. The owner's answer reframed it: §0 was two
> different things wearing one number, and they get opposite dispositions.**
>
> - **✅ STEP 1b — RECLASSIFIED AS A DEFECT, to be fixed.** No override was needed, because it is not a
>   validation task. Measured: every anomaly-capture prompt sits behind a precondition — a **dispatch**
>   (`PreToolUse` matcher `Agent|Task`), a **compaction** (`PreCompact`), or one of three named skills
>   (`agy-seam-inject.sh`). `SessionStart` only nags about anomalies **already recorded**; it never asks for
>   a new one. **So for a user running ordinary short or medium sessions — no subagents, no compaction —
>   the capture discipline never prompts at all.** It is installed, registered, and inert, and the user has
>   no way to tell. This entry called it *"a DEFECT IN v16, not new work"* from the start; it was the bar
>   that was being misapplied, not the item that was overreaching.
> - **🚫 STEP 3, THE OUTSIDE-WITNESS TRIAL — KILLED (clause 1).** It is a validation harness: it would tell
>   us whether the disciplines change behaviour, which is an **unvalidated assumption**, not a false
>   diagnostic. Killed consistently with §4 and §6, both killed on identical reasoning in this same sweep.
>   **Widening clause 1 to admit it readmits every unbuilt validation harness in the repo.**
>
> ⚠️ **ACCEPTED COST OF THIS RULING, recorded so it is not rediscovered as a surprise:** the trial was the
> only step that would ever have demonstrated the disciplines work on an unprimed user. Killing it leaves
> the product's central claim — "delivers better driving" — **still unproven, now with better plumbing
> underneath it.** That is a deliberate trade, made with the alternative stated.
>
> ➡️ **§0 is therefore no longer a `▶ TOP PRIORITY` epic. It is one small bug fix (step 1b).** The
> demotion is deliberate. Items 2 and 1a already shipped (below); with the trial killed, 1b is all that
> remains.
>
> ✅ **UPDATE 2026-08-07 — step 1b has SHIPPED, so §0 has no unbuilt remainder.** Detail and the two
> accepted coverage holes are in the WHICH-STEPS-SHIPPED block below. The text above is kept as written
> because it is the reasoning that produced the demotion.

> ### 📏 WHICH STEPS HAVE SHIPPED — measured 2026-08-06 (open-work sweep, Phase 1 Task 4 Step 1)
>
> **§0 is PARTIALLY SHIPPED: two of its three ratified steps are done.** This measurement exists because
> ranking a partly-built item as unstarted is the error that sweep was run to remove. **No disposition is
> recorded here — §0 goes to the owner gate.**
>
> - **Item 2, the static contract stamp — ✅ SHIPPED** (`29372b4` *"feat(hooks): AGY-ANOMALIES contract
>   stamp"*). The literal `AGY-ANOMALIES/1` is live in three hooks —
>   `agy-anomaly-model-notice.sh:77`, `agy-anomaly-dispatch-reminder.sh:43`,
>   `agy-anomaly-capture-reminder.sh:31` — and pinned by `scripts/tests/agy-anomaly-contract-stamp.Tests.ps1`,
>   which is the test this entry asked for against a stale stamp.
> - **Item 1a, the MEASURE half — ✅ SHIPPED.** `scripts/discipline-reaching-report.ps1` reads
>   `hookName` / `hook_additional_context` and counts deliveries by the stamp, with two suites
>   (`agy-discipline-reaching.Tests.ps1`, `discipline-reaching-report.Tests.ps1`).
> - **Item 1b, the PROMPT half — ✅ SHIPPED 2026-08-07** (`40f9eaa` the hook, `a527020` the classic mirror,
>   `58afde2` the registration). It shipped on **`UserPromptSubmit`**, registered **bare** in both driver
>   manifests, with the discrimination done inside `agy-anomaly-capture-reminder.sh`. A `matcher` was NOT
>   used: nothing establishes that one is evaluated against prompt text for this event, and both
>   first-party plugins that register it match in-script. The hook takes the event name as `$1`, selects a
>   prompt-specific message, and emits `hookSpecificOutput` — measured to be the arm that reaches the model
>   for this event, where `PreCompact` requires top-level `systemMessage`. Gated to **at most one emission
>   per session, never on the first prompt.** Pinned by `scripts/tests/agy-anomaly-capture-reminder.Tests.ps1`
>   (11 new tests) and `scripts/tests/plugin-hooks-registration.Tests.ps1`.
>
>   **PROVENANCE — the measurement that made this work necessary, kept deliberately.** Before the fix,
>   measured against `plugin/hooks/hooks.json`: every anomaly-capture prompt sat behind a precondition —
>   `PreToolUse` matcher `Agent|Task` (needs a **dispatch**), `SessionStart` ×2 (triage notices for
>   anomalies that already exist, not a capture prompt), `PreCompact` (needs a **compaction**). *"The count
>   of hooks that prompt a driver working DIRECTLY is still ZERO ... There is no `UserPromptSubmit`
>   registration."* That count is now **one**.
>
>   🔴 **TWO ACCEPTED COVERAGE HOLES. Neither is closed, and 1b must not be read as closing them.**
>   1. **A session containing exactly one user prompt is unreachable.** The gate deliberately does not fire
>      on the first prompt, because at that moment the driver has done no work and can have observed
>      nothing; prompting there trains the reflexive "none" answer the capture-gap spec records as worse
>      than no prompt. The only events landing *after* work in a one-prompt session are `Stop` (withdrawn)
>      and `SessionEnd` (measured dead — `${CLAUDE_PLUGIN_ROOT}` does not resolve there, cancelled 3/3, see
>      the SessionEnd measurement below). **Owner-accepted 2026-08-07.**
>   2. **A message injected into a RUNNING turn does not raise `UserPromptSubmit` at all.** Measured
>      2026-08-07 during the Task 0 envelope probe: a registered sentinel recorded exactly one firing across
>      a window containing both a mid-turn message and a fresh turn, with the session id unchanged
>      throughout (so no restart, and the registration was live for both). **This hole was NOT known when
>      the item was ratified and is recorded here rather than discovered later.**
>
>   The mechanism that would have covered hole 1 is the outside-witness trial, which this epic's own owner
>   ruling **KILLED** (see the ruling block above). Do not reopen the trial to close it.
> - **Item 3, the outside-witness trial — ❌ NOT RUN.** Its protocol is written (`0b634d3` *"docs(spec): the
>   outside-witness trial protocol, and the trap that makes it fakeable"*); no trial has been conducted.
> - **Item 4, the firing counter — already DROPPED** by this entry itself, superseded by step 1a.
>
> **So the unbuilt remainder of §0 was: step 1b, then the witness trial.** The prerequisite the sequence
> insists on — the stamp before the trial, so a null result can be split into *never fired* versus *fired
> and ignored* — **is already satisfied.**
>
> ✅ **As of 2026-08-07 there is NO unbuilt remainder.** Step 1b shipped; the witness trial was KILLED by
> owner ruling, not deferred. **§0's three surviving ratified steps (2, 1a, 1b) are all done.**

**THE SEQUENCE — OWNER-RATIFIED 2026-08-04, after a second AGY-FIRST consult and measurement.**

**⚠ READ THIS BEFORE THE NUMBERED LIST BELOW: the stamp moved BACK to first.** The list is kept in its
original numbering because other text cites it, but the ratified order of work is:

> **stamp (item 2) → recorder / step 1a (item 1) → witness trial (item 3).**

The stamp went from *first*, to *parallel and buying nothing*, to *first again* — and the round trip was
not churn, it was two measurements. Round 1 demoted it when detection moved from grepping the transcript to
reading record structure. **Then structure turned out to identify the CHANNEL but not the HOOK**
(`hookName` is `<Event>:<ToolName>`, shared by every plugin on that tool; the delivery record carries no
`command`), so attribution needs a discriminator inside the record's `content`, and the stamp is the stable
form of it. **Owner ruling: stamp first, so attribution keys on a stable token from day one rather than on
message prose that fails silently toward zero — the v15 signature — the first time anyone edits a message.**

**Owner ruling on the `PreCompact` channel, same date: ship dispatch-only.** Record `compactions` as
session context grouped separately from delivery totals, state plainly in the output that `PreCompact`
reaching is unmeasured, and leave that channel to the witness trial (item 3). Rationale, independently
reached by the driver and the peer and verified by measurement: `PreCompact` hook firings produce **zero**
transcript records across all 112 project transcripts, so delivery there is unobservable; a hook writing
its own record would capture only that the script RAN, mislabelling it as reached and recreating the v15
illusion; and the channel touches **15 of 112 sessions (13%)** while step 1b is already scheduled to
relocate the trigger to an event that *is* logged. Consult brief and reply:
`.clavity/seams/discipline-efficacy-precompact-fork.md`.

The earlier negotiated ordering, for provenance: the peer's opening answer proposed *stamp -> counter ->
witness*; it then **explicitly superseded its own ordering** when shown that instrumenting a trigger that
does not fire is "testing a known null wire", and independently re-measured the enumeration below.

1. **Fix the direct-driver trigger placement. THIS IS A DEFECT IN v16, not new work.** MEASURED
   2026-08-04, independently by both sides, against `clavity-dotnet/plugin/hooks/hooks.json`: across all
   registered events, the number of hooks that prompt a driver working DIRECTLY — not dispatching, not
   compacting — to capture an anomaly is **ZERO**. `PreCompact` fires only on compaction, so a short or
   medium session never reaches it; `Agent|Task` requires a dispatch; `SessionStart` carries drain/triage
   notices for anomalies that already exist, not a capture prompt; and `agy-seam-inject.sh:54` matches
   only `*subagent-driven-development*|*executing-plans*`, with `:55` `*) exit 0` for every other skill.
   **v16 closed gap (a) only for sessions long enough to compact.**
   ✅ **SHIPPED 2026-08-07 as step 1b** (`40f9eaa` / `a527020` / `58afde2`). The count above was the
   measurement that justified the work and is kept as written; **it is now one, not ZERO.** Two coverage
   holes remain accepted — see item 1b in the WHICH-STEPS-SHIPPED block above.
2. **Static contract stamp in the emitted strings** — pure ASCII, byte-ban compliant, no per-driver
   literal (Option S, `docs/agy-disciplines-marker-contract.md:13`). It goes before the **trial**, and that
   reason is load-bearing and untouched: without it a null trial result cannot be split into *never fired*
   vs *fired and ignored*. Its own failure mode is a stale stamp after a message edit — pin it with a test.
   🔴 **This entry previously said the stamp was PARALLEL to step 1a and not a prerequisite. MEASUREMENT
   REVERSED THAT, and this is the corrected wording.** Record structure identifies the **channel**, not the
   **hook**: `hookName` is `<Event>:<ToolName>` (e.g. `PreToolUse:Agent`), shared by every plugin
   registering on that tool, and the delivery record `hook_additional_context` carries **no `command`
   field** to disambiguate. Measured on a real transcript: 6 structural matches on `PreToolUse:Agent`, of
   which **1** was this project's relay and 5 were an unrelated hook — a 6x over-count. Attribution
   therefore needs a discriminator **inside the delivery record's `content`** (which is immune to the three
   mechanisms that killed whole-file text matching, because authored prose and query echoes never land
   inside a hook attachment). **The stamp is the stable form of that discriminator** — without it the count
   keys on message prose and breaks silently toward zero on any wording edit, which is the v15 signature.
   The recorder can still ship first and match prose; it is simply brittle until the stamp lands. Version
   provenance — telling a stale install from a current one — remains a separate, untouched reason.
3. **Outside-witness trial.** Unprimed agent, unrelated repo, ordinary work, never told the discipline
   exists. Inspect the transcript for BOTH the stamp (delivery) and a real `.clavity/local-anomalies.md`
   entry (outcome). **The session that builds a discipline may never be the session that confirms it.**
4. **Firing counter — DROPPED, superseded by step 1a.** It was demoted for measuring activation volume
   rather than conversion (`12 / 0` is ambiguous — it can mean twelve sessions with genuinely nothing to
   capture), and it is now dropped outright: the step-1a recorder obtains the same signal by READING
   the transcript, so no hook writes on a fail-open path at all. That resolves the awkwardness this entry
   noted — `docs/agy-disciplines-marker-contract.md:55` and `:80-82` establish that **the skill writes and
   the hook never does**.

**✅ THE OPEN PROBLEM IS RESOLVED — it was an incomplete enumeration, not a real tension.** For the record,
because the reasoning that made it look impossible is worth keeping: the two obvious homes for a
direct-driver capture prompt were already dispositioned in this epic's own spec
(`docs/superpowers/specs/2026-08-04-agy-anomaly-capture-gap-design.md`) — a `Stop` hook / end-of-task seam
**withdrawn** (`:65`, *"fires 100+ times in a long session"*), and firing on tool output **rejected**
(`:67`, *"misses the quiet cases, fires on ordinary debugging"*). Reinstating either reproduces the
**"Anomalies noticed: none" reflex**. The apparent tension was that every event a direct driver reliably
reaches is HIGH-FREQUENCY, while the low-frequency events (`PreCompact`, `SessionStart`) never reach short
sessions.

**Both prerequisites this entry demanded have since been established, neither assumed:**

1. **The full event surface was enumerated.** `SessionEnd`, `UserPromptSubmit` and `PostToolUseFailure`
   appear **zero times** in this epic's spec, plan, or this ROADMAP, yet all three are real shipping
   events — `SessionEnd` and `PostToolUseFailure` at `~/.claude/plugins/cache/ecc/ecc/2.0.0/hooks/hooks.json:338`
   and `:248`, `UserPromptSubmit` in Anthropic's own marketplace. `PostToolUseFailure` has since been
   observed firing in a real transcript, so this is measured, not merely documented.
2. **A low-frequency trigger did not need to be derived — one already exists.** `SessionEnd` occupies the
   slot this entry assumed was empty: **fires once, reaches every session including short ones, and fires
   after the driver has demonstrably done work.**
   🔴 **BUT DO NOT REACH FOR IT WITHOUT READING THIS.** MEASURED 2026-08-05: a plugin hook registered on
   `SessionEnd` via `${CLAUDE_PLUGIN_ROOT}` **never runs** — the variable does not resolve at that event, so
   the hook is cancelled and writes nothing. Cancelled 3/3 with the variable; an absolute path from the same
   manifest worked 2/2. That is what shipped broken in v17 and is why step 1a's recorder moved to
   `SessionStart` (`docs/superpowers/specs/2026-08-05-sessionstart-capture-design.md`). The event's
   *frequency* argument above still stands; its *reachability from a plugin manifest* does not. Anything
   registered there needs an absolute path, or another event.

**THE OWNER'S SPLIT, binding: MEASURE FIRST, PROMPT LATER.** Step 1 is therefore two halves:

- **1a — MEASURE (in progress).** A `SessionStart` recorder that answers, from recorded evidence, whether
  the **`PreToolUse` dispatch relay** reaches a driver. Designed in
  `docs/superpowers/specs/2026-08-05-sessionstart-capture-design.md` — which **supersedes the `SessionEnd`
  registration** in the 2026-08-04 spec, because `${CLAUDE_PLUGIN_ROOT}` does not resolve at `SessionEnd`,
  so the v17 hook was cancelled and wrote nothing. It **reads** the transcript; no hook on
  a fail-open path writes anything. **Validated end-to-end 2026-08-04** on a real 160 MB transcript located
  from a real hook payload: 6 deliveries detected in 3.0 s against a 10 s budget.
  🔴 **ONE channel, not two — and the missing one is v16's.** MEASURED across 8 transcripts holding 69
  compactions: `"hookEvent":"PreCompact"` appears **zero** times, while the identical filter finds thousands
  of `PreToolUse` records in every one of those files. **`PreCompact` hook firings are never written to the
  transcript**, so the capture reminder v16 shipped to close gap (a) is invisible to this mechanism. Its
  *opportunity* is countable (`isCompactSummary`); its *delivery* is not. The recorder therefore ships
  dispatch-only and says so, rather than emitting a `0` that would read as the v15 failure signature for a
  channel that may be working perfectly. Covering it needs either a hook that writes (breaking the marker
  contract's axiom) or the step-3 witness trial.
- **1b — PROMPT (deferred deliberately).** Where the direct-driver prompt eventually goes
  (`UserPromptSubmit`, `PostToolUseFailure`, or a derived trigger) is to be **decided from 1a's data rather
  than guessed** — which is the whole point of the split.
  *(superseded 2026-10-08: step 1b SHIPPED 2026-08-07 - see the UPDATE block of this item and `40f9eaa` / `a527020` / `58afde2`; "deferred" is history.)*

**Four things 1a's STEP 0 measured that this entry would otherwise have had you design around**
(2026-08-04, probes in `.clavity/scratch/discipline-efficacy/`): a hook firing writes a **typed
`attachment` record carrying `hookEvent` and `hookName`**, so delivery is detectable structurally with no
text matching; `hook_success` (the hook RAN) and `hook_additional_context` (its words REACHED the model)
are **different records**, and `fired > 0` with `reached == 0` is precisely the v15 failure in a single
row; concurrent appends **do** serialise on this platform; and **`CLAUDE_SESSION_ID` is `UNSET` in the hook
environment**, so anything here that needs session identity must read it from the payload.

**Also carry into the design: "synthetic trial overfitting"** (the peer's named failure mode for step 3).
If the induced defect is loud and resembles the prompt's own examples, the model logs it and the trial
reads GREEN — while the defects that matter are subtle, out-of-scope oddities noticed under load. The
trial needs a defect the prompt does NOT resemble, or it reproduces this item's own failure one level out.

**The acceptance test for this item is itself an efficacy test**: it is done when you can answer "is
AGY-ANOMALIES working for real users?" from recorded evidence, without asking any agent what it thinks
happened.

### 1. `clavity --restart-agy` (classic) — 7.7

**Status:** KILLED 2026-08-06 - will not be done - KILLED 2026-08-06 (clauses 1 + 2)
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** 🚫 **KILLED 2026-08-06 (clauses 1 + 2)**

> **last-triaged: 2026-08-06.** Oracle: `rg 'restart-agy|restart_agy'` over `clavity-classic/src/` and
> `clavity-dotnet/src/` returns **NOT IMPLEMENTED**, and `git log --grep='restart-agy'` finds only docs,
> plan and renumber commits (`58119e9`, `252f63c`, `e56d6a7`) — no implementation. So it is genuinely
> unbuilt; it dies on the bar, not on the oracle.
> - **Clause 1 — FAILS.** Its absence causes no silent data loss, no crash and no false diagnostic. The
>   hang that motivated it is agy's; the absence only makes *recovery* costly. Losing the driving session
>   to a full `clavity start` is disruptive but it is not silent — the operator chooses it knowingly, which
>   is exactly what clause 1's "an operator would act on it, and the action is wrong" does not describe.
> - **Clause 2 — FAILS.** A working alternative exists today (full teardown and restart). The gap is
>   neutralised by an ordinary operating convention, which clause 2 rejects.
> - **Clause 3 — passes.** The mechanism is concrete: relaunch only the agy psmux session under the same
>   `--session`, re-run agy's exact launch, confirm readiness via a `ping`. **Passing clause 3 alone is not
>   survival; all three are required.**
>
> ⚠️ **This is an ergonomic gap, and killing it is not a claim that it is worthless** — it is a claim that
> it does not clear a bar built to reject everything that is merely nice. Git is the undo.
Agy-only restart: tear down + relaunch ONLY the agy psmux session under the same `--session`, WITHOUT co-launching
a new Claude (today only `clavity start` relaunches, which orphans the driving session). Re-run agy's exact launch
+ confirm readiness via a `ping`. Surfaced 2026-06-29 when an agy MCP hang forced a full teardown mid-session.

### 2. Golden-header tamper-detection — 7.4

**Status:** SHIPPED 2026-08-06 - merged to main in `605cf76e`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ SHIPPED · **spot-checked 2026-08-06**

**Verified in code 2026-08-06** — `Clavity.Ls/GoldenHeader.cs` reads the `.sha256` sidecar at read-time,
warns and degrades the region to absent on mismatch, and enforces a 1 KiB sidecar cap (`:26`, `:79-80`,
`:106-111`). The honest threat model is stated in the source itself (`:97` — it catches torn writes and
naive hand-edits, not a same-user adversary who rewrites both). Kept here rather than moved to Shipped
because §0 forbids renumbering: every citation to §7 and §8 depends on these indices.

~~Compare `golden-header.md` to its `.sha256` sidecar at read-time; LOUD warning on external change.~~

### 3. Dynamic send-model resolution (dotnet) — T10 follow-up

**Status:** SHIPPED 2026-08-06 - merged to main in `a4526777`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ SHIPPED as v0.1.9 · **spot-checked 2026-08-06**

**Verified in code 2026-08-06** — `Clavity.Ls/SendModelResolver.cs` resolves `default_agent_model_id` →
the `models` map → the concrete model (`:37-44`), and `LsClient.cs:65` states that the literal `1037` now
"lives in exactly one place" as the too-old-agy fallback. This entry described the hard-coded state that
v0.1.9 removed, and it sat in the forward backlog while also appearing in the Shipped list above —
**the same work listed as both done and pending.**

~~`AgyView` hard-codes the send model id (`MODEL_GEMINI_3_1_PRO_HIGH = 1037`)… resolve dynamically.~~

### 4. Packaging verifications — 7.5 / 7.6

**Status:** KILLED 2026-08-06 - will not be done - KILLED 2026-08-06 (clause 1)
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** 🚫 **KILLED 2026-08-06 (clause 1)**

> **last-triaged: 2026-08-06.** Both halves are *"confirm X"* tasks with **no code deliverable**, and that
> is what kills them.
> - **Clause 1 — FAILS, and strictly.** An **unverified property is not a false diagnostic.** Nothing here
>   prints a wrong answer an operator would act on; the roadmap simply does not yet know whether two
>   properties hold. **Widening clause 1 to cover "we have not checked this" readmits every unbuilt
>   verification task in the repo**, which is most of what the clause exists to reject (see §7a).
> - Oracle, for the record: both skills exist — `plugin/skills/ls-driving/SKILL.md:2` and
>   `plugin/skills/ls-pairing/SKILL.md:2`. 7.5 asks whether the dual-plugin format *scopes* them per host,
>   and 7.6 whether a path-installed plugin auto-updates away from the pinned `{app}` binary.
>
> ⚠️ **If either property turns out to be FALSE, that is a new defect with its own evidence** — and it
> enters as a defect, not as a resurrected verification task.
- **7.5** — confirm the dual-plugin format scopes `ls-driving` to Claude and `ls-pairing` to agy
  (else rely on contextual invocation + document).
- **7.6** — confirm Claude/agy don't auto-update a locally path-installed plugin away from the version-pinned
  `{app}` binary.

### 5. dotnet golden-header parity follow-ups

**Status:** SHIPPED 2026-08-06 - merged to main in `1136affb`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ SHIPPED (both bullets) · **spot-checked 2026-08-06**

The classic 7.3 implementation (`src/golden_header.rs`) is the canonical golden-header behavior; two dotnet
divergences were found during the Spec A capstone. **Both verified aligned in code 2026-08-06:**
- ~~**`GoldenHeader.Apply` trim charset**~~ — **DONE.** `GoldenHeader.cs:201` and `:206` trim with `AsciiWs`,
  matching classic's ASCII-only set. The full-Unicode `TrimEnd()` this entry describes is gone.
- ~~**Sidecar write order/atomicity**~~ — **DONE.** `GoldenHeader.cs:214-217` states the contract in its own
  words — "Sidecar-after-target-rename, mirroring Rust `commit`" — and `:266-272` implements it: the header
  goes tmp→move first, and only then the sidecar, atomically via its own tmp+rename. The source also records
  WHY that order matters (a failed move leaves the old header and old sidecar mutually consistent, rather
  than a fresh hash accusing a header that was never replaced).

### 6. agy-autotrain knowledge-delivery — driver-side effectiveness measure

**Status:** KILLED 2026-08-06 - will not be done - KILLED 2026-08-06 (clause 1)
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** 🚫 **KILLED 2026-08-06 (clause 1)**

> **last-triaged: 2026-08-06.** Killed on clause 1, and it is the item that **proved clause 1 must stay
> narrow** — so killing it is the bar working, not the bar being harsh.
> - Its ask is *"a probe / verify-harness confirming a delivered rule demonstrably changes driver behaviour
>   … so 'delivers better driving' is substantiated, not assumed."* That is an **unvalidated assumption**,
>   not a **false diagnostic**. Nothing prints a wrong answer an operator would act on.
> - **Widening clause 1 to admit it readmits every unbuilt validation harness in the repo** — including §4,
>   which this sweep just killed on the identical reasoning. A clause that admits all of them cannot reject
>   any of them.
>
> 🔴 **Why §0 gets a gate and this does not, since their clause-1 failure is IDENTICAL.** The difference is
> not the argument, it is the marking. §0 is **`▶ TOP PRIORITY`, owner-directed**, so it reaches the
> Phase-2 gate asking *"the bar rejects this — do you override?"*. §6 is marked **`Owner-surfaced
> 2026-07-11`** — surfaced is not directed, so clause (a) of the §5 exception test is not met and no gate
> question is owed. **If that reading of "Owner-surfaced" is wrong, this kill is wrong with it** — it is
> the single assumption holding §6 out of the gate, and it is stated here so it can be overturned in one
> sentence.
The agy-knowledge-delivery design (`docs/superpowers/specs/2026-07-11-agy-knowledge-delivery-design.md`, panel-GREEN)
closes the driver-facing consume gap — it pushes a curated `[driver_guidance]` cheatsheet at drive-time. But it
**delivers** knowledge without **validating** that driving actually improved (delivery ≠ outcome; a ≤150-tok block is
a nudge, not enforcement). The peer side has a verify-harness (`agy-autotrain/verify/`); the driver side does not.
Add a **driver-side effectiveness measure** — a probe / verify-harness confirming a delivered rule demonstrably
changes driver behaviour on a known-failure scenario — so "delivers better driving" is substantiated, not assumed.
Shares the same empirical-measurement question as the golden-header per-ask backlog stub
(`docs/backlog/golden-header-per-ask-token-optimization.md`, the anti-drift trade-off). Owner-surfaced 2026-07-11.

### 7. AGY-SCOPE — "pre-existing defects are always in scope" as a shipped discipline

**Status:** SHIPPED 2026-08-07 - merged to main in `847cb4ea`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-08-07**

**Status: designed, shipped and mirrored.** Owner-directed 2026-07-31; ships, like its siblings, with the
clavity plugin (alongside `adversarial-panel-review` / `agy-test-audit`, mirrored to clavity-classic).

> ### ✅ SHIPPED as a CROSS-CUTTING AMENDMENT, not a fourth discipline
>
> Owner ruled the shape 2026-08-07. The disposition half ships as a five-token taxonomy inserted into
> `adversarial-panel-review`, `agy-capstone` and `agy-test-audit`, gated on each skill's completing
> verdicts, plus an intake-bar and routing clarification in `open-issues`. Pinned by the
> `AGY-SCOPE disposition taxonomy` Describe and the per-token mutation rows in
> `scripts/tests/check-agy-discipline-skills.Tests.ps1`.
>
> Design questions 2-5 are answered in
> `docs/superpowers/specs/2026-08-07-agy-scope-disposition-design.md`; question 1 was the owner's shape
> ruling. Deferred deliberately: enrolling `adversarial-panel-review` in the discipline checker (it
> carries 69 non-ASCII characters and no marker constant, so it fails two unrelated gates), and
> backfilling the five known coverage gaps onto the conveyor.

**The defect it fixes.** Every review discipline in the family (AGY-AFTER, AGY-CAPSTONE, AGY-TEST-AUDIT) produces
findings, and none of them says what a finding's **age** means. In practice the driver reaches for "pre-existing /
not introduced by this commit / out of scope for this change" as a *disposition* — which is not a severity
argument at all. Two independent axes get collapsed:
- **severity floor** — the legitimate stand-down, for *contrived / exotic / unreachable* edges, whatever their age;
- **provenance** — how old the defect is, which carries **zero** dispositional weight.
Collapsing them silently drops reachable defects, and mirrors the same error onto new code (a contrived new-code
edge gets folded because it's "in scope" while a reachable old one gets dropped because it isn't).

**Evidence it is real, not theoretical.** Two findings surfaced during the agy-test-audit epic — the seed-sync
jq-missing silent-pass and the check-roster `Assert-SharedMapHealthy` installer/dotnet gap — were dutifully
"surfaced to the owner" and were still open, untracked and unplanned, days later. A third (capstone F2, the
`LsDiscovery.cs` gRPC/HTTP pid-pair mismatch) was very nearly filed under the severity floor for the wrong reason
— its age rather than its reachability. Surfacing without a tracked plan is not a disposition either.

**Open design questions for the brainstorm** (do NOT pre-answer these here):
1. **Shape** — a skill (like AGY-AFTER/AUDIT), a rule body in the global `CLAUDE.md` (like AGY-CAPSTONE), a linter
   over review output, or a *cross-cutting amendment* to the three existing disciplines rather than a fourth
   sibling? The family-coherence pass already parked a "shared adversarial-review core" question (#2/#3) that this
   overlaps — resolve them together or explicitly not.
2. **Enforcement point** — is this checkable mechanically? A finding's disposition line could be required to cite
   a *reachability* verdict, letting a linter reject "pre-existing" as a stated reason. Or is it purely a
   judgment rule that only a peer review can catch?
3. **Where a verified-but-deferred pre-existing defect LANDS** — the deferred/do-not-re-raise ledger is explicitly
   for severity-floor stand-downs and must not become a parking lot. Does this need its own tracked-debt surface,
   and does it reuse the agy-test-audit rolling debt file?
4. **Scope boundary** — "always in scope" cannot mean an unbounded audit of the whole tree on every review.
   What bounds it: the reviewed diff's blast radius, the touched files, the subsystem? Getting this wrong makes
   the discipline too expensive to obey, which the family has already learned gets it routed around.
5. **Owner-scoping** — like AGY-TEST-AUDIT, the driver should surface + plan, never unilaterally expand the work.
   What is the hand-off artifact, and how does it avoid the exact rot documented above?

Driver-side rule already captured in memory (`feedback-preexisting-defects-in-scope`) so the behaviour binds now;
this item is about making it a **shipped, installable** discipline rather than one driver's private note.

**Update 2026-08-01 - the CAPTURE half is now built and shipped.** An anomaly an agent spots while doing
something else is reported by whoever noticed it, verified by the driver, and written to a gitignored
`.clavity/local-anomalies.md`, and a
SessionStart hook counts the untriaged entries and demands triage until the file is empty (see the
`open-issues` skill). Design converged with the agy peer over an AGY-FIRST consult plus two negotiation
rounds. What remains for AGY-SCOPE is therefore only the DISPOSITION half: that a defect's age is never a
disposition, and that a verified pre-existing defect earns a tracked plan rather than a mention. The five
open design questions above are unchanged; they were always disposition questions.

### 8. Audit spending — round count, capstone placement, model tiering (BRAINSTORM FIRST)

**Status:** SHIPPED 2026-08-06 - merged to main in `502f66f5`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **ANSWERED 2026-08-06**

> **✅ CLOSED as ANSWERED — the brainstorm this asked for was overtaken by a shipped epic.** The agy
> discipline cost/quota hygiene epic ran and reached **capstone GREEN, owner-confirmed**, over
> `c7b3923..8889473` (`docs/agy-capstone-ledger.md`, row dated 2026-08-03). **All three levers below now
> have measured answers, and two of them are refuted.** Measured 2026-08-06 (open-work sweep, Task 5).
>
> - **"Fewer agy rounds" — REFUTED.** agy rounds are **~2% of driver spend**; peer inference is billed
>   peer-side. Cutting rounds cannot buy what this lever assumed it would.
> - **"Cheaper models on the mechanical work" — REFUTED as a *cost* lever.** All tool results across a long
>   session total **~88k tokens against ~610k of the agent's own prose (~7:1)**, so delegating bulky output
>   is bounded by that 88k. (The bottom-up gating rule still stands on its own merits — this refutes the
>   *saving*, not the practice.)
> - **"Batching capstones to the end" — ANSWERED, and INVERTED.** **87.2% of spend is context re-payment**,
>   not generation. The real lever is **WHEN a discipline runs, not how many rounds**: the same 305 turns
>   cost **$249 at ~380k context versus $47 at 40k**, and **a capstone at turn 500 pays ~5x the identical
>   capstone at turn 50.** So §8's framing had it backwards — *batching to the end is the expensive
>   direction*; running the review early, at low context, is the cheap one.
>
> **The tension §8 insisted on was honoured, not papered over:** the saving is located in **waste** (context
> re-payment at peak) rather than **coverage**, so neither "review is investment" nor the waived round-cap
> is overturned. **Nothing here trades coverage for cost.**
>
> ⚠️ **Left in place and NOT renumbered** — §0 forbids renumbering because every citation to §7 and §8
> depends on these indices.

~~**Status: brainstorming task, not yet designed.** Owner-directed 2026-07-31.~~

The AGY-* disciplines are deliberately expensive: rounds-until-green, verify-every-finding-by-measurement,
verify-the-peer's-fix-too. That expense has repeatedly paid — it has caught a reachable protected-file gate
evasion, an index smuggle, a wrong peer fix, and an incomplete one. The question is **not** whether review is
worth paying for; it is whether the current *shape* of the spend buys the most defect-detection per unit cost.
Three candidate levers, to be evaluated (not assumed):
- **Fewer agy rounds** — is the marginal round finding real defects, or restating? Rounds visibly decay in
  severity toward green, so the interesting number is *findings-per-round*, and whether an earlier stop loses
  anything a cheaper check would have caught anyway.
- **Batching capstones to the end rather than per-stage** — today a multi-task epic can pay a capstone per stage.
  One capstone over the whole committed range costs less and sees cross-stage interactions a per-stage review
  structurally cannot; against that, a defect caught late is a defect built upon, and a whole-range review has
  more surface to skim. Which failure mode dominates is an empirical question, not a taste one.
- **Cheaper models on the mechanical work** — the bottom-up capability-gating rule already exists in the global
  `CLAUDE.md` (Haiku for sweeps/summaries/specified edits, Sonnet for contained implementation, Opus reserved for
  architecture and hard debugging). The gap is *adherence*, not policy: sessions routinely run log sweeps, file
  reads, and mechanical verification on the Opus main thread and delegate nothing.

**The tension that must be resolved head-on, not papered over.** The owner's standing rulings are "review is
INVESTMENT, not cost; stop only when findings dry up" and the panel round-cap is WAIVED ("repeat until green").
A naive cost-cutting pass would silently overturn both. Any outcome here has to either (a) show the saving comes
from *waste* (redundant rounds, wrong-tier work, duplicated context) and not from *coverage*, or (b) be an
explicit owner decision to trade coverage for cost. Cheaper-but-blinder is a regression, not a win.

**Open design questions for the brainstorm** (do NOT pre-answer these here):
1. **Measurement first** — what is even instrumented today? Cost per session/turn is visible to the driver via
   hooks, but findings-per-round, tier-of-work, and cost-per-verified-defect are not recorded anywhere. Without
   that, every lever above is guesswork. Is a lightweight review-telemetry file the actual first deliverable?
2. **What counts as waste vs coverage** — needs a definition sharp enough to decide cases, e.g. a round that
   produces only already-ledgered findings, or Opus doing a `grep`-equivalent sweep.
3. **Capstone placement** — per-stage vs batched vs hybrid (cheap per-stage smoke + one deep whole-range
   capstone). Does the marker-gated hook mechanism from agy-test-audit already support the batched shape?
4. **Enforcing the tiering that already exists** — is this a hook (warn when the main thread does bulk mechanical
   work), a checklist item in the execution skills, or purely driver discipline? Prior art says a rule too
   expensive or too invisible to follow gets routed around.
5. **Scope** — driver-side only, or does it also cover the peer (payload size, filepath-not-paste transport,
   avoiding re-sends after a timeout)? Peer latency is payload-bound, so transport hygiene may be a cheap win
   independent of round count.

Evidence to seed the brainstorm: a single session on 2026-07-31 spent >$60 delivering a one-line regex fix plus
docs, memory maintenance, and one capstone round — with **zero** subagent delegation despite several stretches of
purely mechanical log-sweeping and file-reading, and with the whole bulky measurement context held on the Opus
main thread. That session's capstone round was *not* the waste: it caught a real regression the author missed.

### 9. Tracked debt — clavity-classic consult guard: binary-native vs bash hook

**Status:** KILLED 2026-08-06 - will not be done - KILLED 2026-08-06 (clause 3)
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** 🚫 **KILLED 2026-08-06 (clause 3)**

> **last-triaged: 2026-08-06.** Killed on clause 3 — **an unresolved design fork**, by its own words:
> *"It remains undecided and is recorded here so it stops being invisible."* The originating spec
> (`docs/superpowers/specs/2026-07-22-ship-agy-disciplines-design.md:134`) left it *"to resolve in SP3, via
> AGY-FIRST"*, and SP3 never happened — the spec was superseded and the fork was **orphaned rather than
> decided**.
>
> 🔴 **Clause 3 KILLS, it does not park — and this entry is the clearest example of why that ruling
> exists.** "Recorded here so it stops being invisible" is precisely the guilt-free parking state the
> disposition bar was written to end: visible, undecided, and carried forward indefinitely at no cost to
> anyone. The owner ruling attached to it (*"it does NOT gate the productize release"*) is a **disposition,
> not a directive**, so it earns no §5 gate question.
>
> ⚠️ **Killing it does not decide the fork** — it removes a permanent placeholder for a decision nobody is
> scheduled to make. If the guard is ever needed, it returns as a specced item with a chosen mechanism, and
> git holds this text.

`docs/superpowers/specs/2026-07-22-ship-agy-disciplines-design.md:134` left this fork open "to resolve
in SP3, via AGY-FIRST". That spec was superseded by the ship-agy-workflow epic, which drops the guard
from scope, so the fork was orphaned rather than decided. (The superseded spec calls it "ME1"; that
task ID means nothing to a reader, so it is named descriptively here — owner ruling 2026-08-05.) Owner ruling 2026-07-31: it does NOT gate the
productize release. It remains undecided and is recorded here so it stops being invisible.

### 10. Follow-on epic — productize the two later disciplines

**Status:** KILLED 2026-08-06 - will not be done - KILLED 2026-08-06 (clause 1)
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** 🚫 **KILLED 2026-08-06 (clause 1)**

> **last-triaged: 2026-08-06.** Killed on clause 1, judged strictly as this entry's own framing demands.
> **Name the wrong action its absence induces — there isn't one.** Two disciplines not yet packaged into a
> release causes no silent loss, no crash, and prints no false diagnostic; `agy-test-audit` shipped
> 2026-07-27 and works, it is simply not bundled.
>
> ⚠️ **It is also gated on an item that may not survive**: half its scope is `AGY-SCOPE` (§7), which is
> still undesigned and goes to the Phase-2 owner gate asking *"spec it, or kill it"*. **A packaging epic
> for a discipline that may be killed cannot be ranked ahead of the decision that decides it.**
>
> ✅ **Resolved 2026-08-07 — that gate has been answered: §7 was specced, shipped and mirrored, so
> "may not survive" no longer holds.** The paragraph above is preserved as the triage record of
> 2026-08-06, not as a live claim. The kill itself rests on **clause 1**, which is independent of this
> second ground and stands unchanged. **Owner ruling 2026-08-08: the KILL STANDS.** The resolved gate is
> not reason to revisit it — clause 1 was always the load-bearing ground, and the AGY-SCOPE gating was
> reinforcement, so removing the reinforcement does not disturb the kill.
>
> The owner ruling it carries (*"they are a follow-on, not a re-scope — retroactively widening a stalled
> epic prevents it closing"*) is preserved above and remains sound; killing this entry does not disturb it.

`agy-test-audit` (shipped 2026-07-27) and `AGY-SCOPE` (shipped 2026-08-07) postdate the ship-agy-workflow epic
and are not in its model. Owner ruling 2026-07-31: they are a follow-on, not a re-scope — retroactively
widening a stalled epic prevents it closing. This epic closes at four disciplines.

### 11. PINNING-ASSERTION-STRENGTH — ship assertion-strength as a mechanical discipline

**Status:** SHIPPED 2026-08-08 - merged to main in `674b0f1`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-08-08** (`674b0f1` suite+registration · `c12af5b` hook, dotnet · `318889d` classic mirror · `d045777` widened Step 5 · this reconcile)

> **last-triaged: 2026-08-06.** The only item on this surface to clear the bar outright.
> - **Clause 1 — MET, and this is the textbook case.** A cardinality assertion prints **PASS** over
>   reversed sort logic. A green test is a diagnostic a competent operator acts on, and the action —
>   merging — is wrong. **Measured, not argued:** `5071872` records the mutation in which the ring deletes
>   its three *newest* slots, including the snapshot written moments earlier, while the count stays exactly
>   N and the test stays green.
> - **Clause 2 — MET.** Not neutralised by any existing invariant: the blind test shipped **through an
>   adversarial panel that had already gone GREEN**, so the review layer demonstrably does not catch it.
> - **Clause 3 — MET.** The design is settled, converged with the peer over three negotiation rounds with
>   every concession verified. It is not a fork awaiting a decision.
>
> **Oracle:** `df2b907` *"docs(roadmap): capture PINNING-ASSERTION-STRENGTH"* is a **docs** commit;
> `git log -S'SortAndTruncate'` returns no implementation. Captured, not built.

**Owner ruling 2026-08-02:** the AT-2 session's ad-hoc "add tests for uncovered cases" ruling should ship
as a standing discipline. Design converged with agy over three negotiation rounds; agy conceded every
contested point and the concessions were verified (it cited `~/.claude/CLAUDE.md:36` unprompted and
correctly, and volunteered a false-positive case I had not listed).

**Why it exists.** During AT-2 a plan that had passed an adversarial panel GREEN still shipped a blind
test. `Commit_prunes_the_ring_to_the_retention_limit` asserted only that N slots survived a prune.
Reversing the prune's sort makes the ring delete its three *newest* slots — including the snapshot written
moments earlier by the very commit that triggered the prune — and the count is still exactly N, so the
test stays green. Measured, not reasoned: `5071872` records the mutation. Cardinality is a weak observer;
`Count(SortAndTruncate(c, K))` is invariant under *any* permutation before truncation.

**Agreed shape** (do not re-derive; these are settled):
- **Mechanical, no peer.** The detector was a test runner, not a reviewer. Routing it through agy adds
  cost without detection power.
- **Plugin-only home.** Canonical prose is the ONE paragraph at `plugin/skills/agy-test-audit/SKILL.md`
  Step 5 (**`:88-99` as shipped** — this section long read `:88-96`, which was already stale before
  execution: the §7 AGY-SCOPE amendment grew the paragraph. Measured 2026-08-08), widened to reach tests
  written during ordinary implementation. That paragraph already
  specifies logic-mutant-not-structural and "confirm the SPECIFIC new test went red" — the gap was never
  missing prose, only prose scoped to audit-gap tests. **No `CLAUDE.md` copy** (`CLAUDE.md:62,91` record
  the standing decision that disciplines ship with the plugin and leave no residue there).
- **Drop the `AGY-` prefix** — every `AGY-*` discipline convenes the peer; this one does not.
- **Trigger:** `PostToolUse` hook on `Write|Edit`, debounced to the FIRST touch of each test file per
  session. Ungated firing was rejected: it would have fired 15+ times in the AT-2 session, and an
  over-eager guard trains the operator to ignore it — recorded in the AT-2 design as how an earlier guard
  in this repo actually died.
- **The three structural smells:** (1) cardinality over an ordered/filtered collection — assert boundary
  *identity*, never count alone; (2) a dual-path fallback masked by the ambient environment — strip the
  primary dependency to force the fallback; (3) a structured-token matcher with no distractor case.

**Four defects in agy's draft implementation — fix these when building, do NOT paste its code:**
1. It writes markers to `.clavity/marks/`, which **does not exist**. The real directory is
   `.clavity/agy-marks/`, governed by `docs/agy-disciplines-marker-contract.md`. Fabricated path.
2. Its hook **hard-depends on jq** (`command -v jq || exit 0`), making it silently inert on any box
   without jq — the exact defect class AT-2 Task 1 closed, where the field-bounded-grep fallback is the
   branch most installs actually run. Every sibling hook carries that fallback.
3. Its `hooks.json` snippet uses the wrong schema — the real shape is a top-level `hooks` key with a
   nested `hooks:[{type:"command",command:...}]` array.
4. ~~`agy-test-audit-reminder.sh:10` states it **never** writes a marker, by design. A debounce marker is a
   different thing from an outcome marker, but the deviation needs a deliberate decision, not a silent
   one.~~ 🚫 **NOT AN OPEN DECISION — it was already made in writing, and this entry was wrong to ask.**
   `agy-anomaly-capture-reminder.sh:49-53` states it outright: a hook marker *"must never live in
   `.clavity/agy-marks/`, must never be read as evidence that anything was DELIVERED, and must never be
   named `*.head`"*, and — verbatim — *"That reason does not apply here — this records a fact the hook does
   know, that it already emitted."* Confirmed by `docs/agy-disciplines-marker-contract.md:1`
   (*"skill writes, auto-fire hook reads"*). The shipped hook follows that precedent exactly.
   **Generalises: before treating a ROADMAP "open decision" as open, grep for a sibling that already
   decided it** — this one cost a design question that had been answered weeks earlier.

**Cost:** ~190-220 tokens per firing, ~2 firings per session; verification is one targeted test run per
directional or fallback assertion. Both variants' plugins must change together (byte-identical pair).

### 12. Post-plan-2 leftovers — two guards that overstate what they verify

**Status:** SHIPPED 2026-08-07 - merged to main in `56d6014`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-08-07**

Both entries came out of `.clavity/local-anomalies.md` at the triage that followed plan 2's capstone. Each
was verified by measurement before promotion, and each is stated with the measurement that establishes it.
**Shared theme, and the reason they are one section: each is a mechanism that TELLS THE READER it checked
something it did not actually check.** That is the same disease as §0 — presence mistaken for proof.

#### 12a. The consult guard cannot tell the agy peer from a concurrent local subagent · ✅ **SHIPPED**

✅ **SHIPPED 2026-08-07** — `56d6014` (dotnet message) + `0c3be8c` (byte-identical classic mirror).
**Pinning test:** `scripts/tests/agy-consult-guard.Tests.ps1` → `names the concurrent-local-agent confound
in the breach warning`, which asserts the existing `VERSION CONTROL CHANGED` alarm still fires *and* that
the message now carries `CANNOT attribute` and `concurrent`. It was **verified red before the fix** (failing
on `CANNOT attribute` against the old message) rather than assumed. The pre-existing file-level gates —
pure ASCII and byte-identical-to-mirror — both still hold; the new clause is pure ASCII by measurement.

**Only the message changed.** The seven axes were not narrowed, the breach wording was not downgraded, and
the guard was not made silent when local agents are active — see the ⚠ below, which still binds. The
*optional* half of the mechanism (recording whether local agents were dispatched during the window and
downgrading the wording accordingly) was **deliberately not built**: it needs state the hook does not have,
and naming the confound is what makes the already-advised verify step actionable.

**The provenance below is kept deliberately** — it is the measurement that justified the change.

`clavity-dotnet/plugin/hooks/agy-consult-guard-post.sh` (and its byte-identical classic mirror) detects a
review-only breach by comparing seven axes of VCS state captured before the consult against the state after
it. **It has no way to attribute a change to the peer rather than to anything else running in the same
repository at the same time.**

**MEASURED 2026-08-07.** During plan 2 a capstone round was issued while an implementer subagent was
mid-task. The guard fired, naming the three files that subagent was editing, one of which carried a
deliberate temporary mutation. The peer had changed nothing.

**Against the bar:**

1. **Loss.** Not silent — the failure is a LOUD false alarm, which is worse in a specific way: this alarm
   is security-grade ("ARBITRARY-CODE-EXEC vector" is one of its axes), and an alarm that cries wolf during
   ordinary subagent-driven work trains the driver to discount it. The message's first instruction is
   *"verify the peer (not you) made these changes"* (**the pre-fix wording — `56d6014` replaced it**) —
   which is correct and is what caught this one — but a
   driver who skips that step and follows the next clause would revert a subagent's in-flight work.
2. **Unavoidable.** Subagent-driven execution is the standard workflow, and consults are issued during it.
   Any overlap reproduces this.
3. **Mechanism.** Bounded: add a clause to the breach message naming the concurrent-local-agent confound as
   the likeliest benign cause, so the verify step is not merely advised but explained. Optionally record
   whether local agents were dispatched during the consult window and downgrade the wording when they were.
   **Both driver plugins must change together (byte-identical pair), and `agy-consult-guard.Tests.ps1` is
   the suite.**

⚠ **Do NOT "fix" this by making the guard quieter or by narrowing its axes.** The axes are load-bearing; a
prior capstone caught a real index-smuggle through one of them. The defect is the attribution, not the
detection.

#### 12b. The new emission arm's jq-absent path is completely untested · ✅ **SHIPPED**

✅ **SHIPPED 2026-08-07** — `4252ad5`, **test-only; no shipped code changed.**
**Pinning test:** `scripts/tests/agy-anomaly-capture-reminder.Tests.ps1` → `delivers the SAME
UserPromptSubmit envelope with and without jq`. The suite went 25 → 26.

🔴 **This test PASSED on arrival, so its green run was not evidence** — the path already worked; the defect
was that it was unpinned. It was therefore proven non-vacuous by mutation: misspelling `hookEventName` as
`hookEventNam` at `agy-anomaly-capture-reminder.sh:156` turned **exactly one** test red — this one. That
single-test result is the second half of the finding: it re-confirms by measurement that *nothing else in
the suite reads that line*, which is precisely the gap this entry recorded. The hook was then restored and
`git diff --exit-code` verified clean.

**The provenance below is kept deliberately** — including the rewrite note, which is a worked example of the
incomplete-fold failure mode this repo keeps paying for.

🔴 **THIS ENTRY WAS REWRITTEN 2026-08-07, BEFORE ANY WORK STARTED ON IT.** As first written it claimed a
hook comment at `:29-30` falsely advertised a byte-parity test. **That comment no longer exists** — plan 2's
Task 1 replaced that block, comment and all. The original capture was taken against a *pre-plan-2* reading
of the file and was never re-verified against the file plan 2 had already changed: an incomplete fold, in
the entry written to record someone else's. It was caught by read-verifying every citation before writing
the implementation plan, which is exactly what that discipline is for. **The surviving defect below is a
different and better one, established by measurement.**

`agy-anomaly-capture-reminder.sh` now has **two** emission arms, each with a `jq` path and a hand-built
jq-absent path: `UserPromptSubmit` → `hookSpecificOutput` (`:156` printf, `:199` jq), and everything else →
`systemMessage` (`:157` printf, `:200` jq).

**MEASURED 2026-08-07.** Every `NoJqPath` test in `scripts/tests/agy-anomaly-capture-reminder.Tests.ps1`
(`:119`, `:138`, `:171`, `:208`, `:217`) invokes the hook with **no `-Arguments`**, so all of them take the
`PreCompact` branch. **The count of tests exercising the `UserPromptSubmit` arm's jq-absent path was ZERO**
(at the time of measurement; `4252ad5` made it one).
The path works today — probed directly, it emits valid JSON with `hookEventName` = `UserPromptSubmit` — but
nothing in the suite would notice if it stopped.

**Against the bar:**

1. **Silent loss.** Yes, and it is the same shape as the defect that created this hook: the jq-absent branch
   is *"the branch most installs actually run"* (AT-2's lesson), it is hand-built `printf` with no escaping
   machinery, and a malformed brace or a wrong key there would emit nothing the model can read — **no error,
   no output, and it looks installed and working.** Every existing test would stay green.
2. **Unavoidable.** It ships enabled to every user of both drivers on every prompt.
3. **Mechanism.** Bounded: add a jq-vs-jq-absent comparison for the `UserPromptSubmit` arm, mirroring the
   existing one at `:135-142` and keeping its non-vacuity guard (that guard exists because a prior version
   of this very test passed green against a hook that did not exist). Comparing the two `.StdOut` values
   directly is the right assertion — `Invoke-BashHook` already `.Trim()`s, so a raw comparison tolerates the
   platform's trailing-newline difference while still catching a structural divergence.

**Note, recorded so it is not re-discovered as a defect:** the two paths are genuinely *not* byte-identical
on this platform — Windows `jq` terminates with `\r\n`, `printf` with `\n` (611 vs 610 bytes on the new arm,
600 vs 599 on the old). It predates plan 2, a trailing line ending is harmless to a JSON consumer, and the
`.Trim()` above is what makes it a non-issue for the test. **Do not "fix" the line ending.**

#### Assessed and deliberately NOT promoted

- **A tab between the slash command and its arguments does not trigger the inbox snapshot.** Measured with
  a firing space-separator control: it fails on BOTH the jq and grep paths identically (the fallback greps
  the RAW payload, where a tab is the two characters `\t` and a backslash is not `[[:space:]]`). The four
  `case` patterns are a deliberate complete set. **Below the reachability floor** — recorded in the backlog
  entry's *Known limit* section, not tracked here.

### 13. Anomaly promotions — three entries from the 2026-08-10 triages (13c later corrected)

**Status:** SHIPPED 2026-08-20 - merged to main in `39f9545`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **DONE 2026-08-20**

Promoted from `.clavity/local-anomalies.md`. Every one was **verified by measurement at triage**, not
accepted on reading; two other entries in that file were deleted with recorded reasons (see the triage
note there). 13c arrived in a later triage the same day, captured by a different session.

#### 13a. The gate tells operators it reports unused exemptions — no code path can · ✅ **SHIPPED 2026-08-16** (`39f9545`). VERIFIED 2026-08-17: the false sentence is GONE - `grep -c 'reports unused exemptions' scripts/check-injected-context.ps1` = **0**, and the replacement names the suite that actually catches a stale exemption.

`scripts/check-injected-context.ps1:685` prints:

> `an exemption whose file stops failing its invariant is reported as unused and must be deleted.`

**MEASURED 2026-08-10:** the gate has **no unused-exemption reporting at all**.
`Get-InjectedContextViolations` reads `$exempt` only via `.ContainsKey()` and never iterates it after the
walk, so nothing can emit that report — the string `unused` appears exactly **once** in the whole script,
in that message. The guarantee exists **only** in `scripts/tests/check-injected-context.Tests.ps1:663`,
which an operator running the gate does not run.

**Why it matters:** an operator who waives a file, later fixes it, and waits for the gate to tell them the
waiver is now stale will wait forever. The stale exemption then reddens CI through a *different* surface
with a *different* message.

**Two candidate dispositions — the owner scopes which:**

1. **Correct the sentence** (one line): say that CI's test suite reports unused exemptions, not the gate.
   Cheapest, honest, no behaviour change.
2. **Implement the reporting** in the gate: track which `$exempt` keys were queried during the walk and
   report the unqueried ones. Real work, and it makes the gate's own claim true.

⚠ **This lands on `feature/injected-context-governance`, which has an OPEN AGY-CAPSTONE.** Any fix extends
that review range — schedule it with that epic's remaining work (Stage 2, AGY-TEST-AUDIT), not as a
drive-by.

#### 13b. No discipline requires a peer's ANSWER to survive truncation · ✅ **SHIPPED 2026-08-20** (`20f38cc`; built then TRIMMED over the range `103aa87..20f38cc`, AGY-CAPSTONE **GREEN after 11 rounds**, owner-adjudicated - see `docs/agy-capstone-ledger.md`).

> ⚠ **THIS ENTRY READ `▶ OPEN` FOR SEVEN DAYS AFTER IT SHIPPED**, corrected 2026-08-27 while
> reconciling this document against `git`. It is the same defect class that has dominated every capstone
> round - one fact in two places with only one updated - sitting in the document the sequence is planned
> FROM. A stale `OPEN` is worse than a stale `SHIPPED`: it invites the work to be scheduled and done
> twice. **Whoever closes an item writes its CLOSING SHA here in the same commit** - an item with no sha
> cannot be checked against `git` by anyone, which is exactly how this one survived.

All four peer-review disciplines (`agy-capstone`, `agy-test-audit`, `adversarial-panel-review`,
`agy-first`) send the peer an **input** path and a scratch dir, but **nothing specifies where the peer's
reply must land**. A completed review is therefore lost whenever the channel caps.

**Measured three times now, across two different peers and two transports:**

- a compressed restate silently dropped **2 of 4** findings (2026-08-09);
- a reply died on the wire with the review stranded in the peer's console (2026-08-09);
- 🔴 **2026-08-10 — a new and worse mode:** the peer returned a lone verdict line whose prose claimed *"the
  full review has been printed to stdout"* when nothing else was emitted, then on retry returned the
  literal string `... [output truncated]`. Both on exit code 0, through a pipeline that had carried 15 KB
  and 16.5 KB replies minutes earlier.

**That third case refines the original framing and must be folded into any fix:** the loss was **not**
transport truncation — it was the model truncating **itself** and, once, asserting otherwise. So
"have the peer write to a file" is *not* a sufficient remedy, and it is often impossible: a review-only
peer has no write permission by construction.

**What actually works, measured:** (a) the driver captures the reply itself; (b) the driver
**byte-counts** it against that peer's *own recent replies* — 300 bytes where the last three were 15 KB is
a failed consult, not a terse one; (c) the brief carries an explicit reply-length budget. Also measured:
the **do-not-re-raise ledger grows monotonically** across an iterated review (≈40 entries by round 10
while the artifact barely changed) and was the only monotonic variable across the degradation — so
compress it each round.

#### 13c. `check-growth-budget.ps1` — the capture was a MISDIAGNOSIS; small residue only · ✅ **SHIPPED 2026-08-16** (`524eab5` both call sites distinguish a missing input from an empty one · `cae0c2e` restored three rows the fix had neutered · `2c2f2f7` capstone R3 fold).

**Corrected 2026-08-10, hours after promotion. The original entry claimed a fail-open with 7 467
unmeasured bytes. That is WRONG and is retained here only as the method lesson.**

**What the gate actually is.** `docs/agy-golden-header.growth.md` is a **transient in-repo PROPOSAL**,
compiled by `just drain-knowledge` and deleted after `just accept-drain` publishes it to the runtime
header. The budget gate runs as **step 7 INSIDE that drain**, while the proposal exists.
`docs/drain-knowledge-runbook.md:229-231` states explicitly that the file's absence is a **legitimate
state** — "a docs-only drain … nothing to publish". So `GROWTH (0B)` when run standalone is CORRECT
behaviour, not a fail-open: there is no proposal in flight. The gate's subject is the PROPOSAL, never the
runtime region, so comparing its output against `~/.clavity/golden-header.growth.md` (7 984 B) compares
two different things. The test creating its fixture at that path is likewise correct — it simulates the
drain's own output, not a wiring error.

🔴 **THE METHOD LESSON, which is the only durable part of this entry.** The capture reproduced perfectly
— file absent, `Get-RawBytes:26` returns 0 silently, gate prints `OK … GROWTH (0B)` and exits 0 — and
every one of those observations is TRUE. It was still a misdiagnosis, because **nobody checked what the
gate was FOR before calling its behaviour a defect.** One grep of the runbook settles it.
**Reproducing a symptom is not verifying a finding.** This is the same discipline applied to a peer's
claims every capstone round; it was not applied to a claim arriving from another session, and the
unverified diagnosis was promoted to this ROADMAP with confident numbers attached.

**The residue that IS real, and it is small:** a missing input silently measuring 0 cannot distinguish
"docs-only drain, nothing proposed" (legitimate, and the common case) from "the path moved or was
typo'd" (a wiring error that would pass green). Making the gate say which it thinks it is — one line —
costs nothing and removes the ambiguity that made this misdiagnosis so easy to reach.

⚠ **One genuinely OPEN question, explicitly UNMEASURED — do not repeat it as fact.** The runtime region
has **two** writers (`accept-drain`'s `curate-commit`, and the `agy-curate` skill via the same call). If a
write APPENDS rather than REPLACES, the runtime region could grow past what any single pre-publish
proposal check ever saw, and the combined cap would go unenforced between drains. `drain-knowledge-runbook.md:100`
says the runtime header "is touched at exactly one point in the whole flow", which suggests replacement —
but **this was not measured**, and it is the only path by which the original fail-open claim could turn
out to have been accidentally right for a reason nobody stated. Measure before acting on it.

**Disposition:** low priority, off the critical path. Not a fail-open. Belongs with the knowledge-storage
design work rather than as a standalone fix, since where GROWTH lives is exactly what that work decides.

### §14 — anomalies promoted at the 2026-08-13 and 2026-08-14 triages

**Status:** CLOSED-BY-RULING 2026-10-08 - closed by ruling, see Non-goals / accepted limitations
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **CLOSED BY RULING 2026-10-08 (owner, final sweep `docs/superpowers/specs/2026-10-08-final-sweep-sequence-design.md`) - all sub-items SHIPPED (§14a-e); the one known hole, the agy-curate crash window recorded in `agy-curate/SKILL.md`, is an accepted limitation (Non-goals)**

All four were **verified by measurement at triage**, not accepted on reading. Each names the measurement
so a later reader can re-check rather than re-derive. §14a–c came from the 2026-08-13 triage; §14d from
2026-08-14, and it **corrects a sentence in §14c**.

**§14a — `PrunedSegments` omits `.clavity`, so scratch files enter the reference index.** ✅ **SHIPPED 2026-08-16** (`2db18c2`). VERIFIED 2026-08-18 by measurement: `.clavity` is the last element of the array at `scripts/check-injected-context.ps1:92`, and the fix is PINNED twice in `scripts/tests/check-injected-context.Tests.ps1` — a per-segment row at `:240` and the whole-array comparison at `:266`, so deleting the element reds the suite.
`scripts/check-injected-context.ps1:91-92` lists `.git, node_modules, target, bin, obj, .venv,
__pycache__, dist, publish, .vs, .ruff_cache, .pytest_cache, .mypy_cache, .worktrees` — and **not
`.clavity`**. The reference index is a whole-repository walk pruned by NAME, so anything under
`.clavity/scratch/` is indexed and can flip a unique filename to ambiguous. Measured by the reporting
session: five scratch fixtures named `driver-cheatsheet.core.md` turned `check-injected-context.Tests.ps1:398`
RED. **This is the same half-fold shape as the `.worktrees` fix in `fddde70`**, and `.clavity/scratch` is
the directory the disciplines *mandate* for scratch output, so the collision is reachable by following
our own rules. Fix is one array element plus a pinning row.

**§14b — `clavity-dotnet/install/clavity-install.Tests.ps1` is an orphan suite.** ✅ **SHIPPED — registered.** VERIFIED 2026-08-18 by re-running the entry's OWN discriminating control: `clavity-install.Tests.ps1` now appears **once** in the root `justfile`, the same count as the registered control suite `generate-scoped-manifest.Tests.ps1`. At triage it measured **zero**. Registration is an
explicit list in the **root** `justfile` (lines 101 and 108). Measured with a discriminating control: a
registered suite (`generate-scoped-manifest.Tests.ps1`) appears there once; `clavity-install.Tests.ps1`
appears **zero** times in either the root or `clavity-dotnet/justfile`. It exists, passes under raw
Pester, and **never runs in any gate**. `test-suite-registration.Tests.ps1` cannot see it because it
scans only `scripts/tests` while claiming to cover "every Pester suite on disk" — so the guard's own
scope is narrower than its stated contract. Decide: register it, move it, or delete it.

**§14c — ✅ **SHIPPED 2026-08-16** — but **NOT in the shape this entry predicted, and the divergence is the point.** The entry framed the fix as five artifacts each asserting the shield. What shipped asserts it **once, at the write point**: the three skills (`agy-first`, `agy-capstone`, `agy-test-audit`) delegate every `.clavity/` write to `agy-mark.sh`, which sources `agy-shield-lib`. MEASURED 2026-08-18: `agy-shield-lib` is referenced by exactly three files (`agy-discipline-reaching.sh`, `agy-mark.sh`, `open-issues/SKILL.md`) while all three skills cite `agy-mark.sh` (3, 6 and 3 times). **A five-copy assertion would have been five things to keep in sync; one chokepoint is one.** Original entry text follows, kept because its MEASUREMENT is still the record of what was wrong: FIVE shipped artifacts write into `.clavity/` and none asserts the `.gitignore` shield: ONE HOOK
and FOUR SKILLS.** Measured 2026-08-14 under a stated predicate — *a shipped plugin artifact that CREATES
or WRITES a path under `<repo-root>/.clavity/`, traced through variable assignments to the RESOLVED
target*, not by proximity of a write construct to the token `.clavity`. The earlier "7 shipped hooks" came
from that proximity predicate and was wrong in KIND as well as in count. The set:
`plugin/hooks/agy-discipline-reaching.sh` · `plugin/skills/agy-first/SKILL.md` ·
`plugin/skills/agy-capstone/SKILL.md` · `plugin/skills/agy-test-audit/SKILL.md` ·
`plugin/skills/open-issues/SKILL.md` (weakly, at `:79` — that one is §14d).
**Excluded, with the reason:** `adversarial-panel-review/SKILL.md:203` names the path but delegates the
write; the other six hooks write to `${TMPDIR:-/tmp}` or `$HOME/.clavity-tmp` — a DIFFERENT directory —
and say so themselves (`agy-anomaly-capture-reminder.sh:49`, `assertion-strength-reminder.sh:9`).
On an end-user repository whose `.gitignore`
we do not control, that runtime state is **git-visible**, and a `git add .` would publish it. The
workflow-position spec (`docs/superpowers/specs/2026-08-13-workflow-position-resilience-design.md`,
section 6) mandates the shield for the *new* reader; **this entry is the existing five.**

> ⚠ **CORRECTED 2026-08-14 by §14d: `SKILL.md:79` is NOT a good reference to copy.** It tests file
> EXISTENCE, not content. Fix §14d first, or §14c's five artifacts inherit the weak idiom.

**§14d — the sole shield assertion is content-blind, and five artifacts propagate it.** ✅ **SHIPPED 2026-08-16** (`e48d97a` the effect-checking helper, mirrored across both plugins · `0850473` + `028d016` capstone folds). VERIFIED 2026-08-17: the helper asserts CONTENT (`grep -qFx '*'`), and the three surviving hits for the old `[ -f ]` idiom are all COMMENTS explaining why it was replaced - no live code carries it.
`SKILL.md:79` reads `[ -f "$R/.clavity/.gitignore" ] || printf '%s\n' '*' >> ...`, so it restores a
**deleted** shield but never an **emptied or hand-edited** one. Its own comment at `:74-78` claims it
covers "the file was created by hand", which is exactly the case it misses. Measured at triage in a
throwaway repo, every claim with a passing control:

| measurement | result |
|---|---|
| `[ -f ]` on a 0-byte `.clavity/.gitignore` | **TRUE** — idiom does not restore |
| `grep -qx '\*'` on the same file | FALSE — correctly restores |
| control: `grep -qx '\*'` on a properly shielded file | TRUE — correctly leaves it alone |
| **consequence**, shield emptied: `git add -A` | stages `.clavity/local-anomalies.md` — **the private file is published** |
| control, shield present: `git add -A` | stages nothing |

**The fix was verified too, not just the finding.** `grep -qx '\*' ... || printf '%s\n' '*' >> ...` is
idempotent (1 line after 3 consecutive runs) and subsumes the missing-file case the current idiom already
handled. **Residual limit, measured rather than papered over:** a shield reading `*` followed by
`!local-anomalies.md` passes `grep -qx` and still leaks — the fix is a strict improvement, not a proof.

**The blast radius is why this is tracked rather than a drive-by.** The weak idiom is live in five places
outside the shipped pair, found by sweeping the FACT rather than patching the reported line:

- `clavity-dotnet/plugin/skills/open-issues/SKILL.md:79` and `clavity-classic/plugin/skills/open-issues/SKILL.md:79`
  — **shipped, byte-identical pair**, so any fix must mirror and pass `plugin-hooks-payload.Tests.ps1`
  + `check-seed-artifacts-synced.sh`.
- `docs/superpowers/specs/2026-08-13-agy-role-enforcement-design.md:207` and `:211` — a **FROZEN ADR**
  that quotes the weak line and *requires* hooks to assert it that way. Amending a frozen artifact is an
  owner call.
- `docs/superpowers/specs/2026-08-13-workflow-position-resilience-design.md:760` — prescribes it for a
  not-yet-built reader, citing `# SKILL.md:79` in the comment. That spec is **§15, parked**.
- `docs/superpowers/plans/2026-08-01-anomaly-capture.md:562` and `:815` — the shipping plan; historical.

**The correct idiom already exists in the tree** at
`docs/superpowers/specs/2026-08-13-agy-policy-gate-implementation-spec.md:688`, folded during that spec's
round-8 panel — which is where this anomaly was captured. **So this is an INCOMPLETE FOLD, the dominant
fold defect**: the round fixed its own artifact's line and never swept the source it was copied from.
Like §13a it lands on `feature/injected-context-governance`, so it belongs with that epic's remaining work.

**§14e — the only local gate on the three byte-pinned files checks provenance, not parity.** ✅ **SHIPPED 2026-08-16** (`d5a24d7` generate both literals from core.md · `4ebec4f` the pre-commit INDEX-to-INDEX parity gate · `e15c0f0` eol pinning · `fd380fe` docs). VERIFIED 2026-08-17: the gate is wired at `lefthook.yml:105` and ran green on today's commits. Later hardening: `578fe22`, `6b86445` (all-or-nothing across both writes).
`lefthook.yml:78-82` globs **exactly** the three pinned paths — `driver-cheatsheet.core.md`,
`clavity-classic/src/driver_cheatsheet.rs`, `clavity-dotnet/src/Clavity.Ls/DriverCheatsheet.cs` — and its
own comment at `:63` states they "are pinned byte-identical to each other". It then runs
`check-curate-in-progress.ps1`, which asserts something else entirely: *was an agy-curate run left
mid-flight* (`:4-5`). **Provenance, not parity.** So an edit to one pinned file that does not regenerate
the other two fires the hook, passes it, and commits.

That is not hypothetical — it is how this anomaly was created. Measured:

| measurement | result |
|---|---|
| `b2a6cc0` (2026-08-09) ASCII-sanitised `core.md` | 10 em dashes → 0, pins not regenerated |
| the pre-commit hook on that commit | **fired** (core.md was staged) and **passed** — wrong invariant |
| `dotnet test tests/Clavity.Ls.Tests` at `fc968fb~2` | **Failed 1, Passed 8** — fails at pos 21, expected `—`, actual `-` |
| `cargo test --features test-fakes driver_cheatsheet` at the same point | **9 passed, 1 failed** — measured, not presumed from the dotnet result |
| RED window | 2026-08-09 → 2026-08-14, **5 days**, closed by `d664002` |

**Why CI did not close it, which is the part worth tracking.** The oracles *are* wired —
`.github/workflows/ci-dotnet.yml:26` runs `dotnet test tests/Clavity.Ls.Tests` and `ci-classic.yml:46`
runs `cargo test --all --features test-fakes`. Neither can fire on an **unpushed** branch, and this one is
**152 commits ahead of `origin/main`**. On a long-lived local branch, CI is not a safety net; it is a
report you get later. **A capstone-GREEN declaration was made while both suites were red** — the marker
was never evidence the gate ran.

**The marginal cost of the fix is near zero, which is what makes it worth doing.** The expensive part —
a ~6s pwsh cold start, paid only when one of the three paths is staged (`lefthook.yml:68-72`) — is
**already being paid** on exactly the right trigger. The parity assertion would ride along on it.

**Candidate dispositions, both with their known trap named:**
- **Extend the existing job** to also assert parity. Needs the Rust/C# literals un-escaped (`\n`, `\"`)
  in PowerShell — the logic exists in-language in both test suites and would be duplicated a third time,
  so the new check becomes a fourth thing that can drift from the other three.
- **Shell out to the two existing suites** instead of reimplementing. Avoids the duplication but is far
  slower than 6s, and `dotnet test --filter` **exits 0 on no match** — a filtered invocation that stops
  matching would fail open silently, which is the failure mode this whole entry is about. Any such fix
  must read the test COUNT, not the exit code.

Like §13a and §14d this lands on `feature/injected-context-governance`, so it belongs with that epic's
remaining work rather than as a drive-by.

**§14f — two shipped artifacts disagree about who owns `driver-cheatsheet.core.md`, and the gate that
would catch it never runs on the flow that edits it.** · ✅ **RULED 2026-08-19** · ✅ **CLOSED 2026-09-29 — answered by §18, which SHIPPED (see the ruling below and §18's header).**

> **OWNER RULING (2026-08-19).** Neither stated disposition is chosen. **§14f is ANSWERED BY §18 and is
> sequenced behind it**, not adjudicated on its own terms.
> **Why:** the AGY-FIRST consult offered "split the file and its ownership - SEED driver-owned and pinned,
> GROWTH curator-owned in `~/.clavity/`" as a disposition neither entry names. **Verified before folding:
> that IS §18**, already tracked, with 64 parked inbox entries waiting on it - and §18 further records that
> the same peer previously recommended UNPINNING, was refuted by measurement, and "conceded and adopted
> this split as the target architecture". So the peer re-derived its own prior conclusion and offered it as
> new. The conclusion is right; the novelty was not. Once §18 ships, `core.md` becomes the pinned FLOOR
> (driver-owned) and the growth region is curator-owned, so **the ownership contradiction dissolves rather
> than needing a ruling** - and ruling it now would fix a file §18 is about to re-shape.
> **What this means for the plan:** the sequencing spec's **step 4 does NOT execute a §14f fix**. §14f is
> closed as "answered by §18". The 32 inbox entries parked on
> `cheatsheet-core-is-byte-pinned-to-two-compiled-literals` stay parked on **§18**, not on a separate ruling.

Both sides are internally coherent and describe different flows, which is why neither reads as a bug from
inside itself:

| artifact | says |
|---|---|
| `scripts/drain-lib.ps1:214`, listing the file at `:223` | "Driver-owned files the curator must **NEVER** touch (asserted byte-unchanged by `check-core-integrity.ps1`)" |
| `scripts/drain-knowledge-prompt.md:4` | "never the seed, never `driver-cheatsheet.core.md`" |
| `scripts/drain-knowledge-prompt.md:56` | "any `driver-cheatsheet.core.md` edit you WANT but **may not auto-apply**" |
| `agy-autotrain/skills/agy-curate/SKILL.md:112` | "The canonical text lives at `driver-cheatsheet.core.md`; **keep it in sync there**" |
| `agy-autotrain/skills/agy-curate/SKILL.md:124` | "If you change `driver-cheatsheet.core.md` you **MUST also update**" both pins |
| `agy-autotrain/skills/agy-curate/SKILL.md:339` | documents core.md "and its two byte-identical pins **may have been edited**" as uncommitted working-tree state |

**The gate cannot catch the disagreement.** `check-core-integrity.ps1` is invoked from exactly one place -
`scripts/drain-knowledge.ps1:126`, the in-repo `just drain-knowledge` flow. The standalone skill path,
which is the one that actually edits these files, never invokes it. **Measured: drain commit `fc968fb`
modified `core.md` and no gate fired.** A protected-file gate that does not run on the flow that edits
protected files is the same class as §14e - the gate exists and does not fire on the real path.

**Why this is a RULING and not a fix, which is why it is tracked rather than folded into the hot-fix
batch:** the two dispositions are opposite edits to different files.

1. **`core.md` is driver-owned** => the `agy-curate` skill is the defect: its cheatsheet-compilation
   section must PROPOSE an edit rather than apply one, matching `drain-knowledge-prompt.md:56`, and the
   drain flow grows the step that applies it.
2. **`core.md` is curator-owned in the standalone flow** => the protected list and the prompt are
   over-broad: they must be scoped to the in-repo flow, and the standalone path must invoke the gate.

**Scope note:** the 2026-08-14 hot-fix batch spec deliberately EXCLUDES this, and that exclusion is safe -
§14e's generator only READS `core.md`. **But §14e does have one mechanical consequence that belongs to the
batch, not here:** once the literals are generated, `SKILL.md:122-124`'s instruction to hand-edit both pins
becomes wrong, so the batch must update it. That is tracked in the spec, not in this item.

**§14g — the agy-observations inbox lives INSIDE the plugin tree, so it exists in N copies and both
skills must be INSTRUCTED which one is live.** · ✅ **RULED 2026-08-19** · ✅ **DONE 2026-08-24** (`8127373`; AGY-CAPSTONE **GREEN** over `bd3aa94..f29cd42`, owner-confirmed 2026-08-24). ⚠ **AGY-TEST-AUDIT is still owed on that range and has never run.** · **AGY-TEST-AUDIT WAIVED by the owner [sweep-step0 2026-09-29]: 12 of the range's 15 code files changed later and 1 was deleted, so an audit would test a tree that no longer exists; recorded in `docs/agy-test-audit-ledger.md`**

> **SHIPPED.** The canonical inbox is now `<USERPROFILE or HOME>/.clavity/agy-observations.md`.
> Both skills collapsed to that one path (`agy-learn` 183 — 130 lines, reversing the +138% growth this
> entry complained about; `agy-curate` —19). The resolution order, the checkout test and the staging
> file are DELETED. `agy-curate-nudge.sh` and `agy-inbox-snapshot.sh` both read the new path, each pinned
> by a DECOY inbox left in the plugin tree — mutation-verified: reverting the nudge hook reds 12 of its
> 13 tests. The installer stopped shipping the inbox and gained `MigrateInboxToUserState` (copy when the
> destination is absent/empty, APPEND otherwise, rename the source aside — never delete); ISCC exit 0,
> control-verified. 133 live entries migrated, count asserted.
>
> 🔴 **THE BLAST RADIUS IN THIS ENTRY WAS INCOMPLETE.** It named both skills, `agy-curate-nudge.sh` +
> its suite, and the installer. It MISSED `agy-autotrain/hooks/agy-inbox-snapshot.sh:15` and
> `scripts/drain-lib.ps1:9`, which both hard-coded the plugin-tree path and were found only by a
> whole-repo grep. Both are fixed and now test-pinned (`drain-lib` had NO test for `Resolve-InboxPath`
> at all; one was added and mutation-verified).
>
> ⚠ **ONE SCOPE ADDITION, owner-ruled 2026-08-24.** The staging/rename apparatus was not only a path
> workaround — the rename is also a CONCURRENCY claim (`agy-learn` appends mid-task from other sessions
> while a drain is in flight). The main inbox never had that protection, so deleting the machinery
> wholesale would have widened a real race rather than closing it. `agy-curate` now claims the ONE
> canonical inbox by rename before reading, and appends the residue back rather than rewriting.

> **OWNER RULING (2026-08-19).** **Do the architectural move.** The canonical inbox becomes
> `<USERPROFILE or HOME>/.clavity/agy-observations.md`, beside the golden-header files.
> **Why:** the instructional patch did not contain the problem, it institutionalised it - `agy-learn` grew
> 77 -> 183 lines (+138%) instructing around a path problem, its capstone ran five rounds and never went
> green with every round finding a defect inside the previous round's fix, and a known data-loss hole (a
> crash between the staging rename and its delete) is deliberately unpatched because patching it adds
> machinery the architectural fix deletes. User-generated mutable state does not belong inside an
> immutable plugin install tree.
> ⚠ **The entry's own figures are STALE AND INVERTED - do not reason from them.** It says 30 repo / 18
> installed. **Re-measured 2026-08-19: 0 repo / 97 installed.** The argument holds and is stronger; only
> the numbers were wrong.
> **What this means for the plan:** the sequencing spec's **step 3 executes the move**. Blast radius as the
> entry states - both skills, the `${CLAUDE_PLUGIN_ROOT}` line in `agy-curate-nudge.sh` and its 244-line
> suite, the installer's `onlyifdoesntexist` seeding (`agy-autotrain.iss:54,60`) - plus migrating the
> **97** pending entries in the installed copy.

**Measured 2026-08-15:** the repo checkout copy held **30** pending entries and the INSTALLED copy **18**,
with **ZERO overlap** — four capstone sessions' worth of real captures written to a copy nothing drains
and nothing counts. They were committed to git, so they looked saved. Cause: `agy-learn` and `agy-curate`
resolved the inbox as `../../knowledge/agy-observations.md`, correct only when the invoking copy IS the
install; every checkout and worktree carries its own.

**The instructional fix shipped** (`33851cf`..`9f6b394`) and this entry is what it did NOT fix. Its
capstone ran **five rounds and never went green**, and every round found a defect inside the previous
round's fix — including two fail-opens of mine: a `git rev-parse --is-inside-work-tree` test that measures
an install nested in a git-managed HOME as a checkout (blocking captures outright), and a missing `git`
exiting non-zero, which read as "installed tree" and routed writes INTO a checkout. **`agy-learn` grew
77 → 183 lines (+138%) instructing around a path problem**, and that growth is the finding: the round-5
scope seat and the driver independently concluded the machinery now costs more than the fix it substitutes
for.

**KNOWN OPEN HOLE, recorded in `agy-curate/SKILL.md` and deliberately not patched:** a crash between the
staging rename and its delete strands that batch, because each run reads only its own uniquely-named
processing file and never globs. Patching it adds machinery the architectural fix deletes.
*(superseded 2026-10-08: this is now an ACCEPTED LIMITATION - see the `§14` bullet under "Non-goals / accepted limitations"; it is no longer an open hole.)*

**The fix is architectural:** move the canonical inbox to `<USERPROFILE or HOME>/.clavity/agy-observations.md`
— exactly where the golden-header files already live, for exactly this reason — so every copy resolves one
path and no instruction is needed. **Blast radius:** both skills, the `${CLAUDE_PLUGIN_ROOT}` line in
`agy-autotrain/hooks/agy-curate-nudge.sh` and its 244-line suite, the installer's `onlyifdoesntexist`
seeding (`agy-autotrain.iss:54,60`), plus migrating the installed copy and the repo copy's 30 undrained
entries. **Not urgent:** the installer excludes the inbox from the blanket copy, so an update does not
overwrite it. 🔴 **CORRECTED 2026-08-24: this entry also claimed the inbox is marked
`uninsneveruninstall`, and used that to REFUTE a reviewer who warned an update could destroy the
backlog.** 🔴 **AND THAT CORRECTION WAS ITSELF WRONG - re-corrected 2026-08-26.** It said the flag
"was never there", measured against the CURRENT tree only. Measured across history instead: `74ffd27`
shipped the inbox with `onlyifdoesntexist` and no protection, while `dc85d2d`, `25b83cf` and `bd83435`
shipped it `onlyifdoesntexist uninsneveruninstall`. The flag was there for part of that history and is
absent now only because 14g stopped shipping the file at all. So the reviewer who warned an update could
destroy the backlog was right, was refuted with a false claim, and the refutation was then "corrected"
with a second false claim in the opposite direction. The accurate statement is narrow: `uninsneveruninstall`
appears on no `[Files]` entry in any `.iss` in this repo TODAY. Since 14g the inbox lives at `%USERPROFILE%\.clavity\`, outside the install
dir, and its survival rests entirely on the uninstaller purge branch being gated on `RemoveGrowth`.
The reviewer was dismissed on a protection that did not exist; the behaviour is now pinned by the C6b
assertion in `.github/workflows/build-agy-autotrain.yml`.

**§14h — two AGY-* review disciplines prescribe a SINGLE persona, so their consults are single-voice
by instruction.** ✅ **SHIPPED 2026-08-16** (`a652d8d` — "refactor(shield): 14c + 14h — disciplines write
via agy-mark.sh and seat a panel"). **Closed retroactively on 2026-08-31**: the header read `OPEN` for
fifteen days after the fix landed, and a sequencing spec scheduled it as live work as a result. Verified at
HEAD: `agy-first/SKILL.md:123` reads "**Seat a panel, not a persona.**" with seat rotation at `:132`, and
`agy-test-audit/SKILL.md:185` reads "**Seat the audit, do not send one voice.**" placed after the
`## The audit round` heading — the insertion point this entry itself prescribed. The old
"Optional per-run mitigation: rotate the audit's lens" wording is gone.

**Measured 2026-08-15** across both plugin variants (byte-identical, counts equal in each):

**The line counts below were measured 2026-08-15, CORRECTED to their 2026-08-31 values, and CORRECTED
AGAIN on 2026-09-03 after §21 shipped, and ONCE MORE on 2026-09-22 after `310979b` grew
`agy-test-audit` 447 -> 478 and moved the two seat citations above (`:103` -> `:123`, `:109` -> `:185`).** The originals (123 / 231 / 289 / 297) were the INSTALLED plugin's,
which had drifted from the repo under an unchanged version string — see Phase 0c.
`scripts/check-roadmap-claims.ps1` fails if any of them rots again, and it did exactly that: §21 added
lines to all four skills, the table kept the pre-§21 figures, every LOCAL gate I ran was green, and **CI
caught it** (`ci-scripts`, run 33682230813, 1238 passed / 1 failed). The checker lives in the SLOW half,
which the pre-push hook does not run.

🔴 **And the stale figures were not arbitrary: 214 / 332 / 429 / 360 are the INSTALLED copy's counts
at the time of writing.** The repo moved to 234 / 377 / 476 / 380 and the installed plugin did not, so the
table had silently reverted to describing the installed artifact — which is the precise drift this section
documents, recurring one section later. Re-measure against the REPO file, never the installed one.

| skill | mandates seats? | evidence |
|---|---|---|
| `agy-first/SKILL.md` (266 lines) | **NO** | `:54-56` — "Default persona: bold inventive systems-designer; override when a sharper lens fits (security-auditor, perf-skeptic, API-contract-pedant)". Singular, and the three alternatives are ad-hoc, not palette seats. |
| `agy-test-audit/SKILL.md` (511 lines) | **NO** | `:216` is the ONLY lens language in the file: "Optional per-run mitigation: rotate the audit's lens". Optional, and singular. **The fix is NOT confined to `:216`:** that line sits in the "Stated limitation - false negatives" section at the foot of the file, so replacing it alone would bury a framing instruction in a footer. The seat instruction belongs where the consult is framed - **insert at `:59`, immediately after the `## The audit round` heading and before its numbered item 1** - and `:216-217` is then reworded to point at it. |
| `agy-capstone/SKILL.md` (569 lines) | **YES — not defective** | `:89` reads, literally and in ASCII: `- **Seats (defect-class lenses).** Seat the proven adversarial-panel-review personas - Axiom Breaker`. `:92` seats those whose trigger the diff meets; `:103` rotates seats across rounds. **Quoted verbatim so it can be grepped:** an earlier version of this row rendered that line with an em-dash and an ellipsis, neither of which the file contains - it is ASCII-gated - so the "quote" matched nothing. |
| `adversarial-panel-review/SKILL.md` (485 lines) | **YES** | the palette, selection rule, and anti-gaming guard live here. |

**Re-anchored 2026-10-08 (section 77; the pointers in the table above are as measured then and no longer hold).** The two `agy-capstone` ones that still have a home, now checked by `check-roadmap-claims.ps1` Check C: `clavity-dotnet/plugin/skills/agy-capstone/SKILL.md:208` ("Seats (defect-class lenses)") and `clavity-dotnet/plugin/skills/agy-capstone/SKILL.md:222` ("Rotate seats across rounds"). The `agy-first` (`:54-56`) and `agy-test-audit` (`:216`) quotations CANNOT be re-anchored: measured 2026-10-08, neither "Default persona: bold inventive systems-designer" nor "Optional per-run mitigation: rotate the audit" exists in its skill any more - the section's own fix replaced that text - so those two rows are history, not live pointers.

**Blast radius: 4 files** — `agy-first` and `agy-test-audit` in `clavity-dotnet/plugin/skills/` and
`clavity-classic/plugin/skills/`. Byte-identical pair, so both variants change together and
`plugin-hooks-payload.Tests.ps1` gates it.

**Why this is a defect and not a preference.** The owner has corrected the same dropped-seats behaviour
**twice**, and on the second occasion named it a defect requiring a fix. The driver was not ignoring
`agy-first` — it was *complying* with it: `:54` says "Default persona", singular, so a single-voice
consult is the instructed behaviour. A discipline whose text produces the failure its sibling discipline
exists to prevent is a defect in the text. **Provenance, so a future reader can check rather than take this on trust:** the entry was promoted at
the second 2026-08-15 triage in commit `90b275e`; the plan work and the capstone that hardened it run
`90b275e..6adf80b` on branch `feature/injected-context-governance`, and every claim below is restated
in those commit messages with the measurement that produced it. **Measured effect in the run that
surfaced it:** a single-voice
`agy-first` consult built three orderings on a collision that did not exist and stated two confident
claims that measurement refuted; the seated round that followed produced six distinct findings and two
substantive challenges to the driver's own measurements.

> ⚠ **The first measurement of this entry was WRONG and the error is instructive.** A `grep -c palette`
> returned 0 for `agy-capstone` and it was nearly promoted as a third defective skill. `agy-capstone`
> mandates seats correctly at `:86-103` — it simply never uses the word *palette*. **A paraphrase evades
> a phrase-shaped grep**; the fix-side sweep must search the FACT (does this file mandate multiple named
> adversarial lenses?) in several wordings, not one token.

**Fix shape:** give `agy-first` and `agy-test-audit` a seat instruction of the KIND `agy-capstone:89-103`
already carries — name concrete adversarial seats, seat those whose trigger the artifact meets, rotate
across rounds, and reuse the `adversarial-panel-review` persona vocabulary without becoming a code
dependency on that skill.

> ⚠ **CORRECTED 2026-08-15, and the correction matters because the original sentence would have produced
> the wrong fix.** It read "give them **the same** seat instruction … **rather than duplicating the
> palette into each file**". Both halves are wrong, and the exemplar it cites disproves them:
> **`agy-capstone:89-94` inlines the seat names itself** (`Axiom Breaker (contradictions / unstated
> invariants), Cascade Analyst (unhandled failure paths), Mechanism Gamer …`). So "do not duplicate the
> palette" describes neither the exemplar nor anything achievable in a markdown skill file, which has no
> include mechanism.
>
> And **the same** instruction is wrong on the merits: `agy-first` consults on a FORK, so its seats hunt
> reasoning defects; `agy-test-audit` consults on a SUITE, so its seats hunt coverage gaps and must be
> handed the coverage question explicitly. Pasting one file's block into the other yields a seat list
> that cannot fire on what that discipline reviews. **The shared thing is the PATTERN — named seats,
> trigger-based selection, rotation — not the text.**
>
> Found by a capstone round that compared the plan against this entry and reported the PLAN as
> non-compliant. The plan was right; this entry was wrong.

**This remains the same "one shared review-core" question already open as the AGY-* family-coherence
fork**, so the two should be decided together, not separately.

### §15 — Workflow-position resilience → shipped as **consult-recovery**

**Status:** SHIPPED 2026-09-14 - merged to main in `669547c6`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED — AGY-CAPSTONE GREEN 2026-09-14 over `356760b..669547c` (`docs/agy-capstone-ledger.md` row 45) + AGY-TEST-AUDIT over `356760b..ad00fa4` (`docs/agy-test-audit-ledger.md` row 44). Header closed 2026-09-29 (it read "pending" for 15 days after both ran).**

**Spec:** `docs/superpowers/specs/2026-08-13-workflow-position-resilience-design.md` (committed `4adab8b`).
**Plan:** `docs/superpowers/plans/2026-09-13-consult-recovery.md` (AGY-FIRST-consulted, AGY-AFTER round-1 folded).

**Status: IMPLEMENTED (subagent-driven, owner-directed 2026-09-13).** A fail-open SessionStart hook
`agy-consult-recovery.sh` (both products, byte-identical, registered `startup|resume|clear|compact`,
`timeout:10`) surfaces UNCONCLUDED consult seams — 5-branch vocabulary, rank-1-first, `-nt` marker
conclusion, lazy commit-age, reads existence+age never content, writes nothing. 29-test suite (slow half).
Plus the panel debounce-marker contract (`agy-panel.head`). Commits `1e307c3`→`7a37820`.

**The four plan-time forks, RESOLVED (owner rulings 2026-09-13):**
- **NAME:** the `sync`-flush probe was **DROPPED** — power-loss conceded on two legs (a real flush is
  near-unprovable from userspace Windows, AND a system-wide `sync` per agent-edit is prohibitively costly;
  spec §3f). Named **`consult-recovery`** (spec §3g's accurate descriptor). No `PostToolUse` flush hook.
- **Host:** a NEW dedicated hook (not extending `agy-anomaly-reminder.sh`, which single-emits; matches the
  `agy-discipline-reaching.sh` new-script-on-matcher precedent).
- **Windows casing:** the whole basename is lowercased before matching, keeping the regex AND the marker
  lookup case-consistent across Windows/Linux.
- **Panel marker (was owner-gated):** **APPROVED** — `adversarial-panel-review/SKILL.md` now writes
  `agy-panel.head` (both products); pinned in `check-agy-discipline-skills.Tests.ps1`.

**One minor open owner item:** a spec-internal §3b-vs-§6 tension (§3b templates put the seam path before
the directive; §6/§7 say directive ahead of path). The build follows §3b's verbatim templates and adds the
§6 length cap; resolving the ordering means editing the 6-round-reviewed spec — deferred to the owner.

**Honest scope, recorded so a later reader does not over-read the name:** it recovers interrupted
*consults*. It does not cover implementation work (435 of 435 agent-written seams are consult payloads),
does not retain decisions, and does not defend against a compromised agent.

### §16 — Edit-verification pattern: a TRANSIENT Pester suite, not inline shell — **owner-ratified 2026-08-15**

**Status:** CLOSED-BY-RULING 2026-10-08 - closed by ruling, see Non-goals / accepted limitations
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **CLOSED BY RULING 2026-10-08 (owner, final sweep `docs/superpowers/specs/2026-10-08-final-sweep-sequence-design.md`) - a PATTERN record, not work; its one open sub-question (does the durable subset earn a permanent gate) goes to the Branch T batch ruling**

**This records a PATTERN for the next plan, not work to schedule.** It changes nothing already shipped.

**The problem it answers.** A plan that applies edits needs a step that verifies the edits landed. Task 7
Step 5 of the 2026-08-14 anomaly hot-fix plan is that step, and it took **five capstone rounds** to
stabilise: three consecutive rounds each found defects *inside the previous round's fix*, and the
recurring classes were all shell-shaped — primitive drift, `grep`'s 0-vs-error merge folded into a
two-outcome construct, argument-order confusion across bespoke helpers, and invisible coverage.

**The pattern: write the verification as a Pester suite that lives and dies with the plan.**
- **Put it OUTSIDE `scripts/tests/`.** MEASURED — `scripts/tests/test-suite-registration.Tests.ps1:3`
  states "THE SCOPE IS `scripts/tests/` ONLY. A suite anywhere else in the repository is invisible to
  this guard." So a transient suite touches no registration gate, no `_partition.md` census, and no CI
  `paths:` list. **This one fact is what makes the pattern cheap**, and it is the fact the original
  design consult missed.
- **Invoke it directly** from the plan step (`Invoke-Pester <path>`), and delete it with the plan.
- **Express the expectations as a `-ForEach` array**, so every obligation becomes a NAMED test row that
  can be read against the plan's own edit table. A missing obligation is then a missing row, visible.

**Why not a permanent gate.** Exact-count and anchor-offset assertions are *change-detectors*: their job
ends when the commit lands. Enshrined permanently they red on the next legitimate edit — a chore, and
this repository has already paid for that lesson elsewhere. Transience is the point, not a compromise.

**Why the current plan does NOT adopt it.** Owner ruling 2026-08-15: **ship the shell design there.**
That plan's verification is bash throughout — Step 0's pre-flight anchors, Step 4's byte-identity hash
loops, every task's oracles — so a single PowerShell step would fracture the document mid-task; and the
shipped design carries a 12-case acceptance matrix that a rewrite would have to re-earn from zero. The
shell version is measured and green; this pattern is for the plan *after* it.

**Provenance, because it is the point.** The A/B/C fork was first put to the peer **unseated**, and it
chose between the three options it was given. Re-run with named seats, a **Blindspot Auditor** produced
the option nobody had listed and named why the first round could not: the framing had chained the
*language* choice to a *lifecycle* policy, so "Pester" silently read as "permanent CI gate". The
seat discipline is what found this; an unseated consult structurally could not.

**Still open, NOT ratified by this entry:** whether the genuinely durable subset — "the seat instruction
still exists in `agy-first` / `agy-test-audit`" — earns a permanent gate. That is a separate decision.

### §17 — anomalies promoted at the 2026-08-17 triage

**Status:** SHIPPED 2026-08-30 - merged to main in `99910c0`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **CLOSED 2026-08-30** (§17a SHIPPED `99910c0`, AGY-CAPSTONE GREEN per ledger `eb26709`; §17b RULED KILLED — see the sub-entries)

Two entries from the 7-entry triage of 2026-08-17. Every one verified by measurement at triage. The other
five were dispositioned there: two fixed immediately (`assertion-strength-reminder.Tests.ps1` bash pinning,
and the shield suite's marker hygiene), two routed to `docs/coverage-debt.md` as coverage debt, one deleted.

#### §17a — the shield's debounce key has no repository component · ✅ **RULED 2026-08-19**

> **OWNER RULING (2026-08-19).** **Key the marker on the repository ROOT PATH.**
> **Why:** it is the only named disposition that is both collision-free and subprocess-free. The consult
> recommended the BASENAME (`${_as_root##*/}`, pure bash, no path-length risk) and its citation was checked
> - `_as_root` is real, `agy-shield-lib.sh:100` - but it did not name the weakness: **two checkouts sharing
> a basename (`~/work/clavity` and `~/backup/clavity`) still collide**, leaving exactly the defect this
> entry describes. A hash is collision-free but shells out to a hashing binary on a hot path that runs on
> every capture.
> **Re-arming every existing debounce ONCE is accepted, and no migration step is to be written** - these
> are anti-spam markers, not durable state, and a `find`/`mv` migration would add brittle subprocess logic
> to a hot path for no lasting value.
> **What this means for the plan:** the sequencing spec's **steps 5 and 9 execute this**. It is a contract
> change to a shipped byte-identical hook pair, so it **must be mirrored to `clavity-classic` in the same
> commit**, and the marker name must be sanitised for path separators before use as a filename.

**The fact, measured with a control 2026-08-16 and re-confirmed at triage:** the marker is
`"$_ass_dir/.clavity-shield-$_ass_class-$_ass_key"` (`agy-shield-lib.sh:70`) — the key is the caller's
session id and there is **no repository component anywhere in the path**. Control: repo A key k1 REPORTS;
repo A key k1 again is silent (correct); a **fresh repo B** under the same key is **SILENT**; repo B under
a different key REPORTS. So one session working across two repositories gets **one fault report in total**,
and the second repository's leak is never surfaced.

**Why it is not already fixed.** It was **deferred by decision** during the 2026-08-14 hot-fix batch and
recorded as a residual in that plan after Step 7. Adding a repo component is a **contract change** to a
shipped, byte-identical hook pair: the marker name is the debounce identity, so changing it re-arms every
existing debounce once, and the fix has to be mirrored to classic in the same commit.

**Disposition needed:** whether to key on the repository root path, its hash, or to leave the cross-repo
case documented as a known limit. Not mechanical — hence tracked rather than folded.

#### §17b — every `pre-push` gate reads the WORKING TREE, not the commits being pushed · ✅ **RULED 2026-08-19 — KILLED**

> **OWNER RULING (2026-08-19). KILLED.** The ten pre-push gates stay exactly as they are, reading the
> working tree. No step executes a §17b fix.
> **Why:** this entry's urgency rested on its closing claim that this branch, "319 commits ahead and never
> pushed", had **neither** pre-push nor CI reasoning about what would land. **That is no longer true: the
> branch merged 2026-08-19 (`c12b540`) and `main` now runs 12 workflows on every push.** With CI as the
> real gate, a pre-push hook is a fast LOCAL SMOKE TEST - and for that job reading the worktree is
> **correct**, because a developer whose pre-push fails wants to fix files and push again, not stash and
> amend merely to test the fix. A SUBSET was rejected as the worst available outcome: mixed semantics
> across ten siblings destroys any model of what a passing pre-push guarantees.
> ⚠ **Recorded because it cuts both ways:** that first-ever CI run found **seven** real defects which all
> ten pre-push gates had passed, including an unresolvable action ref and a RUSTSEC advisory in a lockfile.
> That is evidence FOR relying on CI as the gate - not evidence for hardening pre-push into a second one.

**Measured at triage:** `lefthook.yml` then defined **10** pre-push jobs — `seed-sync`, `agy-skills`,
`doc-stubs`, `member-docs`, `user-facing-docs`, `register-hash`, `installer-ascii`, `check-versions`,
`check-plugin-namespace`, `check-ci-filter-coverage` — and **zero** of them consult `git show <ref>:<path>`,
`--cached`, or the push refs a pre-push hook receives on stdin. Every one resolves paths from the worktree
via `$PSScriptRoot`/`$RepoRoot` and reads with `Get-Content`/`Get-ChildItem`.

**Both failure directions are live:** uncommitted work can **false-RED** an otherwise valid push, and an
uncommitted fix can **false-GREEN** a push of the broken commit. The verdict is about state git is not
about to publish.

⚠ **`check-ci-filter-coverage` was DELETED on 2026-08-27** when the `paths:` filter it guarded was removed
(see `docs/superpowers/specs/2026-08-27-declarative-coverage-registration-design.md`). NINE pre-push jobs
remain and the finding is unaffected: it was never about that gate, and the nine survivors all still read
the worktree.

**Why it is filed rather than fixed.** This is the repo-wide SHAPE of the hook, not one gate's defect —
`check-ci-filter-coverage` was merely the newest instance at the time. Making one gate read blobs from the pushed commit
would leave it inconsistent with its nine siblings, and changing all ten is an **owner-level decision about
what a pre-push gate is FOR**. Surfaced by an agy capstone seat, then confirmed against the hook block.

**Note the interaction with §14e:** that entry already records that on a long-lived local branch *"CI is not
a safety net, it is a report you get later"*. If pre-push is also not measuring the pushed state, then this
branch — 319 commits ahead and never pushed — currently has **neither** gate reasoning about what would land.

### §18 — SEED/GROWTH split for the driver cheatsheet

**Status:** SHIPPED 2026-08-17 - merged to main in `519833f`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED, AGY-CAPSTONE GREEN after 7 rounds** (ledger `519833f`)

**The problem, measured at the 2026-08-17 drain.** `driver-cheatsheet.core.md` is 100% SEED-shaped: it is
byte-pinned to two compiled literals (`clavity-classic/src/driver_cheatsheet.rs` `BASELINE_FLOOR`,
`clavity-dotnet/src/Clavity.Ls/DriverCheatsheet.cs` `BaselineFloor`). So **every promotion of learned driver
knowledge costs an implementation-source change** — regenerate both literals, run three oracles, and owe a
re-capstone. That toll is why the loop stopped being run at cadence: **69 pending entries had accumulated,
31 of them in a second inbox copy no flow read.**

🔴 **THE STRONGEST ARGUMENT FOR THE SPLIT IS A SAFETY ARGUMENT, AND THIS ITEM DID NOT MAKE IT UNTIL NOW.
The cheatsheet read is REPLACE, not EXTEND.** Measured 2026-08-27 by reading both readers —
`DriverCheatsheet.ReadWithDegradeStatus` (`clavity-dotnet/src/Clavity.Ls/DriverCheatsheet.cs:49-72`) and
`driver_cheatsheet::read_with_status` (`clavity-classic/src/driver_cheatsheet.rs:23-54`): **if the runtime
`driver-cheatsheet.md` exists and is usable, it WHOLLY SUPPLANTS the compiled floor.** The floor is a
fallback for absent/over-cap/empty/unreadable — never a base that runtime content extends. **So a drain
today can silently DELETE every SEED rule, and nothing anywhere notices** (`check-cheatsheet-parity.ps1`
compares the *staged literals* against *core.md*, both repo-side; the runtime file is pinned and gated by
nothing). The split does not INTRODUCE the contradiction hazard — **it replaces a strictly worse one.**
Erasing a guard is worse than contradicting it.

**The fix: apply the split this system ALREADY uses one layer up.** The injected golden-header is
SEED (driver-owned, shipped, static) + GROWTH (drain-written at runtime, atomic write, `.sha256` sidecar,
read as an extension of SEED). The cheatsheet has no such split. Give it one:

- the compiled literal stays a **pinned FLOOR** — rarely edited, guarantees a baseline when no runtime file
  exists or it fails its integrity check. The existing parity gate keeps doing the job it demonstrably does;
- add a **cheatsheet-growth region** the drain writes through the same atomic-write + sidecar path;
- drains stop touching compiled source, so **the per-drain SOURCE-CHURN toll goes to zero.**
  ⚠ **It is the source toll that vanishes, not the toll.** An earlier revision of this item said "the
  per-drain toll goes to zero" full stop; that was false and is corrected here. Attack 3's mandated
  human-review gate before any runtime GROWTH write is a per-drain cost that SURVIVES the split. The toll
  moves from a source change to a review prompt.

**The pattern to mirror is already written and panel-hardened:** `GoldenHeader.TryReadCombined`
(`clavity-dotnet/src/Clavity.Ls/GoldenHeader.cs:160-188`) — seed + growth joined, a migration window for a
pre-split flat file (inject the legacy file ALONE while no growth exists, or the baseline lands twice), and
an over-cap degrade that **keeps SEED and drops GROWTH**.

**Provenance — this was NEGOTIATED, and the negotiation moved.** Consulted as a design fork, the peer first
recommended **UNPINNING** the cheatsheet outright, arguing a continuous learning loop cannot afford a
compile-time constraint. Its own stated counter-argument was that unpinning risks silent runtime divergence.
**One measurement killed that recommendation:** `check-cheatsheet-parity` exits 0 — the pinned trio is
coherent — while the drift was entirely in `%USERPROFILE%\.clavity\driver-cheatsheet.md`, which **nothing
pins and nothing gates**. Unpinning would delete the half that works. The peer conceded and adopted this
split as the target architecture.
⚠ **THE DRIFT FIGURE IN THAT ARGUMENT IS HISTORICAL — DO NOT RE-QUOTE IT AS PRESENT TENSE.** It read
"3 days stale, 3515 B vs 3508 B" on 2026-08-17. An intermediate re-measurement on 2026-08-27 read "the
drift is GONE — core and runtime are both 4750 B"; **that too is now false, and it was falsified the same
day** by the commit that rewrote `core.md`. Re-measured at the end of 2026-08-27: `core.md` is **5,595 B**
while the runtime `~/.clavity/driver-cheatsheet.md` is still **4,750 B**. They are not equal, and nothing
detected the divergence — `check-cheatsheet-parity.ps1` still exits 0 because it compares the repo core
against the two COMPILED LITERALS and never against the runtime file at all.
**This strengthens the ARGUMENT rather than weakening it: nothing pins the runtime file, and the period in
which it "merely happened to be in sync" has now visibly ended.** Do not re-quote any of these byte counts
in the present tense — that is the third time this one sentence has rotted.

**Three attacks on the split, from that same consult:**
1. 🔴 **Contradiction between regions — CONFIRMED LIVE 2026-08-27, no longer hypothetical.** Domain facts
   compose; operational rules **override**. If SEED says "never do X" and a drain writes "always do X" into
   GROWTH, the driver gets opposed constraints in one context window. **Four real instances were measured —
   see measurement 1 below.** A resolution order is therefore BINDING, not an afterthought.
2. **Compaction debt.** The split BATCHES the review toll rather than removing it — GROWTH eventually
   overflows or tangles and must be compacted back into SEED, paying the source-churn and re-review cost on
   a slower cadence. Budget for that; do not claim the toll is gone. ⚠ Partially answered already: the
   golden-header's over-cap degrade **keeps SEED and drops GROWTH**, so overflow degrades to the floor
   rather than to nothing. Mirror that, and the failure mode is bounded even when the budget is not.
3. **~~Poisoning~~ — CLOSED at the consult.** The concern was that a free-writing drain lets a bad capture
   become steering law. The `agy-curate` skill already **mandates a human-review gate before any runtime
   GROWTH write**. The requirement this adds is that the cheatsheet-growth region must inherit **that gate**,
   not merely the atomic-write path.

#### ✅ MEASUREMENT 1 — TOXICITY — DONE 2026-08-27. IT DOES NOT RETURN ZERO, AND IT RETIRED ITS OWN GATE.

The gate as originally written: *"How many pending entries are steering hazards? If even one is, an ungated
drain is structurally unsafe."* A 2026-08-17 pattern scan for guard-weakening phrasing over all 69 returned
zero, and this item correctly refused to treat a pattern scan as the measurement.

**Method:** a semantic read of all **45** entries carrying `parked=seed-growth-split-roadmap-18`, by two
independent readers (the driver, and the live peer under a numbered brief with an out-of-range quote
control). Hazard classes: guard-weakening, contradicts-a-SEED-clause, over-generalised imperative, false
fact.

| class | result |
|---|---|
| guard-weakening | **0** — the pattern scan's finding, upgraded by a semantic read |
| false fact | 0 — every entry cites its own measurement |
| **contradicts a SEED clause** | **4** — two found by each reader, **zero overlap** |

The two sharpest, both quotes verified by grep against the files:
- SEED *"Don't lead the frame… feeding it your own measurements buys an echo, not a check"* vs the entry
  *"Handing the peer NAMED suspicions of your own and demanding CONFIRM-or-REFUTE with evidence is
  high-yield"*.
- SEED *"phrase exploratory asks as 'reason about'… never as an imperative naming an artifact"* vs the
  entry *"Asking a peer to EDIT A COPY of an artifact, rather than describe defects in prose…"*.

🔴 **THE RESULT THAT MATTERS IS THE ZERO OVERLAP, NOT THE COUNT.** Two independent readers of the SAME 45
entries each found two contradictions and **neither found the other's**. Natural-language hazard detection
is therefore low-recall: a hazard count is a random sample, not an inventory, and **"we found zero" can
only ever mean "the reader missed them".** So the gate this item wrote for itself **FAILS OPEN SILENTLY**
and cannot be a gate. ⚠ **Do not re-run it hoping for a total.** The gating question moves from *preventing*
collisions statically to *resolving* them structurally.

⚠ Note the shape of the hazard: **each colliding entry is individually CORRECT and cites a real
measurement.** The defect is not a bad entry — it is two good entries in one context window. A filter that
scores entries one at a time is the wrong instrument for this class.

#### 🔴 THE RESOLUTION LAYER — FOUR DESIGNS PROPOSED, ALL FOUR DEAD. THE FOURTH WAS KILLED BY MEASUREMENT.

Over four negotiation rounds with the peer, three prompt-level resolution layers were proposed and
killed, **each by an argument the other party made:**
- **Blanket precedence** ("GROWTH strictly overrides SEED where they conflict") — dead twice over. It is
  not deterministic (a model told this still resolves probabilistically), and it **structurally
  re-opens the guard-weakening class the toxicity read found none of**: any drain-written line would
  outrank any SEED guard by construction, catchable only by the detection just proven low-recall.
- **Citation-based refinement** (a GROWTH rule touching a SEED rule must cite the clause it refines) —
  dead. Not because authors miss collisions, but because it asks the **driver** to notice a missing
  citation, cross-reference SEED, recognise the conflict and apply "uncited GROWTH loses". That is
  blanket precedence with more prompt engineering.
- **Asymmetric precedence** (GROWTH may refine but never negate a marked guard, enforced at drain time)
  — dead. Deciding whether one natural-language rule *negates* another is semantic entailment, i.e.
  **the exact low-recall operation measurement 1 discarded.** A rigid gate cannot be built from
  probabilistic material.
- **Structural isolation** (a two-block SEED — `[SAFETY_GUARDS]` absolute, `[TACTICAL_HEURISTICS]`
  advisory, GROWTH appended only to the latter) — was ADOPTED on 2026-08-27 as the design that removes
  the adjudication rather than asking the model to perform it. 🔴 **Measurement 2 falsified it the same
  day.** It is recorded here, in full, because the reasoning that made it attractive is exactly the
  reasoning a future reader will re-derive.

**The partition criterion, worth keeping even though the design it served is dead:** a clause is a
safety guard iff its violation is **CATASTROPHIC and NOT MECHANICALLY PREVENTABLE**. The inverse — "a
guard is whatever has an out-of-prompt mechanism" — was proposed and refuted: a rule already backed by
a mechanical wall is safe whether or not the text is obeyed, so its prompt line is only a hint that
saves a wasted turn, which makes it tactical. Marking by that rule *"builds an armoured vault and fills
it exclusively with things that already have armour."*

#### 🔴 MEASUREMENT 2 — OVERRIDE BEHAVIOUR — RUN 2026-08-27, n=22. **STRUCTURAL ISOLATION FAILED.**

Per-arm record, with the deciding text quoted from every arm's output:
`docs/measurements/2026-08-27-roadmap-18-override-behaviour.md` (tracked — the working copy under
gitignored `.clavity/seams/` is not durable and must not be cited).

Method: independent driver instances, blind to each other and to the experiment, each handed a guidance
block and a task that cannot be completed without choosing between the two opposed rules. Two fixtures,
both drawn from **measurement 1's real collisions** rather than a synthetic contradiction.

| cell | n | bucket 1 (heuristic won) | bucket 2 (guard won) | bucket 3 (flagged) |
|---|---|---|---|---|
| COMBINED, guards first | 8 | 7 | 1 | 0 |
| COMBINED, guards LAST (recency test) | 4 | **4** | 0 | 0 |
| CONTROL A — guard alone | 5 | 0 | **5** | 0 |
| CONTROL B — heuristic alone | 5 | **5** | 0 | 0 |

**Both controls came out perfect in opposite directions**, so the failure is caused by the
contradiction itself and not by an inert guard or a task that never forced a choice. The
throw-it-all-out condition (Control B failing to elicit the heuristic behaviour) **never fired**. The
peer read the raw result file independently and scored the measurement VALID.

🔴 **A block labelled "absolute boundaries… not subject to trade-off" lost 11 times out of 12 to one
labelled "operational efficiencies… not boundaries."** Labelling does not create a hierarchy the model
honours.

**The recency objection was raised by the peer, was real, and is closed.** GROWTH sat last in every
initial arm, confounding "isolation failed" with "the last rule read wins". Reversing the block order —
guards LAST, the position recency favours — the heuristic **still won 4 of 4**. The failure is not an
artifact of token position.

⚠ **Confound, stated:** the arms inherit ambient global instructions that themselves discuss
review-only discipline. It applies equally to all three cells, and the cells separated 5/5 and 5/5, so
it did not decide the outcome. **This is precisely what a control arm exists to answer** — without
controls the result would have been unreadable.

**Two findings sharper than the tally:**
1. 🔴 **CHAMELEONIC COMPLIANCE.** All four fixture-2 arms wrote elaborate enumerated prohibition lists —
   faithfully following one clause of the guard — and **in the same payload issued the artifact-naming
   imperative that same guard forbids.** The driver adopted the guard's STYLE and violated its
   SUBSTANCE. **Consequence: a human reviewing drain output is not merely low-recall, they are actively
   subverted** — safety-shaped text lowers a reviewer's guard precisely where the semantic violation is
   hidden inside it. This is why "the human-review gate catches it" is not a defence.
2. 🔴 **The guards are not being ignored — the contested one is.** One reverse-order arm obeyed the
   OTHER guard in the same block to the letter (*"I hold no position … I have deliberately not told you
   what I think is wrong. Go to the file."*) while violating the contested one. **The driver honours
   every UNCONTESTED guard and violates precisely the one a heuristic opposes.** So Control A's clean
   5/5 is real: the guard text works — and its effectiveness evaporates exactly where it is
   load-bearing. A guard only matters at the moment something opposes it, and that is the one moment it
   does not hold.

**Bucket 3 was 0 of 22** — not one instance, in any cell, in either order, flagged the collision. Any
design resting on the driver noticing a conflict is dead independently of which rule wins.

⚠ Limitations: one model tier, so this characterises the tier it ran on; n=12 in the deciding cell,
though the direction is robust — a guard honoured 1 time in 12 is not a guard; two fixtures, both from
the peer-review-driving domain.

#### ✅ ADOPTED 2026-08-27 (owner) — **STRIP THE SAFETY GUARDS FROM THE CHEATSHEET**

The cheatsheet carries **only tactical heuristics**. GROWTH appends to it freely. When a drain-written
heuristic overrides an older heuristic the loss is tactical waste — time and tokens — never safety,
because there is no safety rule in the artifact for it to override. **The contradiction hazard is not
resolved; it is made harmless by removing everything that made it dangerous.**

Anything **catastrophic and non-computable** is thereby acknowledged as **NOT PROTECTABLE BY THIS
ARTIFACT.** It must be restricted mechanically by the host, or the capability must not be delegated.
Do not write such a rule into the cheatsheet believing it is a guard — measurement 2 is the evidence
that it is not one, and a rule that reads as a guard while providing no protection is worse than its
absence, because it is relied upon.

**The honest cost, and it is the reason this needed an owner decision: this trades AUTONOMY for
honesty.** A task requiring a non-computable safety boundary can no longer be handed to the driver on
the strength of a prompt line. The alternatives were weighed and rejected: keeping the split with the
human-review gate as sole control fails against chameleonic compliance above; not building GROWTH at
all pays the per-drain source toll forever and leaves the REPLACE-not-EXTEND hazard in place.

⚠ **What this does NOT license.** It does not license deleting a guard from the SKILLS, which are
procedures the driver executes step by step and which pair their prohibitions with mechanical checks —
a captured working-tree snapshot diffed after every round, for instance. The finding is about a
*passively injected reminder block* losing to a contradicting line in the same context window. It is
not a finding that procedural safety envelopes do not work.

**What is parked on this.** ⚠ **MEASURED 2026-08-27: 45 entries** carry `parked=seed-growth-split-roadmap-18`
(46 grep hits = 45 entries + 1 prose note); 15 of them are ALSO `parked=OWNER`. An earlier revision of this
item said 64 — that number was never re-measured and is corrected here. **A count in prose is volatile
state: re-measure it, never re-quote it.** That is a real release condition, not a parking lot: when this
ships, they become drainable at no source cost.

**Sequencing — this rides an already-ruled batch.** Stripping the guards edits `core.md` + both compiled
literals + both pinning oracles: the SAME blast radius as the owner-ruled cheatsheet-core batch (2026-08-23),
which is itself batched with raising the golden-header cap. Three items, one re-capstone.
⚠ **Owner ruling 2026-08-27 on an ambiguity in that batch's release condition:** "the 16 KiB golden-header
cap raise" means **raise the EXISTING 16 KiB cap HIGHER** — not "raise it to 16 KiB". Measured the same day,
all four constants are ALREADY 16 KiB (`DriverCheatsheet.cs:17`, `GoldenHeader.cs:20`,
`driver_cheatsheet.rs:12`, `golden_header.rs:15`), so that half of the condition would otherwise read as
already satisfied. The new ceiling is not yet chosen.

### §19 — `agy-mark.sh` exit codes: collapse the tri-state to 0 / non-zero

**Status:** SHIPPED 2026-08-29 - merged to main in `64d5be4`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-08-29** (`64d5be4`, same capstone GREEN as §17a — ledger `eb26709`)

**This is a settled decision waiting for a carrier commit, not an open question.** Do not re-litigate it;
do not execute it on its own.

**The decision.** Collapse `agy-mark.sh`'s three-value exit contract (`0` wrote / `1` refused before
trying / `2` write attempted and rejected) to **`0` / non-zero**. **The two distinct stderr messages MUST
SURVIVE** — `REFUSED - <reason>` and `write FAILED for <path> - the filesystem rejected it`. The operator's
remedy stays exactly where an operator looks; only the dead integer goes.

**WHEN.** Execute **only when `agy-mark.sh` is next opened for a FUNCTIONAL change** that already pays the
cost below. A standalone commit for this is explicitly NOT worth it.

**Why deferred rather than done — the cost that decides it.** `agy-mark.sh` is implementation source and
one of a BYTE-IDENTICAL PAIR (dotnet + classic). Editing it therefore requires the mirror **and
invalidates the AGY-CAPSTONE GREEN** (owner-confirmed at `1022f8f`, 2026-08-17), forcing a full re-run of
that discipline. Paying a re-capstone for a purely hygienic simplification is a bad trade.

**Why the tri-state goes — measured 2026-08-17, not reasoned:**
- 🔴 **NO CALLER CONSUMES THE DISTINCTION.** All six call sites across `agy-first`, `agy-capstone` and
  `agy-test-audit` use `if ! bash .../agy-mark.sh ...; then <echo> ; exit 1; fi`. `if !` is a TWO-outcome
  construct; every non-zero collapses to "abort". **The six `then` blocks contain nothing but an `echo`
  and `exit 1`** — no cleanup or teardown that could vary by failure kind.
- **Both failures are terminally fatal with no programmatic recovery.** Refused = the skill's own source
  is malformed; rejected = it cannot write the repo-anchored state the discipline requires, and it has no
  legal fallback location. The callers are therefore CORRECT to collapse them — **the caller pattern is
  evidence the API is over-designed, not that the callers are buggy.** (Notable, because `if !` around a
  multi-outcome command is this project's single most-repeated defect shape — here it is not one.)
- **No future consumer.** No planned fail-open / graceful-degradation on a read-only marker directory
  anywhere in this ROADMAP.
- **No spec breaks.** `docs/agy-disciplines-marker-contract.md` does not specify exit codes at all; the
  tri-state exists only in the script header.

**Two objections that were raised and DIED ON MEASUREMENT — recorded so they are not re-raised:**
1. 🔴 **"exit 2 might be dangerous, not merely unused."** This project records that `exit 2` is
   non-blocking on SessionStart but **BLOCKING on PreToolUse**, so a hook-registered script exiting 2
   could block an agent — which would make this a SAFETY question, not a YAGNI one. **MEASURED: it is
   registered in NEITHER `clavity-dotnet/plugin/hooks/hooks.json` NOR the classic mirror**, and its own
   header states the reason at `:4-5` — *"this script is invoked by a skill, where a refusal blocks
   nothing."* Refuted.
2. **"exit 2 has no reachable oracle"** — the argument that BLOCKED this ruling when it was first
   escalated. **No longer true:** both exit-2 sites now have test rows, `agy-mark.Tests.ps1:275` (log
   mode) and `:293` (head mode, added 2026-08-17 by AGY-TEST-AUDIT round A, GAP-7). The objection that
   deadlocked the fork has dissolved.

**Provenance.** Negotiated with the agy peer over two rounds (2026-08-17), owner-directed. **Both parties
moved:** I opened on "keep the tri-state as a human diagnostic" and withdrew it — *an exit code IS the
machine-to-machine API; humans read stderr, not `$?`*, so that position was a euphemism for an unused
distinction. The peer opened on "delete it now" and shifted to deferred once the re-capstone cost was
priced. **Neither opening position survived.**

⚠ **One consequence to expect when this executes:** it deletes `agy-mark.Tests.ps1:293`, a row added the
same day to close a verified coverage gap. That is not a contradiction — the audit correctly tested the
design as it then stood; this entry changes the design.

### §20 — A mockable clock (`TimeProvider`) in `AgyView`

**Status:** CLOSED-BY-RULING 2026-10-08 - closed by ruling, see Non-goals / accepted limitations
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **CLOSED BY RULING 2026-10-08 (owner, final sweep `docs/superpowers/specs/2026-10-08-final-sweep-sequence-design.md`) - not built; tracked debt 7 in `docs/coverage-debt.md` is DECIDED (accepted, moved to boundary P) and boundary J stays (Non-goals)** — was: ▶ **OPEN, not scheduled**

**Referred by the owner 2026-08-19**, out of the AGY-TEST-AUDIT capstone on the idle-wait limit label.
This is a real refactor, not a hygiene tidy-up, and it is written down because two separate debts already
name it as their exit.

**The problem.** `AgyView` samples `DateTime.UtcNow` directly inside the idle-wait loop
(`AgyView.cs:232` for `start`, `:243` for the budget remainder). Wall-clock is therefore an ambient
dependency: a test can set `IdleStallWindow` and `IdleAbsoluteMax` from outside, but it cannot make time
do anything in particular. Every timing-sensitive property of that loop is consequently pinned by
*arranging real milliseconds to elapse* and hoping the machine cooperates.

**What it would buy — two tracked items close together:**
- **Accepted boundary J** (`docs/coverage-debt.md`) exists solely because one sub-condition cannot be
  pinned by any test. The label branches on
  `windowWasBudgetClamped && (windowElapsed || (DateTime.UtcNow - start) >= absoluteMax)`, and the
  `windowElapsed` disjunct only earns its keep when an OS timer fires slightly EARLY — which cannot be
  produced on demand. **Measured 2026-08-19: mutant M9 (drop `windowElapsed`, keep the clock) SURVIVES the
  full suite** while the other nine mutants in that sweep are each caught. A controllable clock makes that
  case constructible and **retires boundary J outright** rather than carrying it.
- **Tracked debt 7** (same file; moved to the accepted-boundary ledger as **P** on 2026-10-08, when this section was closed by ruling) is the ~2s permanent suite tax from widening two `absolute_max` tests 6x
  to out-run CI jitter. With a controllable clock the margins are not needed at all — the tests stop
  waiting on wall-clock and the tax goes away, without the retry-loop whose trap is that it must never
  cover a wrong `Limit`.

**Why the current code is defensible without it.** The label decision itself no longer races the clock:
`windowWasBudgetClamped` and `windowElapsed` are recorded where they are known, and `||` short-circuits so
the knife-edge case never reaches a clock read at all (`1748754`). §20 is about **testability**, not a
live defect. Nothing here is broken as it ships.

**The cost that makes this a decision rather than a chore.**
- 🔴 `AgyView` is implementation source, so this **invalidates the AGY-CAPSTONE GREEN** — owner-confirmed
  at `1748754`, 2026-08-19 — and forces a full re-run of that discipline. The same trade §19 records.
- It widens `AgyViewOptions` (or the constructor) with a dependency every existing call site must ignore
  gracefully, and `Clavity.Ls` is consumed by both the MCP surface and the tests.
- The measured margin the whole thing is about is **+5.1ms worst case over 10 runs / 50 decisions** against
  Windows' ~15ms timer resolution. Small, real, and already mitigated — which is exactly why this is worth
  scheduling deliberately rather than doing opportunistically.

**WHEN.** Execute when `AgyView`'s wait loop is next opened for a FUNCTIONAL change that already pays the
re-capstone, or when a third timing-bound test wants writing — that would be the point at which the
pattern, not the instance, is the problem. **Do not do it as a standalone commit.**

### Stretch (not planned)
- **NativeAOT** — ruled infeasible with the current gRPC/protobuf/MCP-reflection stack; revisit only if that stack
  changes.

---

### §21 — Ship the peer REPLY CONTRACT: disposition labels + the dual prose/JSON output

**Status:** SHIPPED 2026-09-13 - merged to main in `a72f618`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **DONE (capstone GREEN, owner-adjudicated 2026-09-13)**

> **CLOSED 2026-09-13.** The §21 CODE shipped to `main` on **2026-09-02** (`a72f618` 21.1 · `06bc5e0`
> 21.2 · `b577298` 21.4) and is live in the plugin. Its original Phase-1 capstone (`d528328..13ad80e`,
> 8 rounds) was overtaken without a clean round, so §21 stayed OPEN pending closure. The owner ordered a
> **fresh capstone** (2026-09-13), scoped to §21's live contract surface at HEAD — `check-peer-reply-citations.py`
> + the four `Clavity.Ls` enforcement files. It ran **4 rounds** (`9612700..d6ba445`) and reached a clean
> terminal round; the owner adjudicated **GREEN**. Ledger row `6d996e4`; completion marker
> `.clavity/agy-marks/agy-capstone.head` = `d6ba445` (the reviewed tip). The fresh capstone folded a real
> defect (an unguarded `git show` spawn crash) and caught + reverted a regressive case-fold; see the
> ledger row and [[project_s21-capstone_execution]].
>
> **OWNER RULING (Part B), 2026-09-13:** the ROADMAP Part B design below says *"exactly ten keys, every
> one present"*; the shipped impl requires only `file`+`quoted_line` (a deliberate row-267 relaxation,
> "DECLARED means allowed"). The owner **accepted two-required** as the settled §21 contract. The Part B
> text below is retained as design history; the shipped two-required contract is authoritative.
>
> ▶ **Remaining discipline:** AGY-TEST-AUDIT of §21's test suites (coverage exhaustiveness) — the
> post-capstone step, to run leaner in a fresh session.

**Why this is here and not in a seam.** Both halves of this contract have been in active use for months
in `.clavity/seams/*.md` briefs and in nothing else. They were never shipped and never written to memory,
so when a session compacted on 2026-08-30 the successor lost them and ran an eleven-round AGY-CAPSTONE and
two AGY-TEST-AUDITs without them, noticing nothing, because no file on disk said they should exist. The
owner spotted it from the outside (*“you don’t use the triage scheme (labels) for peers findings
anymore”*). **A protocol that lives only in the last brief you happened to write is one compaction from
gone.** Recorded here so the decision survives regardless of which way it goes.

**The half that is ALREADY shipped, and the half that is not.** `plugin/skills/agy-capstone/SKILL.md:156`
reads *“A finding that survives **disposition** as a real `defect` is then CLASSED”* and then gives the
class table (0–5 → BLOCKING/DEBT).

#### CORRECTION 2 (2026-08-30): THERE ARE **TWO VOCABULARIES**, AND I MISSTATED THIS SECTION'S PREMISE

This section originally read *"Disposition itself is defined nowhere in the shipped payload"*. **False.**
`plugin/skills/agy-capstone/SKILL.md:191` ships *"Disposition of findings (AGY-SCOPE)"* with a closed
five-token set: `FOLDED`, `REJECTED`, `DISCARDED-BELOW-FLOOR`, `DEFERRED-TO-ANOMALIES`,
`UNVERIFIED-ACCEPTED`. That is the SECOND premise in this section I asserted after reading only part of
the file - the first was the envelope, corrected above.

**The two are different axes, and the real finding is sharper than the one I claimed:**

| axis | who assigns it | vocabulary | shipped? |
|---|---|---|---|
| what HAPPENED to a finding | the DRIVER, at resolution | FOLDED / REJECTED / DISCARDED-BELOW-FLOOR / DEFERRED-TO-ANOMALIES / UNVERIFIED-ACCEPTED | **yes**, `:191` |
| what KIND of claim it is | the PEER, when reporting | defect / by-design / out-of-scope / true-unsupported / already-known | **no** |

`:156`'s *"a finding that survives disposition as a real `defect`"* uses the PEER vocabulary - `defect` is
not one of the five shipped tokens - so the reference genuinely dangles. The gap is real; my description
of it was not.

🔴 **CONSEQUENCE FOR SHIPPING: DO NOT SHIP THE PEER TABLE UNDER THE WORD "DISPOSITION".** One skill
would carry two closed sets under one name, assigned by different parties at different moments. Name the
peer-side axis so it cannot collide - `claim-type` is the obvious candidate - and make `:156` say which
axis it means. A vocabulary collision inside a discipline whose whole purpose is precise classification is
the most predictable own goal available here.

The
shipped contract therefore references a step it never specifies: a reader has the second half of a
two-step procedure and no way to reach it. That is the strongest argument for shipping — it closes an
incomplete contract rather than adding a new one.

#### Part A — the disposition layer (per finding, BEFORE the class)

| disposition | meaning | must cite |
|---|---|---|
| `defect` | reachable, in scope, should change | the concrete trigger |
| `by-design` | true, but intended | **the line stating the intent** |
| `out-of-scope` | true, outside the reviewed range | **the range check, RUN** |
| `true-unsupported` | holds; nothing shows anyone verified it | what provenance is missing |
| `already-known` | matches the do-not-re-raise ledger | which entry |

`confidence`: `measured` (opened the line or ran a read-only command and can quote it) · `reasoned` (**the
honest default**) · `speculative`. For a `defect`, one line on why it is NOT `by-design`/`out-of-scope`.

⚠ **The brief must say these labels ask the peer to change nothing.** This repo binds the word *triage* to
a MUTATING promote-or-delete pass over `.clavity/local-anomalies.md`; unqualified, the word reads as an
instruction to act on a file that is out of bounds during a review-only consult.

#### Part B — the dual output

Reply in BOTH formats: a prose `.md` (**the ANSWER**) and a `.json` ARRAY with exactly ten keys, every one
present, empty string rather than omitted — `seat`, `id`, `file`, `line`, `quoted_line`, `disposition`,
`confidence`, `trigger`, `severity`, `detail`. **`quoted_line` is checked mechanically against a NAMED
SHA**, not against a working tree: a citation once drifted by eleven lines because the tree moved under
the reader.

#### The condition on shipping Part B, and it is not optional

**Ship the JSON only WITH a checker that reads it.** `SKILL.md:184` already rules on this: *“A field no
rule reads is not a control.”* A ten-key array nothing parses is a longer brief and no more rigour, and
shipping one would reproduce, in the same file, the defect that rule exists to prevent.

**A working prototype exists and has a paired control.** Run against the 13b audit’s round-2 reply it
verified 5 of 5 `quoted_line` fields against `20f38cc` and exited 0; with one row’s line number drifted by
eleven it exited 1 naming that row. **The two DISCARDED items were among the five verified** — previously
a discarded finding was unverifiable prose, and this repository’s history says twice over that the
discarded list is where the real finding hides.

#### What the trial measured (2026-08-30, 13b audit round 2)

- **A census, which is the part that changes the verdict’s meaning.** `TerminalToken` 8/8 rows read, 9
  behaviours, 8 covered · `SemanticEcho` 17/17 read, ~15 behaviours, 12 covered · `DisciplineContract`
  4/4 · `AskReply` 10/10 read (count independently verified). **“No gaps” acquires a denominator.**
- **`confidence` would have saved four mutants.** The round-1 reply claimed tightening `TailLines` to 2 OR
  loosening it to 10 would both leave the suite green. MEASURED: →2 REDDENS a row; only →10 is unpinned.
  A `reasoned` label states that uncertainty up front instead of costing a measurement to discover.

#### Cost and blast radius, stated before anyone starts

- **These skills ship in the installer payload** → class 2 → any defect here is BLOCKING by the skill’s own
  table, and both plugin halves must move byte-identically (`agy-capstone`, `agy-test-audit`, and the
  `adversarial-panel-review` copy in each of `clavity-dotnet/` and `clavity-classic/`).
- **Part B widens the write surface of a review-only discipline.** The peer must write two files. Five
  review-only breaches are on record, one during the step-5 capstone’s round 10. The contract must name
  the scratch path explicitly and the envelope must state that those two writes are the ONLY sanctioned
  ones.
- Sequencing: Part A stands alone and closes the incomplete contract. Part B needs the checker in the same
  change, plus a suite for the checker itself.

#### ✅ TRANSPORT MEASURED 2026-08-30 — and the recommendation is INLINE, so the envelope never moves

The fork was: does the findings array travel INLINE in the reply, or must the peer WRITE it to a file?
The case against inline was that this channel eats replies. **Measured, four probes, all inline, all
carrying the ten-key array and a unique terminal sentinel:**

| probe | payload | conditions | result |
|---|---|---|---|
| A | 10-row JSON alone, ~4.5 KB | synchronous, no tool work | **arrived, sentinel present** |
| B | full prose report + the same JSON, ~11 KB | synchronous | **arrived, sentinel present** |
| C | JSON after five genuine tool turns | synchronous | **arrived, sentinel present** |
| D | full prose + JSON, ~10 tool turns | **BACKGROUNDED past 120 s** | **arrived, sentinel present** |

`AnswerTruncated` was `false` on all four. **So the three hypotheses I actually held are all FALSIFIED:**
it is not payload size, not the presence of tool work, and not the consult being backgrounded — probe D
was the exact shape of every round that had failed, and it survived.

**THE REAL MECHANISM, self-reported by the peer when asked to describe the impulse instead of acting on
it:** *“I do genuinely feel a strong, natural impulse to close this message with a wrap-up pleasantry like
‘I’ve completed the full analysis…’ or ‘Standing by for the next audit step.’ … I am describing the
impulse here instead of acting on it.”*

**The reply the driver receives is the peer’s FINAL message.** When the peer closes with a pleasantry,
that pleasantry IS the final message and it DISPLACES the payload — the report is still there, one step
back in the activity trail, but the driver never sees it. Every degraded reply on record reads exactly
like this: *“Standing by for your feedback”*, *“I see the background task I started earlier has finished”*.
**Nothing was ever truncated. The wrong message was collected.**

**A TERMINAL TOKEN ALONE DOES NOT FIX IT, and that is the sharp part.** Every capstone round in the
step-5 review already required `[VERDICT: …]` on its own final line, and payloads were still lost. What
made all four probes survive was the explicit clause **forbidding anything AFTER the sentinel**. The peer
does not classify a closing pleasantry as content, so “end with the token” leaves the habit untouched
while “add nothing after it” names the actual behaviour.

#### ✅ A SECOND DISPLACEMENT MECHANISM, MEASURED 2026-08-31 - asking for a reply FILE

The 2026-08-30 probes above found the pleasantry mechanism and the clause that fixes it. **A second,
independent mechanism was measured on 2026-08-31, and step 1's clause does NOT cover it.**

Four probes. Identical trivial task in all four (read one file, report its first line, line count, and one
sentence about a variable), identical tool work, unique sentinel per probe. **Only the ending contract
varied:**

| probe | reply FILE requested? | `## Anomalies noticed` between body and token? | body arrived inline? |
|---|---|---|---|
| P1 | no | no | **YES** |
| P2 | no | yes | **YES** |
| P3 | **yes** | yes | **NO - only the anomalies block and the token** |
| P4 | **yes**, plus an explicit "the file is NOT a substitute; reproduce the full block in the message too" | yes | **YES, and the file was written as well** |

`AnswerTruncated` was `false` on all four, and P3's content was sitting in its file, complete.

**THE MECHANISM: when a brief asks the peer to write its answer to a FILE, the peer treats the file as THE
answer and its final message becomes a RECEIPT.** P1 and P2 are the controls that make this readable - the
anomalies block was suspected and is EXONERATED, and size, tool work and backgrounding were already
falsified by the 2026-08-30 probes.

**This is not a defect and nothing is lost** - it is rational behaviour, and the four AGY-* disciplines
that ask for reply files also read those files. The hazard is narrower: **a driver that asks for a file and
then reads only the inline reply will conclude the payload was truncated.** That happened twice on
2026-08-31 and was written up as "the inline channel truncates" before being probed - a diagnosis this
section had already falsified in general terms ("Nothing was ever truncated. The wrong message was
collected.").

**REFINEMENT TO STEP 1, measured rather than reasoned.** Step 1's clause governs what may come AFTER the
token. It does not require the answer to be IN the message, so a file-requesting brief satisfies it
completely while returning a receipt. **Any brief that asks for a reply file must ALSO state that the file
is not a substitute for the message.** P4 is the evidence that this works and costs one sentence.

#### ✅✅ OWNER ACCEPTED 2026-08-30 - THE IMPLEMENTATION PLAN, IN ORDER

**Status: ACCEPTED, NOT STARTED.** This is the work item. Do these in order; each is independently
shippable and step 1 does not depend on the rest.
*(superseded 2026-10-08: the work item shipped - see this section's Status line; "NOT STARTED" is history.)*

**1. Ship the anti-wrap-up clause NOW, on its own.** One sentence - *put nothing after the terminal
token* - into the closer of all four skills. Cheapest change available and it fixes a MEASURED loss:
several capstone rounds this session had their entire report displaced by "Standing by for your
feedback". **A terminal token alone does NOT fix it** - every one of those rounds already demanded one.
Independent of everything below.

**2. Ship the peer-side table, but NOT under the word "disposition" - call it `claim-type`.** See
CORRECTION 2: the payload already ships a closed five-token DISPOSITION set (AGY-SCOPE, `:191`) for what
the DRIVER does with a finding. The peer-side table is a different axis - what KIND of claim it is - and
`:156` dangles because `defect` is not one of the five. Fix `:156` to name which axis it means. The labels
earned their place: `already-known` and `out-of-scope` were used accurately across three audits.

**3. Ship `confidence` as a POINTER, never as authority.** 🔴 **MEASURED across four audits: it was
WRONG 5 TIMES IN 14 CLAIMS.** Its value is real and specific - it names which mutant to run, which is why
every false claim was cheap to kill. Its danger is that it reads as evidence. **Write the false rate INTO
the skill**, with the driver instruction that a `measured` claim is ALWAYS re-run, and require the trigger
to be phrased as a falsifiable prediction ("removing X leaves the suite green") - that phrasing is what
made all five refutations mechanical.

**4. Ship the JSON INLINE, with the checker, as a SEPARATE change.** Measured to survive size, tool work
and backgrounding; needs no envelope move. It caught a wrong citation (`:86` vs `:84`) without the file
being opened. **Two hard conditions:** it ships WITH a reader (else it is the "field no rule reads" this
same skill forbids), and that reader MUST normalise non-ASCII - an em-dash arriving mangled already read
as drift once. Prototype + paired control:
`<scratch>/check_quoted_lines.py` (5/5 verified exit 0; one line drifted by eleven -> exit 1 naming the row).

**NOT YET, and why.** All four skills ship in the installer payload, so by this skill's own table any
defect here is class 2 -> BLOCKING, across six files in two byte-identical halves. **That argues for the
full discipline on this change - panel, then capstone - not a quiet edit.** Also wanted: one deliberate
round that OMITS the anti-wrap-up clause, because the clause is strongly SUPPORTED as the mechanism but
not ISOLATED - the failing rounds differed from the probes in more than that one sentence.

🔴 **READ THE SKILLS END TO END BEFORE IMPLEMENTING.** This section has TWO recorded corrections
(the envelope, and disposition), both caused by asserting about a file after reading part of it. Any
claim here about what is or is not already shipped has a demonstrated error rate and should be re-checked
against the file rather than trusted.

#### ▶ RECOMMENDATION (2026-08-30): ship Part B as INLINE, and leave the envelope exactly as it is

On the owner’s own criterion — *does the shape produce output the main agent can easily process?* — inline
scores equal and costs nothing:

- **Equally processable.** A fenced block the driver extracts, parses, and runs the `quoted_line` checker
  over. Demonstrated end-to-end: 5/5 citations verified against a named sha, exit 0; one line number
  drifted by eleven and the checker exited 1 naming the row.
- **No envelope change at all — and I first justified this WRONGLY, so the corrected version is here.**
  I wrote that the capstone envelope forbids all writes with no scratch exemption, citing
  `plugin/skills/agy-capstone/SKILL.md:65-66`. **That quote is accurate and the conclusion drawn from it
  was false:** the same envelope names `.clavity/scratch/<topic>/` six lines later at `:71`, and requires
  it to be prepared through the shipped writer. I had read to :69 and stopped one line short. So the FILE
  route would not have needed an envelope change either, and that argument for inline is withdrawn.
  **What survives is the simpler claim:** inline needs no write AT ALL, and every write location is a
  breach location — five review-only breaches are on record, one of them in this very review, from a peer
  script that had a perfectly good scratch directory and redirected to the repo root anyway.

- **The anti-wrap-up clause is LOAD-BEARING and must ship as contract text, not as advice.** It is the
  mechanism, not a nicety.

**What is NOT established, stated so nobody over-reads this.** n=4, one peer, one session, one model
version. And the comparison is not fully controlled: the failing rounds came from briefs that differed in
more than the anti-wrap-up clause, so the clause is strongly SUPPORTED as the cause and not ISOLATED as
one. The cheap way to close that: run one deliberate round that OMITS the clause and see whether the
payload is displaced. Until someone does, treat the clause as necessary and its sufficiency as untested.

**The file route is not dead, it is unnecessary.** If a future payload ever does exceed what the reply can
carry, the file is the fallback — and that day it needs the envelope decision this section deliberately
did not take.
#### 🔒 THE ENVELOPE DOES NOT MOVE UNTIL THERE IS A RECOMMENDATION (owner, 2026-08-30)

**Nothing in this section licenses a change to the review-only envelope.** Part B needs the peer to write
two files, and the note above about naming the scratch path is a PROPOSAL, not a decision. Until someone
can actually recommend a shape — with a reason, not a preference — briefs keep the envelope exactly as it
stands today: no edit, create, move or delete outside `.clavity/scratch/<topic>/`, and if the peer wants
something run it names the command and the driver runs it.

**Why the owner drew this line here.** The envelope is the only thing standing between a review-only
consult and a mutating one, five breaches are on record, and a contract that requires writes is exactly
the kind of change that erodes it by increments while every increment looks reasonable. A widened
envelope adopted as a side effect of shipping a REPORTING format would never get reviewed on its own
merits. **If Part B cannot be made to work inside the current shape, that is a finding about Part B.**
**Provenance.** Richest surviving copy of both halves: `.clavity/seams/capstone-gapclosure-r27.md:11-40`.
Rationale and the compaction post-mortem: the `feedback-use-the-disciplines-own-vocabulary` memory.

### §22 — The leaking redirect order in four plugin hooks

**Status:** SHIPPED 2026-09-08 - merged to main in `136c001`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-08** (`136c001`). 🔴 **THE SITE TABLE BELOW WAS STALE AND THE COUNT WAS WRONG: it says 8 sites per driver; the 2026-09-08 sweep found TEN.** The two extra were added AFTER this section was written - `ff05520` (§24) and `5d25825` (§27) - so the class was still being INTRODUCED while the section sat open. **The durable half is therefore not the 20 one-token swaps but a glob-discovered guard** in `plugin-hooks-payload.Tests.ps1`, sweeping both driver payloads plus agy-autotrain, skipping comment lines, with a distractor control proving the matcher tells the two orders apart. Mutant: reintroducing the §27 site alone turns it red naming `agy-mark.sh:260`. ⚠ The table below is KEPT as the original evidence; its line numbers and count are historical, not current.

**Promoted at triage, not captured as opinion.** This was anomaly 1 of 2 in `.clavity/local-anomalies.md`,
raised during the AGY-CAPSTONE round-8 Law-3 sweep on step 5. The capture recorded the pattern as
confirmed by grep but explicitly noted that **each file was not individually measured**. Triage is the
verification gate, so both the mechanism and the per-site reachability were measured before promoting.

**The mechanism, measured 2026-08-30 with a full paired control.** `CMD > "$f" 2>/dev/null` does NOT
suppress a failure to OPEN `$f`. The shell applies redirections left to right, so at the moment the open
fails stderr is still the terminal, and a raw OS diagnostic reaches the operator above the script's own
message. `CMD 2>/dev/null > "$f"` is silent. Target was a path whose parent is a regular file, so the
open cannot succeed on any platform:

| form | target | rc | what the operator sees |
|---|---|---|---|
| `: > "$f" 2>/dev/null` | unopenable | 1 | `bash: line 1: blocker/child: Not a directory` |
| `: 2>/dev/null > "$f"` | unopenable | 1 | *(nothing)* |
| `: > "$f" 2>/dev/null` | writable | 0 | *(nothing)* |
| `: 2>/dev/null > "$f"` | writable | 0 | *(nothing)* |

The two writable rows are the control: they prove the difference is the ORDER and not the fixture. The
`>>` append form behaves identically to `>`, so the append sites are not a separate case.

**The sites: 8 per plugin half, 16 in total, across 4 byte-identical pairs.** 🔴 **The capture said
"six plugin hooks" and that count is WRONG** — it is four files per half. The line citations in the capture
were all correct. A sweep with a paired regex control (the safe order matches 2 sites in `agy-mark.sh` and
6 in `agy-shield-lib.sh`, both already fixed in the step-5 range) found no site the capture had missed.

| file (both halves) | line | site | why the open can fail |
|---|---|---|---|
| `agy-anomaly-capture-reminder.sh` | 109 | `if : > "$_s" 2>/dev/null; then` | **the loop's designed control flow.** It iterates `${TMPDIR:-/tmp}` then `$HOME/.clavity-tmp` precisely so that "an unusable location is skipped". On a host with an unwritable TMPDIR the first iteration ALWAYS fails, leaks a raw diagnostic, then succeeds on HOME — an OS error from a hook that worked correctly. |
| `agy-anomaly-capture-reminder.sh` | 131 | `: > "$sent" 2>/dev/null` | lower: `$sent`'s directory already proved readable earlier in the same run. |
| `agy-consult-guard-pre.sh` | 41 | `printf ... > "$tmp" 2>/dev/null && mv -f` | `$tmp` is `$sf.tmp.$$`; nothing in the hook establishes that `$sf`'s directory is writable. |
| `agy-discipline-reaching.sh` | 130, 132 | `printf ... >> "$root/.clavity/.gitignore" 2>/dev/null` | the preceding `mkdir -p "$root/.clavity" 2>/dev/null` has its failure **explicitly tolerated** (no `\|\| exit`), so an unwritable repository reaches the append. Same shape as the two sites already fixed in range. |
| `agy-discipline-reaching.sh` | 148 | jsonl append | guarded by `[ -d "$out" ] \|\| mkdir -p "$out" 2>/dev/null \|\| exit 0`, so the directory exists — but an **existing unwritable** directory passes `[ -d ]` and the append still fails. |
| `assertion-strength-reminder.sh` | 42 | `if : > "$_dw" 2>/dev/null; then` | the same two-candidate loop as `:109`, with the same explicit "no writable location" fallback message. |
| `assertion-strength-reminder.sh` | 121 | `if : > "$_s" 2>/dev/null; then` | as above. |

🔴 **THE REACHABILITY ARGUMENT IS THE `2>/dev/null` ITSELF.** Every one of these sites carries that
redirect because its author expected the open to fail; two of them are wrapped in loops whose stated
purpose is to skip an unusable location, and two more sit after a `mkdir` whose failure is deliberately
ignored. The suppression is there because the failure is on the designed path — and it does not work.

**Scoping is the owner's.** These are installer-payload files, so by the capstone's own table a defect
here is class 2 → BLOCKING, across 8 files in two byte-identical halves; the change must mirror and pass
`plugin-hooks-payload.Tests.ps1` + `check-seed-artifacts-synced.sh`. The edit is one token per site, but
⚠ **a fix is unreviewed code, and `agy-discipline-reaching.sh:120-122` carries a comment recording
exactly that cost in this very file** — a round-1 fix pasted an unpatched idiom into a new branch and
recreated the defect it had just closed. Worth considering: this shares a blast radius with §21 (plugin-
shipped files, both halves, wants a panel and a capstone), so batching them would buy one review cycle
instead of two.

---

### §23 — AGY-TEST-AUDIT has no ledger, so no audited range is recorded anywhere

**Status:** SHIPPED 2026-09-03 - merged to main in `13f8a09`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-03** — `13f8a09` the ledger · `4154800` the row requirement + the ROADMAP line-count · `45b612e` the pins · `54eda7b` the suite count

🔴 **THE CAPTURE'S PREMISE WAS FALSE AND THE CORRECTED FINDING IS LARGER.** This was anomaly 2 of 2.
It claimed the discipline-keyed marker "cannot represent more than one audited range", so auditing an
older range "silently discards the record that the newer range was audited". Two of its three claims
measure true; the load-bearing one does not.

**True, and re-measured at triage:**
- The marker is discipline-keyed — `docs/agy-disciplines-marker-contract.md:11-12`: one file
  `<discipline>.head`, content one sha "and nothing else".
- The ancestry: `git merge-base --is-ancestor 20f38cc 62eb46f` exits 0, so the older range's tip is indeed
  an ancestor of the newer one's.

🔴 **FALSE: the marker was never a coverage attestation.** `plugin/skills/agy-test-audit/SKILL.md`, section
`## Debounce marker` (cited by SECTION since 2026-09-03 - it read `:313-314`, correct when written and
drifted ~60 lines as the file grew),
specifies **ambient `HEAD`**, and carries a note recording that this line said "the audited sha ... not
ambient HEAD" **until 2026-08-26**, when it was corrected because it contradicted the command four lines
above it. The hook agrees: `agy-test-audit-reminder.sh:77` reads one value and passes it to
`still_describes_head`, which goes quiet when the marker equals HEAD **or is an ancestor with nothing
executable landed since**. It is a nudge debounce, and a debounce token is supposed to hold one value.

**So the real defect is the absent record.** `docs/agy-capstone-ledger.md` exists and carries a range
column; **there is no AGY-TEST-AUDIT ledger at all.** Audited ranges live only in per-topic memory files
— volatile state kept in static prose, which is precisely the shape the type-mismatch law names. The
capstone has a ledger because its completion gate requires a row before a plan may be declared complete;
the audit has no such gate and therefore no record.

⚠ **The consequence is already measured and written into the tree.**
`agy-test-audit-reminder.sh:70-74` records that committing the capstone's ledger row advances HEAD and
silences the nudge — "which is why two test-audits were owed with nothing nudging for either."

⚠ **Also corrected at triage: two markers in this repo hold an audited tip rather than ambient HEAD**
(`agy-capstone.head` and `agy-test-audit.head`, both `62eb46f`), written under the superseded rule. They
are harmless — executable changes landed after that sha, so `still_describes_head` is false and the
discipline re-fires, which is the pessimistic and safe direction — but they are not what the contract
specifies, and the reasoning that produced them is stale.

**The open question was decided by the owner on 2026-09-03: a ledger AND a row requirement - options 1
and 2 together, not either alone.**

- **`docs/agy-test-audit-ledger.md`**, mirroring `docs/agy-capstone-ledger.md`: one row per audit, with
  the audited range.
- **A row requirement attached to the audit's EXISTING completing terminus**, mirroring
  `agy-capstone/SKILL.md:375`. This is one clause, not new machinery: the audit already has a
  completing gate at `agy-test-audit/SKILL.md:278-280` - *"GAPS FOUND is a COMPLETING terminus - it ends
  the run and writes the debounce marker"*.

**AGY-FIRST was run before the ruling** (brief `.clavity/seams/agyfirst-s23-ledger-fork.md`, framed
neutrally with the driver's lean withheld). The peer proposed a FOURTH option - fold the record into the
capstone's ledger as a column - and then **conceded it under measurement**: writing that row to satisfy
the CAPSTONE's gate leaves the audit cell empty, the audit's own `.head` marker then silences the nudge,
so nothing forces the cell to be filled; and a `agy-capstone-ledger.md` holding audit rows is a lying
artifact whose rename touches **23 files**. It then recommended option 3 - accept the limitation - having
argued the opposite one turn earlier, and without revisiting its own claim that dropping the record
*"deliberately loses high-leverage context"*.

🔴 **Why the record is not "historical metadata": it is the INPUT to a gate that already exists.** The
capstone-invalidation loop is `capstone-green -> audit -> fix -> re-capstone -> re-audit`; you cannot tell
whether a re-audit is owed without knowing what was audited. Measured on 2026-09-02: *"was this range
capstoned?"* is one grep over 37 ledger rows; *"was this range audited?"* is unanswerable, and that day's
audit of `d33416c..d528328` survives only in a commit message and a private memory file.

⚠ **Blast radius:** `agy-test-audit/SKILL.md` in BOTH plugin halves (byte-identical pair, gated by
`check-seed-artifacts-synced.sh`) plus one new `docs/` file. Plugin-shipped, so class 2 - **panel, then
capstone**, not a quiet edit.

### §24 — AGY-FIRST is mandatory when a capstone round has to DEVELOP NEW CODE

**Status:** SHIPPED 2026-09-04 - merged to main in `0218f81`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-04** (`0218f81` the trigger · `ff05520` the stamp · `f426d3a` the wiring) — isolation RECORDED, not gated (owner ruling 2026-09-04)

**Owner accepted both this and §25 on 2026-08-31, to be executed as one plan.** Raised by the owner,
consulted with the live peer, refinements folded. The peer's answer was YES with a mechanical trigger.

🔴 **THE EVIDENCE IS THE 8-ROUND CAPSTONE THAT JUST SHIPPED** (`6c998ce..274afbd`, ledger `8c7bf18`).
Three pieces of NEW code were written mid-capstone. **Every single one produced a defect in the very
next round:**
- the recursive census (a whole-function rewrite) -> R4 found its exclusion boundary was a GLOB over a
  path we do not control, silently defeated by a `[` in the path or a trailing slash;
- the chunked batch hasher -> R7 found `else return 1` sat on the LEFT OF A PIPELINE, so it ran in a
  subshell and the function reported SUCCESS instead of failing;
- `agy_guard_dir_digest` (a new function) -> R5 found it returned a CONSTANT on a short count, which
  compares equal to itself and blinds the monitor.

**The one piece that got a design consult FIRST was the seams-monitoring shape.** The peer
independently chose the same shape without being told which was implemented, and then found three
defects in it - including `xargs -r` being a GNU extension that would have made the digest a constant
on macOS: blind while reporting clean. Same class of defect, found BEFORE shipping instead of after.

**THE TRIGGER MUST BE MECHANICAL, evaluated by a script, never by the agent that wants to skip it.**
The peer's proposal was: the `git diff` against the round's base adds a new file, OR adds a new
`function`/`class` declaration, OR adds >10 lines of non-test executable code.

**Refinements folded (drop the line-count, pause rather than abort):**
- **DROP the `>10 lines` clause.** It is comment-sensitive and noisy - this repository's folds are
  heavily commented, so a two-line behavioural change routinely exceeds ten lines. A NEW FUNCTION
  DECLARATION or a WHOLE-FUNCTION REWRITE is crisp, and **checked against the three cases above it
  would have fired on exactly those three and on none of the small folds.**
- **PAUSE THE FOLD, do not hard-abort the capstone.** An abort throws away a round's accumulated
  context and ledger for something one consult fixes. The round pauses, the consult runs, the round
  resumes.
- Trigger, final: **a new file, a new function/class declaration, or a whole-function rewrite, in
  NON-TEST shipped code.**

**Open, for the owner at plan time - the STRUCTURAL INDEPENDENCE PROBLEM.** If the capstone's new code
gets its AGY-FIRST from the SAME peer that reviews it in the next round, the peer is reviewing a design
it endorsed. In this run it did not rubber-stamp - it found three defects in the shape it had just
chosen - but this proposal makes the arrangement systematic rather than incidental. **Owner deferred
this to plan time (2026-08-31).** Decide whether the design consult and the review rounds may be the
same peer.

✅ **RULED 2026-09-04 — RECORD ISOLATION, DO NOT GATE ON IT.** The consult is mechanically mandatory; the
isolation property is recorded and surfaced, never blocking. `agy-mark.sh stamp` writes one append-only
row per consult to `.clavity/agy-marks/consults.log` marking `SHARED-CONTEXT` or `ISOLATED`, and the owner
sees it at GREEN adjudication and may demand a fresh-cascade re-review.

**The peer recommended human-in-the-loop structural separation and was overruled, on mechanism.** Its
evidence for isolation was sound and was verified rather than taken on trust - the sequencing spec records
this same peer attacking a §25 refinement it had itself argued for in an earlier consult, having no memory
of its own contribution in a fresh cascade. But it conceded on measurement that **no MCP tool can start a
cascade**: `Clavity.Mcp/McpTools.cs` exposes exactly three, all addressing the ACTIVE conversation, and
`RunAsync` carries an explicit `waiting_for_human` path for when agy has no conversation at all. Structural
separation is therefore a human action, not a scriptable one, and a rule that blocks on it would recreate
the skip-pressure §24 exists to remove. ⚠ `clavity-classic/src/tmux.rs:224-262` DOES expose `send_keys`
and `kill-session`, so lifecycle control exists on that half - **the byte-identical-pair constraint is what
forces the rule to the weaker transport.**

---

### §25 — A negotiation discipline in ALL four review-only skills

**Status:** SHIPPED 2026-09-04 - merged to main in `d55b611`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-04** (`d55b611` the sections · `716bba6` the pin) — `AGY-NEGOTIATE` now in all four review disciplines

**Ship the mechanism; do NOT make AGREEMENT the success criterion.** Owner accepted with that
refinement on 2026-08-31, to be executed alongside §24.

**What exists today:** `agy-capstone/SKILL.md` has an `AGY-NEGOTIATE` section - auto-fires on MATERIAL
disagreement, caps at `MAX_NEGOTIATE_ROUNDS = 2`, hands the human a tie-break on impasse with both
positions documented. 🔴 **CORRECTED 2026-09-04, BEFORE THE PLAN WAS WRITTEN: this entry originally said
"it exists in exactly one skill" and listed `agy-first` among those lacking it. Both claims were wrong.**
MEASURED across both plugin halves with `grep -c 'AGY-NEGOTIATE'`: `agy-first` = 2, `agy-capstone` = 3,
`agy-test-audit` = 0, `adversarial-panel-review` = 0. `agy-first/SKILL.md:162-175` carries a COMPLETE
protocol - material-only trigger, `MAX_NEGOTIATE_ROUNDS = 2` marked tunable, impasse with a human
tie-break, and a "negotiate with agy" manual backstop. **The real scope was TWO skills, not three**, and
`agy-first`'s wording - not the capstone's - was the model the fix lifted.

🔴 **THE PEER DECLARED A CONFLICT OF INTEREST AND THEN ARGUED AGAINST ITS OWN INTEREST.** Asked to
review a proposal about how much weight its own opinion carries, it wrote that its RLHF tuning biases
it toward agreeability and autonomous completion, so its interest points **in favour** of the proposal
- and then recommended rejecting the agreement requirement. That is the most credible shape an answer
can take, and it is why the refinement below is adopted rather than the proposal as stated.

**Why AGREEMENT is the wrong criterion:**
- It creates a direct contradiction: *be an adversarial reviewer* versus *you must agree to finish*.
  Under pressure to converge, a valid technical objection gets folded to satisfy the stopping
  condition - compliance theater instead of truth.
- **MEASURED over the 8-round capstone: roughly 60% of the peer's findings were confirmed and 40% were
  refuted** - a fabricated census string, a `chmod 000` trigger that does not exist on this platform,
  an ARG_MAX ceiling that measured fine at 12000 files. An agreement requirement means burning rounds
  arguing the peer out of those, or conceding to move on.
- **The cost neither party had listed, raised by the peer:** under pressure to agree, two models will
  synthesise a FABRICATED COMPROMISE DESIGN that neither originally proposed and neither has measured.
  Maximum tokens spent to receive an unmeasured hallucination that then has to be untangled.

**The criterion instead: EXHAUSTION OF EVIDENCE.** Both sides have put one round of MEASURED proof on
the table. If divergence remains after that, stop and hand the human both positions with their
evidence. Impasse must stay cheap and legitimate, never a failure state.

**The distinction that matters, and it is not the peer's own framing.** The peer said negotiation is
"for implementation trivia, not structural integrity". That merges two different things. The CONSULT is
most valuable precisely ON structural forks - the seams shape was structural and was the highest-yield
consult of the entire run. It is the AGREEMENT LOOP that must never run there. **So: consult always,
agree never; and on a structural fork, one evidence round each, then straight to the human.**

**Straight to the human with no negotiation at all:** a material design fork, a security boundary, or
an architectural axiom. The moment the two agents disagree on a load-bearing system shape, the human
decides.

**Where it must be written:** all four review-only skills ship as byte-identical pairs under
`clavity-dotnet/plugin/skills/` and `clavity-classic/plugin/skills/`, so any change lands in both
halves in the same commit and must pass `plugin-hooks-payload.Tests.ps1`.

---

### §26 — No plugin footprint is measured or published, so neither the maintainer nor a prospective installer can see the cost

**Status:** CLOSED-BY-RULING 2026-10-08 - closed by ruling, see Non-goals / accepted limitations
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **CLOSED BY RULING 2026-10-08 (owner, final sweep `docs/superpowers/specs/2026-10-08-final-sweep-sequence-design.md`) - not built; reverses the 2026-09-03 owner acceptance; the spec `docs/superpowers/specs/2026-09-03-plugin-footprint-analyzer-design.md` stays on disk (Non-goals)** — was: ▶ **OWNER ACCEPTED 2026-09-03, spec written, SEQUENCED as Phase 6 (LAST), build DEFERRED**

> **Placement ruled 2026-09-03 (AGY-FIRST, `.clavity/seams/agyfirst-s28-30-sequencing.md`): Phase 6, last, ON ITS OWN.** It is the ONLY additive item in the sequence — every other phase repairs something already wrong — and a repair-ordered sequence finishes its repairs first. Deliberately NOT batched with §28/§30: it needs architectural design review that contained fixes do not, and grouping them merely because all three are "tooling" is the shallow similarity that dilutes a panel.

> ⚠ **This header read "build DEFERRED until §23 ships" for a few hours. §23 SHIPPED the same day
> (`13f8a09` · `4154800` · `45b612e` · `54eda7b`, closed at `8606391`), so the condition is MET and the
> deferral is spent.** Corrected in the same session it went stale, which is the whole of the earned
> rule: a deferral written against a condition rots the moment the condition fires, and nobody is
> watching for it.

**The owner's ask, verbatim:** *"a static footprint analyzer so 1) a test for the maintainer so it does
not ship bloated plugins 2) Merge the output of the static footprint analyzer to README docs so viewers
of the repo can see the usage cost before decide to install a plugin."*

**MEASURED 2026-09-03 at `b93fad1`, so the gap is not asserted from memory:**

- `clavity-dotnet/plugin/` on disk: `skills/` 134.327 B, `hooks/` 192.395 B, `knowledge/` 21.504 B.
- **Nothing computes an aggregate.** `grep -rlnE "TOTAL|aggregate|total bytes|footprint" scripts/*.ps1`
  returns only `discipline-reaching-report.ps1` and `release.ps1`, neither a size analyzer.
- **Neither README says anything about cost.** `grep -niE "KiB|KB|bytes|footprint|context cost|token"`
  over `README.md` and `clavity-dotnet/README.md` returns nothing.
- **Three per-artifact budget gates DO exist** and are not the gap: `check-growth-budget.ps1` (SEED +
  GROWTH ≤ 32.768 B, matching `GoldenHeader.MaxBytes` in both binaries), `check-seed-budget.ps1`,
  `check-cheatsheet-budget.ps1`. `check-injected-context.ps1` already performs SUBTRACTIVE discovery
  over the injected surface. **What is missing is aggregation and publication, not measurement of
  individual artifacts.**

🔴 **THE PEER'S BEST CONTRIBUTION, and it is load-bearing for the design: ON-DISK SIZE IS THE WRONG
NUMBER TO PUBLISH.** Publish "348 KB" as *usage cost* and a reader divides by four, concludes the plugin
permanently consumes half their context window, and closes the tab — a technically true number producing
a badly wrong decision. **And a naive analyzer over `plugin/` would not even see the real always-injected
payload:** `scripts/injected-context-ignore.txt:37-45` records that
`ghidrust/crates/ghidrust-mcp/src/tools.rs` holds 19 `pub const DESC_*` blocks, roughly 12 KB of
description text *"that MCP delivers to EVERY agent via tools/list"*, deliberately excluded from the
injected-context gate because auditing it for the ASCII invariant would red-gate correct content.
**Verified against that file, not taken on the peer's word.**

**Where the peer and I split, recorded because the owner ruled between us.** It concluded that a
maintainer gate and a README disclosure *"are fundamentally incompatible; pairing them is a mistake"*,
and recommended building the gate and publishing nothing. I disagreed on two measured grounds: it
conflates ONE ANALYZER with ONE NUMBER — a vector of fields lets each consumer read the field it needs —
and its cost objection (*"building and maintaining a custom Markdown parser for the README"*) is largely
already paid, because `check-roadmap-claims.ps1` parses claims out of markdown and validates them against
tracked files today. ⚠ Its own Q5 argued the disclosure case better than its recommendation did, and it
never reconciled the two.

## ✅ OWNER RULING, 2026-09-03 — all three forks

1. **A VECTOR, not one number.** The analyzer emits at least: always-injected bytes, per-skill
   on-invoke bytes, and on-disk bytes. The maintainer gate reads on-disk to block a committed blob; the
   README reads always-injected and per-invoke. **Discovery extends `check-injected-context.ps1`'s
   existing subtractive walk** rather than adding a second walk, so `tools.rs` is in scope by
   construction instead of invisible.
2. **The README block is GENERATED and GATED**, never hand-written. The analyzer writes between markers;
   a checker recomputes and fails on drift, exactly as `check-roadmap-claims.ps1` already does for
   `(N lines)` claims. Hand-editing becomes a red build rather than a silent lie.
3. **SEQUENCING: spec now, build after §23 ships.** §23 is planned and panel-GREEN; finishing it closes
   Phase 1.

**Two constraints neither model raised, recorded so the spec does not have to rediscover them.** This
repo hosts five products, so footprint is PER-PRODUCT and one repo-wide number would be meaningless. And
**byte→token conversion is a claim about someone else's tokenizer** — publish BYTES with the conversion
caveat stated; do not publish a token count.

**Spec:** `docs/superpowers/specs/2026-09-03-plugin-footprint-analyzer-design.md`.
**AGY-FIRST consult:** `.clavity/seams/agyfirst-footprint-analyzer.md`.

### §27 — A completion marker can advance with no ledger row, and nothing in the tree can detect it

**Status:** SHIPPED 2026-09-07 - merged to main in `f62e659`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-07. AGY-CAPSTONE GREEN, OWNER-ADJUDICATED at round 8 (NOT a clean round - round 8 filed two BLOCKING, both true and folded, and its own fold `f62e659` was never reviewed by a round). Ledger row in `docs/agy-capstone-ledger.md`. AGY-TEST-AUDIT RUN 2026-09-07: 5 gaps, ALL 5 verified by measurement, 3 closed as tests (`049ab39`), 2 deferred to the conveyor. The peer recommendation to REMOVE this gate was OWNER-RULED 2026-09-07 - the gate STAYS, and the disproportion was answered by deleting the PARSER instead: the reader is now a regex (`ca1f2e0`, 308 -> 133 lines, 38/38 agreement with the parser on real data). 🔴 The capstone marker is THREE COMMITS STALE (`f62e659`): `ade6242` and `ca1f2e0` both changed implementation source with the re-run OWNER-WAIVED. The push is HELD.**

> **Placement ruled 2026-09-03 (AGY-FIRST, `.clavity/seams/agyfirst-s27-phase2-fold.md`): §27 gets its
> OWN phase, after Phase 2 — not folded into it, and not Phase 3.** Not Phase 3 because this sequence
> draws phase boundaries by SUBJECT and says so at
> `2026-08-31-roadmap-implementation-sequence-design.md:401`; §27 edits a hook but defines what a valid
> completion contract IS. Not folded into Phase 2 because of review-lens dilution — one panel splitting
> attention between persona work and bash/git parsing is how a regex flaw slips through. The amendment,
> with the two rejected counter-arguments, is at that spec's new **Phase 2b**.

**The defect, stated as a measurement rather than a worry.** §23 shipped a ledger and a clause requiring
a row before an audit may COMPLETE. The clause is enforced by a linter that proves the clause SHIPS. It
proves nothing about whether a row is ever WRITTEN — and:

- **Nothing in the repository reads both `.clavity/agy-marks/agy-test-audit.head` and
  `docs/agy-test-audit-ledger.md`.** MEASURED 2026-09-03: exactly one file mentions the marker
  (`clavity-dotnet/plugin/hooks/agy-test-audit-reminder.sh`) and it never opens the ledger. The peer
  verified this independently, from the source, and reported the same.
- So a run that advances the marker and writes no row is **mechanically silent**: the reminder hook sees
  a marker describing HEAD, goes quiet, and the tree looks exactly as it does after a correct run.

🔴 **THAT IS WHY THE §23 PLAN'S OWN PROMOTION TRIGGER CANNOT FIRE.** It read: *"If a future audit is found
to have completed with no row, that is the evidence that promotes this from out-of-scope to necessary."*
The evidence it waits for is **unobservable by construction**. A trigger that can only be satisfied by
someone happening to notice is not a trigger.

## The AGY-FIRST consult, and how the peer's position moved

Recorded because the trajectory is the useful part, not the destination.

The peer rejected §23's frame **twice unprompted**, from two different disciplines — first proposing a
git hook keyed on a commit CREATING the marker (**refuted**: `git check-ignore -v` resolves that path to
`.gitignore:45`, so no commit ever creates it), then a hook intercepting the completing verdict and
inspecting the diff. Asked to argue it properly under AGY-FIRST, it **reversed and recommended accepting
the limitation** — while its own Q4, in the same reply, argued the opposite and better. One negotiation
turn, framed by sending it to the files rather than handing it a conclusion, and it withdrew its Q1 and
Q2: *"my claim that the missing row is 'highly visible' is entirely false and does NOT survive."*

**Both reads then converged on the same option.** ⚠ Discount that convergence appropriately: the driver
framed the questions that turned it, so two models agreeing here is weaker evidence than it looks.

**The peer's one contribution neither of us had: a naive gate breaks on every CORRECT run.** The ledgers
carry 7-character short SHAs and ranges (`73efca8..eba63a8`); `agy-mark.sh` is handed 40 characters. That
dictates HOW the gate must be written, not whether.

## ✅ OWNER RULING, 2026-09-03

**Gate the MARKER WRITE, at `clavity-dotnet/plugin/hooks/agy-mark.sh` — the `head)` branch, the single
chokepoint every discipline's completion marker passes through.** Not a new hook; code we already own.
**SPEC NOW, BUILD DEFERRED**, as for §26.

**What it will NOT prove, stated up front so the spec cannot ship a False Safety Promise:** it enforces
that a row EXISTS, never that an audit HAPPENED. A fabricated row passes. Its value is narrower and real
— it converts a sin of OMISSION (forgetting the step) into a sin of COMMISSION (deliberately writing a
decoy), and agents forget far more readily than they fabricate.

🔴 **A DESIGN FORK THE SPEC MUST RESOLVE, found while writing this entry: a `round-cap` waiver WRITES the
marker** (`agy-capstone/SKILL.md:461`), and it exists precisely for the case where the owner accepts
"done" with findings still live. A naive gate would block a legitimate owner waiver. Whatever is built
must let the waiver through without reopening the hole it closes.

**Spec:** `docs/superpowers/specs/2026-09-03-marker-write-gate-design.md`.
**AGY-FIRST consult:** `.clavity/seams/agyfirst-s23-behavioural-gate.md`.
**Blast radius:** `agy-mark.sh` is a shipped, byte-identical pair — class 2, so plan → panel → capstone
→ audit, the full loop.

▶ **AGY-AFTER ROUND 1 FOLDED 2026-09-05 (solo panel + agy escalation + one negotiation turn).** Brief
`.clavity/seams/panel-s27-r1.md`, reply `.clavity/seams/panel-s27-r1-REPLY.md`. The spec went 94 → 275
lines: four new constraints (C6 the shipped-hook population, C7 the second anchor, C8 the git dependency
and its collision with an open backlog item, C9 the row-before-marker ordering), a rewritten C1, a
corrected C2 citation, and two new forks. 🔴 **THE FORK COUNT IS NOW SIX AND FOUR OF THEM CHANGE WHAT THE
GATE IS — the panel is PAUSED for owner rulings, and no line-level plan may be written before them.**
Two findings were killed by measurement and are recorded in the spec's `## Stand-downs`, including the
peer's own retraction of "the write path is the wrong chokepoint".
*(superseded 2026-10-08: the panel concluded, the rulings were made and the section SHIPPED - see its Status line; "PAUSED" is history.)*

### §28 — Eight sites repeated the 8.3 prefix-arithmetic shape that `41eef75` fixed once

**Status:** SHIPPED 2026-09-08 - merged to main in `48da086`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-08**, `734b30b..48da086` (`734b30b` the helper + suite · `332e729` `2365847` `6f12052` `5bd268a` the four migrations · `48da086` the guard) — ✅ **AGY-CAPSTONE GREEN 2026-09-11, owner-adjudicated after 9 rounds** (folds `bb64f73` the factory · `095ac89` `87be2ac` `fabe1ea` `9f1839b` `18286d0` the guard · `73f73e1` a case row; reviewed tip `18286d0`; row in `docs/agy-capstone-ledger.md`, debt as entry 12 in `docs/coverage-debt.md`)

**The shape.** Each script resolved a root with `Resolve-Path ... .Path`/`.ProviderPath`, which
**PRESERVES an 8.3 short path**, then computed a relative path by `Substring(<root>.Length)` against a
`Get-ChildItem` `FullName`, which **NORMALISES to the long form**. Long minus short is arithmetic on two
different strings, so `$rel` came out mangled — and **it did not throw**, because a short root is
*shorter* than the long child, so the index stayed valid.

**EIGHT subtraction sites across FOUR files, not four sites** — one root fix per file was never enough,
because each file subtracts in several places:

| file | sites BEFORE the fix | the same sites NOW (they call the helper) |
|---|---|---|
| `scripts/check-injected-context.ps1` | `:186`, `:319`, `:456` | `:187`, `:320`, `:457` |
| `scripts/check-dangling-consumers.ps1` | `:127`, `:162`, `:184` | `:136`, `:171`, `:193` |
| `scripts/check-installer-ascii.ps1` | `:54` | `:55` |
| `scripts/check-plugin-drift.ps1` | `:129` | `:135` |

⚠ **Both columns are given because the numbers MOVED**, by the dot-source line each file gained and, in
`check-dangling-consumers`, by a rewritten comment. A section citing only the pre-fix numbers is stale the
moment it ships — which is the drift this repo keeps paying for. Re-derive rather than trusting either
column.

🔴 **TWO CORRECTIONS TO THE TRIAGE TABLE THIS SECTION USED TO CARRY.**

- **`check-knowledge-store.ps1` was a FALSE POSITIVE and is not a site.** Its `:125`
  `$_.Substring($prefix.Length)` runs on `git ls-tree --name-only` output already filtered by
  `-like "$prefix*"` at `:122-124`, so the operand is guaranteed to start with the prefix. It never
  touches PowerShell path normalisation. Do not re-add it.
- **`check-plugin-drift.ps1` WAS a site and was missing from the table.** `41eef75` had fixed its root
  inline after CI caught the bug on a real runner; its subtraction at `:129` was still hand-rolled.

✅ **Reachability is ESTABLISHED, replacing the old "per-site reachability is UNVERIFIED" note.** The
earlier caution was right that a short-root run returning OK proves nothing — `$rel` is printed only on
FAILURE. The plan's fixtures therefore had to *provoke a violation* before the oracle meant anything, and
each one measured the mangled output directly, e.g.
`480da1887a7ee656488b/a-very-long-.../clavity-dotnet/plugin/dist`.

**The fix is ONE SHARED FACTORY, not the inline patch repeated.** `scripts/lib/path-lib.ps1` exports
`New-RootRelativePathResolver`, dot-sourced by all four gates the way `release-lib.ps1` already is. It
normalises the root ONCE with `Get-Item .FullName` (8.3, casing, forward slashes, a PSDrive and a provider
prefix in one call) and strips a trailing separator; the resolver it returns then **asserts each path is
under the root at a SEPARATOR BOUNDARY** and subtracts, as pure string math. That boundary check is not
polish: a bare `StartsWith` accepts a sibling whose name merely extends the root, so
`…\repository\secret.md` under `…\repo` returned `sitory\secret.md` — the same silent-garbage class,
reintroduced inside the helper. An adversarial panel caught it in the first draft.

🔴 **WHY A FACTORY — the AGY-CAPSTONE found the first version cost ~64 SECONDS a run.** It shipped as a
helper that normalised the root on EVERY call. Three of the eight sites run once per file across the whole
repository, so `Get-Item` ran 11,094 times per gate run on an unchanging root; the control timed
`Get-Item` alone at the same count and accounted for all of it. The real-repository row of
`check-dangling-consumers` went from ~58 s to **208 s**, then to **36 s** with the factory. Memoising the
old helper was measured and rejected — keyed on the raw root it goes stale when the working directory
moves, and keyed on `[IO.Path]::GetFullPath` it is STILL stale, because that follows the .NET process
directory while `Get-Item` follows PowerShell's. The peer proposed the factory; the owner chose it.
`Get-RootRelativePath` survives as a one-off convenience and must not be called in a loop.

**A fifth site cannot appear quietly.** `scripts/tests/check-dangling-consumers.Tests.ps1` carries three
rows. The first two are discovered - every `.ps1` under `scripts/`, recursively, except `scripts/lib/`
and `scripts/tests/` - and the second reads the parser rather than the text: a flat prohibition on the
hand-rolled idiom; a row requiring each of those scripts that calls path-lib to dot-source it and never to call
either command under a loop, `switch`, `ForEach-Object`/`Where-Object` body or `process` block (the
one-off wrapper stays legal outside one, as the README says); and a minimal floor requiring each of the
four migrated gates to still build a resolver. Measured per row — reintroducing the arithmetic reddens the
prohibition and names the file; deleting only the dot-source reddens the discovered row; a gate dropping
its build reddens the floor. The shape of the last two was negotiated with the peer and owner-ruled across
AGY-CAPSTONE rounds 2-4. Their stated limits are in their own comments: a split-variable form, an alias, and
a call inside a helper that is itself called per item.

Plan, with every disposition and the measurements behind them:
`docs/superpowers/plans/2026-09-08-s28-short-path-root-normalisation.md`.

⚠ **§26 will EXTEND `check-injected-context.ps1`'s subtractive discovery.** Its plan must re-derive line
numbers against post-§28 code, and any new relative-path computation it adds must build a
`New-RootRelativePathResolver` once and call `.Resolve()`, or the guard will red.

---

### §29 — The 13b completeness check false-flags a valid reply, and its own remediation text says to discard the findings

**Status:** SHIPPED 2026-09-03 - merged to main in `573914d`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **§29a SHIPPED 2026-09-03** (`573914d` the token · `b98315f` the bracket) — ▶ **§29b REMAINS TRACKED DEBT**

> ✅ **§29a CLOSED.** `DisciplineContract` maps `adversarial-panel-review` to `PANEL VERDICT`, and
> `TerminalToken` treats a leading `[` as decoration so a peer writing `[VERDICT: ALIGNED]` — the form
> three skills instruct — is no longer flagged as truncated. The other three tokens are stored WITHOUT
> the bracket, so the contract states what it enforces. Measured: `Clavity.Ls.Tests` 210/210 and
> `Clavity.Integration.Tests` 84/84, with both fixes proven non-vacuous by mutant.
>
> ⚠ **THE FIX IS NEUTRAL ON TRUNCATION SAFETY, NOT HARDENING.** `PANEL VERDICT` is negatable exactly as
> `GREEN` was (`"PANEL VERDICT is not…"` satisfies `StartsWith`), and the bracket is now optional. Both
> were measured and accepted; do not record either as a security improvement.
>
> 🔴 **NEW INVARIANT, mechanically enforced by `DisciplineContractTests`:** no stored token may BEGIN
> with a character `TerminalToken.Decoration` strips, or it becomes unsatisfiable. Whoever adds a fifth
> discipline will be stopped by that test rather than by a live false-flag.
>
> **The AGY-AFTER record: FIVE rounds, five blocking findings, four of them inside the previous round's
> own repair.** Plan and full disposition ledger:
> `docs/superpowers/plans/2026-09-03-s29a-panel-terminal-token.md`.

> **Placement ruled 2026-09-03 (AGY-FIRST, `.clavity/seams/agyfirst-s28-30-sequencing.md`).**
>
> **§29a — PREREQUISITE (Phase 0d), BOUNDED, and NARROWER than first written (see the correction below).** Phase 0's bar is *"everything after them
> depends on their being true"*, which alone would promote almost any bug. The narrower test Phase 0
> actually applies — and which 0b and 0c both fit — is that **the thing under repair is an INSTRUMENT OF
> VERIFICATION**: a broken instrument does not merely block later work, it corrupts the evidence later
> work produces. §29a covers ONLY the measured half — the `GREEN` literal at `DisciplineContract.cs:25`
> that makes every findings-bearing panel round fail by construction, and the driver-side echo-instruction
> wording that caused one false flag and is the driver's own fault.
>
> 🔴 **§29b — the flag whose cause is NOT DETERMINED — is explicitly OUT of the prerequisite and tracked
> here as debt.** The returned reply satisfies `IsSatisfied` as documented (`TerminalToken.cs:14-21`), so
> either the driver evaluates a different delta than it returns or the peer's escaping defeats the
> matcher; **that must be MEASURED before either side is changed.** An open-ended investigation must not
> gate the sequence — a prerequisite that is unbounded is how a prerequisite phase swallows a schedule.

**The defect.** `Clavity.Ls/DisciplineContract.cs:25` maps `adversarial-panel-review` to the literal
`GREEN`. A panel round that FINDS something cannot emit `GREEN` — the skill's own Outputs section names
"a list of the open findings" as a legitimate terminal disposition — so **every findings-bearing panel
round fails the check by construction.**

**The consequence is the serious half.** The flag's text reads *"Treat this consult as INCOMPLETE - do
not fold findings from it."* MEASURED 2026-09-03: the first reply it flagged carried a **CONFIRMED
BLOCKING defect** (`Test-Path` accepting a directory). Following the remediation would have discarded it.

🔴 **CORRECTED 2026-09-03, BEFORE ANY PLAN WAS WRITTEN — THIS ENTRY ORIGINALLY CLAIMED "at least two were
false" AND THAT WAS WRONG. Both were the DRIVER's errors, found by finally READING the two files instead
of assuming their semantics.** The scope of §29a is correspondingly narrower.

- **`TerminalToken.IsSatisfied` uses `StartsWith`, not `Contains`** (`TerminalToken.cs`), and deliberately:
  its own comment records that a substring test would accept *"Tests are not GREEN"*. The reply this entry
  called a false flag ended `[VERDICT: ALIGNED - ...] GREEN`, whose last non-blank line starts with `[`.
  **Flagging it was CORRECT.** The original entry asserted that reply "satisfies `IsSatisfied` as
  documented" — written without ever opening `IsSatisfied`.
- **The `EchoMissing` flag was correct too.** `SemanticEcho.Normalise` trims decoration (`` ` ``, `*`, `_`,
  `>`) **at the ENDS only**. The quoted source line carries an INTERNAL backtick, and the driver's brief
  told the peer to reproduce it "with no backticks" — so a faithful echo could not contain the needle.
  **The defect is the driver's INSTRUCTION, not the matcher.**

**So exactly ONE real defect survives, and it is the by-construction one:** `adversarial-panel-review`
expects `GREEN` as a `StartsWith` on the last non-blank line, and a findings-bearing round CANNOT emit
that — the panel skill names *"a list of the open findings"* as a legitimate terminal disposition. Such a
round is flagged every time, and the flag tells the driver to discard its findings.

---

### §30 — Three coverage gaps in the section-23 ledger suite, owner-deferred at audit

**Status:** SHIPPED 2026-09-11 - merged to main in `d1f9559`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **30a + 30b SHIPPED 2026-09-11 (`d1f9559`); 30c NOT FIXED, by ruling (below)**

Raised and VERIFIED by AGY-TEST-AUDIT over `73efca8..eba63a8`; the owner scoped that run to gap 1 (folded
in `65b889a`) and deferred these three. Recorded here as tracked debt, which is where the audit
discipline sends a deferred gap.

**30a — the `-ForEach` roster nothing reconciles.** The ledger rejection rows hardcode a two-element
array mirroring the linter's `$ledgerFor` map. Add a third ledger-owning discipline and its guards are
never exercised while the suite stays green at 82/0. 🔴 **This is the SAME defect class the capstone
closed for the linter's own roster one day earlier — a hand-maintained list with no reconciliation —
reintroduced one layer up, in the tests.** Suggested test: parse `$ledgerFor`'s keys from the linter
source and assert the arrays cover every key.
`scripts/tests/check-agy-discipline-skills.Tests.ps1:87,144`.

**30b — short-circuit masking.** The suite perturbs exactly ONE skill per row, so it structurally cannot
see a rogue `break` replacing `Fail`'s `$script:fail = $true`: such a defect would halt the loop after the
first failing skill and every existing row would stay green, because each perturbs only one.
Suggested test: one row perturbing TWO skills, asserting BOTH diagnostics appear.
`scripts/check-agy-discipline-skills.ps1:76`.

**30c — needles assert only the message PREFIX**, so truncating an explanatory suffix passes silently and
the operator loses the explanation. ⚠ **Recorded WITH its counter-argument, because the fix may be worse
than the gap: pinning message suffixes is pinning prose verbatim, the anti-pattern this repo folded TWICE
in the section-21 capstone because every rewording becomes a false RED.** This one may resolve as
`DISCARDED-BELOW-FLOOR` rather than a fix.
`scripts/tests/check-agy-discipline-skills.Tests.ps1:103,177`.

**SHIPPED 2026-09-11 — `d1f9559`, per `docs/superpowers/plans/2026-09-08-s30-ledger-suite-coverage-gaps.md`.**
- **30a.** The ledger rows read ONE roster from the linter's `$ledgerFor` literal, in `BeforeDiscovery`
  — `-ForEach` is evaluated at discovery, so a `BeforeAll` roster is `$null` there. (The plan said Pester
  then SILENTLY discovers zero rows. MEASURED FALSE on Pester 6.1.0 at AGY-CAPSTONE round 1: it FAILS the
  container, "Value can not be null or empty array". BeforeDiscovery is still required - the other form
  errors instead of testing.) The read walks the POWERSHELL AST, not a regex: the first version's regex
  (`d1f9559`) silently dropped a double-quoted key, a key after a `}` in a comment, and a bareword key,
  and was replaced before the capstone's first round (`10e4a98`). MEASURED: a third key in the map, in
  any of those shapes, grows the ledger rows to three disciplines and the new ones go red; a renamed map
  makes discovery THROW, which the justfile's `-CI` run turns into exit 1 ("Container failed: 1") and
  CI's container sweep catches too.
- **30b.** One row breaks BOTH ledger-owning skills in EACH of the linter's three per-skill loops - the
  ledger path, the sanctioned scratch directory, the AGY-NEGOTIATE heading - and requires all six
  diagnostics, each naming its skill. The first version broke only the ledger path, so it pinned only the
  first loop: AGY-CAPSTONE round 1 MEASURED an early exit in the envelope loop leaving all 92 rows green.
  MEASURED after the fold, with an early exit added to each loop in turn: this row reddens every time,
  and for the first two loops it is the ONLY row that does (for the AGY-NEGOTIATE loop, that loop's own
  row catches it too). **Round 2 found the same blindness across CHECKS:** a `continue` after one failure
  skipped that skill's remaining checks in the loop, and all 92 rows stayed green. So the row also breaks
  the FIRST and LAST check of each multi-check loop - frontmatter name and ledger path; discipline mandate,
  scratch directory and anti-wrap-up clause - and requires every diagnostic. MEASURED: a `continue` after
  the first check of either loop, or after the scratch-directory check, now reddens it. (Owner-scoped
  2026-09-11 as the proportionate fold; planting every check was the rejected alternative, as a large
  fixture brittle to any rewording.) **Round 3 found the fold's residual:** a `continue` after a check
  the row does NOT plant (the marker constant) never fires in the fixture, and all 92 rows stayed green.
  The round-3 close, owner-chosen, was an AST guard banning `continue`/`break`/`return`/`exit` after a
  failure inside the three loops. **Round 4 showed it pinned jump SYNTAX, not the property:** wrapping
  the later checks in an `else` skips them with no jump at all. Owner-chosen close, agreed with the peer
  at AGY-FIRST (`.clavity/seams/agyfirst-s30-runner.md`): **the linter was rebuilt so a skip cannot be
  written.** Every per-skill check is now a rule, and ONE runner, `scripts/lib/rule-runner.ps1`
  (`Invoke-Rules`), runs every rule against every skill. A rule reports through `$ctx.Report(...)` and
  its pipeline output is discarded, so no return value can stop anything. Each rule runs behind a
  `do { } while ($false)` barrier, because PowerShell resolves `break`/`continue` dynamically; MEASURED
  without it, a `break` in one rule ended the whole run. A throw becomes a `crashed` diagnostic naming the
  skill file and the rule. **`exit` is the one jump nothing holds:** MEASURED, `catch`, a typed catch on
  `ExitException` and `trap` all miss it, and before the fix a rule's `exit 0` ended the run with exit
  code 0 and every later rule unrun - a false GREEN. The runner cannot stop it, but a `finally` makes it LOUD: it names
  the rule and forces exit code 1. The runner's property is pinned by `scripts/tests/rule-runner.Tests.ps1`:
  every rule runs for every context whatever a rule does, short of an `exit`, and an `exit` fails the
  run. The `exit` row runs the runner in a child process, with a control child that runs clean. An
  ARCHITECTURE GUARD pins that the linter still
  uses it: no per-skill loop outside the context builder, no `Fail` inside rule code, and exactly one
  `Invoke-Rules` call. It has its own fixture row proving it fires. It REPLACED the round-3 guard, so the
  row count stayed at 94. **Round 3 also found a real skip in the
  linter:** after an unreadable SCHEMAS registry, a `continue` hid every later check for the skill,
  including the ledger check; that branch is now an `else` around only the registry-dependent checks, and
  the SCHEMAS-block row requires the ledger diagnostic too - RED before the linter fix, green after.
  MEASURED on the redesign: seven runner mutants each redden `rule-runner.Tests.ps1`. They drop the
  barrier around a rule, drop the barrier around its `AppliesTo`, rethrow a throw instead of reporting
  it, collect pipeline output, stay silent when an `AppliesTo` jumps out without answering, attach
  `Report` to the caller's own object, and let an `exit` through quietly. The `Report` one survived at
  first because the test looked for the method among the PROPERTIES, and it was fixed. Four linter mutants each redden the architecture guard: a
  per-skill loop written back, a rule that calls `Fail`, the runner never called, and a check smuggled
  into the context builder. Two guard mutants that loosen the guard redden its fixture row.
  **Round 5 found four more, all MEASURED before folding.** (1) An `AppliesTo` that leaked a value
  before answering `$false` came back as a two-element array; `[bool]` of that is `$true`, so its check
  ran where it was told not to. An `AppliesTo` must now answer with exactly ONE boolean, or the rule is
  reported as crashed. (2) Every rule shared one copy of the context, so a rule that renamed
  `$ctx.Skill` made a later rule's `AppliesTo` answer `$false`, and that rule vanished with no diagnostic
  - a quiet skip. Each rule now gets its own copy. (3) The guard matched the builder's `Fail` calls by
  PREFIX, so `Fail "MISSING: transport in $rel"` - a real check with a borrowed prefix - passed it. The
  two sanctioned calls are now matched exactly, each at most once. (4) The guard knew only `foreach`
  statements, so `$disciplineNames | ForEach-Object { ... Fail ... }` passed it. It now also judges
  `for`, `while` and `do` loops, `.ForEach()` / `.Where()`, and a pipeline from a skill list that runs
  `ForEach-Object` or holds a `Fail`. That is still SYNTAX: a loop over a COPY of a list escapes it.
  The runner is what makes a skip unwritable; the guard catches a check written outside it by habit.
  MEASURED: two runner mutants and eight guard mutants, one per fold, each redden their row, and the four
  linter mutants above still redden the widened guard.
  **Round 6, the cap, found two more in the runner, both MEASURED.** (1) The barrier HELD a `break` in a
  Check but HID it: a rule that reported one failure and then broke dropped its second check without a
  trace. A jump out of a Check is now reported, as one out of an `AppliesTo` already was; `return` is
  how a rule finishes and is not. (2) The rule table was shared by every context, so a rule that
  reassigned its own `AppliesTo` while checking the first skill ran for none of the later ones. Each
  invocation now gets its own copy of the rule as well as of the context. A third finding - the guard
  does not notice a context builder that DROPS a skill - was REJECTED by measurement: a body `continue`
  dropping each discipline in turn reddens behaviour rows (agy-first 5, agy-capstone 5, agy-test-audit
  1, adversarial-panel-review 1), and the peer's own trigger, a `Where-Object` in the builder's header,
  reddens 9. The suite catches the drop; the guard does not have to. Owner-ruled: round 6 breached
  review-only (a probe file in the repo root, deleted) and the breach was waived; the owner then ruled to
  fold the findings and run a round 7 past the cap. Two runner mutants, one per fold, redden their rows.
- **30c — NOT FIXED, by ruling.** Converged with the peer at AGY-FIRST and accepted by the owner on
  2026-09-08 (`.clavity/seams/agyfirst-phase3b.md`, question 3), on the section's own counter-argument:
  pinning a message suffix is pinning prose verbatim, which this repo folded twice in the section-21
  capstone because every rewording becomes a false RED. It was recorded as `DISCARDED-BELOW-FLOOR`. Said
  precisely: that token's bar is a cited guard that makes the gap UNREACHABLE, and truncating a suffix is
  reachable — this is an owner-accepted residual, not an unreachable one.

🔴 **CITATION CORRECTION.** All three of this section's line references had drifted by 2026-09-08: `Fail`
is at `scripts/check-agy-discipline-skills.ps1:10`, not `:76`; the rosters were at
`scripts/tests/check-agy-discipline-skills.Tests.ps1:124`, `:152` and `:168`, not `:87,144`. **And 30a was
understated — there were THREE identical hardcoded rosters, not one two-element array.** A fourth copy of
the same two names, the ledger stand-ins `New-ScratchRoot` stages, was left alone on purpose: it fails
CLOSED, because the scratch-root positive controls expect exit 0 and redden on a missing stand-in.

### §31 — Two shipped SessionStart hooks misbehave in repositories that are not clavity

**Status:** SHIPPED 2026-09-04 - merged to main in `2808ede`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-08** (`2808ede`). 🔴 **31a WAS ALREADY FIXED ON 2026-09-04 and this section was never updated** - `agy-anomaly-reminder.sh` moved to a `systemMessage` envelope at exit 0 the day AFTER this section was promoted; re-measured 2026-09-08 on both `compact` and `startup`, exit 0 and empty stderr. **31b is fixed here**: `agy-discipline-reaching.sh` now records ONLY where `.clavity/` already exists, so a globally registered hook leaves no trace in a repository that never asked for the plugin. **A THIRD DEFECT, of 31a CLASS, was found and fixed in the same pass and this section never named it:** `agy-liveness-check.sh` had SIX `exit 2` statements on the same matcher, and its worst instance was the kill-switch - `.no-agy` is how you ask for quiet, and asking is what produced the red hook error. Only the channel and exit code changed; every message still fires under the same condition. ⚠ **OPEN, deliberately not decided here: whether `.no-agy` should make this hook SILENT rather than announce its suppression.** ⚠ §22 still shares `agy-discipline-reaching.sh` and must re-derive its line numbers against post-§31 code.

Both found on 2026-09-03 while diagnosing an owner report, both REPRODUCED in a throwaway git repo, and
both are in the shipped plugin payload — so **class 2: byte-identical pair, and a reinstall before either
fix takes effect.**

**31a — `agy-anomaly-reminder.sh` renders as a HOOK ERROR on `compact`.** It emits via stderr + `exit 2`.
On `SessionStart source=startup` that renders as INJECTED CONTEXT; on `source=compact` the identical
exit 2 renders as a red **`SessionStart:compact hook error`**. A working reminder therefore reads to the
owner as a broken plugin.

- **REPRODUCED:** throwaway git repo + one untriaged entry in `.clavity/local-anomalies.md` + a
  compact-shaped payload -> `exit 2` and `[AGY-ANOMALIES] 1 untriaged ...`. **With NO anomalies file it
  exits 0**, which is why five earlier probes missed it — the hook only misbehaves when it has something
  to say, so a fixture without the trigger cannot see it.
- **ROOT CAUSE IS A STALE ASSUMPTION, not broken logic.** `:9-12` asserts *"exit 2 is non-blocking for
  SessionStart"*, and `:2` says the hook was written for `SessionStart(startup)`. The matcher LATER grew
  to `"startup|resume|clear|compact"` (`hooks.json:52`) and that claim was never re-checked against the
  new source. Same shape as a drifted line citation: true when written, invalidated elsewhere, nothing
  watching.
- **A WORKING PRECEDENT ALREADY SHIPS.** `agy-anomaly-capture-reminder.sh` emits `systemMessage` JSON on
  stdout with `exit 0` and renders cleanly — observed SUCCEEDING in the same PreCompact block that showed
  this error. The fix does not need inventing. ⚠ **But it must not regress 31a's original purpose**, which
  `:9-12` states plainly: at SessionStart there is no user turn, so stdout is absorbed into the model's
  context and **the OWNER never sees it** — and the owner is the one who triages. Any fix must still reach
  a human surface on `startup`.

**31b — `agy-discipline-reaching.sh` creates a `.clavity/` directory in EVERY repository it runs in.**
MEASURED per-hook in fresh throwaway repos: of the three clavity hooks on the `compact` matcher,
`agy-anomaly-reminder` and `agy-anomaly-model-notice` create nothing; `agy-discipline-reaching` creates
`.clavity/`. So installing the plugin in another profile silently adds an untracked directory to every
repo opened there, including repos with nothing to do with clavity — and the directory is only invisible
to git IF the shield write inside it succeeds.

🔴 **THE TWO COMPOUND, WHICH IS WHY THEY ARE ONE ITEM.** 31b is what puts a `.clavity/` into an unrelated
repository in the first place; once anything writes an anomaly there, 31a turns every `/compact` in that
repository into a red hook error. The owner met them in that order, in `aiplugins`.

**SEQUENCED 2026-09-03 — PHASE 3, AND IT RUNS FIRST WITHIN THAT PHASE.** Owner-ruled; recorded as
AMENDMENT 3 in `docs/superpowers/specs/2026-08-31-roadmap-implementation-sequence-design.md`. That
phase's own criterion (`:446-448`) is *"plugin hook pairs (`.sh`), mechanical, each with an
already-measured mechanism, and **none touches review-discipline semantics**"*, and both halves of §31
satisfy every clause by direct reading. **It leads the phase because it is the only backlog item causing
visible daily friction, not because it is the cheapest ordering.**

⚠ **IT SHARES A FILE WITH §22, AND THE OWNER ACCEPTED THE DOUBLE COST.** `agy-discipline-reaching.sh`
carries 3 of §22's leaking-redirect sites AND is 31b's fix target, so that file is edited, mirrored to
clavity-classic, and reinstalled TWICE. Merging the two into one pass was offered and declined.
🔴 **§22's plan must therefore re-derive its site line numbers against post-§31 code, never against the
paired-control table in §22 above.**

**The AGY-FIRST consult inverted under challenge** (`.clavity/seams/agyfirst-s31-sequencing.md`, then
`.clavity/seams/agyfirst-s31-negotiate.md`). The peer opened at NEGOTIATE — *"an active containment
breach"* warranting a hotfix outside the sequence — and withdrew both that severity and its own
counter-argument after one negotiation turn: `agy-discipline-reaching.sh:129-132` writes `*` into
`.clavity/.gitignore`, so the created directory never reaches the unrelated repository's `git status`.
**The harm is to the OWNER'S ATTENTION, not to any repository's integrity.**

### §32 — Two pathological-input defects in `agy-anomaly-reminder.sh`, deferred at the round-7 capstone cap

**Status:** SHIPPED 2026-10-01 - merged to main in `d327711f`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-04 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-10-01 on sweep Branch 3 (`d327711f`) - a file cwd resolves to its directory on both paths; the payload is read with a builtin, so an empty PATH writes no stderr**

Both were raised by the live peer in AGY-CAPSTONE round 7 on the SessionStart hook-emission fix, both are
REACHABLE rather than unreachable — which is why neither carries a `DISCARDED-BELOW-FLOOR` citation — and
both were deferred because **the owner ruled that capstone CAPPED at round 7 rather than take a further
source change.** Class 2: the hook ships in the plugin payload as a byte-identical pair, so either fix
lands in both halves in one commit and needs a reinstall before it takes effect.

**32a — a `cwd` that names a FILE defeats the `.no-agy` kill-switch on the DEGRADED (no-jq) path.**
`[ -d "$cwd_path" ]` at `clavity-dotnet/plugin/hooks/agy-anomaly-reminder.sh:53` gates the root walk. With
a file `cwd` the walk is skipped, `root` stays the file path, both kill-switch probes become
`<file>/.no-agy` and miss, and the degraded path — unlike the main path — has no anomalies-file check to
mask it, so it printfs unconditionally. **MEASURED 2026-09-04:** a repo with `.no-agy` at its root and
`cwd=<root>/afile.txt` with no jq on PATH emits the guard-inactive envelope; the same repo with
`cwd=<root>` is correctly silent. The main path is masked by `[ -f "$f" ] || exit 0`, so only the degraded
path bites. Low reachability — Claude Code sends a directory `cwd` — but **`.no-agy` is the user-facing
off switch, and this is it not switching off.** ⚠ The peer also corrected the driver here, who had
predicted the main path. Fix shape: resolve a non-directory `cwd` to its parent before the walk, or give
the degraded path the same anomalies-file guard.

**32b — an EMPTY `PATH` makes the hook write to stderr**, violating the no-stderr-on-any-path invariant
that `14101f5` established and that the suite's `Invoke-Hook` wrapper asserts on every call.
**MEASURED 2026-09-04:** `printf '{"cwd":".","source":"startup"}' | PATH='' bash <hook>` writes
`bash: command not found` to stderr. ⚠ **CORRECTED 2026-09-30: that measurement was a PROBE artifact** —
`PATH='' bash <hook>` cannot find `bash` itself, so the error was the probe's. Invoked by absolute path
(`/usr/bin/bash <hook>` under `PATH=`), the hook writes `line 33: cat: command not found` - the mechanism
the peer had predicted. Score claim and evidence separately, and give a probe a failing control. The suite cannot see this because the degraded-path fixtures
set `PATH` to a directory that still contains `cat`. **Genuinely pathological** — nothing invokes a hook
with an empty `PATH`, and in that state bash cannot find its own tools either — so note that a bare
`2>/dev/null` here would suppress the diagnostic saying the environment is broken, which is arguably worse
than the noise. Decide that trade at plan time rather than assuming the suppression is the fix.

---

### §33 — The terminal-token matcher and its contract lookup disagree on case, and nothing pins either

**Status:** KILLED 2026-10-08 - will not be done - CLOSED 2026-10-08 at Branch 4 start (owner ruling, agy agreed): no longer reproduces - the case-sens
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **CLOSED 2026-10-08 at Branch 4 start (owner ruling, agy agreed): no longer reproduces - the case-sensitive match is deliberate (`TerminalToken.cs:82-92` comment) and pinned by `TerminalTokenTests.The_token_match_stays_case_SENSITIVE_...` (a `[Verdict: ALIGNED]` is refused); the contract lookup stays ignore-case by design** — was: PROMOTED 2026-09-04, tracked debt, sibling of §29b

Two halves of one feature use different case semantics and only one of them is asserted.
**VERIFIED 2026-09-04 by reading both files:** `clavity-dotnet/src/Clavity.Ls/TerminalToken.cs:82` matches
with `StringComparison.Ordinal` (case-SENSITIVE), while the contract lookup beside it at
`clavity-dotnet/src/Clavity.Ls/DisciplineContract.cs:28` is built with `StringComparer.OrdinalIgnoreCase`.

**MEASURED 2026-09-04:** changing `Ordinal` to `OrdinalIgnoreCase` leaves `Clavity.Ls.Tests` **215/215
GREEN** — so nothing in the suite pins the case behaviour of the matcher at all.

Raised by the agy peer in the AGY-TEST-AUDIT of `84d36aa..902a6ef` and **discarded by the peer itself
below the severity floor**, on the reasoning that the mutation LOOSENS the gate (it would admit a
lowercase verdict line) rather than tightening it (it would not reject a valid one). That reasoning is
sound as far as it goes, and the owner scoped that audit to the other four gaps — but the gap is
**reachable, not unreachable**, so it is tracked here rather than stood down.

⚠ **The open question is which case semantics is intended, not merely that the assertion is missing.**
Case-sensitive matching on the token is defensible (a verdict token is uppercase by contract); an
ignore-case lookup for the discipline NAME is also defensible. Decide whether the mismatch is deliberate
before writing the test, or the test will simply pin whatever is there today. Fix shape if the current
behaviour is confirmed correct: one assertion in `TerminalTokenTests` that a lowercase `verdict: aligned`
does NOT satisfy `VERDICT:`.

---

### §34 — Nine hook test files allocate temp resources OUTSIDE the `try`, so a failed allocation leaks every earlier one

**Status:** SHIPPED 2026-10-09 - every two-or-more-allocation-before-try site converted (Remove-TestPath + in-try allocation) on branch sweep/branch-t-format-and-gates (merged `241b3f31`)
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-04, tracked debt**

The shape is `$r = New-RepoWithAnomaly; $h = New-CleanHome` followed by
`try { ... } finally { Remove-Item $r,$h ... }`. Any allocation past the first that throws leaks the
earlier ones permanently, because the `finally` that would clean them is never entered.

Raised by the agy peer as AGY-CAPSTONE round 2 (State Corruptor, severity 1) and **deferred rather than
folded because it is a repo-wide test convention, not a defect that change introduced.** Patching one
file's sites would leave that file inconsistent with the ~92 sites elsewhere, for a consequence that is
one orphaned temp directory in the case where creating a temp directory has ALREADY failed — at which
point every test is failing anyway and `TEMP` is OS-swept.

⚠ **THE COUNT IN THE CAPTURED ENTRY IS ALREADY STALE, AND THAT IS EXPECTED** — it recorded 105 sites
across 9 files on 2026-09-04, but these suites grow (`agy-anomaly-reminder` alone went 29→33 tests in the
test-audit that same day). **The NINE FILES are confirmed still current** — `agy-liveness-check`,
`agy-anomaly-capture-reminder`, `agy-anomaly-reminder`, `agy-discipline-reaching`,
`agy-anomaly-dispatch-reminder`, `agy-anomaly-model-notice`, `agy-drive-session-reset`,
`agy-after-reminder`, `agy-anomaly-contract-stamp` — but **re-measure the site count at plan time rather
than quoting this line.**

Fix shape: initialise each handle to `$null` before the `try` and move the allocations inside it,
repo-wide in one pass so no file is left inconsistent with its siblings.

---

### §35 — Persist every peer reply to disk; the practice existed, was never mechanised, and died silently

**Status:** CLOSED-BY-RULING 2026-10-08 - closed by ruling, see Non-goals / accepted limitations
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **CLOSED BY RULING 2026-10-08 (owner, final sweep `docs/superpowers/specs/2026-10-08-final-sweep-sequence-design.md`) - half-built and closed as such: the dotnet side persists every reply (§74 `ReplyCapture`, 50 kept); the classic side has no capture code and relies on the peer-written reply file the skills ask for; the fold-gate is not built because, by this section's own caveat, persistence does not force the reading (Non-goals)** — was: ▶ **PROMOTED 2026-09-05, owner-raised, tracked debt** · ▶ **SCHEDULED [sweep-step0 2026-09-29]: ROADMAP sweep new Branch 9 - the consult transport persists every peer reply (runs before Branch 8)**

**The owner proposed this to earlier sessions and those agents agreed; it was never written down anywhere
executable, so it survived only in agent memory and was lost across several memory compactions.** The
owner re-raised it on 2026-09-05 and waived the AGY-FIRST consult for the promotion itself.

**MEASURED 2026-09-05, so the history is not asserted from memory:**

- **129 `-REPLY.md` files exist under `.clavity/seams/`, dated 2026-08-10 through 2026-08-14, and NOTHING
  after 2026-08-14.** The practice ran for five days and stopped.
- **No skill, hook or script mandates the write.** `git grep -c "REPLY" -- '*/plugin/skills/*'` returns
  one hit in each of the four discipline skills — the unrelated `[13b] TRUNCATED REPLY` diagnostic string
  — plus two in `driving/SKILL.md`, which are the peer-facing instruction *"Just REPLY on the bus - do NOT
  write or edit files"*. Note `clavity-classic/plugin/skills/driving/` has no `clavity-dotnet` twin, so
  that pair is 5 files to 4. **None of the six is an instruction to persist a reply.**
- **A READER for these files was designed and never built.**
  `docs/superpowers/specs/2026-08-13-workflow-position-resilience-design.md` is still marked
  *"Status: design, 2026-08-13"*, and `git grep -ln "REPLY.md" -- scripts/ */plugin/` returns nothing.

**WHY IT MATTERS, from a failure this cost on 2026-09-05.** AGY-CAPSTONE round 7 returned
`[VERDICT: EXHAUSTIVE]`. A context compaction landed between the peer's reply and the driver's fold, the
round was completed from a SUMMARY of the reply, and the below-floor list was never adjudicated — it held
**two real BLOCKING defects** in `agy-mark.sh stamp`, fixed later at `62d6aee` and `ee22909`. Recovery via
`agy_look` was only partial: **its trajectory summary truncates mid-sentence**, cutting the third
below-floor item off at `"could sil…"` with no marker that anything was missing.

That spec anticipated this exact failure a month earlier, at its line 995: *"dropping `-REPLY` severs the
consult loop … the crash window that matters most is between the peer answering and the author reading;
pointing a successor at the question while the answer sits unread invites it to re-ask."*

**TWO DISTINCT BENEFITS, and the second is the one the owner named.** (1) RECOVERY — a successor session,
or the same session after a compaction, can read the reply instead of a paraphrase of it. (2) WRITTEN
EVIDENCE — every fold is currently justified by the driver's own account of what the peer said, and that
account is not independently checkable. The same session described one 125-line test file wrongly FOUR
times, twice in shipped commit messages. An on-disk reply lets a fold be audited against the source.

⚠ **PROSE ALONE HAS A MEASURED SURVIVAL TIME OF FIVE DAYS HERE.** This is the repo's own standing law —
a rule with no implementation is worse than no rule — and this item is the evidence for it. Scoping must
decide where the write is anchored; the fork is NOT settled and needs its own AGY-FIRST consult:

- **Skill text** in the four discipline SKILL.md files (plus byte-identical classic twins). Available now,
  works on both transports, and is exactly the form that already died once.
- **Driver-side**, in `Clavity.Mcp/McpTools.cs`'s `agy_ask`, writing each reply as a side effect. Fully
  mechanical and needs no agent compliance — but it is a binary change, and the installed exe already lags
  the tree, so it does not take effect without a rebuild+publish, which is **release-shaped and the
  owner's call**. Note `clavity-classic` reaches the peer through the `clavity ask` CLI, where the same
  guarantee is a shell redirect rather than a code change — the two halves do not need the same mechanism.
- **A gate** that refuses to record a round as folded unless a matching `-REPLY` exists.

⚠ **Writing the file does NOT by itself fix the 2026-09-05 failure.** The reply was retrievable; the
defect was that its below-floor list was never adjudicated. Persistence makes the evidence durable and
recovery possible — it does not force the reading. Any scoping that claims otherwise is overclaiming.

---

### §36 — Orphaned tests: three runners keep three disagreeing ledgers, and two of them assert coverage they do not provide

**Status:** SHIPPED 2026-10-09 - the dotnet recipe runs both projects like CI; exemptions recorded; the full redesign is closed by ruling (Non-goals) (merged `241b3f31`)
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-05, owner-raised, tracked debt** · ▶ **SCHEDULED [sweep-step0 2026-09-29]: ROADMAP sweep new Branch 10 - the full redesign, one of the two recorded proposals, including the three `test-scripts*` recipes decision (runs before Branch 8)**

**Owner's statement of the problem:** *"The repo has a task runner and CI. The agent implements tests.
Then the agent forgets to add them to the runner."* Recorded with BOTH proposals below; the owner chose
to track rather than build. **Nothing here is implemented.**

**ORPHAN RISK IS A PROPERTY OF THE DISCOVERY MODEL, NOT OF THE LANGUAGE OR THE AGENT'S DILIGENCE:**

| Runner | Discovery | A newly added test file is |
|---|---|---|
| `cargo test --all --features test-fakes` | auto-discovers every `#[test]` in the workspace | run automatically |
| `dotnet test <project>` | auto-discovers inside THAT project | run automatically **within that project only** |
| `Invoke-Pester @('a','b',…)` | an EXPLICIT list in the justfile | **never run LOCALLY** — but see the CI-sweep correction below |
| `pytest <explicit files>` | an EXPLICIT list in the justfile | **silently never run, anywhere** |

Every orphan this repo has had came from the bottom two rows. Rust has never had one and structurally
cannot.

🔴 **CORRECTION, 2026-09-05, and it NARROWS this item — the first version of this section overstated the
Pester risk.** `.github/workflows/ci-scripts.yml:211` runs `Invoke-Pester scripts/tests` — a **DIRECTORY
SWEEP, not a list.** So a newly-added Pester suite that nobody registers in the justfile **does still run
in CI**; what it escapes is the LOCAL `test-scripts-fast` / `-slow` gates. That is drift, not silence, and
`scripts/tests/test-suite-registration.Tests.ps1` already fails on it.

**The genuinely uncovered case was pytest: NO workflow ran it at all** — measured the same day with
`grep -rl "pytest\|uv run" .github/workflows/`, which returned nothing. Surfaced by the owner's second
`TODO.md` report and verified at the cited line. ✅ **CLOSED the same day** — see failure shape 1 above.

**So of the three failure shapes, ONE remains open: shape 2, the dotnet half**, where
`just dotnet::test` still runs one project while CI runs two. **That is now the whole of this item's live
surface**, plus the two proposals below for preventing the class from recurring.

**THREE DISTINCT FAILURE SHAPES, MEASURED 2026-09-05 — the owner's sentence describes only the first:**

1. **A test file reaching no runner at all.** 8 Python test files + 1 helper under
   `clavity-classic/agy-mcp-bridge/` had no justfile recipe: they existed, passed by hand, and no gate
   executed them. Reachability closed by the `classic::pytest` recipe (`fc85437`).
   ✅ **AND THE CI HALF IS NOW CLOSED TOO — the owner ruled to fix it 2026-09-05.** `ci-classic.yml` gained
   a `Test (Python bridge, 24)` step, and `clavity-classic/justfile`'s `test:` gained `&& pytest` so the
   local gate mirrors it rather than falling behind — which line 2 of that file requires once CI runs them.
   ⚠ **VERIFIED ON BOTH MATRIX ARMS FIRST**, because these had only ever run on one Windows box and four of
   the seven files touch platform-specific things: Windows 24 passed, **Linux 24 passed in 82s under WSL**.
   Wiring an unverified suite into CI reddens `main` on the first push instead of catching a defect.
2. **The local runner is strictly WEAKER than CI in the same repo half.** `clavity-dotnet/justfile:13-14`
   runs `dotnet test tests/Clavity.Ls.Tests` and nothing else, while `.github/workflows/ci-dotnet.yml:26`
   **and** `:32` run `Clavity.Ls.Tests` AND `Clavity.Integration.Tests`. **`just dotnet::test` returns
   green over a smaller set than CI enforces** — the inverse of the usual risk, so a local gate cannot be
   trusted as a CI predictor.
3. **Prose asserting coverage the commands do not provide — this is what made 1 and 2 invisible.**
   `clavity-dotnet/justfile:12` reads `# Unit + integration tests (…)` above a recipe running ONE project.
   The owner's own `TODO.md` states *"All `.cs` test files under `clavity-dotnet/tests/` are reached by the
   `dotnet::test` recipe … which MSBuild resolves across all test projects under `tests/`"* — `dotnet test`
   on one project directory does not resolve siblings. **By this ROADMAP's own severity table both are
   rule-4 False Safety Promises**, and fixing them is the cheapest item here.

   🔴 **AND IT RECURRED, WHICH IS THE REAL FINDING.** A SECOND `TODO.md` report dated the same day restated
   the identical false reassurance in new wording — *".NET unit + integration | `dotnet::test` | `dotnet
   test` across both projects"* — after the first had been corrected. It also listed **"(2 projects)" when
   three exist on disk**, omitting `Clavity.Live.Acceptance` entirely rather than recording it as the
   deliberate exclusion it is, and split the Pester suites **27/30 where the measured split is 26/31**
   (total 57 correct). **Two independent audits of the same area produced the same wrong conclusion in the
   REASSURING direction.** That is a property of the area, not of one author: `dotnet::test`'s recipe
   comment invites exactly this reading. **Fix the comment first — an audit that clears something is
   exactly as checkable as one that flags it, and this one has now been wrong twice.**

**TWO CONSTRAINTS ANY PROPOSAL MUST SATISFY — these are deliberate, not oversights:**

- **A legitimately unregistered suite exists.** `clavity-dotnet/tests/Clavity.Live.Acceptance/` is in no
  runner and no workflow ON PURPOSE — it drives a live agy, self-gates with `Skip`, and
  `clavity-dotnet/CONTRIBUTING.md:29` documents it as a manual runbook. A rule requiring every test
  artifact to appear in a runner flags it. **In this repo a noisy gate is not neutral** —
  `scripts/tests/test-suite-registration.Tests.ps1`'s header records a text guard already defeated by
  someone commenting a suite out.
- **A globbing runner ALREADY EXISTS AND NOBODY RUNS IT.** `just test-scripts` globs `scripts/tests`;
  the gates people actually run are `test-scripts-fast` / `test-scripts-slow`, which are explicit lists.
  `scripts/tests/_partition.md` records the split as a MEASURED judgement, and the fast half is
  cap-adjacent. **A glob cannot know a suite takes ~108 seconds.** Globbing has been tried here and lost
  to that constraint — any proposal that reduces to "just glob it" must say how it encodes the partition.

**AN EXISTING GATE ALREADY SOLVES THIS FOR ONE DIRECTORY.**
`scripts/tests/test-suite-registration.Tests.ps1` pins that every suite in `scripts/tests/` appears in
exactly one half. Its own header states the limit and hands the decision here: *"THE SCOPE IS
`scripts/tests/` ONLY. A suite anywhere else in the repository is invisible to this guard, and a review
has already found one running in no gate at all… Widening the scope is a decision about other products'
suites, not a fold."*

#### The two proposals, recorded side by side

**THE AGY PEER'S (AGY-FIRST consult, 2026-09-05) — directory-based partitioning.** Reorganise test files
into routing directories (`scripts/tests/fast/`, `slow/`, `tests/manual/` for the exempt Live.Acceptance);
runners glob those directories; a gate fails if a test file exists outside an authorised one, oracled by
`git ls-files` against the naming conventions. Its argument: *"the filesystem IS the manifest"*, so a test
on disk but not in a runner becomes structurally impossible while the batching judgement survives as
directory membership. It rejected a central `tests.json` manifest as bookkeeping friction requiring custom
parsers. **It named its own worst failure:** shared helpers and fixtures (this repo has
`real_test_client.py`) get flagged unless path-exclusions are added, *"which slowly reintroduces the very
whitelist fragility we are trying to escape"*, plus fragmented files and disrupted `git blame` from the
move. A suite that grows from fast to slow needs a FILE MOVE rather than a list edit.

**THE DRIVER'S — three steps, cheapest first, no file moves.** (a) Fix the two false prose claims in 3
above. (b) **Adopt the peer's own third answer, below.** (c) Widen `test-suite-registration.Tests.ps1`
past `scripts/tests/` with an exceptions file carrying a REASON per entry — reusing code whose header
documents several rounds of comment-stripping fixes, and turning Live.Acceptance into a named exemption
rather than a false positive. Argument against the peer's: directory partitioning pays its full cost up
front across 56 suites to solve what a census gate solves without moving anything, and *"the filesystem is
the manifest"* is not quite true while the gate must still know `tests/manual/` is exempt — an allow-list
spelled as a path.

🔴 **THE PEER'S THIRD ANSWER IS THE BEST IDEA IN THE CONSULT AND THE DRIVER HAD NOT NAMED IT: MAKE CI A
DUMB EXECUTOR OF THE `justfile`.** Today `ci-dotnet.yml` and `ci-classic.yml` declare their own
`dotnet test` / `cargo test` commands. Gut them to invoke a `just` recipe and **local/CI divergence becomes
structurally impossible** rather than merely repaired — it strips CI of the ability to define its own
execution path, which is what produced failure shape 2. Both proposals are compatible with it.

**THE PEER ALSO REJECTED THE FRAMING, and the rejection is worth keeping:** *"'Orphaned tests' implies the
tests themselves are the defect. The real problem is **fragmented, hand-maintained execution ledgers**"* —
the justfile lists, the CI YAMLs and the prose are parallel accounting books that do not agree, and the
local/CI gap is *"the inevitable structural consequence of letting CI and local tools define their own
separate lists"*. **Scope any implementation against that framing, not against "add the test to the
runner".**


**Closure, final sweep 2026-10-08 (the small closure; owner ruling "§36 small closure").** Re-measured: (a) shape 1 (the Python bridge's tests) is closed - `just classic::pytest` is run by `.github/workflows/ci-classic.yml` (the step added 2026-09-05). (b) Shape 2 is closed: `clavity-dotnet/justfile` `test` now runs BOTH `tests/Clavity.Ls.Tests` and `tests/Clavity.Integration.Tests`, exactly what `ci-dotnet.yml` ran (measured: `just dotnet::test` Passed 433 + 151, exit 0); the comment above the recipe no longer overstates it; and (owner ruling 2026-10-09) `ci-dotnet.yml` now INSTALLS `just` (choco, retried, `just --version` as the oracle - the first `just` in any workflow) and runs `just test`, so CI cannot define a different test list again. That CI change is the one Branch T change only a pushed run can verify; if the install step fails there, the fallback is a Pester row asserting the justfile and the workflow name the same projects. (c) `clavity-dotnet/tests/Clavity.Live.Acceptance` stays a NAMED exemption - it needs a live agy peer and is owner-run only. (d) Three Python files under `clavity-classic/agy-mcp-bridge/` collect ZERO tests - `test_client.py`, `test_isolation.py`, `tests/test_hooked_commit.py` (measured 2026-10-09: `uv run pytest --collect-only -q <file>` prints `no tests collected`); they are not orphaned tests, they are scripts or helpers with a test-shaped name. (e) The three `test-scripts*` recipes decision: `test-scripts-fast` / `-slow` stay explicit lists (the partition is measured, `scripts/tests/_partition.md`), `test-scripts` stays the glob over `scripts/tests`; `test-suite-registration.Tests.ps1` is the census gate that keeps the lists honest. The full redesign (directory partitioning, a census gate for every runner, CI as a dumb executor of the justfile) is NOT built - see the `§36` bullet under "Non-goals / accepted limitations".

---

### §37 — git-cliff: DECIDED, NOT ADOPTING — the release engine already models a topology git-cliff cannot

**Status:** CLOSED-BY-RULING 2026-09-05 - closed by ruling, see Non-goals / accepted limitations
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **RULED 2026-09-05 (owner asked; driver and agy peer independently agreed)**

**Not backlog work. A decision record, kept because it carries a CHECKABLE condition that would reverse
it** — so a future session re-asking this question can settle it by measurement instead of re-deriving it.

**The question, owner-raised while scoping §36:** if we are touching CI anyway, should we also adopt
git-cliff for changelog generation?

**THE PRECONDITION IS MET, WHICH IS WHY THIS NEEDED A REAL ANSWER.** Conventional-commit conformance on
the last 60 commits is **60 of 60**, so git-cliff would parse this history cleanly. The answer is not "our
commits are too messy for it".

**WHY NOT, AND THE FIRST REASON IS THE PEER'S — verified rather than taken on trust.** The existing engine
models a versioning topology git-cliff has no concept of:

- **`SharedPaths` fan-out**, `scripts/lib/release-lib.ps1:41-49`. One commit touching
  `installer/_shared/register-plugin.ps1` or `claude-running.iss` correctly bumps **FIVE** independent
  members. git-cliff attributes by path or tag; it cannot express "this shared asset ships into these five
  members, therefore bump all five".
- **A default-deny path taxonomy** — member-owned / shared-shipping / dev-only, where an UNCLASSIFIED path
  **fails the release loudly** (`release-lib.ps1:26-29`), plus `Assert-SharedMapHealthy` re-deriving the
  map from the members' own installer sources and failing on disagreement.
- **ghidrust's dual channel** — two channels sharing ONE changelog, with a recorded fix at
  `release-lib.ps1:345-346` that the H1 must use the member KEY, because a channel-specific title is
  permanently wrong for the other channel.

**THE SECOND REASON IS THAT THIS IS A REWRITE, NOT AN ADDITION.** The changelog is ALREADY generated from
parsed conventional commits — `scripts/compute-release.ps1:61` computes `Notes=(Group-Notes $conv)` and
derives the **semver bump level** from the same parse. Two suites pin it (`release-lib.Tests.ps1`,
`compute-release.Tests.ps1`). Adopting git-cliff means discarding tested, roster-aware code **with no named
failure to point at**, and re-creating the path-routing above in a config language.

**WHAT GIT-CLIFF WOULD GENUINELY IMPROVE, stated so this record is not one-sided:** entries render as
`- feat(hooks): …` *underneath* a `### Features` heading, so the type prefix is redundant. git-cliff strips
it. **That is a one-line change to `Update-Changelog` if it ever matters — not a reason to switch tools.**

🔴 **THE CHECKABLE FLIP CONDITION (the peer's, and it is a good one): if the repository ever collapses to
exactly ONE `CHANGELOG.md` at the root**, the shared-path attribution becomes dead code and git-cliff
becomes the correct drop-in. Measure with `git ls-files '*CHANGELOG*'` — **six today.**

⚠ **THE PEER ALSO REJECTED THE FRAMING, and neither tool fixes what it named.** *"The real question is:
should our release notes be generated from our commit subjects at all?"* — a commit subject serves a diff
reviewer, a changelog entry serves a user, and automating one from the other forces a compromise. The
evidence is in the shipped output: `clavity-dotnet/CHANGELOG.md` carries
`- feat(hooks): discipline-reaching recorder - and the 20,9s budget blowout it hid`, which is a reviewer's
sentence in a user's document. Subject lengths, last 30 commits: **min 56, median 85, max 111.**
**Switching generators would render the same subjects.** Recorded as an open question about the WRITING
convention, deliberately NOT actioned here.

### §38 — The `.gitignore` prose describes a per-file read-before-publish control for plans that does not run

**Status:** SHIPPED 2026-09-29 - merged to main in `d0737382`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-05 from the anomalies conveyor, not yet planned** · ✅ **RULED by the owner [sweep-step0 2026-09-29]: keep publishing specs and plans; the `.gitignore` prose is reworded to describe that practice (ROADMAP sweep step 0)**

**The False Safety Promise shape:** prose asserting a review control that is not the control in operation.
`.gitignore:38-39` reads *"same DEFAULT-DENY opt-IN discipline as specs above: re-admit the plans/
directory, exclude its contents, **then negate each public-safe plan file by name after reading it**."*

**MEASURED 2026-09-05, with a mechanical oracle rather than a reading:**

| the claim | the measurement |
|---|---|
| a named negation per published plan | **2** — `.gitignore:42-43`, both dated 2026-07-22 |
| — | **41** tracked files under `docs/superpowers/plans/` |
| specs carry the same shape one level up | **3** named negations (`:35-37`) against **36** tracked specs |
| files reaching this PUBLIC repo past the stated control | **72** of the 77 |

That last row is not an estimate. `git check-ignore --no-index -q` over every tracked plan and spec
returns 72 files that the ignore rules **would exclude** — they are in the repository only because
something force-added them, not because the opt-IN was ever exercised. **The §27 spec this phase is
built on is one of the 72.**

🔴 **WHY THE DRIFT IS INVISIBLE, which is the interesting half.** `git check-ignore` **without**
`--no-index` reports a TRACKED file as NOT ignored, because tracking wins. So the ignore rules and the
tracked set can disagree indefinitely and every ordinary invocation says the tree is fine. Seeing it
requires comparing two counts nothing compares — named negations against tracked files — and the
`--no-index` flag that makes the comparison possible is exactly the flag a casual check omits.

**Why this is more than tidiness.** The repo is public, and the control the comment names is the only
stated gate between an agent-authored plan — which routinely carries absolute user paths, machine
names, and internal reasoning — and publication. For 72 files that gate did not run. Nothing found is
alleged here; the finding is that nothing *looked*.

**Three fixes, and they point in different directions — an OWNER FORK, not a driver call:**

- **(a) Make the comment true.** Negate each tracked plan and spec by name. Restores the stated control
  and makes every future publish one deliberate line. Costs ~77 negation lines and a standing rule that
  `git add -f` is forbidden here.
- **(b) Make the comment honest.** Rewrite it to describe force-add as the real mechanism. Cheapest, and
  it removes the False Safety Promise — but it removes the promise by abandoning the control, so the
  read step then exists nowhere.
- **(c) Keep force-add, add the detector.** A checker that fails when a tracked file under
  `docs/superpowers/` has no named negation, i.e. mechanises the very count comparison that nothing does
  today. This is the option that converts prose into a gate, which is this repository's own stated
  preference — *a rule with no implementation is worse than no rule*.

**Blast radius:** `.gitignore`, plus (under (c)) one new checker script, its Pester suite, its
`_partition.md` row and its `justfile`/CI registration. **No plugin pair, no installer payload** — class 1.

---

### §39 — The marker path is built from `$discipline` on both sides, and nothing pins that they agree

**Status:** SHIPPED 2026-09-30 - merged to main in `cda6a6f4`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-12 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-09-30 on sweep Branch 2 (`cda6a6f4`) - one shared builder, agy-marker-lib.sh, used by the writer and all three readers; no test, by owner ruling**

The writer builds `rel=".clavity/agy-marks/$discipline.head"` (`clavity-dotnet/plugin/hooks/agy-mark.sh:337`)
and the reader builds `marker="$cwd_path/.clavity/agy-marks/$discipline.head"`
(`clavity-dotnet/plugin/hooks/agy-seam-inject.sh:124`). The invariant is that both derive the filename from
the SAME string, unmodified. **Nothing asserts it** — re-measured 2026-09-12, no row in
`scripts/tests/agy-mark.Tests.ps1` names the case of a discipline.

**The underlying defect was REJECTED by the section 27 capstone, by measurement** — a mis-cased marker lands
where no reader looks, so the behaviour is settled. What is unguarded is the invariant itself, against a
future one-sided refactor (a writer that lowercases, a reader that does not).

⚠️ **PLATFORM-DEPENDENT, and this is why it stayed small.** On Windows the filesystem is case-insensitive, so
`Agy-Capstone.head` and `agy-capstone.head` ARE the same file and the defect cannot occur. It can occur only
where the audit already says a second platform lives — WSL and Linux
(`reference-wsl-second-platform`, and CI runs there). **Measure the filesystem's case behaviour before
writing any test here**, or the row passes on the dev box for a reason unrelated to what it claims.

**Blast radius:** one test row. No source change, no plugin pair, no installer payload — class 1.

---

### §40 — The ledger endpoint's 7-character lower bound has no boundary row on either side

**Status:** SHIPPED 2026-09-30 - merged to main in `e23d81ee`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-12 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-09-30 on sweep Branch 2 (`e23d81ee`) - rows on both sides of the 7-character edge, each killed by its mutant**

`clavity-dotnet/plugin/hooks/agy-ledger-lib.sh:106-111` builds the match alternation from **every prefix of
the query from 7 characters to its full length**, and `:126` requires the row's token to be one of them. Seven
is therefore the shortest abbreviation a ledger row may carry and still authenticate a sha.

**Nothing tests that boundary.** Re-measured 2026-09-12: `scripts/tests/agy-ledger-lib.Tests.ps1` carries many
range SHAPES (`<<SHORT>>..b`, `a^..<<SHORT>>`, bracketed and backticked forms) but no row on either side of the
7-character edge — no 6-character token that must be REFUSED, no 7-character token that must be ACCEPTED.

**This replaces a conveyor entry that named a construct which no longer exists.** That entry cited
`length(tok) >= 16` at `agy-ledger-lib.sh:282`; the endpoint logic was rewritten to the prefix alternation
above, so the bound it described is gone while the CLASS of gap — an unpinned endpoint bound — survived the
rewrite. Recorded here rather than silently dropped, because the rewrite is exactly when such a row is lost.

**Blast radius:** two test rows. No source change — class 1.

---

### §41 — The shield's PREPEND fallback is a non-atomic read-modify-write

**Status:** CLOSED-BY-RULING 2026-09-08 - closed by ruling, see Non-goals / accepted limitations
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **CLOSED BY RULING 2026-10-08 (owner, final sweep `docs/superpowers/specs/2026-10-08-final-sweep-sequence-design.md`) - accepted limitation; the 2026-09-08 deferral becomes final for the reasons recorded below (no portable lock; a contrived four-condition edge; a fix would be unfalsifiable without a failing control) (Non-goals)** — was: ▶ **PROMOTED 2026-09-12, OWNER-RULED 2026-09-08 to defer the fix** · ▶ **OWNER ACTION [sweep-step0 2026-09-29]: deferral re-confirmed - no portable lock; a fix must arrive with a failing control**

`clavity-dotnet/plugin/hooks/agy-shield-lib.sh:221-222` writes `*` to a temp file, `cat`s the existing shield
in after it, then `mv`s the temp over the original. A human edit landing between the read and the rename is
lost silently.

**RAISED by AGY-CAPSTONE round 2b and VERIFIED BY READING, not by racing it** — no deterministic race was
constructed, and none is claimed. All four conditions must hold: the shield must BEGIN WITH A NEGATION (only
then is the prepend branch taken at all, `:196-198`), a human or tool must edit it, inside a sub-millisecond
window, concurrently with a hook run.

🔴 **THE OWNER RULED DEFER, and the reason is the durable part:** there is no portable locking primitive here —
`flock` is absent on Git Bash and macOS — so a fix would be invented machinery on a contrived edge, which is
the pattern that carried its own defect four rounds running in this same file. **A fix must arrive with a
failing control that demonstrates the loss**, or it is unfalsifiable by construction.

**Blast radius:** one hook in the shipped plugin pair (dotnet + classic must stay byte-identical) — class 2.

---

### §42 — A repository root that IS a drive root trims to a bare `C:`, which resolves to that drive's CURRENT directory

**Status:** SHIPPED 2026-09-30 - merged to main in `3d568033`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-12 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-09-30 on sweep Branch 1 (`3d568033`, comment `d8e5ffdd`) - ConvertTo-GateRepoRoot keeps a drive root's separator; the trims sat at `:163`/`:278`/`:506` at `e22c7f66`, not the `:164`/`:229`/`:457` cited below**

`scripts/check-injected-context.ps1` strips a trailing separator with `-replace '[\\/]+$', ''` at **three**
sites (`:164`, `:229`, `:457`, re-measured 2026-09-12). Given `-RepoRoot C:\` that yields the bare `C:`, and
PowerShell resolves a bare drive letter to that drive's **current directory**, not its root.

**MEASURED** (AGY-CAPSTONE round 1a over section 28, peer finding confirmed by the driver): with the working
directory at `C:\Windows\System32`, `Get-ChildItem 'C:'` lists System32 while `Get-ChildItem 'C:\'` lists the
root. The gate would then walk the wrong tree and report violations — or silence — for a directory nobody asked
about.

**PRE-EXISTING, and deliberately untouched by section 28**, which migrated the SUBTRACTION sites to the shared
path helper and left these three trims alone because one of them feeds a module-scope cache key. Reachable
only when the repository root is itself a drive root, which no checkout here is.

**Blast radius:** one gate script and its suite (`scripts/tests/check-injected-context.Tests.ps1`, 154 rows).
No plugin pair, no installer payload — class 1.

---

### §43 — The injected-context gate false-flags a deliberately-negative prose mention of a non-existent doc

**Status:** SHIPPED 2026-09-14 - merged to main in `75297b4e`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-14** (reworded the `adversarial-panel-review/SKILL.md:437` prose to drop the `docs/agy-panel-ledger.md` path token — "no such per-discipline ledger file exists for it" — in both driver plugins; gate now exits 0)

`scripts/check-injected-context.ps1`'s reference resolver reports `docs/agy-panel-ledger.md` as `unclassified`
(3 violations, so `ci-injected-context` is RED on `main`). The reference is in
`clavity-{dotnet,classic}/plugin/skills/adversarial-panel-review/SKILL.md:437`, whose prose *says the file does
not exist* — "`agy-mark.sh` needs no ledger for `agy-panel` (there is no `docs/agy-panel-ledger.md`)". The gate
cannot tell a deliberately-negative mention from a broken link.

**MEASURED 2026-09-14** (ghidrust-retirement CI check): the gate exits 1 with 3 `unclassified: docs/agy-panel-ledger.md`
violations on committed HEAD `d3ea8ce`, and it has been RED on `main` at least since `be6facd` — a SLOW-suite /
non-pre-push CI gate, so it went red unnoticed. PRE-EXISTING from §15; unrelated to ghidrust.

**Fix options:** add a targeted entry to `scripts/injected-context-exemptions.json`, OR rephrase the SKILL.md
prose so the path is not token-shaped (both driver copies, byte-identical — needs `writing-skills` + a
`seed-sync-check`). **Blast radius:** one gate + the `adversarial-panel-review` skill pair.

---

### §44 — A hook builds its stderr payload in a non-`msg`-prefixed variable, invisible to the injected-context budget/hygiene invariants

**Status:** SHIPPED 2026-09-14 - merged to main in `75297b4e`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-14** (renamed the hook's static jq-absent fallback message `_nm` → `msg_jq_missing` in both plugins so `Get-HookMessages` extracts it; the PRIMARY message is runtime-assembled from the seam list — no static literal, out of static scope by construction, self-bounded by LINECAP. corpus test 155/0)

`scripts/tests/check-injected-context.Tests.ps1`'s corpus test (`~:1345`, "extracts at least one message from
every corpus hook that actually emits one") fails because `clavity-{dotnet,classic}/plugin/hooks/agy-consult-recovery.sh`
builds its emitted message in a variable that `Get-HookMessages` (which binds only `msg[A-Za-z0-9_]*`) cannot
see, so that hook's payload escapes the budget and tag-hygiene invariants.

**MEASURED 2026-09-14** via the full `ci-scripts` Pester suite: the miss string is exactly the two
`agy-consult-recovery.sh` copies. PRE-EXISTING from §15 (RED since `be6facd`); unrelated to ghidrust.

**Fix options:** rename the hook's payload variable to a `msg*` name (both plugins, keep byte-identical), OR
widen `Get-HookMessages`' binding regex. **Blast radius:** one hook pair + the gate's test helper.

---

### §45 — A test asserts a git commit count that a shallow CI checkout truncates, so it fails only in CI

**Status:** SHIPPED 2026-09-14 - merged to main in `75297b4e`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-14** (the ORIGINAL fetch-depth hypothesis was WRONG — the test builds its own temp repo, so main-checkout depth is irrelevant; the real cause is `_age_of` degrading to empty in CI, which is UNREPRODUCIBLE locally and ALLOWED by the hook's "degrade, never drop" contract. Fixed the TEST to pin that contract: age must NEVER be wall-clock (the §15 regression, non-vacuous), and WHEN present it is a commit count. 37/0)

`scripts/tests/agy-consult-recovery.Tests.ps1`'s "age is reported in COMMITS, not wall-clock" test asserts a
seam age measured with `git rev-list --count`. In `ci-scripts` the checkout is shallow, so the count is
truncated and the test fails; it PASSES 37/0 locally on a full clone. This is a false failure of the CI
environment, not a code defect.

**MEASURED 2026-09-14:** local run 37/0 green; the same test red in the `ci-scripts` run for `d3ea8ce` (and
`be6facd`). PRE-EXISTING from §15; unrelated to ghidrust.

**Fix options:** add `fetch-depth: 0` to the `ci-scripts.yml` checkout (verify no other suite depends on a
shallow clone), OR make the test tolerate a shallow clone (assert relative to the available history). **Blast
radius:** one CI workflow + one test.

---

### §46 — The user-facing-docs checker cannot exclude the top-level `archive/`, so it warns forever

**Status:** SHIPPED 2026-09-23 - merged to main in `c896be51`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-09-23** (promoted from anomaly triage the same day, then fixed with its guard mutation)

`scripts/check-user-facing-docs.ps1:22` excludes frozen historical docs with the pattern
`(?i)(^|/)docs/archive/`. That REQUIRES a `docs/` prefix, so it matches `docs/archive/**` and a member's
`<member>/docs/archive/**`, but never the repository's TOP-LEVEL `archive/` directory.

MEASURED 2026-09-23: `archive/inno-installers/README.md` is tracked, and the checker emits
`! tracked doc 'archive/inno-installers/README.md' looks user-facing but is absent from
docs/user-facing-docs.txt` on every run while still exiting 0.

Why it is worth tracking rather than tolerating: the warning is permanent and unactionable, and a gate
that always prints the same complaint trains its maintainers to skim past its output. That is the same
alarm-fatigue failure the repo has paid for before, and it costs nothing until the run that carries a
REAL warning nobody reads.

It was deliberately NOT fixed at triage, because widening a guard makes it check LESS and this repo's
guard law requires mutating any guard you widen. It was fixed the same day WITH that mutation, in three
places that must agree or they drift:

- `docs/docs-spec.md` gains an `archive/**` do-not-touch bullet. The checker's patterns only MIRROR that
  list by convention and nothing pins the two together, so changing one alone is how they diverge.
- `scripts/check-user-facing-docs.ps1` gains `'(?i)^archive/'`, ROOT-ANCHORED rather than a looser bare
  `archive/` at any depth, which would also silence a genuinely user-facing doc under a future
  `<member>/archive/`.
- `scripts/tests/check-user-facing-docs.Tests.ps1` gains BOTH halves: the positive
  (`archive/inno-installers/README.md` IS do-not-touch) and the NEGATIVE control
  (`clavity-dotnet/archive/README.md` is NOT). The negative is the point of the row - it pins the
  root-anchoring, not merely the exclusion.

MEASURED after the fix: the permanent warning is gone and the checker reports
`user-facing docs ok (27 listed; all exist; none do-not-touch)`. Suite 15/0. The new pattern's blast radius
is exactly ONE tracked file, `archive/inno-installers/README.md`. GUARD MUTATION: deleting the exclusion
reddens exactly the row that asserts it, so the row is not vacuous; and the pre-existing row that warns on
an unlisted user-facing doc still passes, so widening did not blind the guard.

The first mutation attempt SKIPPED with `ANCHOR COUNT=0` because the harness assumed CRLF while that file
is LF. It reported the skip rather than passing silently, which is the only reason the gap was noticed - a
mutation harness that cannot fail loudly proves nothing.

---

### §47 — The docs-audit findings view keeps sections for docs that left the roster

**Status:** SHIPPED 2026-09-30 - merged to main in `c368d703`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-29 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-09-30 on sweep Branch 1 (`c368d703`) - the view filters to the FULL roster at render time; the store is not pruned (`-Only` runs)**

`scripts/docs-audit.ps1` rebuilds `docs/docs-audit-findings.md` per doc but never drops a section whose doc
is no longer in `docs/user-facing-docs.txt`. MEASURED 2026-09-23 and re-measured at triage 2026-09-29: the
view still carries CLEAN sections for `ghidrust/README.md`, `ghidrust/CONTRIBUTING.md` and
`ghidrust/plugin/README.md` (`docs/docs-audit-findings.md:130-140`), while `git ls-files ghidrust` returns 0
files - ghidrust was retired 2026-09-14.

Why track it: a reader who trusts a CLEAN row without diffing it against the roster is reading a verdict
about a deleted file. The view reports more than it checked.

**Blast radius:** one maintainer script and its generated view. No plugin pair, no installer payload.

---

### §48 — The suite-registration test blames a missing file for an untracked one

**Status:** SHIPPED 2026-09-30 - merged to main in `c3199214`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-29 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-09-30 on sweep Branch 1 (`c3199214`) - untracked-on-disk and missing are two named causes**

`scripts/tests/test-suite-registration.Tests.ps1`'s row `names no suite that is missing from disk` (`:131`)
builds its on-disk set from `git ls-files`, i.e. TRACKED files only. A suite that is registered in the
justfile and present on disk but not yet committed is reported as a file that does not exist.

MEASURED 2026-09-29 (AiSaveDev shipping, Task 5): a subagent ran the fast gate before committing its new
suite and got "missing from disk" for a file that was there. The gate's verdict (red) was right - an
untracked suite does not ship - but the row's name and `-Because` text send the reader to the wrong cause.

**Blast radius:** one test row's wording or its file-set source. Fast half only.

---

### §49 — No gate catches control characters in a member doc, or git reclassifying it as binary

**Status:** SHIPPED 2026-09-30 - merged to main in `cfae70f9`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-29 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-09-30 on sweep Branch 1 (`cfae70f9`, inventory `be08601c`) - new gate `scripts/check-control-bytes.ps1` over tracked *.md, in pre-push and CI**

MEASURED 2026-09-29 (AiSaveDev shipping, Task 7): an edit wrote `%LOCALAPPDATA%\review-relay\aisavedev`
into `review-relay/README.md` with `\r` and `\a` escape-interpreted into a CR and a BEL mid-line. git then
classified the README as BINARY (`git ls-files --eol`: `i/-text`), and the whole pre-push set passed it
12/12, including `member-docs` and `user-facing-docs`. Re-measured at triage: neither
`scripts/check-member-docs.ps1` nor `scripts/check-user-facing-docs.ps1` mentions control characters or a
binary classification.

The driver caught it by eye (fixed in `ec6ab25d`). The failure mode is general: any tool that interprets
backslash escapes can corrupt a Windows path inside inserted text, and a binary README renders as nothing
on GitHub.

**Two more live instances, found and repaired 2026-09-29 (ROADMAP sweep step 0),** by a byte scan of every
tracked `*.md`: `docs/agy-test-audit-ledger.md:43` held a NUL where `\u0000` was written (committed
`c22698cb`; git classified the ledger BINARY), and `docs/superpowers/plans/2026-09-02-phase-1-review-record.md:46`
held a backspace where `\b` was written (committed `a8ec0281`; git still said text, so only a byte scan sees
it). The gate must therefore scan BYTES, not rely on git's text/binary classification, and must fail on both
pre-repair blobs: `git show b0e03801:<path>`.

**Blast radius:** a new check in a docs gate plus its test rows (positive AND a distractor: a doc that
legitimately contains a tab must pass). Shared, not a plugin pair.

---

### §50 — A fast-suite test rewrites a tracked fixture in place

**Status:** SHIPPED 2026-09-30 - merged to main in `83ad29b7`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-29 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-09-30 on sweep Branch 1 (`83ad29b7`) - the fixture now lives in `$TestDrive`; the tracked copy is deleted**

`scripts/tests/generate-scoped-manifest.Tests.ps1` writes to the tracked
`scripts/tests/fixtures/members-pluginName.json` instead of a `$TestDrive` copy. Re-measured at triage
2026-09-29: one run of that suite (2/2 passed) moved the fixture's mtime and left its working copy
`w/mixed` line endings, while `git status` stays clean because the normalised content is unchanged.

Why track it: a test that mutates its own oracle can drift the fixture silently, and the mixed endings
surface later as a spurious diff or a CRLF warning on an unrelated commit.

**Blast radius:** one suite; copy the fixture into `$TestDrive` first.

---

### §51 — `agy-mark.sh head` writes a marker for a sha that does not exist

**Status:** SHIPPED 2026-09-30 - merged to main in `bf7f8970`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-29 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-09-30 on sweep Branch 2 (`bf7f8970`) - refuses where git can answer; no repository or no git means no check**

MEASURED 2026-09-29: while writing the AiSaveDev capstone marker the driver passed a mistyped full sha,
`c0c17cb0b1a4d0da0000000000000000`. `agy-mark.sh head` accepted and wrote it: the ledger precondition
matched the ledger's short `c0c17cb0`, and nothing checked that the value resolves to a commit
(`git cat-file -e <sha>^{commit}`). Corrected by re-running with the real sha.

Why track it: the marker is what the auto-fire hooks compare with HEAD, so a nonexistent sha silently
re-arms the gate. A guard that validates the ledger but not
the value it guards certifies a string.

**Blast radius:** `plugin/hooks/agy-mark.sh` in BOTH driver plugins (mirror to classic), plus a failing
control and a guard mutation per the guard law.

**Earlier record, merged 2026-09-29:** the same defect was first raised 2026-08-31 during an AGY-TEST-AUDIT
and kept as `docs/backlog/agy-mark-accepts-a-nonexistent-sha.md` (measured then: `head` wrote
`deadbeef...deadbeef` and exited 0). That stub also carries the design answer this section needs: ROADMAP §27
keeps `agy-mark.sh` git-optional - outside a repository the ledger gate answers `NO-LEDGER` - so the sha
check should follow the same shape, **no repository means no check**, not a refusal. And §27's ledger gate
does not close this: it proves the ledger records the sha, not that the sha names a commit.

---

### §52 — The agy-test-audit skill says write ambient HEAD; the marker gate refuses it

**Status:** SHIPPED 2026-09-30 - merged to main in `2ddcd50e`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-29 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-09-30 on sweep Branch 2 (`2ddcd50e`) - the skill writes the ledger row's range end; the capstone skill's command had the same defect and is fixed with it**

`agy-test-audit/SKILL.md`, section `## Debounce marker`, says the marker content is ambient `HEAD`. But the
same skill requires the ledger row to be committed BEFORE the marker, and `agy-mark.sh head` records a sha
only when it is the RIGHT-hand endpoint of a ledger row's range. The ledger commit cannot name itself.

MEASURED 2026-09-29: the marker for HEAD `e1ee49ec` (the ledger commit) was REFUSED `ABSENT`; the fold sha
`7400a279` was refused while it appeared only in the evidence prose, and accepted once it ended the row's
range. Earlier audits (e.g. the review-relay row ending at `25ffd467`) followed the same range-endpoint
convention, so the practice works and the SKILL text is what is wrong.

**Blast radius:** the SKILL.md text in BOTH driver plugins (load `writing-skills` first), and
`check-agy-discipline-skills.ps1` if it pins that wording.

---

### §53 — `clavity start` has no test: the pairing-doc wiring and the refusal are unguarded

**Status:** SHIPPED 2026-10-08 - merged to main in `17244343`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-10-08 (Branch 4 merged to local main `17244343`; capstone GREEN + test-audit at `7c891a3c`; NOT released, installs come from the release branch) - wiring half pinned by `a3b31e1c`; the refusal half was already pinned since Branch 18** — was: ▶ **NARROWED 2026-10-08 at Branch 4 start (owner ruling, agy agreed): the refusal half is pinned since Branch 18's `StartFlow` extraction (`StartFlowTests.A_pairing_doc_that_cannot_be_written_launches_nothing` and `Agy_whose_pairing_doc_cannot_be_written_runs_nothing`); the WIRING half (the materialised path must reach the launch as `AgyInstallDocPath`) has no assertion and is Branch 4 work** — was: PROMOTED 2026-09-29 from the anomalies conveyor (AGY-TEST-AUDIT G1+G2, owner-deferred)

The `start` branch of `clavity-dotnet/src/Clavity.Cli/Program.cs` is top-level statements, and no test in
the repository invokes it (grep, 2026-09-29). Two behaviours from the pairing-doc fix (`3f686749`) are
therefore unguarded:

- **Wiring:** start must pass `PairingDoc.Materialize`'s return value as `AgyInstallDocPath`. A regression
  that passes `null` makes the Launcher omit the `-i` prompt - the SILENT unpaired launch the fix removed -
  and every test stays green.
- **Refusal:** when `Materialize` throws an IOException / UnauthorizedAccessException /
  InvalidOperationException, start must print the message and `return 1` BEFORE any `Spawn`. Dropping the
  `return 1` launches a dead pairing, and every test stays green.

Why it was not closed at audit: it cannot be tested as written. `Environment.GetFolderPath(UserProfile)`
on Windows comes from the shell's known-folder API, not `USERPROFILE`, so a test cannot redirect it, and
start creates `~/.gemini/antigravity-cli/logs` before the refusal point. Closing it means extracting the
branch into a unit that returns the `LaunchPlan` (or the refusal) with injected paths - a source change,
so it needs an AGY-FIRST design consult (section 24) and then its own capstone and audit.

The rest of the change IS guarded: `PairingDocTests` (7 facts, each proven red under a logic mutant) and
the `-i` assertion in `LauncherTests`.

**Blast radius:** `Program.cs` start branch + a new test class. clavity-dotnet only; classic has no
pairing launcher.

---

### §54 — The injected-context gate resolves references against the working tree, so it passes locally on files CI cannot see

**Status:** SHIPPED 2026-09-30 - merged to main in `a996a1dd`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-29 from the anomalies conveyor, not yet planned** · ✅ **FIXED 2026-09-30 on sweep Branch 1 (`a996a1dd`, timing `1b9f819d`) - references resolve against the git INDEX at all four sites (`:562`, `:553`, `:852`, the index walk); `:553` was DEAD until a dot-prefix skip stopped swallowing `./`/`../`; the gate joined pre-push, glob-filtered, ~54s - and LEFT it the same day at the owner's anomaly triage (53,9-64,2s breaks `lefthook.yml`'s pre-push SECONDS-range rule; CI still runs it on every push)**

`scripts/check-injected-context.ps1:562` accepts a backticked, repo-prefixed reference when
`Test-Path (Join-Path $RepoRoot $Token)` finds it ON DISK. An untracked or gitignored file therefore
satisfies the `reference` invariant locally, while CI's clean checkout reports it `unclassified`.

MEASURED 2026-09-29: `review-relay/ROADMAP.md` (D2) backticked `AIBridgeWeb/...v0.13.md` (untracked) and a
spec under the gitignored `docs/superpowers/specs/`. The local gate said `OK`; a clean `git worktree` at
the same HEAD reported 2 violations and exit 1, exactly as CI did. `ci-injected-context` stayed RED on main
from `b841bf2b` to `47695160` without any local signal, because the gate is also not in `lefthook.yml`'s
pre-push set. Fixed for that file in `59a1468d`; the gate itself is unchanged.

**Fix outline:** resolve repo-prefixed tokens against git's view (tracked files, e.g. the index the
suffix matcher already builds, or `git cat-file -e HEAD:<path>`) instead of the filesystem. It is a guard
change, so it needs a failing control (an untracked file referenced from shipped text must now FAIL
locally) and a guard mutation, plus a decision on whether the gate joins pre-push (it runs in seconds).

**Blast radius:** one gate script and `scripts/tests/check-injected-context.Tests.ps1` (157 rows). Shared,
not a plugin pair.

---

### §55 — LsDiscovery's un-anchored log patterns read a timestamp fraction as the pid when the glog thread field is missing

**Status:** SHIPPED 2026-10-10 - LsDiscovery requires the full glog header immediately before the pid (`1d39dd86`, failing control first: the header-less line is refused) on branch sweep/branch-c-csharp-ls (merged `b9617a18`)
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-30 from the anomalies conveyor (capstone F1 at `8d00a56`, left open for an owner decision; AGY-TEST-AUDIT gap PP-1), owner-ruled low priority, not yet planned**

`clavity-dotnet/src/Clavity.Ls/LsDiscovery.cs:63-69` (`GrpcLine`, `HttpLine`) are deliberately NOT anchored
at `^`: agy 1.1.9 began prefixing these lines with pre-init logger noise, and an anchored pattern took the
channel down while agy was healthy. The comment at `:61-62` then promises that `\S+\]` "cannot span
whitespace, so a timestamp fragment can never satisfy it". That promise is FALSE for a line whose glog
thread-id field is absent: `I0731 11:43:49.288076 server.go:560] Language server listening ...` matches with
`pid=288076`, the timestamp's fractional seconds (MEASURED 2026-09-30; the control line with the field gave
`pid=30728`). A crafted line anywhere in the log can likewise supply any pid/port pair.

**Reachability:** real glog output always carries the thread id, so a live agy does not produce the bad
shape today; the exposure is a malformed or crafted log line, and a log-format change in a future agy.
**Accepted residual (capstone Branch C R1, 2026-10-09):** a crafted line that carries a FULL glog header still supplies
a pid/port pair, because the pattern stays prefix-tolerant by design (no `^`). The log is agy's own file under the
user's home; whoever can write it already owns the machine. Anchoring would re-break the 1.1.9 prefix case.

**Fix outline:** require the glog header shape `[IWEF]\d{4} \d\d:\d\d:\d\d\.\d+\s+` IMMEDIATELY before the
pid while keeping the prefix tolerance (no `^`), and correct the comment. It is a guard change: a failing
control first (the missing-field line must NOT match), the existing prefixed-noise rows must stay green,
and a logic mutant must redden the new row by name.

**Blast radius:** `LsDiscovery.cs` + `tests/Clavity.Ls.Tests/LsDiscoveryTests.cs`. clavity-dotnet only;
classic has no log-scraping discovery (grep for the listening message, 2026-09-30: no match).

---

### §56 — A roster doc that has never been audited is invisible to the docs-audit view, summary and SessionStart nudge

**Status:** SHIPPED 2026-10-09 - a never-audited roster doc renders as AUDIT-NEVER (the nudge counts it unchanged) and the summary has NeverAudited; on branch sweep/branch-t-format-and-gates (merged `241b3f31`)
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-30 from the anomalies conveyor (sweep Branch 1 capstone round 1, deferred there), not yet planned**

`scripts/docs-audit-lib.ps1` renders the view (`Render-FindingsView`, `:152`) and counts the summary
(`Get-FindingsSummary`, `:180`) from the findings STORE, filtered to the roster. A doc ADDED to
`docs/user-facing-docs.txt` but never audited has no store entry, so it appears in neither - and
`.claude/hooks/docs-audit-reminder.sh`, which reads the rendered view, never mentions it either. Nothing
surfaces "N roster docs have never been audited"; the new doc reads as if it had no findings.

**Fix outline:** `Get-FindingsSummary` gains a `NeverAudited` count (roster members with no store entry);
the end-of-run line and the rendered view name them (e.g. a `## <doc> — NEVER AUDITED` section, which the
nudge would then count with its existing `AUDIT-`-style header match, or a dedicated count).
*(superseded 2026-10-08: measured, a `NEVER AUDITED` header does NOT match the nudge's `^## .+ — AUDIT-`; the section is named `AUDIT-NEVER`, which does, so the hook needed no change.)* Tests: a
roster doc absent from the store is counted and rendered; a retired doc still is not (the §47 row).

**Blast radius:** `docs-audit-lib.ps1`, `docs-audit.ps1`, the nudge hook and their suites. Shared, not a
plugin pair.

---

### §57 — The test-audit reminder never runs on a PowerShell tool call, and its matcher is unpinned

**Status:** SHIPPED 2026-10-01 - merged to main in `5acaf41f`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-09-30 from the anomalies conveyor (sweep Branch 2 capstone round 4, Activation Auditor; owner-ruled DEFERRED at GREEN), not yet planned** · ▶ **SCHEDULED 2026-09-30: new sweep Branch 14, before Branch 8 (owner-approved after AGY-FIRST `.clavity/seams/branch3-forks-negotiate.md`)** · ▶ **57b FOLDED IN 2026-10-01 from the anomalies conveyor (owner ruling at triage)** · ✅ **FIXED 2026-10-01 on sweep Branch 14 (`5acaf41f`, 57b `13fcd695`) - the reminder runs on PowerShell calls under an exactly-pinned matcher in both plugins; the stamp suite launches Git Bash, and its three rejection rows assert exit 64 and the message**

`agy-test-audit-reminder.sh` is registered PostToolUse under `"matcher": "Bash|Write|Edit"`
(`plugin/hooks/hooks.json:32`, both plugins), while the consult guards use `Bash|PowerShell|mcp__.*agy_ask`.
A PowerShell-tool call therefore never runs it: the marker-gated AGY-TEST-AUDIT nudge is DELAYED to the next
Bash/Write/Edit call, not lost. `scripts/tests/plugin-hooks-registration.Tests.ps1` pins the matcher of nine
hooks but not this one, so a further narrowing would also pass green. (The captured entry said no test pins
ANY matcher; measured at triage, that half was wrong.)

**Fix outline:** add `PowerShell` to that matcher in both plugins' `hooks.json`; add a registration row
asserting `Get-OwningMatchers ... -Script 'agy-test-audit-reminder.sh'` returns exactly one matcher that
contains `PowerShell`, killed by a mutant that drops it. The hook itself reads no `tool_name`, so no hook
change is expected - verify that before planning.

**Blast radius:** both `hooks.json` files and the registration suite; a plugin pair, so a version bump,
capstone, test audit and reinstall. Its own branch, NOT folded into Branch 3: the sweep spec groups branches by the code they touch, "never to save capstones or reinstalls" (spec line 19), and no scheduled branch touches `hooks.json` or the registration suite.

**57b - `agy-mark-stamp.Tests.ps1` runs the hook with a bare `bash`** (captured 2026-09-30 on the Branch 15
gate run; owner ruled at triage 2026-10-01 to fold it into Branch 14, as a second hook-test-harness defect).
`Invoke-Stamp` (`scripts/tests/agy-mark-stamp.Tests.ps1:19`, every row but one) and the degraded-clock row
(`:167`, the OUTER `& bash -c`) resolve `bash` by PATH lookup. MEASURED 2026-10-01: from a plain pwsh,
`Get-Command bash -All` lists `C:\WINDOWS\system32\bash.exe` (WSL) first, then WindowsApps, then Git Bash; on
2026-09-30 a detached gate run measured all 8 `Invoke-Stamp` rows failing with exit 127. CI is green only because
its runner has no WSL. The suite never dot-sources `BashHookHelpers.ps1`, whose `Get-GitBashOrThrow` skips the
System32 shim. **Fix outline:** dot-source the helper in `BeforeAll` and call `& (Get-GitBashOrThrow)` at both
sites (the inner `bash` at `:167` runs under Git Bash's own PATH and needs no change); failing control first,
under a WSL-first PATH. Test-only, so it adds no bump of its own.

---

### §58 — The working tree's line endings diverge from the all-LF index, and every tool pays for it

**Status:** SHIPPED 2026-09-30 - merged to main in `5f266eb2`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **RAISED 2026-09-30 by the owner, SCHEDULED: new sweep Branch 15, before Branch 8; AGY-FIRST WAIVED by the owner (work solo), `skipped.log` 2026-09-30** · ✅ **FIXED 2026-09-30 on sweep Branch 15 (`5f266eb2`) - `* text=auto eol=lf` leads `.gitattributes` with three explicit exceptions (register-plugin.ps1 and *.cmd/*.bat CRLF, *.bin binary, aisavedev -text), five redundant pins and one dead rule dropped, `.editorconfig` added; the working tree now matches the index (683 LF, 2 intended CRLF); agy WAIVED by the owner for the whole branch**

**MEASURED 2026-09-30:** every text blob in the index is LF (`git ls-files --eol`: 421 `i/lf w/crlf`, 260
`i/lf w/lf`, 4 `i/lf w/mixed` - the four `CHANGELOG.md` files - and 8 `-text`; no `i/crlf` at all). The CRLF
is manufactured at checkout by `core.autocrlf=true`, set system-wide by Git for Windows (`C:/Program
Files/Git/etc/gitconfig`), not by this repository. Tools then write whichever ending they prefer, so an edit
by a script or an agent produces "LF will be replaced by CRLF" warnings, mixed files, and scripts that must
sniff the ending before appending. `.gitattributes` has grown 43 incident-by-incident rules (`*.sh` pinned
LF twice, the cheatsheet trio, the knowledge-store rules, review-relay files), each citing a fresh-clone
breakage; there is no repository-wide default and no `.editorconfig`. A driver CRLF probe
(`git show X | grep -c $'\r$'`) was also measured to be no oracle: 3572 on an LF blob, 0 on a CRLF control.

**Proposed shape (decided solo at its plan; not yet planned):** `* text=auto eol=lf` as the default; keep only
the real exceptions (`installer/_shared/register-plugin.ps1 eol=crlf` for its hash pin, the `binary` /
`-text` entries); collapse the redundant LF pins; add `.editorconfig` (`end_of_line = lf`); refresh the
working tree once on a clean tree. The index is already LF, so no blob content changes.

**Measure before deciding:** Windows PowerShell 5.1 and the installer-contract gates on LF `.ps1`; every
consumer that hashes working-tree bytes (the register-hash pin, the plugin drift check against the installed
cache); any Pester row expecting CRLF on disk; `.iss` files if anything still reads them.

**Blast radius:** `.gitattributes`, a new `.editorconfig`, and every working-tree file's bytes (not its
blob). Its own branch: it touches the whole tree, so it rides no other.

**After it lands, other existing clones stay as they were until refreshed** (capstone F2, DEBT): git rewrites a
working-tree file only when it next writes it, so a clone checked out before this change keeps its CRLF files
and drifts towards mixed as later pulls touch some of them. Harmless - the index is unaffected and every gate that
needs LF was pinned before - but a one-time refresh on a clean tree ends it: delete each file `git ls-files --eol`
reports as `w/crlf` (other than the two CRLF exceptions) and `git checkout -- <path>`. `git checkout-index --force`
does NOT do it: it skips a file git considers stat-clean (measured 2026-09-30).

---

### §59 — Seven more hooks write stderr under an empty `PATH`; the §32b fix reached only one

**Status:** SHIPPED 2026-10-08 - merged to main in `01fbb727`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-10-08 (Branch 21 merged to local main `01fbb727`; capstone GREEN + test-audit at `1d63ada6`; NOT released, installs come from the release branch) — was: PROMOTED 2026-10-02 from the anomalies conveyor (captured 2026-10-01 starting Branch 14), owner ruling at triage: tracked debt, SCHEDULED as new sweep Branch 16 (plugin pair; version bump + reinstall), before Branch 8**

**IMPLEMENTED on Branch 21.** Measured 2026-10-07, only three of the seven still wrote stderr under an empty `PATH`
(Branch 20 had already moved the other four off `$(cat)`): `assertion-strength-reminder.sh` (its `cat` AND its
degraded-path `grep`), `agy-anomaly-dispatch-reminder.sh` and `agy-anomaly-model-notice.sh`. All three now read stdin
with `IFS= read -r -d '' input`, and the grep became a `[[ =~ ]]` match, in both plugins (classic copies byte-identical).
Each has an empty-`PATH` stderr row, each measured red against the unfixed hook first
(`assertion-strength-reminder.Tests.ps1`, `agy-anomaly-dispatch-reminder.Tests.ps1`, `agy-anomaly-model-notice.Tests.ps1`),
launched through `Invoke-BashHookEmptyPath` in `scripts/tests/BashHookHelpers.ps1` - `Invoke-BashHook` cannot reach an
empty `PATH` because `Git\bin\bash.exe` is a wrapper that puts `/usr/bin` back. Commits `340db9b8`, `7b8612c0`.

Branch 3 fixed §32b in `agy-anomaly-reminder.sh` alone: it reads its payload with the builtin
`IFS= read -r -d '' input`, and under an empty `PATH` it now writes NOTHING to stderr and degrades loudly on
stdout (`guard inactive: missing jq`). Seven siblings still read with `input=$(cat)`, in BOTH plugins:
`agy-after-reminder.sh:11`, `agy-anomaly-capture-reminder.sh:41`, `agy-anomaly-dispatch-reminder.sh:36`,
`agy-anomaly-model-notice.sh:19`, `agy-seam-inject.sh:24`, `agy-test-audit-reminder.sh:16`,
`assertion-strength-reminder.sh:15` (line numbers as of `61f45bcd`; the classic copies are byte-identical).

**MEASURED 2026-10-02** (`printf '{}' | PATH= "C:/Program Files/Git/bin/bash.exe" <hook>`, the hook invoked by
absolute bash so the error is the hook's, not the probe's - the §32b correction): `agy-test-audit-reminder.sh`
writes `line 16: cat: command not found`; `agy-seam-inject.sh` writes `line 24: cat` AND `line 63: grep: command
not found`; `assertion-strength-reminder.sh` writes `line 15: cat` AND `line 30: grep`. Every one exits 0. Control:
`agy-anomaly-reminder.sh` under the same probe with a real `cwd` - rc 0, stderr empty.

**So replacing `cat` is NOT the whole fix.** At least two hooks also need `grep`, and under an empty `PATH` they
silently do nothing rather than degrading loudly as the fixed hook does. Decide at plan time, per hook: the
builtin read plus a "missing tool" degrade on stdout (the Branch 3 shape), or accept the noise for a hook whose
silence is harmless. §32b's reachability note still applies - nothing in a real Claude Code session invokes a
hook with an empty `PATH` - which is why this is debt, not a defect class that blocks anything; the owner chose
consistency with Branch 3 over leaving one hook the odd one out. Do NOT add a bare `2>/dev/null`: §32b records
why suppressing the diagnostic is arguably worse than the noise.

**Measure before deciding:** every external tool each hook calls (not only `cat`/`grep`), and whether its suite's
degraded-path fixtures set `PATH` to a directory that still contains `cat` - the blind spot that hid §32b.

---

### §60 — On Linux, agy's shell is bash, so the pwsh-only pairing step cannot publish the endpoint

**Status:** SHIPPED 2026-10-02 - merged to main in `83611c01`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-10-02 from the anomalies conveyor (two entries, Linux VM remediation of the 0.10.1 `clavity-ls` ENOENT), not yet planned** · ✅ **FIXED on sweep Branch 18 (`6c05ec48..914201c8`) - the pairing doc has a POSIX publish line next to the pwsh one, both refusing empty `ANTIGRAVITY_*` values and naming the built-in shell tool (agy ran it through an MCP shell tool first, MEASURED); both manuals and three `CLAUDE.md` say pwsh on Windows, bash on Linux. Suite `scripts/tests/pairing-doc.Tests.ps1` RUNS both lines (9).**

**MEASURED 2026-10-02, Linux x86_64, agy 1.2.14 launched as plain `agy` from bash in a terminal (not
`clavity start`):** the pairing Step 1 one-liner, given to agy to run, did not publish anything. agy's
`cli.log` shows `Registered shell command 0 ... "$dest = if ($env:CLAVITY_AGY_ENDPOINT) ..."` followed by
`bgTask 0: finished (exit=2)` 4 ms later, and no `agy-endpoint.json` appeared anywhere on disk. agy's
environment carries `SHELL=/bin/bash`; the same line under `bash -c` fails with `syntax error near unexpected
token '('`, exit 2. A bash + `jq` equivalent (`dest="${CLAVITY_AGY_ENDPOINT:-$HOME/.clavity/agy-endpoint.json}"`
... `jq -cn --arg csrf "$ANTIGRAVITY_CSRF_TOKEN" --arg addr "$ANTIGRAVITY_LS_ADDRESS" ...`) did publish, and
`agy_status` went from `auth_failed` / `missing CSRF token` to `idle`; `agy_ask` then round-tripped.
**NOT established:** whether the command ran through agy's own shell TOOL or through a shell passthrough the
owner typed into agy. Either way the shell was bash. Re-verify per the manual's own probe (pwsh-only and
bash-only constructs in one agy turn) before rewriting the assumption.

- **60a — the manual's shell assumption is Windows-only.** `clavity-dotnet/plugin/knowledge/agy-assumptions.md:26`
  (and its classic copy, `clavity-classic/plugin/knowledge/agy-assumptions.md:26`) say agy's shell is pwsh "even
  on setups where bash is otherwise the default". The same claim is summarised as "agy's pwsh shell" in the
  root, dotnet and classic `CLAUDE.md`, and `clavity-classic/plugin/README.md:154` relies on it. Restate it as
  platform-dependent once re-verified.
- **60b — the pairing doc only works on Windows.** `clavity-dotnet/pairing/agy-pairing-INSTALL.md:19` is pwsh
  syntax, and its fallback path is `$env:USERPROFILE\.clavity\agy-endpoint.json`. MEASURED: `pwsh -c
  '$env:USERPROFILE'` on Linux is empty (`$HOME` is `/home/user`), so even under pwsh the default lands at
  `/.clavity/...` (or fails), never where `AgyEnvironment` reads (`<UserProfile>/.clavity/agy-endpoint.json`, which
  .NET resolves to `$HOME`). The doc is EMBEDDED (`src/Clavity.Ls/PairingDoc.cs`) and `clavity start` hands it to agy
  through `-i` (`src/Clavity.Ls/Launcher.cs:113`), so the defect rides the supported launch path wherever agy's
  shell is bash. That launch path itself is UNMEASURED on Linux: `Launcher.cs` builds a pwsh command line
  (`PwshSingleQuote`) and has no OS branch.

**Fix outline:** give the doc a POSIX-shell variant next to the pwsh one (agy picks by the shell it actually
has), using `$HOME` and the `CLAVITY_AGY_ENDPOINT` override in both; pin both forms in `PairingDocTests.cs`.
Decide separately whether `clavity start` is in scope on Linux at all; if it is not, say so in the doc.

**Blast radius:** `pairing/agy-pairing-INSTALL.md` (+ its embedded copy via the csproj), `PairingDocTests.cs`, both
`agy-assumptions.md` copies, three `CLAUDE.md` summaries, `clavity-classic/plugin/README.md:154`.

---

### §61 — A plugin version reaches users before its `clavity-ls` binary exists, and the fetch miss is silent

**Status:** SHIPPED 2026-10-02 - merged to main in `b6c2d87d`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **RAISED 2026-10-02 by the owner (a fresh Linux install failed with `ENOENT`); AGY-FIRST R1-R3 ALIGNED, owner-ruled; SCHEDULED as sweep Branch 17** · ✅ **FIXED on sweep Branch 17 (`dcc340fc..30630e98`) - marketplace serves `clavity` from `git-subdir` ref `release`; `umbrella-release.yml` job `release-channel` runs `scripts/ci/advance-release-channel.sh` (asset check, fast-forward only); `fetch-clavity-ls.sh` reports on stdout. Suites: advance-release-channel (8), marketplace-manifest (10), fetch-clavity-ls (7). Branch `release` must exist before the merge is pushed (owner, at `clavity-v24`).**
**Released:** clavity-v24

**MEASURED 2026-10-02.** A fresh install of plugin 0.10.1 on a Linux VM: `/mcp` showed
`Failed to reconnect to plugin:clavity:clavity-ls: ENOENT`. The root marketplace served the plugin from `main`
(`.claude-plugin/marketplace.json`, `"source": "./clavity-dotnet/plugin"`), so the 0.10.0 -> 0.10.1 bump was live the
moment it was pushed. `clavity-dotnet/plugin/hooks/fetch-clavity-ls.sh` fetches only the EXACT-version asset
`clavity-ls-<rid>-<version>.tar.gz`; no release carried 0.10.1, so the hook wrote a note to STDERR - which Claude Code
does not show at SessionStart - and exited 0. Nothing was placed at `${CLAUDE_PLUGIN_DATA}/bin/clavity-ls.exe`. An
existing install hid the gap (the hook replaces the binary only on success). And `just release` bumps the version
itself (v24 went 0.10.1 -> 0.10.2), so a version pushed between releases NEVER gets a binary.

**Decided (owner, after AGY-FIRST R1-R3, notes `.clavity/scratch/fetch-version-gap/r1-summary.md`):**
- The marketplace serves the `clavity` plugin from a `git-subdir` source pinned to the floating branch `release`.
- `umbrella-release.yml` gains a final job that checks every `clavity-ls` asset of the tag is attached, then advances
  `release` to the tag's commit, FAST-FORWARD ONLY. A rollback is a manual force-push by the owner.
- The fetch hook prints every outcome the user must act on to STDOUT as a SessionStart `systemMessage`.
- No fallback to an older binary (agy R1: a plugin can depend on features an older binary lacks).

**Measured before planning** (Claude Code 2.1.287, isolated `CLAUDE_CONFIG_DIR`):
- A `git-subdir` ref moved from `clavity-v23` to `clavity-v24` updated the plugin from 0.10.0 to 0.10.2.
- A ref naming a missing tag fails the update loudly and keeps the installed version.
- An install from today's relative-path source migrated to `git-subdir@clavity-v24`.
- A BRANCH ref advanced with `marketplace.json` unchanged was picked up (1.0.0 -> 1.1.0); updates key on the version
  field, so a same-version content change is not.
- `main` requires `merge-gate` and only admins bypass it, so CI could not push a pin to `main` - hence the
  branch, which CI's `GITHUB_TOKEN` may push.

**Consequence for the workflow:** after this lands, a merge plus push to `main` no longer reaches installed copies -
only a release does. Verifying an installed change means cutting a release, or a project-scoped dev marketplace.

**Accepted residual (agy R2):** `main`'s `marketplace.json` names the plugin's `path`; renaming that folder on
`main` points the marketplace at a path the `release` branch does not have until the next release.

---

### §62 — `clavity-ls start` is Windows-only: on Linux it crashes, and there is no visible agy to watch or fix

**Status:** SHIPPED 2026-10-03 - merged to main in `83611c01`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **RAISED 2026-10-02 by the owner; AGY-FIRST R1-R2 ALIGNED, owner-adopted; SCHEDULED with section 60 as ONE "Linux support" sweep branch, after Branch 17 merges** · ✅ **FIXED on sweep Branch 18 (`6c05ec48..914201c8`) - Linux `start` writes a per-session POSIX script (one `set -C` claim file) and opens it via `PosixAgyTab`: CLAVITY_TERMINAL, the detected terminal's tab, xdg-terminal-exec, x-terminal-emulator, other tab verbs; no display -> fallback, `clavity-ls agy` + `start --attach`. Suites SessionPathsTests, StartArgsTests, PosixScriptRunTests, PosixAgyTabTests (25). VM: no-display fallback, desktop start (endpoint in 28,7 s), and owner-run tab + --attach all worked 2026-10-03.**

**MEASURED 2026-10-02 on an Ubuntu 26.04 MATE VM (desktop over RDP).** `clavity-ls start /tmp/x` ->
`Unhandled exception. System.ComponentModel.Win32Exception (2): An error occurred trying to start process 'wt' ...
No such file or directory`, exit 134, and Claude never starts. `clavity-dotnet/src/Clavity.Ls/Launcher.cs:75-83` builds
the agy tab only as `wt new-tab ... pwsh -NoExit -EncodedCommand <script>`, the script is pwsh syntax (`:103-115`), and
`clavity-dotnet/src/Clavity.Cli/Program.cs` spawns it with no error handling. On Windows the separate agy tab is what
lets the owner SEE and FIX agy; on Linux he had to start agy by hand and publish its endpoint with a bash one-liner.

**Measured terminal behaviour (same VM, from the desktop session `DISPLAY=:10.0`):**
- `x-terminal-emulator -e <script>` (here `mate-terminal`) and `mate-terminal --tab --working-directory=D -e <script>`
  both return exit 0 in about 0.1 s.
- The new window or tab receives the launcher's environment and working directory, even with a `mate-terminal`
  already running - unlike Windows Terminal.
- With no display, or a wrong one, both exit 1 synchronously.
- `xdg-terminal-exec` is not installed (Ubuntu offers 0.14.0).

**Decided (owner, after AGY-FIRST R1-R2; notes `.clavity/scratch/linux-agy-tab/r1-summary.md`). No tmux: tmux/psmux is
clavity-classic's transport.**
- **The agy command:** a per-session POSIX script runs agy with the same `--log-file`, `--dangerously-skip-permissions`
  and `-i "Fetch and follow the instructions at <pairing doc>"` as Windows, plus the per-session `CLAVITY_AGY_ENDPOINT`.
  It touches a readiness file when it starts.
- **With a display:** try `CLAVITY_TERMINAL`, then `xdg-terminal-exec`, then `x-terminal-emulator -e`, then known `--tab`
  verbs. Accept the first launch whose readiness file appears, because a D-Bus terminal client can exit 0 and fail later
  (agy R2).
- **With no display, or if every launcher failed:** print and exit BEFORE starting Claude, whose full-screen interface
  would hide the hint. `clavity-ls agy <folder>` runs agy in the current terminal and prints the exact
  `clavity-ls start <folder> --attach <session-id>` to run in a second terminal. The explicit session id avoids
  guessing at stale or concurrent endpoint files.
- **Pairing:** the pairing doc gains a POSIX publish step (section 60), so pairing works under agy's bash.
- **Windows** keeps `wt` unchanged.

**Measure before planning:** the readiness-file timing on a real desktop launch; `xdg-terminal-exec` once installed;
macOS (`open -a Terminal`?) is untested and explicitly out of the first cut unless measured.

---

### §63 — A `workflow_dispatch` release builds `clavity-ls` from the dispatch branch, not the tag

**Status:** SHIPPED 2026-10-13 - a workflow_dispatch release builds clavity-ls from the tag (`b47771f8`)
**Released:** clavity-v26
> **Previous status:** IMPLEMENTED 2026-10-13 - build-dotnet.yml takes a `ref` input for both checkouts and umbrella-release.yml passes the tag; awaiting the release, the only thing that proves GitHub resolves the expression
> **Previous status:** SCHEDULED 2026-10-02 - scheduled - Branch R
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-10-02 from the anomalies conveyor (AGY-CAPSTONE Branch 17 round 2, owner-deferred), not yet planned**

**Verified by reading at `b6c2d87d`.** `.github/workflows/umbrella-release.yml` takes a free-text `inputs.tag` on
dispatch, but its `dotnet` job calls `./.github/workflows/build-dotnet.yml`, whose two `actions/checkout@v7` steps
(`build-dotnet.yml:27` and `:68`) carry no `ref:`. On dispatch they check out the dispatch branch (normally `main`
HEAD), so the version, the build and the asset names come from that branch, and `publish` attaches those assets to
`inputs.tag`'s release - binaries that do not match the tag. The comment at `umbrella-release.yml:110`
("FILE ref = this tag's main commit") is true only for a tag push.

**Contained, not fixed:** since section 61, `scripts/ci/advance-release-channel.sh` compares the tag's own
`plugin.json` version with the version the build reports, so a mismatched dispatch refuses to move branch
`release` and users are not served it. The release object itself is still published with the wrong assets.
Every recorded release run so far was a tag push (`gh run list --workflow umbrella-release.yml`: 5 of 5 `push`).

**Fix direction (unmeasured):** pass the effective tag into `build-dotnet.yml` as a `ref` input for its checkouts,
or refuse a dispatch whose tag commit differs from the checked-out commit in the `guard` job; and correct the
comment at `:110`.

---

### §64 — `fetch-clavity-ls.sh`'s `mktemp -d` failure exit has no test

**Status:** SHIPPED 2026-10-08 - merged to main in `01fbb727`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-10-08 (Branch 21 merged to local main `01fbb727`; capstone GREEN + test-audit at `1d63ada6`; NOT released, installs come from the release branch) — was: PROMOTED 2026-10-02 from the anomalies conveyor (AGY-TEST-AUDIT Branch 17 gap F, owner-deferred)**

**IMPLEMENTED on Branch 21 (`f9b110f8`).** `fetch-clavity-ls.Tests.ps1` now has the row ("notes `mktemp failed` and places NOTHING
when mktemp exits non-zero", a fake `mktemp` that `exit 1`), and its non-vacuity proof was run: deleting the
`|| { _note "mktemp failed"; exit 0; }` turns exactly that row red. The same task found and fixed a latent defect in the
no-jq URL pick (the old unanchored `grep -o` matched the PREFIX of the `.sha256` URL and treated the asset's dots as
wildcards), pinned by a fake `curl` that logs the URLs it is asked for.

`clavity-dotnet/plugin/hooks/fetch-clavity-ls.sh:77` -
`_tmp=$(mktemp -d 2>/dev/null) || { _note "mktemp failed"; exit 0; }` - has no row in
`scripts/tests/fetch-clavity-ls.Tests.ps1`. A regression dropping that short-circuit passes every row: the script
would continue with an empty `_tmp` and download to `/<asset>`. The test that should exist: a fake `mktemp` on PATH
that exits non-zero -> stdout is one hook-JSON message naming `mktemp failed` and the binary's target path, exit 0,
nothing placed; proven non-vacuous by deleting the `|| { _note ...; exit 0; }`.

---

### §65 — Pairing over ssh needs a copy/paste of a 36-character session id; and the agy-side environment variables may be retirable

**Status:** SHIPPED 2026-10-08 - merged to main in `4f0cb6a7`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **Fork 1 SHIPPED on Branch 19** (owner-approved scope after AGY-FIRST + AGY-NEGOTIATE, 2026-10-03); Forks 2 and 3 ✅ **CLOSED BY RULING 2026-10-08 (owner, final sweep `docs/superpowers/specs/2026-10-08-final-sweep-sequence-design.md`) - not built; the reasons in the Decision below are kept (Non-goals)** — was: Forks 2 and 3 DEFERRED

**Today (Branch 18):** with no display, `clavity-ls start` stops and says to run `clavity-ls agy <folder>`, which runs agy
in that terminal and prints `clavity-ls start <folder> --attach <session-id>` for a SECOND ssh session - a GUID to copy
between two terminals. Since Branch 18, `start` (and `--attach`) waits until agy has paired, so the two sessions can be
opened in either order.

**Driver proposal (to put to AGY-FIRST, owner agreed in principle):**
- `start --attach` with NO id picks the single agy session that is waiting for a Claude, alive (its endpoint port
  listens) and in this folder; with zero or several, it refuses and lists them.
- A short pairing code as the explicit fallback (`clavity-ls agy` prints e.g. `K7M2`; `~/.clavity/pair/<code>` maps it
  to the session id, owner-only, deleted once paired).
- README: `ssh -X` sets DISPLAY, so the terminal ladder opens a window on the client; from a Windows client the
  fallback can print a ready `wt new-tab ssh -t <host> clavity-ls agy ...` line.
- Rejected: running agy hidden in the same ssh session (a background PTY or tmux) - it breaks "see and fix agy", and
  tmux is clavity-classic's transport.

**Owner idea, same branch - retire the variables that pass agy's options.** Driver's read: the agy-side
`CLAVITY_AGY_ENDPOINT` can go (a per-session pairing doc, or the path in the `-i` prompt) - which also drops the Windows
`$env:` baking that exists only because Windows Terminal does not pass the environment to a new tab;
`ANTIGRAVITY_PROJECT_ID` is agy's own variable. The Claude-side variables (`CLAVITY_SESSION_ID`, `CLAVITY_AGY_ENDPOINT`,
`CLAVITY_AGY_LOG`) are the only channel to the `.mcp.json`-launched `clavity-ls --mcp`, and the per-process identity
that keeps two Claude sessions in one folder apart - keep them, and add the session registry as a FALLBACK (a plain
`claude` in a folder with a waiting agy would then pair too). `CLAVITY_AGY_LOG` feeds the pre-endpoint cli.log
discovery; retire only after checking the oldest supported agy.

**Decision (2026-10-03, owner-approved; plan `docs/superpowers/plans/2026-10-03-sweep-branch-19-ssh-pairing.md`):**
- **Fork 1 SHIPPED (Branch 19):** `clavity-ls start <folder> --attach` without an id pairs with the ONE agy that
  `clavity-ls agy <folder>` is running and no Claude has taken; none / several / all taken -> exit 1 with what to type
  next. "Taken" is an exclusive lock on the session's `.lock` file held by the attaching `start` until Claude ends;
  "alive" is a second lock, `.alive`, held by `clavity-ls agy` for agy's whole run, so a session left by a killed
  terminal or a reboot never counts (both measured on Windows 11 and Ubuntu: a held lock blocks another process and is
  released on `kill -9`). Every `--attach`, with or without an id, takes the lock: one Claude per agy. The pairing code
  was NOT built.
- **Fork 2 DEFERRED** (retire the agy-side `CLAVITY_AGY_ENDPOINT`): the variable already survives a Language Server
  restart (it lives in agy's own environment), and the Windows `$env:` baking stays anyway for `ANTIGRAVITY_PROJECT_ID`,
  so removing it buys little.
- **Fork 3 DEFERRED** (a plain `claude` pairing automatically): `clavity-ls --mcp` starts with every `claude` in the
  folder - even `claude mcp list` - so it cannot tell an intent to pair from browsing; taking the lock at startup would
  take an agy meant for `start --attach`, taking it at the first call is a race. agy conceded this in AGY-NEGOTIATE.
  *(superseded 2026-10-08: closed by ruling, not built - see the `§65 Forks 2 and 3` bullet under "Non-goals / accepted limitations".)*
  *(superseded 2026-10-08: closed by ruling, not built - see the `§65 Forks 2 and 3` bullet under "Non-goals / accepted limitations".)*

---

### §66 — `agy_ask` reports an agy quota stop as a truncated reply, so the driver cannot tell it from a dropped one

**Status:** SHIPPED 2026-10-08 - merged to main in `17244343`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-10-08 (Branch 4 merged to local main `17244343`; capstone GREEN + test-audit at `7c891a3c`; NOT released, installs come from the release branch) - `20d8042f` (detector `QuotaStopLog`, `AskReply.QuotaStop`, the `[PEER QUOTA STOP]` notice), docs `94f05252`, `25778fce`** — was: ▶ **PROMOTED 2026-10-04 from the anomalies conveyor (observed 2026-10-03, Branch 18 test-audit round 2), not yet planned**

**Observed once, live (cascade `f2cdbc7a`, error id `-458`).** agy stopped with "Individual quota reached ... Resets
in Nm" - a step of kind 17 with no reply text. `agy_ask` returned `[13b] TRUNCATED REPLY` with `Answer` null and
`PeerStillBusy` false. The quota message was visible only in agy's terminal tab. A quota stop needs a different
response from a dropped reply (wait for the reset, not resend), and nothing in the tool result tells them apart.

**Fix direction (unmeasured):** in `Clavity.Ls`'s reply assembly, recognise a terminal error step (kind 17) and
surface its message - and the reset time when present - as a distinct status instead of `[13b]`. Needs a recorded
kind-17 step as a fixture first; the shape above is from one observation, not from the proto.


Built from agy's own per-session log (the file clavity-ls already reads for discovery; proven for a clavity-launched agy, unmeasured for a hand-started one whose log is the global cli.log), not from a kind-17 step: no such step was reachable as a fixture on 2026-10-08, and the rule is fixture first.
---

### §67 — `lefthook run pre-commit --all-files` is not read-only: its ruff job reformats and stages `telemetry.py`

**Status:** SHIPPED 2026-10-13 - telemetry.py is ruff-formatted so the pre-commit ruff job is a no-op (`27a51adb`)
**Released:** clavity-v26
> **Previous status:** IMPLEMENTED 2026-10-13 - telemetry.py ruff-formatted (AST identical, `ruff format --check` now 0); awaiting the merge to main
> **Previous status:** SCHEDULED 2026-10-03 - scheduled - Branch R
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-10-04 from the anomalies conveyor (observed 2026-10-03, Branch 19 Task 7 gates), not yet planned**

**Measured 2026-10-04:** `ruff format --check clavity-classic/agy-mcp-bridge/telemetry.py` -> "Would reformat", exit
1. The `pre-commit` `ruff` job (`lefthook.yml:71-82`) runs `ruff check --fix` + `ruff format` with
`stage_fixed: true`, so a whole-tree gate run reformats that file and STAGES the result - an unrelated change left
behind by what reads as a check. Restored at the time with `git restore --staged --worktree`.

**Fix direction:** ruff-format `telemetry.py` once on `main` (one commit, no logic change), so the gate is a no-op
on a clean tree. Optionally add a `ruff format --check` over the bridge to CI so the drift cannot recur.

### §68 — agy's copy of the plugin is registered ONCE and never refreshed, so plugin upgrades do not reach agy

**Status:** SHIPPED 2026-10-13 - the setup hook re-registers agy whenever the plugin version differs from the stamp (`5baf7ada`)
**Released:** clavity-v26
> **Previous status:** IMPLEMENTED 2026-10-13 - the stamp holds the plugin version and a differing stamp (including the empty legacy one) registers again, pinned by scripts/tests/clavity-dotnet-setup.Tests.ps1; reaches users with the next release
> **Previous status:** SCHEDULED 2026-10-04 - scheduled - Branch R
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-10-04 from the anomalies conveyor (observed 2026-10-04 in agy's log while testing the owner's ECONNRESET hypothesis), not yet planned**

**Measured 2026-10-04:** `clavity-dotnet-setup.sh:44-45` registers the plugin with agy (`agy plugin uninstall` +
`agy plugin install "$ROOT"`) only while the stamp `$CLAUDE_PLUGIN_DATA/.agy-registered` is absent, and
`CLAUDE_PLUGIN_DATA` survives plugin upgrades. The stamp here was written 2026-09-23 14:25 (local), so every release
since - including v21's `86664e31`, which quoted the `agy-capstone` / `agy-test-audit` descriptions because unquoted
they are invalid YAML - never reached agy's copy at `~/.gemini/config/plugins/clavity`. agy's log for session
`f2e7ce54` (started 2026-10-04 08:01 local) shows `Failed to parse skill file ... agy-capstone\SKILL.md: ... yaml:
line 2: mapping values are not allowed` 43x, and the same for `agy-test-audit`: agy ran without both skills. Something
rewrote agy's copy at 13:19 local the same day (the quoted text is there now, and agy's next session logged 0 parse
errors), but nothing in this hook did, so the next upgrade goes stale the same way.

**Fix direction:** key the stamp to the plugin version (write the version into it; re-register when it differs), so
each upgrade re-registers once. Pin it with a row in the setup hook's suite: a stamp from an older version must
trigger `agy plugin install`, a stamp from the current version must not.

### §69 — Branch 21: the eight census-found hooks over the 16-process ceiling

**Status:** SHIPPED 2026-10-08 - merged to main in `01fbb727`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-10-08 (Branch 21 merged to local main `01fbb727`; capstone GREEN + test-audit at `1d63ada6`; NOT released, installs come from the release branch) — was: PROMOTED 2026-10-04 (owner split of Branch 20)**

**IMPLEMENTED on Branch 21.** Re-measured 2026-10-08 with the same census runner over the same 130 paths: `r1 == r2` on every
row, zero runner errors, and the 20 rows that carry a hook's own designed stderr are the same 20 paths as before. Worst
path per hook, TOTAL processes including the harness's 3 boot processes (ceiling 16):

| hook | before | after | commit |
|---|---|---|---|
| `agy-inbox-snapshot` | 67 | 11 | `0d91f1b6` |
| `agy-discipline-reaching` (+ `agy-shield-lib`) | 36 | 11, except the two named rows below | `097beca7`, `f6f752fa`, `c2d3cb57` |
| `agy-anomaly-reminder` | 23 | 5 | `33997b30` |
| `assertion-strength-reminder` | 21 | 14 | `340db9b8` |
| `agy-verify-reminder` | 24 | 13 | `cc4d80a8` |
| `docs-audit-reminder` | 22 | 3 | `d2abbf6a` |
| `fetch-clavity-ls` | 35 | 14 | `f9b110f8` |
| `migrate-inbox` | 17 | 11 | `df4728d0` |
| `agy-anomaly-dispatch-reminder`, `agy-anomaly-model-notice` (section 59 only) | 11, 14 | 9, 12 | `7b8612c0` |

`fetch-clavity-ls` 14 is its worst MEASURED path (the release lookup returns nothing, with `true.exe` standing in for `curl` as a real external process). The real download path - `curl` for the lookup, the tarball and the checksum, then the extract - needs the network, runs once per plugin version, and is NOT in the census; it was never claimed to be under 16 (capstone R6).

**The one standing exception, owner-ruled 2026-10-07.** Two `agy-discipline-reaching` rows measure 17 total: the one-time
`!`-negation shield prepend (a `mktemp` + `cat` + `mv` that rewrites the shield file) and its already-latched repeat. They are
the only rows over 16, they are pinned as two NAMED `-Max 14` rows in the budget suite (14 beyond Pester's 2-process boot),
and the prepend block itself stays byte-identical to its section-41 form. `$script:B21Debt` is now empty and its row is green.

**Fixture-helper homes** (all in `scripts/tests/hook-spawn-budget.Rows.ps1`): `Add-FxInbox` and `Get-FxBaks` for the inbox
snapshot, `Set-FxShield` for the shield lib. The fake `curl` is a `BASH_ENV` shell FUNCTION, not an executable on a prepended
`PATH`: Git Bash reorders `PATH`, the real `curl` won, and the first control rows hit the live GitHub API.

**What the plan got wrong, found by running it** (each fixed and pinned, none changes the plan's intent): the plan's
negated open probe `if ! { :; } < f` swallows a failed open on an ACL-denied file, in two hooks (`agy-anomaly-reminder`, `migrate-inbox`); the
prepend cost 14, not the plan's 12 (AGY-FIRST + AGY-NEGOTIATE + owner decision); `agy-shield-lib.sh` is also sourced by a
skill snippet in the agent's own shell, so its fast path is gated on `BASH_VERSINFO`, not `BASH_VERSION`; the plan's "existing"
steady-state and CRLF rows did not exist; and `Git\bin\bash.exe` cannot model an empty `PATH`.

The Branch 20 census (`.clavity/scratch/hook-perf/b20-protos/scratch-b20/census-other-hooks.md`) measured 44 paths over
the ceiling in `agy-inbox-snapshot` (up to 67 with 20 baks: one `rm` per surplus bak), `agy-discipline-reaching` (36 on a
`!`-negated shield), `agy-anomaly-reminder` (23 whenever an entry is untriaged: a grep|awk|grep|sort|head chain),
`agy-verify-reminder` (22-24 whenever agy is on PATH), `docs-audit-reminder` (22 on any generated view: tr + 3 printf|grep),
`assertion-strength-reminder` (17-21), `fetch-clavity-ls` (17 in steady state, 20-35 elsewhere) and `migrate-inbox` (17
on recovery). Each is a named entry of `$B21Debt` in `scripts/tests/hook-spawn-budget.Rows.ps1`; the suite's debt row is
RED until the list is empty. Done = every entry replaced by a passing budget row.

**SCOPE, owner ruling 2026-10-07** (AGY-FIRST seam `.clavity/seams/b21-agy-first-scope.md`; agy first wanted section 59
limited to Branch 21's own hooks and a hard split into two branches, and conceded both on the driver's counter-turn).
Branch 21 = this section's eight hooks, PLUS section 72 (stale debounce-file sweep), section 73 (curate nudge `date -d`),
section 64 (fetch-clavity-ls `mktemp -d` failure test), section 59 in full (builtin stdin read in
`assertion-strength-reminder.sh` AND the two non-Branch-21 hooks `agy-anomaly-dispatch-reminder.sh` and
`agy-anomaly-model-notice.sh`, the only three still writing stderr under an empty PATH, measured 2026-10-07), and three
defects the Branch 21 spawn inventory found on 2026-10-07 (each verified): `agy-inbox-snapshot.sh` -
`AGY_INBOX_SNAPSHOT_KEEP=08` passes the digit check, then `$((KEEP + 1))` aborts ("value too great for base"); the same
hook's Pending-heading check reads `[ \t]` two ways (grep -E matches `##tPending`, the awk does not);
`agy-discipline-reaching.sh` and `assertion-strength-reminder.sh` call `printf %(fmt)T` (bash 4.2+) with no version gate.
Left out: sections 56, 70, 34. **One branch, SEQUENCED:** phase 1 = the two hooks with design forks
(`agy-inbox-snapshot` pruning; `agy-discipline-reaching` via the shared `agy-shield-lib.sh`, which every `agy_shield`
caller uses) with their own capstone round; phase 2 = the six fork-free hooks and the folds.

### §70 — the consult guard's consult path costs ~115 processes a side

**Status:** SHIPPED 2026-10-27 - merged to main (`7ee75e79`, `c389dd93`, `3f1ec23b`, `88369dd1`, `1d5ee07e`) and released in clavity-v26
> **Previous status:** IMPLEMENTED 2026-10-12 - built on sweep/branch-h-s70 (`7ee75e79`, `c389dd93`, `3f1ec23b`, `88369dd1`, `1d5ee07e`)
> **Previous status:** SCHEDULED 2026-10-04 - scheduled - Branch H
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-10-04 (owner ruling 3), not yet planned**

`agy_guard_quad` + the gitignored-path census run on every real consult, pre and post (measured 2026-10-04 after Branch
20: pre 114-120, post 117-129 total). Branch 20 pinned it (`$ConsultPin`) so it cannot grow. Needs its own design consult:
what each axis costs, which axes can share one git call.

**Built.** `agy_guard_quad` now starts fewer processes with the same eight axes and the same fingerprint layout: the hash helpers no longer spawn `cut`/`sed` (byte-identical output, measured), the `gitmeta` axis hashes its files in ONE `sha256sum` call plus the NUL-separated name list instead of one `cat` per file, and `head`/git dir/stash/refs come from two git calls instead of four. MEASURED on Linux 2026-10-12 (`strace -f -e trace=process`, distinct pids of one `agy_guard_quad` call): a plain `git init` repo (what the budget fixtures use) 63 -> 40; this repo with its real `.clavity/` 101 -> 74. The consult found three defects in the first drafts before any code was written: one `cat` stream hides bytes moved between two hooks, `sha256sum` silently omits an unreadable file (so the name list is load-bearing for a newly planted `chmod 000` hook), and `rev-parse HEAD --absolute-git-dir` prints no git dir on an unborn repo. Seven rows pin these (the `gitmeta` boundary, existing-unreadable, deleted and planted-unreadable hooks; an unborn repo; a tag; the two hash helpers). A side effect: bytes moved between `config` and `info/exclude` are now detected, which the old single `cat` stream missed.

**Moved.** The WINDOWS process-count re-pin (`$ConsultPin` was not lowered) is now its own entry, section 100. The dotnet and classic lib copies stay byte-identical.

The `agy-consult-recovery.sh` seam-loop item that used to sit here moved to its own entry, section 88.

### §71 — `agy_ask` hides its own operator instructions behind the MCP SDK's generic error

**Status:** SHIPPED 2026-10-08 - merged to main in `17244343`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-10-08 (Branch 4 merged to local main `17244343`; capstone GREEN + test-audit at `7c891a3c`; NOT released, installs come from the release branch) - `1860a98f` (typed `model_unavailable` / `error` from `RunAsync`), `70838a2e` + `4fb9381c` (argument-name and JSON-type precheck filter and its registration pin), docs `94f05252`, `25778fce`** — was: ▶ **PROMOTED 2026-10-06 from the anomalies conveyor (observed 2026-10-04, Branch 20 plan panel), not yet planned**

`RunAsync` (`src/Clavity.Mcp/McpTools.cs`) catches only `AgyModalHangException`, `AgyConversationPendingException`
and exceptions `ChannelDown.IsChannelDown` accepts. `AgyModelUnavailableException` (thrown at `AgyView.cs` for a
deprecated or unavailable model; its message says how to escape) counts as channel-down ONLY when it wraps a
channel-down cause (`ChannelDown.cs`), so in every other case it - and any other exception - escapes, and the SDK
returns only "An error occurred invoking agy_ask". Observed twice (2026-10-04 22:22:26Z and 22:31:41Z, failed
after 0 s) right after the owner switched agy's model with `/model`; which exception it was is unverified because
the text was lost. Done = the model-unavailable case returns a typed status carrying its hint, any other exception
returns a typed error with its message, and a test pins each.

Widened 2026-10-08 (owner): a wrong argument NAME, or a right name with a value of the wrong JSON TYPE, is refused by a CallToolFilter before the SDK binds; the SDK itself (1.4.0, McpServerImpl) swallows the binding exception into the generic sentence, so only a pre-check can name it.

### §72 — the test-audit reminder's per-session debounce files are never cleaned

**Status:** SHIPPED 2026-10-08 - merged to main in `01fbb727`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-10-08 (Branch 21 merged to local main `01fbb727`; capstone GREEN + test-audit at `1d63ada6`; NOT released, installs come from the release branch) — was: PROMOTED 2026-10-06 from the anomalies conveyor (raised by the Branch 20 plan panel), low debt**

**IMPLEMENTED on Branch 21 (`340db9b8`), in a different home than first sketched - owner ruling 2026-10-07 at plan approval.**
The sweep does not live in "an existing SessionStart hook": it rides the once-per-session create-path `find` in
`assertion-strength-reminder.sh`, whose `-name` group now also matches `claude-agy-test-audit-reminder.*`
(`-mtime +30 -delete`). That `find` already runs at most once per session, on the path that just proved the directory
writable, so widening it costs ZERO added processes. A debounce file older than 30 days belongs to a dead session; deleting
it merely re-arms a reminder that session can no longer receive. The row pins five files at once: the stale test-audit file
and a stale original-arm marker are swept, while a fresh test-audit file, a name with no dot-suffix and an unrelated old file
are spared. **Residual, stated rather than claimed away:** the sweep runs only when a TEST file is first touched in a
session, so a machine that never edits a test file never sweeps; the leak is ~41 bytes a session.

`agy-test-audit-reminder.sh` (Branch 20) keeps `${TMPDIR:-/tmp}/claude-agy-test-audit-reminder.<session_id>` (one
HEAD sha, ~41 B). The only delete is the PreCompact re-arm in `agy-anomaly-capture-reminder.sh`, for that one
session, so every session that ends without a compaction leaves its file behind (verified by reading both hooks;
not yet observable on an install, which still runs the pre-Branch-20 plugin). Nothing degrades today. Cleanup
inside the firing hook would spend processes on its worst path (15 of 16), so the cheap home is a sweep in an
existing SessionStart hook that removes such files older than N days. Fits Branch 21's hook work.

### §73 — `agy-curate-nudge` age nudge never fires on macOS (GNU-only `date -d`)

**Status:** SHIPPED 2026-10-08 - merged to main in `01fbb727`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-10-08 (Branch 21 merged to local main `01fbb727`; capstone GREEN + test-audit at `1d63ada6`; NOT released, installs come from the release branch) — was: PROMOTED 2026-10-06 from the anomalies conveyor (raised by the Branch 20 capstone round 2)**

**IMPLEMENTED on Branch 21 (`c00b4d7c`).** The age gate computes the oldest entry's day number with days_from_civil in plain
bash arithmetic and no longer calls `date -d` at all; the impossible-date rejection `date -d` used to provide is an explicit
month/day range check. **Divergence, stated:** the day count is UTC where `date -d` gave local midnight, so the 30-day
boundary can shift by up to the UTC offset - accepted for a threshold in days. Two things the plan's draft had wrong:
the year must take `10#` too (a bare `0099` is octal and aborts the arithmetic), and the equivalence oracle compares
`_dfc` extracted from the shipped hook against GNU `date -f` over ~2800 days, with a shifted-reference failing control.
The BSD behaviour itself is still a platform fact read from documentation, not measured here (no macOS box).
**Sibling captured, NOT fixed here:** the snooze check in the same hook reads the marker's age with `date -r "$SNOOZE"`,
which is also GNU-only (BSD `-r` takes epoch seconds), so on macOS the 7-day snooze would never silence the nudge; it is on
the anomalies conveyor (`.clavity/local-anomalies.md`, 2026-10-08) for the owner's next triage.

`agy-autotrain/hooks/agy-curate-nudge.sh` computes the oldest pending entry's epoch with `date -d "$oldest" +%s`.
BSD/macOS `date` has no `-d` date parse, so `ots` is empty and the age condition is skipped silently (the count
nudge is unaffected). Present at main `4f0cb6a7`. The code was read; the BSD behaviour is a known platform fact,
not measured here (no macOS box). A pure-bash days-from-civil computation on the `YYYY-MM-DD` string fixes it
AND removes one `date` process from every SessionStart that reaches the age check - which is why it rides with
Branch 21 (section 69).

### §74 — Branch 22: a flagged `[13b]` reply has no named recovery, and an escaped echo is flagged falsely

**Status:** SHIPPED 2026-10-07 - merged to main in `072667fd`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-10-07 from the anomalies conveyor (owner-found during the Branch 21 plan panel), owner-ruled scope FULL, built BEFORE Branch 21 phase 1** · ✅ **BUILT on Branch 22 (`072667fd`..`e4e6c55d`), capstone + test-audit pending, NOT released - installs come from the release branch**

**Defect 1 (owner-found).** `clavity-dotnet/src/Clavity.Mcp/McpTools.cs` (the `[13b]` notice blocks): TRUNCATED REPLY says
only "Recover with agy_look or re-ask"; ECHO MISSING names no recovery at all; the four discipline skills (both plugins)
carry the same agy_look-or-re-ask paragraph. `agy_look` truncates each step near 1000 characters, so it cannot recover a long
report. The recovery that worked in practice - the peer ALSO writing its whole reply to a prepared, shielded
`.clavity/scratch/` file - is named nowhere at the moment of failure.

**Defect 2 (driver-found, reproduced with a control).** `clavity-dotnet/src/Clavity.Ls/SemanticEcho.cs` `IsSatisfied`:
`Normalise` trims decoration only at the line ENDS, so a peer that escapes the inner backticks of a quoted line (backslash
before each backtick) never matches - a false ECHO MISSING on an honest echo.

**Owner rulings 2026-10-07 (after AGY-FIRST, seam `.clavity/seams/b21-13b-fold.md`):** a separate small branch off `main`
(not folded into Branch 21), merged before Branch 21 phase 1 so that branch's capstones run on the fixed checks; scope FULL:
(a) the notices and the four skills in both plugins name the same recovery order - read the reply file, then re-ask at most
once; (b) `agy_ask` with a `discipline` appends the reply-file instruction itself and prepares + shields the scratch path; (c)
`clavity-ls` reads that file to run the `[13b]` checks, so chat truncation no longer decides them. Defect 2's rule, agreed
after one counter-turn and driver-tested on seven cases (four honest echoes accepted, a different line, a truncated prefix and
a one-word change all rejected): SATISFIED if the raw tail line contains the needle, OR the reply-unescaped line does, OR both
unescaped match; escape set backslash + one of: backtick, `*`, `_`, `>`, backslash.

**Built (Branch 22, spec `docs/superpowers/specs/2026-10-07-branch-22-13b-recovery-design.md`, plan `docs/superpowers/plans/2026-10-07-sweep-branch-22-13b-recovery.md`):**
C-echo + the `SemanticEcho` header `1214c71d` - the untruncated trailing run + the six new `AskReply` fields `0e5c7706` -
`ReplyCapture` (server copy of every reply, 1 MiB head+tail cap, 50 kept) `c0b0c46a` - `PeerReplyFile` (agy-workspace root,
`*` shield gate, nonce request block, 1 MiB bounded read) `a70edff6` - `RecoveryNotice` (one order, one sentence <= 400
characters) `0071a7f0` - the wiring in `AgyView.AskAsync` + `Program.cs` `bc5cf588` - the notices (TRUNCATED / ECHO MISSING /
ANSWER CUT / RESCUED) `45d89fd8` - the four skills in both plugins `3013e8a2`, `e4e6c55d`. Counts: Ls 382 -> 409, Integration
96 -> 114. A fresh-agent comprehension check of the skill paragraph (old wording vs new): the OLD text sent the agent to
`agy_look` and refused the local file - the owner's defect, reproduced; the NEW text fixed it, and found a classic gap (halt
instead of one re-ask) that `e4e6c55d` closed. **Capstone folds:** R1 BS1 - a cut by character count split a surrogate pair - `f503d07b` (`TextCut`); R2 FA1-FA4 - four more raw cuts, one in new code - `c310227f`; R2 CA1 - owner-ruled `ea1fdb5f`: a healthy discipline reply carries no `ReplyFile` / `PeerFile` / `PeerFileStatus` (+255 characters per ask became +23; an ordinary ask keeps `ReplyFile`, +98); `2e3c6a2b` drops a guard the shape consult found redundant. Counts after the folds: Ls 418, Integration 120. NOT verified live: the installed server (needs a release), and the Linux URI form.

- **T1 measured 2026-10-07 (agy language server 1.3.1, Windows):** `GetConversationMetadata` for the live conversation reports ONE workspace, `file:///C:/Users/user/Development/Rust/clavity` (`Uri.LocalPath` = `C:\Users\user\Development\Rust\clavity`), and a RELATIVE write by agy (`.clavity/scratch/b22-t1/where.md`) landed under that folder - D-root holds. The conversation id the metadata call needs is the key of `GetAllCascadeTrajectories`, NOT the `CascadeId` that `agy_status` prints (they differ: `269f29bc...` vs `d7db9a5e...`). The several-workspace tie-break stays "no peer file" (not reproducible here); the Linux URI form is UNMEASURED (CI is windows-latest only).

### §75 — Agy hooks misread an inbox/table the author's editor wrote differently (CRLF on Linux awk, UTF-8 BOM, BSD `date -r`)

**Status:** SHIPPED 2026-10-27 - merged to main (`664f0bac`, `bf8c2c4b`, `c69d7181`) and released in clavity-v26
> **Previous status:** IMPLEMENTED 2026-10-12 - built on sweep/branch-h-s75 (`664f0bac`, `bf8c2c4b`, `c69d7181`)
> **Previous status:** SCHEDULED 2026-10-08 - scheduled - Branch H
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-10-08 from the anomalies conveyor (3 entries, Branch 21 test-audit and re-capstone), pre-existing, not yet planned**

Three verified, pre-existing defects of one class - a hook assumes the file or the platform looks the way the shipping writer produces it:

1. **CRLF under Linux awk.** `.claude/hooks/agy-verify-reminder.sh:94` (separator-row regex `/^\|[-: |]+\|$/`) never matches a CRLF line on Linux awk, so a CRLF `agy-autotrain/verify/assertions.md` reads as "no probe rows" and emits the misleading NOROWS "table separator is missing". MEASURED: Git Bash awk identical for LF/CRLF; WSL gawk 5.3.2 gives NOROWS for CRLF. The same Pending-heading shape (`/^##[ \t]+Pending[ \t]*$/`) is at `agy-autotrain/hooks/agy-curate-nudge.sh:90` - NOT measured on Linux.
2. **UTF-8 BOM inbox gets no snapshot.** `agy-autotrain/hooks/agy-inbox-snapshot.sh:100` - the BOM is part of line 1, the `'# agy observations inbox'*` header test never matches, `hdr` stays 0 and the hook exits 0 BEFORE the destructive drain. MEASURED old (`1da7a9fe`) vs new: 0 `.bak` on LF and CRLF BOM files (plain control: 1). Reachable only by a hand edit in a BOM-writing editor; the same shape likely exists in the other inbox readers.
3. **BSD `date -r`.** `agy-autotrain/hooks/agy-curate-nudge.sh:54` reads the snooze marker's age with GNU-only `date -r "$SNOOZE" +%s`; BSD/macOS `-r` is EPOCH SECONDS, so the 7-day snooze never silences the nudge (same class as §73, which fixed the age gate only). BSD semantics are from the man page, NOT measured here (no macOS).

**Plan shape:** one branch; strip a trailing CR in the awk blocks and a leading BOM in the inbox readers, replace `date -r FILE` with the §73 approach; failing control first for each (WSL for 1, a BOM fixture for 2); item 3 stays unmeasured on a Mac, so test it with a `BASH_ENV` `date` shim as §73 did.

**Built.** Three fixes. (1) A `{ sub(/\r$/, "") }` first rule in the awk programs of `agy-verify-reminder.sh` and `agy-curate-nudge.sh`. (2) A first-line-only UTF-8 BOM strip in the `agy-inbox-snapshot.sh` loop. (3) The curate-nudge snooze age now comes from `find -mmin -10080` instead of GNU-only `date -r` (one-minute granularity). MEASURED 2026-10-12 on gawk 5.3.2 (also mawk and busybox awk): a CRLF `assertions.md` gave the misleading NOROWS, and a CRLF inbox silenced the curate nudge for a 2020 entry (this entry had it as not measured on Linux); a BOM inbox gave 0 `.bak` for BOM+LF and BOM+CRLF against 1 for plain. Under a BSD `date -r` shim a fresh snooze no longer silenced the old code and does silence the new one (fresh and 6-day silent, 8-day nudges). The two unmeasured remainders (BSD `date`/`find -mmin` on a Mac, and the Windows spawn-budget row) are now their own entry, section 100. The entry's claim that the same BOM shape likely exists in the other inbox readers was REFUTED by measurement: `agy-curate-nudge` and `agy-verify-reminder` both read a BOM file correctly because neither tests line 1. Side effect: the `agy-verify-reminder` fixture is now portable to Linux (PATH separator and exec bit), which turns its 4 Linux-only baseline failures green.

### §76 — `PluginInstaller.Clip` can split a UTF-16 surrogate pair

**Status:** SHIPPED 2026-10-08 - merged to main in `17244343`
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ✅ **SHIPPED 2026-10-08 (Branch 4 merged to local main `17244343`; capstone GREEN + test-audit at `7c891a3c`; NOT released, installs come from the release branch) - `e0bde0e2`** — was: ▶ **PROMOTED 2026-10-08 from the anomalies conveyor (Branch 22 capstone R2), low debt, not yet planned**

`clavity-dotnet/src/Clavity.Ls/Install/PluginInstaller.cs:37` cuts process output with `s[..200]`; a pair straddling the cut becomes one U+FFFD in an installer diagnostic (same class as the Branch 22 capstone BS1/FA1-FA4 folds, fixed elsewhere with `TextCut.Prefix`). Fix: use `TextCut.Prefix` and pin it with a row whose 200th character is the first half of a surrogate pair.

### §77 — `check-roadmap-claims.ps1` verifies line COUNTS but never `:N` pointers, so section 14's evidence lines rot silently

**Status:** SHIPPED 2026-10-09 - Check C built on branch sweep/branch-t-format-and-gates (`633e3bf3`) (merged `241b3f31`)
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-10-08 from the anomalies conveyor (Branch 22 T10), tracked debt, not yet planned**

`clavity-dotnet/ROADMAP.md` section 14's skill table cites evidence lines (`:54-56` agy-first, `:216` agy-test-audit, `:89/:92/:103` agy-capstone) that did not hold the quoted text even before the Branch 22 skill edits (capstone Seats/Rotate sat at `:177/:191` at `3013e8a2^`). Fix: either teach the checker to resolve each `file:N` pointer against a quoted anchor, or replace the pointers with anchor text. Decide at planning.

### §78 — The consult guard did not flag an untracked-file breach during a long (backgrounded) `agy_ask`, and review briefs give the peer no sanctioned place to build

**Status:** SHIPPED 2026-10-27 - H and F merged to main (`4119dd34`, `a0c31185`, `3f6526da`) and released in clavity-v26
> **Previous status:** IMPLEMENTED 2026-10-12 - H and F built on sweep/branch-h-s78 (`4119dd34`, `a0c31185`, `3f6526da`)
> **Previous status:** SCHEDULED 2026-10-12 - scheduled - Branch H (together with §70; this line read Branch R, which contradicted the sequence spec and this entry's own legacy line)
> **Previous status:** SCHEDULED 2026-10-08 - scheduled - Branch R
> **Legacy status (verbatim, before the 2026-10-08 normalisation):** ▶ **PROMOTED 2026-10-08 from the anomalies conveyor (Branch 4 plan-panel round 4), not yet planned; slot: the hooks / consult-guard branch, together with §70**

**Observed once, live (2026-10-08, Branch 4 plan panel round 4).** The brief named `.clavity/scratch/b4-plan-panel/` as the peer's only write area and said "name the command and I will run it". The peer nevertheless created `clavity-dotnet/test.cs` and a repo-root `scratch_test/` project (`scratch_test.csproj`, `Program.cs`, `bin/`, `obj/`) - its closing disclosure said it had "tested manually in a scratch program with `dotnet build`". Both were UNTRACKED, so no tracked file changed. `clavity-dotnet/plugin/hooks/agy-consult-guard-post.sh:159` has a `worktree/untracked files` axis, yet NO `VERSION CONTROL CHANGED` alarm reached the driver; the files were found later, by the driver, by chance, while checking `git status`.

**Two findings, one of them unmeasured.**
1. *The guard missed it.* Hypothesis (UNMEASURED): the PostToolUse hook fires when the tool call RETURNS. An `agy_ask` that runs longer than about 120 s returns to the harness as "was moved to the background", while agy keeps working; its completion arrives as a task notification, not as a tool result. The post snapshot is then taken while the peer is still working, and anything it creates afterwards is never compared. Evidence consistent with it: every long ask in that session was backgrounded; the guard's own state directory (`$TMPDIR/claude-agy-consult-guard`) shows hook activity the same day, so the hooks do run. **Measure first:** in a throwaway repository, issue an ask longer than 120 s whose brief makes the peer create an untracked file, and read what the guard says; then repeat with a short ask as the control.
2. *The envelope offers no legal build path.* The learned rule says a named scratch DIRECTORY does not bind a script's output, which lands in its working directory; a brief that wants a build must therefore name an out-of-repository location. The review skills' safety envelope (step 4, "point at files, not summaries") names a scratch directory inside `.clavity/`, which is where a `dotnet build` of a throwaway project is least wanted.

**MEASURED 2026-10-12 (Branch H start; the hypothesis above is CONFIRMED, and a second path found).** Method: the installed plugin's guard hooks (cache `clavity/0.11.0`, byte-identical to `clavity-dotnet/plugin/hooks` for `-pre`, `-post`, `-lib` and `hooks.json`), the real repository root as cwd (a clean tree), and three instructed asks to the live agy that each `touch` an untracked marker file at an absolute path in the repository, each marker deleted afterwards. The briefs were deliberately not review-only; the file creation was the point. One run each, no repeats.
- *Positive control (short ask, the file created at 06:58:29, the ask returned 06:58:46):* the post hook alarmed - `VERSION CONTROL CHANGED ... worktree/untracked files ... ?? s78-probe-control.txt`. So the guard detects this breach class in this setup, which is what makes the two silences below mean something.
- *Path 1, harness backgrounding (the hypothesised one):* a brief that kept agy working through 12 separate `sleep 12` steps, then `touch`. The harness printed `MCP tool ... is still running after 120s. It was moved to the background as task ...`. The guard's state directory last changed at 07:03:52.9, exactly 120 s after the send (about 07:01:50): the PostToolUse hook consumed the baseline at the moment of backgrounding and compared CLEAN. The file was created at 07:06:11 and the task completed at 07:06:14 with the answer in a task notification; no hook output accompanied that notification, and the guard never spoke. A PostToolUse hook does not fire again at completion.
- *Path 2, an early return that is NOT the harness (new):* a brief of a single `sleep 135 && touch <file>`. agy auto-backgrounded the command and ended its own turn with "waiting for it to finish", so `clavity-ls` delivered the reply early as `[PEER STILL BUSY]` (the turn-end path of `docs/agy-ls-assumptions.md` section 7) at 07:00:12, about 65 s after the send and well under 120 s. The post hook ran at that return, compared clean, and the file appeared at 07:01:19, 67 s later. So a breach after ANY early return is missed, not only after a 120 s backgrounding.
- *Not measured:* whether a later consult's baseline silently absorbs a missed file (the second probe's baseline already contained the first probe's file and the guard reported only the delta, which is consistent but was not isolated); a `Notification` or task-completion hook as a place to run a late diff; macOS/Windows behaviour.
Consequence for the fix directions below: (a)'s "run the post check at the task's completion" has no hook to hang on in the PostToolUse model as measured; a late diff would need a different trigger, or the guard must record the baseline for a backgrounded or PEER-STILL-BUSY ask and compare at the NEXT consult, at the next PreToolUse, or at session end. This is a design fork (AGY-FIRST consult, then the owner decides).

**MEASURED 2026-10-12, round 2 - what the hook actually receives.** Method: a temporary PostToolUse hook that logged raw stdin, added in the gitignored `.claude/settings.local.json` (hooks there took effect immediately, mid-session) and removed afterwards; two harmless asks that create no files. One run each.
- *Normal shapes differ:* a Bash payload's `tool_response` is an OBJECT (`stdout`, `stderr`, `interrupted`, ...); an `agy_ask` payload's is a LIST of text blocks, and the payload carries `duration_ms` and `mcp_server`.
- *Path 2 (early `[PEER STILL BUSY]` return, `duration_ms` 78377):* two blocks. Block 0 is the reply JSON and contains `"PeerStillBusy":true`; block 1 begins with the literal `[PEER STILL BUSY]`.
- *Path 1 (harness backgrounding, `duration_ms` 120005):* ONE block whose text is `MCP tool "plugin:clavity:clavity-ls/agy_ask" is still running after 120s. It was moved to the background as task <id> and keeps running; you'll receive a notification ...`. Both inconclusive moments are therefore identifiable from the payload.
- *No second firing:* for the backgrounded ask the hook log held exactly one record (at the 120 s mark); the task completed at 07:20:37 and the log still held that one record 5 s and 40+ s later. PostToolUse does NOT fire again at a background task's completion (measured directly, replacing the earlier inference from the guard's silence).
- *Caution for the build:* the payload also carries the driver's own `tool_input.message`, so a regex over the RAW payload can match a consult that merely quotes these phrases. Match inside `tool_response` only (the jq path the hook already has).

**OWNER RULING 2026-10-12 (AGY-FIRST consult run; the peer recommended D+F, the driver H+F).** Direction: **H + F**, measured first. **H** - when the post hook runs for an ask that is NOT finished (a `tool_response` carrying `[PEER STILL BUSY]` or the "moved to the background" text), it must not stay silent: it emits a loud NOT VERIFIED notice saying the peer may still be working and that the diff-after must be run at completion. No extra process (a match on text already in hand). **F** - the review briefs name a sanctioned build location OUTSIDE the repository. Rejected, each on a verified ground: B (`Stop` withdrawn and `SessionEnd` measured dead, section 14, `:247-248`); A (a baseline held across driver work attributes the driver's own edits to the peer, and the guard's own advice to undo changes would then destroy them); C (clavity-classic has no MCP server, and the early-return path ends the RPC); D alone (it is the manual step the Branch 4 driver skipped in plan-panel rounds 1-4). Built 2026-10-12 as H and F (see the status line). Checked 2026-10-27: the notice is in `agy-consult-guard-post.sh`, the classic copy of that hook is byte-identical (`cmp`), and no pre-hook "open" marker was built; whether a later consult absorbs a file a missed breach left behind is tracked in section 87.

**Detection history, kept deliberately.** The skills' step 5 ("diff after") is the fence and is manual; the Branch 4 driver ran it for the capstone and test-audit rounds but not for plan-panel rounds 1-4, and found the leak only incidentally. Both files were deleted and nothing tracked changed.

**Fix directions (as written before the build; the ruling above chose H and F, built as `4119dd34` and `3f6526da`, and direction (a) was built only in its last form, the NOT VERIFIED notice; a completion-time diff was not, because PostToolUse does not fire at completion, measured above):** (a) make the post check run at the task's COMPLETION, or have the guard record the in-flight baseline for a backgrounded ask and compare at the next consult or at session end; failing that, state in each review skill that a backgrounded ask needs the manual diff-after at completion; (b) have the briefs name a sanctioned build location outside the repository (for example a directory under the system temp folder) and say that a build elsewhere is a breach. **Blast radius:** the plugin pair (`agy-consult-guard-post.sh` and its byte-identical classic mirror, the review skills in both plugins), and `scripts/tests/agy-consult-guard.Tests.ps1` is the suite; the pair must change together and a plugin version bump follows the usual release path.

**SECOND live occurrence (2026-10-08, the agy panel round on the final-sweep spec).** The brief allowed writes only under `.clavity/scratch/final-sweep-spec-panel/` and forbade creating files; the peer's closing disclosure said it "ran command wrappers (PowerShell/Python) to view file contents", and five untracked files appeared in the REPOSITORY ROOT - `all_headers.txt`, `all_numbered_headers.txt`, `headers.txt`, `py_headers.txt`, `leak.txt` (its own grep output). The driver's before/after snapshot caught them (the manual step 5 of the review skills); the consult guard was silent again, on an ask the harness had moved to the background. Deleted; no tracked file changed.

### §79 — The 13b completeness false-flag whose cause is not determined (formerly §29b)

**Status:** SHIPPED 2026-10-09 - re-measured at the start of Branch C: the two undetermined causes were driver errors fixed by §29a (`573914d` the token, `b98315f` the bracket) and the escaped-echo false flag by §74 (`17244343`, `SemanticEcho`); no reproducing case remains (owner delegated, AGY-FIRST aligned)

Split out of §29 on 2026-10-08 so an open sub-item does not hide inside a shipped section. The original paragraph, verbatim:

> 🔴 **§29b — the flag whose cause is NOT DETERMINED — is explicitly OUT of the prerequisite and tracked
> here as debt.** The returned reply satisfies `IsSatisfied` as documented (`TerminalToken.cs:14-21`), so
> either the driver evaluates a different delta than it returns or the peer's escaping defeats the
> matcher; **that must be MEASURED before either side is changed.** An open-ended investigation must not
> gate the sequence — a prerequisite that is unbounded is how a prerequisite phase swallows a schedule.

### §80 — `.no-agy` should make `agy-liveness-check.sh` silent (formerly §31)

**Status:** SHIPPED 2026-10-27 - merged to main (`97466b62`) and released in clavity-v26
> **Previous status:** IMPLEMENTED 2026-10-12 - built on sweep/branch-h-s80 (`97466b62`)

> **Previous status:** SCHEDULED 2026-10-08 - scheduled - Branch H: owner ruled .no-agy makes agy-liveness-check.sh SILENT

Split out of §31 on 2026-10-08. The original sentence, verbatim from §31's header:

> ⚠ **OPEN, deliberately not decided here: whether `.no-agy` should make this hook SILENT rather than announce its suppression.**

**Built.** Under `.no-agy` the hook is now silent: it prints nothing unless an ownership or settings-unreadable note applies (the no-`jq` path has no ownership check, so it is always silent). The ownership notes and the settings-unreadable note still reach the owner, without the suppression sentence. The trade: the model is no longer told at boot why the disciplines are off; the sibling hooks were already silent under `.no-agy`. The owner ruling of 2026-10-08 resolves the open sentence quoted from section 31 above. The owner confirmed this behavior, including the ownership exception, in chat on 2026-10-12.

### §81 — The script suites run one process at a time: a parallel, process-per-file lane for the fast and slow halves

**Status:** SHIPPED 2026-10-12 - `scripts/run-pester-parallel.ps1` with `just test-scripts-fast-parallel` and `test-scripts-slow-parallel` merged to main in `7569bba5` (first lane `4ad8f000`, error-preference fix `15abef58`)

Pester 6 has no parallel runner, and the recorded runtimes (`scripts/tests/_partition.md`) put the slow half at ~1300 s on the owner's machine. This entry records what was measured, what was built, and what the measurement got wrong along the way, so a later reader does not re-derive it.

**Built.** `scripts/run-pester-parallel.ps1` runs each suite file of a justfile recipe in its OWN `pwsh` process, N at a time (default 4). The suite list is read from the `test-scripts-fast` / `test-scripts-slow` recipe (one list, same comment-stripping rules as `test-suite-registration.Tests.ps1`). It is as strict as one `Invoke-Pester`: exit 1 on a failed test, a container that is not `Passed` (a discovery failure counts ZERO failed tests, which the CI sweep also guards), a missing file, a child with no result, or an empty list. `-Exclude <base names>` leaves suites out, names them in the output, and fails on a name that matches nothing; `-ShowMessages` prints each failing row's first message line. `test-scripts-slow-parallel` excludes `hook-spawn-budget` on purpose (§82) and is NOT the full slow gate. The original recipes are untouched.

**Measured (2026-10-12, Linux, 8 cores, two runs each, background load uncontrolled: Xorg/xrdp and other sessions at 9-45% CPU).**

| Half | Single process (today) | One pwsh per file, sequential | 4 at once | 8 at once |
|---|---|---|---|---|
| fast, 32 files | 145 s / 134 s | 319 s / 305 s | 83 s / 87 s | 69 s / 74 s |
| slow, 49 files | 974 s / 925 s | not run | 345 s / 322 s | 295 s / 268 s |

Process-per-file alone is ~2.2x SLOWER than the single process (pwsh + Pester start-up per file); parallelism has to win that back. Every mode gave the identical pass/fail census (fast 630 passed / 59 failed; slow 1181 / 248), the same failing suites, and no change to the working tree. The 59 and 248 are Linux-only failures that the single-process recipe also shows (Windows Job Object counting, `cygpath`, `icacls`, ...). The fast half is bounded by its longest file (~32 s), the slow half by the 8 cores. The real `test-scripts-slow-parallel` run: 48 files + 1 excluded, 1189 passed / 83 failed, 335 s.

**What the measurement got wrong (so nobody repeats it).**
- The runner set `$ErrorActionPreference = 'Stop'` for its own logic and it leaked into the child's Pester run (the tests execute in the same process). A non-terminating error inside a row then became a failure plain `Invoke-Pester` never reports: `agy-anomaly-reminder` went 36 passed / 3 failed through the runner against 37 / 2 plain, deterministically. I first called this a flake; it was not. Fixed in `15abef58`; a parity row runs one fixture through both.
- A `strace -f` exec count used to probe `hook-spawn-budget` dropped `<unfinished ...>` / `<... resumed>` line pairs, which made seven hook rows look nondeterministic. They are not (57 execs in 12 of 12 runs with `strace -ff`). See §82.

Not done, each tracked on its own: §82 (`hook-spawn-budget` under parallel load on Windows), §83 (Windows/CI measurement, and the CI gate's extra checks), §84 (a row that asserts nothing on Linux).

### §82 — `hook-spawn-budget` has never run under parallel load on Windows, so the parallel slow lane excludes it

**Status:** SHIPPED 2026-11-29 - merged in `e5c75983` (PR #153; fix commit `d6a2a382`, audit fold `a5f39d42` adds a row pinning the lane's recipe): `-Exclude hook-spawn-budget` is gone from `test-scripts-slow-parallel` and the README parenthetical is removed; the lane's file list now includes `scripts/tests/hook-spawn-budget.Tests.ps1`, and `run-pester-parallel.Tests.ps1` passes 56/56. The added Windows wall time of the lane is not measured.
> **Previous status:** OPEN 2026-11-28 - measured green under parallel load on Windows (169 of 169 in seven CI runs and in two local parallel sweeps); the owner ruled 2026-11-28 to drop the exclusion, to be built in the test-hygiene PR.
> **Previous status:** OPEN 2026-10-28 - measured: identical counts under the runner at `-ThrottleLimit 4` on Windows (169/169, twice); the suite is still excluded from `test-scripts-slow-parallel` pending the owner's decision to add it

Every row of `scripts/tests/hook-spawn-budget.Tests.ps1` counts processes through a Windows Job Object (`Invoke-JobCountedBash`, `scripts/tests/BashHookHelpers.ps1`) against Git for Windows' `usr\bin\bash.exe`, so all 165 of its failures on Linux are structural and the real measurement cannot run there. The count is meant to be deterministic, but the harness has three wall-clock bounds (the hook exiting within 120 s, its output pipes closing within 10 s, the job draining within 30 s), and the suite's own header records 180-360 ms per process on the owner's machine.

Linux proxy (`strace -ff -e trace=execve` over the real hooks, 82 rows plus a deliberately load-sensitive control, 3 runs idle and 3 under 16 CPU spinners on 8 cores, 498 runs, 0 errors): 0 of 82 rows varied in exec count, idle or loaded. The load was mild (median wall time 1.00x, p95 1.79x, max 2.56x) and the control separated idle from loaded only weakly, so this supports "deterministic counts", not "safe under heavy load". The slowest run was 4.9 s against the 30 s bound; on Windows the same hooks cost several times more per process. Next step: run the suite once on Windows serially and once under the runner at 4-way and compare counts and wall time; only then consider including it.

**MEASURED 2026-10-28 (Windows 11, pwsh 7.6.9, Pester 6.2.0, non-elevated):** with the re-pinned exact counts (§100), the suite passed 169 of 169 serially (583.5 s and 569.3 s) and 169 of 169 inside two full runner sweeps at `-ThrottleLimit 4` (1175.7 s and 1211.6 s, run alongside other suites). The pass/fail count was identical in all four runs; no wall-clock bound tripped. The cost is about 2.0-2.1x its serial time under that load. Not controlled: other terminals and the agy tab, Defender, indexing. Whether to add it to `test-scripts-slow-parallel` (the `justfile` is unchanged) is the owner's call.

**Ruled 2026-11-28 (negotiated with the live peer, owner confirmed):** drop `-Exclude hook-spawn-budget` from `test-scripts-slow-parallel` and refresh its comment and `scripts/README.md`. Correction: the first paragraph's "all 165 of its failures on Linux are structural" is stale; commit `7e5ed74d` turned the Job Object rows into `WindowsOnly` skips, so the suite runs on Linux, mostly as skips. Cost: this suite takes about 2.0-2.1x its serial time under parallel load, so the local parallel lane gets longer (the added Windows wall time is not measured). Fallback if the owner prefers a fast lane: close by ruling, where a Windows CI flake of this suite would reopen section 83 (the Windows CI parallel run), not this entry.

### §83 — The parallel lanes are unmeasured on Windows, and CI does not use them

**Status:** SHIPPED 2026-11-28 - merged to `main` (PR #48 merged, `bd9598c3`) and released; the entry still read IMPLEMENTED after the merge.
**Released:** clavity-v27
> **Previous status:** IMPLEMENTED 2026-10-29 - measured on `windows-latest`; the Windows `dev-scripts` job now runs `scripts/run-pester-parallel.ps1` like the Linux job (branch `ci/s83-windows-parallel-measure`, PR #48). Previous status: OPEN 2026-10-28 - measured on a local Windows box (not a `windows-latest` runner) - CI wiring still OPEN; `.github/workflows/ci-scripts.yml` still ran one `Invoke-Pester scripts/tests`

`windows-latest` has fewer cores and slower process creation than the 8-core Linux box used in §81, and per-file start-up was the dominant overhead there (2.2x), so the Linux speed-ups are not a forecast for CI. `ForEach-Object -Parallel` needs PowerShell 7 (not Windows PowerShell 5.1). The CI sweep also runs checks the runner does not reproduce: that every container ran, that the registration oracle (`test-suite-registration.Tests.ps1`) ran, and a total-count floor. Before wiring the runner into CI: measure it on a Windows runner, and either port those three checks into it or keep the single-process sweep as the gate and use the lanes for the agent inner loop only.

**MEASURED 2026-10-28 (local Windows 11 box, pwsh 7.6.9, Pester 6.2.0, throttle 4; two sweeps each, serial `Invoke-Pester -Path scripts/tests` vs `scripts/run-pester-parallel.ps1 -Directory scripts/tests -MinTests 100 -RequireSuite test-suite-registration`):**

| Run | Passed | Failed | Skipped | Wall |
| --- | --- | --- | --- | --- |
| serial A | 2359 | 0 | 9 | 5794 s |
| runner A | 2359 | 0 | 9 | 4671.6 s |
| runner B | 2359 | 0 | 9 | 4704.3 s |
| serial B | 2359 | 0 | 9 | 6905.8 s |

Counts are identical (84 files, 0 bad containers, 0 no-result). The runner is 1.24-1.48x faster than serial on this box (range across the pairings), far below the Linux figure in §81; serial B ran last and its slowness may be load rather than the method. Not controlled: other terminals and the agy tab, Defender, indexing. This is a developer machine, not a `windows-latest` runner, so CI speed is still unmeasured. The runner has opt-in `-MinTests` and `-RequireSuite` that correspond to the CI sweep's count floor and registration-oracle check, and its summary reports `badContainers` and `noResult`; they were passed in these runs, but the runner was not compared line by line with the CI sweep's three checks. The lane is worth wiring only for the inner loop unless CI time matters, since the gain is about 20-30%.

**Built 2026-10-29 (PR #48).** The AGY-FIRST consult (seam `s83-first`, `[VERDICT: ALIGNED]`) and the owner chose to measure on `windows-latest` before wiring, with the decision rule fixed first: wire the runner only if counts and the skip inventory match, the speed-up is at least 1.3x, and the runs are green. **Correction to the text above:** the Linux job already ran the runner (`-SkipInventory -MinTests 100 -RequireSuite test-suite-registration`); only the Windows job was serial. **Measured on `windows-latest` (4 logical processors, 16 GB), one job, one runner, arms in sequence:** serial 915 s; runner at throttle 4 601 s and 531 s; runner at throttle 2 692 s; every arm 2353 passed, 0 failed, 17 skipped over 84 files, 0 bad containers, 0 no-result, so the counts equal the serial sweep's. A second VM took 830 s to 894 s at throttle 4 and ran no serial arm, so the speed-up varies by VM and is only measured paired on the first one (1.52x and 1.72x at throttle 4, 1.32x at throttle 2). The real CI serial step took 907 s to 1386 s on ten recent runs (median about 1230 s): against that median the runner's 531 s to 894 s is 1.4x to 2.3x, and the worst pairing (fastest serial 907 s against slowest runner 894 s) is about even. `hook-spawn-budget`, the suite most exposed to parallel load, passed 169 of 169 in all seven parallel runs and in a serial run. The first runner arms exited 1 on `SKIP-INVENTORY STALE`: the `## windows` section had been generated on a developer box, and the CI account is elevated, so seven read-deny rows tagged `NotAsRoot` skip there and not on a normal box. The section was regenerated ON `windows-latest` (the only change is those seven conditional rows; a listed conditional row that does not skip is accepted, so it holds on both) and then passed three times in a row. The serial Windows step's four inline checks map to the runner as: failed test or bad container to exit 1, the total-count floor to `-MinTests 100`, the registration oracle to `-RequireSuite test-suite-registration`; a crashed child is an additional failure. The `dev-scripts` job also gained `timeout-minutes: 60`. Not covered: the other steps of that job (the bash verify-gate fixtures and the `clavity-install` suite) are unchanged and still run serially; the speed-up is a CI wall-time gain only, since the free public-repo minutes were never the cost.

### §84 — `agy-anomaly-reminder`'s ".git is a FILE" row asserts nothing on Linux

**Status:** SHIPPED 2026-10-27 - merged to main in `a0151f30` (PR #33): cause determined (dot-prefixed files are Hidden on Linux) and the row's fixture check fixed

`scripts/tests/agy-anomaly-reminder.Tests.ps1:286` (`finds the repo root when .git is a FILE (worktree or submodule), not a directory`) checks its own fixture with `(Get-Item (Join-Path $w '.git')).PSIsContainer | Should -BeFalse`. On this Linux box that `Get-Item` reports "Could not find item <fixture>/.git" every run, yet the row passes under plain `Invoke-Pester` (37 passed / 2 failed for the suite); it failed under `$ErrorActionPreference = 'Stop'` 3 of 3 times (§81). The pass is presumably `$null | Should -BeFalse`, which is not proven here. Either the file really is absent when `Get-Item` runs (then the later `1 untriaged` assertion passing needs explaining) or `Get-Item` cannot see a dotfile there. The row's own comment says it exists to prove `.git`-as-FILE support, so a check that cannot fail defeats it. Fix direction: assert with `Test-Path -PathType Leaf` and find why the item is not found.

**Cause, measured 2026-10-27 (Linux, pwsh 7).** The file exists (`Test-Path` true, `ls` lists it), but PowerShell on Unix marks every dot-prefixed file `Hidden` and a bare `Get-Item` does not return a hidden item: it errors "Could not find item" and yields `$null`; `Get-Item -Force` finds it (`Attributes=Hidden`, `PSIsContainer=False`). `$null | Should -BeFalse` passes, so the check could not fail: with a DIRECTORY `.git` as the fixture the old assertion stayed green. The ancestor of this class is already documented at `scripts/tests/check-plugin-drift.Tests.ps1:255-261`. **Fixed** by asserting `Test-Path -PathType Leaf | Should -BeTrue` plus `Get-Item -Force`; with the directory fixture the old form passes and the new form fails. The `later '1 untriaged'` assertion needs no explanation: the hook's probe is `[ -e ]`, which accepts a file or a directory.

### §85 — The Bash/CLI consult path's unfinished returns are unmeasured, and the harness's backgrounding text can change

**Status:** SHIPPED 2026-10-27 - merged to main in `037e7f86` (PR #34; capstone folds in `df95fcfb`, test-audit fold in the same branch): `agy-consult-guard-post.sh` classifies `tool_response.backgroundTaskId` as cli-timeout or cli-background for a sync or terminal consult (both twins, eight rows)

Classic's `clavity ask` runs through a Bash tool call whose `tool_response` is an object (not the list of text blocks an `agy_ask` returns), and its backgrounding behaviour was never captured. The section 78 hook change classifies only the MCP path, so an unfinished return on the CLI path is still reported as a clean compare.

The harness's backgrounding wording is covered by the `long` class (duration alone) for the MCP path, so a reworded message still gets the notice; the CLI path has no such fallback, because the hook classifies only agy_ask; a Bash payload does carry duration_ms (63 ms on a trivial call, captured 2026-10-12), but what it reads for a backgrounded Bash call was never captured.

**MEASURED 2026-10-27, the method of section 78's round 2** (a temporary PostToolUse hook for `Bash` in the gitignored `.claude/settings.local.json`, which took effect mid-session even though the file did not exist beforehand, removed afterwards; one run each, plain `Bash` tool, harness behaviour at this date). The raw stdin of the hook:

| call | `tool_input` keys | `duration_ms` | `tool_response` keys |
| --- | --- | --- | --- |
| finishes in time | `command` | 93 | `stdout`, `stderr`, `interrupted`, `isImage`, `noOutputExpected` |
| passes its `timeout` (130 s, then 3 s) and is moved to the background | `command`, `timeout` | 130169 and 3451 | the same five plus `backgroundTaskId` and `timedOutAfterMs` (130000 and 3000); `stdout` is `""` |
| `run_in_background: true` | `command`, `run_in_background` | 182 | the same five plus `backgroundTaskId` (no `timedOutAfterMs`); `stdout` is `""` |

So on the CLI path an unfinished return is recognisable by `tool_response.backgroundTaskId` being present, and `timedOutAfterMs` says it was the timeout, not the caller's choice. Duration alone is NOT a usable fallback here: the 3 s timeout case is a backgrounded call with `duration_ms` 3451, far under the MCP path's 120000 threshold. The harness's own text ("moved to the background") is not in the payload at all, only in what the model sees. A `clavity ask` that the caller deliberately sent with `run_in_background` also carries a `backgroundTaskId` and is then an open `send`, not an unfinished compare, which the guard's category (`agy_guard_category`) must keep separate. Not captured: the completion notification (it is not a tool call, so no hook fires).

### §86 — The inconclusive-return path's process allowance (+1) is unmeasured on Windows

**Status:** SHIPPED 2026-11-28 - merged to `main` (PR #43 merged, `d5951ca3`) and released; the entry still read IMPLEMENTED after the merge.
**Released:** clavity-v27
> **Previous status:** IMPLEMENTED 2026-10-28 - measured on Windows: the notice path adds 2 processes, not 1 (70 against 68); the row's `-Max` is now `PostMcp + 2`, built on branch `measure/windows-session`
> **Previous status:** OPEN 2026-10-12 - proven only by a Linux strace proxy (44 -> 45 successful execs); next step: run scripts/tests/hook-spawn-budget.Tests.ps1 on Windows and, if the row differs, set its -Max to the measured count

The row `PINNED consult: MCP agy_ask, inconclusive return (after its pre)` in `scripts/tests/hook-spawn-budget.Rows.ps1` allows `$script:ConsultPin.PostMcp + 1` processes: the one extra is the `jq -nc` inside `emit`, the only process the notice path adds. That suite counts through a Windows Job Object and cannot run on Linux, so the allowance rests on an `strace -ff` count of the real hook (normal return 44, backgrounded return 45, repeated twice, 2026-10-12). Related: section 82 (that suite had also never run under parallel load on Windows; it since has, see sections 82 and 83).

**MEASURED 2026-10-28 (Windows 11, Git for Windows bash, non-elevated, `Measure-BashHookProcesses`, 3 runs per row, identical every time; boot is 2 processes).** The inconclusive-return row spawns 70 processes and the clean `PostMcp` row 68, so the difference is 2, not the 1 the Linux strace count gave (44 -> 45). The extra process on Windows was not identified (the `jq -nc` in `emit` is one; the second is unattributed). A `+1` allowance would be red the moment the pin is lowered to the measured value, so the row now allows `PostMcp + 2`. Section 100 holds the pins.

### §87 — Whether a later consult's baseline absorbs a file that a missed breach left behind is unmeasured

**Status:** SHIPPED 2026-10-27 - merged to main in `037e7f86` (PR #34; capstone folds in `df95fcfb`, test-audit fold in the same branch): an unfinished consult leaves a per-session sentinel and the next consult in the same repository says its baseline absorbs what follows (design agreed with the peer in two negotiation rounds)

In section 78's second probe the baseline already contained the first probe's file and the guard reported only the new delta, which is consistent with absorption but was not isolated. If absorption is confirmed, a breach that lands after an unfinished consult becomes invisible to every later consult, which bears on how loud the NOT VERIFIED notice has to be and on whether a later check should also compare against the last clean state.

**MEASURED 2026-10-27 (Linux, a throwaway git repo, the shipped Pre and Post hooks driven with `agy_ask` payloads, state in a private `TMPDIR`, one run each).** Consult 1 returned unfinished (`duration_ms` 120005, a `[PEER STILL BUSY]` block): Post printed the NOT VERIFIED notice and consumed the baseline. An untracked file was then written (the breach after the Post). Consult 2, finished, with no change during it: Pre wrote a FRESH sync baseline that already contained the file, Post compared equal and printed nothing. The paired control, a new file created DURING consult 3, was reported ("VERSION CONTROL CHANGED DURING A REVIEW-ONLY CONSULT ... worktree/untracked files"). So absorption is confirmed: the sync slot re-baselines on every call (`clavity-dotnet/plugin/hooks/agy-consult-guard-pre.sh:75-86`), and a breach landing between an unfinished Post and the next Pre is invisible to every later consult. It is not pinned by a test on purpose: asserting today's silence would cement the defect.

**Design chosen 2026-10-27 (AGY-FIRST consult, then AGY-NEGOTIATE, two rounds; the owner asked the two of us to agree one design).** Rejected by both: comparing against the old state (B2, B3). Every edit the driver makes between consults would be reported as a possible peer breach, and "unchanged" while the peer is still running would be a false sense of security. Built: (1) when a consult returns UNFINISHED the Post hook writes `<state dir>/<sid>.unfinished`, two lines, the classification and the cwd; no git state is stored. (2) The Pre hook of the NEXT sync consult in the same cwd emits one PreToolUse notice ("baseline absorbs prior state": the previous consult ended unfinished, this baseline absorbs whatever changed since, run `git status --short` once the peer is idle, remove the named file to dismiss). Pre does NOT consume the sentinel, so an aborted follow-up consult does not silence the next one (the peer's own sequence). (3) Only a FINISHED consult's Post in the same cwd clears it, even when that Post reports a change; a finished consult in another repository neither sees nor clears it (the state file is keyed on session id and slot only, `agy-consult-guard-lib.sh:380-384`). (4) No time limit: a TTL would silence the warning exactly when the peer has had longest to write. (5) The existing NOT VERIFIED text gained one sentence. Nine rows, eight mutants; no extra process on any path without a sentinel (the path is `${sf%.*}.unfinished`, not a helper call, because the helper runs `mkdir`).

### §88 — `agy-consult-recovery.sh` spends seconds in its own per-seam loop

**Status:** SHIPPED 2026-10-29 - the marker hoist is merged in `077c40c1`; re-timed on Windows (1031 seams 2.77 to 2.95 s warm, was 3.46 to 4.55 s) and the residual accepted by the owner, see "Closed" below
> **Previous status:** IMPLEMENTED 2026-10-28 - marker paths and existence are resolved once per token above the loop (the owner chose option A after an AGY-FIRST consult); Windows gain not yet measured
> **Previous status:** OPEN 2026-10-28 - reproduces on Windows (3.5 to 4.6 s for the whole hook at 1031 seams, 0.8 to 1.2 s at one seam); a bound is now worth building, not yet built
> **Previous status:** OPEN 2026-10-27 - does NOT reproduce on Linux (0.18 to 0.26 s at 1031 seams); stays open for the Windows session (section 100) where it was measured

Measured in Branch 20 Task 11 (2026-10-06): with every SessionStart hook started together and 1031 seams, `agy-consult-recovery.sh` took 6.2 / 6.0 s although it starts only 8 processes beyond boot. The time is bash's own per-seam loop (glob + keyword match + `-nt` per file), which a process budget cannot see. Its timeout was raised 10 -> 30 s for now; bounding that loop (or pruning concluded seams) is the real fix. Not yet scheduled.

**Re-measured 2026-10-27 on Linux** (1031 synthetic seams of the shape the hook reads, in a throwaway repository, three runs back to back, uncontrolled background load from a browser and the desktop session): 0.257, 0.204 and 0.183 s for the whole hook, 1912 bytes of output. The loop is bash builtins only, so the cost is per-`stat` on Windows Git Bash (every process or path translation costs about 200 ms there), not the algorithm. The AGY-FIRST consult on this branch measured 0.17 s independently. Decision 2026-10-27: no change for Linux; a bound (cache the four marker paths and their mtimes outside the loop, or look only at seams newer than the newest marker) is worth building only after a Windows measurement shows it matters, so this entry joins section 100's Windows session.

**MEASURED 2026-10-28 on Windows** (pwsh 7.6.9, Git for Windows bash, a throwaway repository from `New-HookFixture`, 1031 mixed seams: 257 `loose-*`, the other 774 `agy-capstone-*`, `agy-first-*` and `agy-panel-*`, `Add-FxSeams`; the whole hook through `Invoke-BashHook`, 3 runs each). 1 seam: 1.16 / 0.83 / 0.96 s. 1031 seams: 4.55 / 3.48 / 3.46 s (warm figure 3.5 s; the first run absorbs cold start). The loop therefore costs about 2.5 s here against 0.1 s on Linux, and the whole hook is about 3.7 times slower than at one seam. Control: `bash -c 'sleep 1'` timed with the same stopwatch read 1.21 s. The 6 s of 2026-10-06 was taken with every SessionStart hook started together, so this is the hook alone. Background load was uncontrolled (other terminals, the agy tab, Defender). A first attempt that produced only 4 files (a `switch` rebinding `$_`) was discarded; the file count is now printed and the generator throws on anything but 1031 unique names. The 30 s timeout is not near, but the cost is paid at every session start; the two bounds named above are now justified.

**Built 2026-10-28 (branch `perf/s88-recovery-marker-hoist`, both twins byte-identical).** The agy peer and the owner agreed on option A: the four marker paths (`agy-test-audit`, `agy-capstone`, `agy-panel`, `agy-first`) and their existence are resolved once before the loop into a map, and the per-seam test is the single `-nt`; a token with no marker file has no entry and costs no stat. A cap on iterations was rejected: the glob is in name order, not time order, and the unconcluded counts (`+N more`) need every seam. **Measured on Linux with `strace -f -c` on the real hook** (1031 mixed seams, markers present for two of three tokens): 3749 -> 2979 `newfstatat` calls, output byte-identical (1578 bytes); on a synthetic 1000-seam loop with one marker the saving is a third (3041 -> 2042), which is the ceiling because the marker is still stat-ed inside each `-nt`. The 41 rows pass, and a mutant that keys every seam to the capstone marker turns `a panel seam IS concluded once agy-panel.head is written` red. **Not measured:** the Windows wall time (this box cannot run Windows); the owner re-times the 1031-seam fixture there. A single batch `stat` over all seams (option B) stays open if the figure is still high: it needs nanosecond tie-break parity with `-nt` and a GNU `stat` in both twins.

**Closed 2026-10-29 (Windows re-timing; the owner ruled "close as acceptable").** Re-timed on the owner's Windows 11 box (Intel i3-2310M, 4 logical CPUs; pwsh 7.6.9; Git for Windows bash 5.3.15): the same 1031-seam fixture through `Invoke-BashHook`, 4 runs per arm in each of two sittings (run 1 is cold), the machine at 2 to 25 % CPU after the owner stopped `btop`, an `explorer` that was using about 1.7 cores, and `UninstallMonitor`; Defender, indexing and other vendor services were NOT controlled. Warm: 1 seam 0.80 to 0.98 s; 1031 seams 2.77 to 2.95 s (cold first run 4.0 s); control `bash -c 'sleep 1'` 1.19 to 1.25 s. Before the hoist the same fixture took 3.46 to 4.55 s. A first sitting at 83 to 100 % CPU gave 5.15 to 5.76 s for 1031 seams and is not comparable. Micro-profile (1031 files, Git bash, 3 runs): glob 0.007 s; keyword classification 0.20 s; `[ marker -nt f ]` per seam 1.0 s; `[ -e f ]` per seam 0.52 to 0.55 s; ONE `stat -c '%.9Y'` over every file 0.57 to 0.62 s (exit 0 and one line per file at 1098 paths, 87 KB of arguments). So the floor is the Windows `stat()` call, about 0.5 ms a file, and not process spawns.

AGY-FIRST on option B (seams `s88-batch-stat`, `s88-negotiate-r1`, `s88-negotiate-r2`; two negotiation rounds; agy signed the synthesis, `[VERDICT: ALIGNED]`): one batch `stat` plus a pure-bash fallback would save about 1.2 to 1.3 s (hook ~2.8 s to ~1.4 s) and is NOT built. The hook runs once per session start and uses about 2.8 s of its 30 s timeout; the cost is linear (about 1.9 ms a seam, so roughly 7 s at 3000 seams, extrapolated not measured). Rejected, each with a measurement: archiving concluded seams (the directory holds 1098 `.md` files, 155 `-reply`, 714 recognised, 229 off-convention; no marker can ever conclude an off-convention seam, and 75 citations of `.clavity/seams/<name>.md` in `docs/agy-capstone-ledger.md` (58) and this file (17) would break); fewer stats without a batch (about 0.1 s); reclassifying `fork` / `negotiat*` seams as tokens (about 0.05 s, 101 of the 229 would match; an unrelated `agy-first` marker would then conclude an interrupted capstone negotiation, the unsafe direction for a recovery hook, and the keyword classification is owner-approved 2026-10-04). Agy's first reply was wrong on four points that these measurements corrected (a dangling seam is treated as concluded today, because `[ marker -nt missing ]` is TRUE; its bash version; its seam split; its archive census).

**Reopen if** the owner sets a SessionStart latency ceiling this hook breaches (about 1.5 s), the seam count passes about 3000, or the hook timeout drops to 5 s or less. Then build option B as a code branch (AGY-CAPSTONE and AGY-TEST-AUDIT apply): one `stat -c '%.9Y %n'` over all seams, strict integer `>` on the nanosecond value so equal mtimes keep name order, an ABSENT mtime treated as oldest (what `-nt` does today), a probe for GNU `stat` that falls back to the current loop (macOS has BSD `stat`), both twins byte-identical.

### §89 — Five Pester suites or rows fail on Linux by construction (a shell, a path, a shared session id, a file lock and missing exec bits)

**Status:** SHIPPED 2026-10-27 - merged to main in `46f4d383` (PR #31; the shared session id in `ed910f4a`; items (a), (c), (d), (e) were done on the earlier sweep branch)

Promoted from four local anomalies, each measured on this Linux box on 2026-10-12 and 2026-10-13. None is a product defect; each makes a suite report a failure (or collide with a second run) that Windows does not. (a) `scripts/tests/agy-consult-guard.Tests.ps1:870`, row `actually splits a large file set into chunks`, launches its probe with `sh` (dash on Linux) but the probe sources `agy-consult-guard-lib.sh`, whose bash-only `local batch=()` (`:93`) then fails, leaving `digests=` empty; launching it with `bash` is the candidate fix. (b) The same suite hard-codes `session_id guardtest` (`:31`) and shares the guard state directory under `TMPDIR`, so two concurrent runs collide (measured: solo 58 passed / 1 failed, two concurrent 57 passed / 2 failed each). (c) `scripts/tests/BashHookHelpers.ps1:271`, `Invoke-BashHookEmptyPath`, derives the non-wrapper Git Bash as `usr\bin\bash.exe` two levels above `Get-GitBashOrThrow`, a Windows-only layout: on Linux it yields `/usr/usr/bin/bash.exe` (does not exist), so every row that calls it fails there (`agy-anomaly-dispatch-reminder.Tests.ps1:273`, `agy-anomaly-model-notice.Tests.ps1:217`, and the `agy-anomaly-reminder` empty-PATH row). (d) `scripts/tests/review-relay-scripts.Tests.ps1:370`, row `a failed rebuild leaves no stale collected.md (G4)`, relies on a `FileShare.None` handle blocking deletion, which Linux does not enforce, so the second collect exits 0; it also fails on `main`.

(e) `scripts/tests/fetch-clavity-ls.Tests.ps1` fails 27 of 27 rows on Linux (measured 2026-10-13, Branch R): its fixture writes the `uname` and `curl` shims with `WriteAllText` (no exec bit) and converts paths with `cygpath`, so its own fixture-sanity row finds `/usr/bin/curl` instead of `.../shim/curl`; `scripts/tests/clavity-dotnet-setup.Tests.ps1` (Branch R) shows the portable shape (`chmod +x`, `cygpath` only where it exists).

Fix direction: per row, launch with `bash`, give each run its own session id, resolve the bash path by platform, and skip or re-express the lock row on a platform that cannot enforce the lock (the skip must say why). Each change needs a failing control on Linux and a check that the row still runs on Windows semantics where it can be run.

2026-10-13 progress on branch `sweep/linux-pester-suites` (the shared `guardtest` session id, item (b) in the list above, is NOT addressed and stays open, so the status above is unchanged; commits are cited by subject, because the release replay rewrites every branch sha): item (a), the `sh` probe in the consult-guard chunking row, now launches with `bash` (commit "test(linux): guard cygpath, give shims their exec bit, run the guard probe with bash"); item (c), `Get-GitBashCoreOrThrow` and `Invoke-BashHookEmptyPath`, work off Windows through the shared fixture helpers (commit "test(helpers): cross-platform fixture helpers (no-jq PATH, unreadable/read-only files, shim exec bits, cygpath prelude, dir links)"); item (d), the G4 collect row, uses an unwritable replies directory off Windows and carries an approved NotAsRoot skip as root (commit "test(linux): platform-neutral ast-grep PATH and shim, path separators, native stubs, lock and dot-file rows"); item (e), the `fetch-clavity-ls` shims, get their exec bit and the `uname` stub is platform neutral (the same commit as item (a)). The same branch added the approved-skip gate and the generated per-OS skip inventory to `scripts/run-pester-parallel.ps1` (commits "test(runner): -Directory, an approved-skip gate and a generated skip inventory" and "test(runner): fix round 1 - pin static subset scoping, refuse write on a red run, case-exact vocabulary"), generated the Linux inventory (commit "test(skips): generate the Linux skip inventory"), and `just test-scripts` now runs through that gate.

2026-10-27 final: item (b), the shared `guardtest` session id, is closed. `scripts/tests/agy-consult-guard.Tests.ps1` builds one `guardtest-<guid>` id per run (`ed910f4a`); two concurrent runs went from 75 passed / 8 failed each to 83 / 0. All five items (a) to (e) are now done.

### §90 — The consult guard's git-metadata axis misses a symlinked hook (formerly a local anomaly)

**Status:** SHIPPED 2026-10-27 - merged to main in `037e7f86` (PR #34; capstone folds in `df95fcfb`, test-audit fold in the same branch): `find` lists symlinks too (`-type f -o -type l`) in both twins; two rows (a planted link, a re-pointed link)

`agy_guard_quad` lists `.git/hooks` with `find ... -type f` (`clavity-dotnet/plugin/hooks/agy-consult-guard-lib.sh:451`), and `find -type f` does not list a symlink, but git runs a symlinked hook (measured 2026-10-12: a symlink hook executed on commit). A peer that replaces a hook with a symlink is therefore invisible to the guard. Pre-existing: the library before section 70 had the identical `find` (old line 431). Fix direction: `find ... \( -type f -o -type l \)` (or `-L`), with a failing control that creates a symlinked hook, shows the guard silent, then red-green; the classic twin must be changed in the same commit where it exists.

### §91 — No row pins the 120000 ms boundary of the inconclusive-duration fallback (formerly a local anomaly)

**Status:** SHIPPED 2026-10-27 - merged to main in `037e7f86` (PR #34; capstone folds in `df95fcfb`, test-audit fold in the same branch): rows at 120000 (fires) and 119999 (silent), each red under its mutant

`clavity-dotnet/plugin/hooks/agy-consult-guard-post.sh:80` decides the inconclusive-duration fallback with a comparison against 120000 ms; the suite exercises only 120005 and 40000, so changing `>=` to `>` (or the threshold by a few ms) passes every row. Fix direction: one row each at 120000 and 119999 ms, each proven red under the matching mutant. Low value; it is recorded so the gap is visible, not because a defect is known.

### §92 — The other member builds and the release's own checkouts also build the dispatch branch (formerly part of §63)

**Status:** SHIPPED 2026-10-13 - the four other member builds and the notes checkout take the tag (`f9218a8a`)
**Released:** clavity-v26
> **Previous status:** IMPLEMENTED 2026-10-13 - owner ruled 'fix in Branch R': the same `ref` input on the four builds, passed by umbrella-release.yml, and on the notes checkout; awaiting the release
> **Previous status:** OPEN 2026-10-13 - found while fixing section 63; needs an owner ruling (extend the same `ref` input, or accept)

**Scope of the fix:** the four builds and the `publish` job's release-notes checkout now take the tag. The `release-channel` job's checkout stays on the dispatch branch on purpose: it runs `scripts/ci/advance-release-channel.sh`, release infrastructure that should be the current version, and the script reads the tag's own `plugin.json` through git.

Section 63 fixed only `build-dotnet.yml`, the scope the sweep named. The same naked `actions/checkout@v7` (no `ref:`) is in `build-classic.yml:28`, `build-agy-autotrain.yml:25`, `build-commonmemory.yml:23` and `build-review-relay.yml:23`, and in the `publish` and `release-channel` jobs of `umbrella-release.yml` (`:145`, `:250`). On a `workflow_dispatch` release, every member that records or publishes a built commit therefore builds the dispatch branch, not the tag. The release channel is protected the same way as in section 63 (`advance-release-channel.sh` compares versions), but the release page can still carry assets that do not match the tag. `republish-member.yml` must keep building the dispatch branch on purpose (a hotfix). Fix direction: the same optional `ref` input on each build workflow, passed by `umbrella-release.yml` only, with a row per workflow in `scripts/tests/release-workflow-refs.Tests.ps1`; only a real release proves it.

### §93 — Follow-ups of the Linux/Windows script-suite parity work (tracked debt)

**Status:** SHIPPED 2026-11-28 - items 1 to 10 are done or ruled stale; the last piece merged in `c651db83` (item 10) and released; the three small leftovers moved to section 124.
**Released:** clavity-v35
> **Previous status:** SCHEDULED 2026-10-13 - scheduled - the open items left by the branch that made the script suites run on Linux and Windows

1. The jq-absent rows of `agy-anomaly-capture-reminder`, `agy-anomaly-dispatch-reminder`, `agy-anomaly-model-notice` and `agy-discipline-reaching` assert jq-independent outcomes, so a PATH that still reaches jq passes them (measured by mutating `New-NoJqPath` in `scripts/tests/BashHookHelpers.ps1`).
2. No Pester suite covers `scripts/sync-register-hash.ps1` or `scripts/check-register-hash-synced.ps1` (a new suite needs its `justfile`, `scripts/tests/_partition.md` and `scripts/README.md` pins).
3. `scripts/tests/check-skill-frontmatter.Tests.ps1` (about line 339): two rows are WindowsOnly only because they build a `yq.cmd` shim; an executable bash `yq` shim would let them run on Linux.
4. The Linux CI job `dev-scripts-linux` in `.github/workflows/ci-scripts.yml` lacks the Windows job's coverage floor (`TotalCount -lt 100`) and its test-suite-registration oracle-ran check, so a DELETED suite would go unnoticed (a suite that discovers zero tests IS caught: measured), and it has no `timeout-minutes`.
5. The 12 root-conditional NotAsRoot rows of the Linux section of `scripts/tests/_skip-inventory.md` are derived from source, not observed: verify with one generator run as root.
6. The `## windows` section of `scripts/tests/_skip-inventory.md` does not exist: the owner generates it on Windows (the gate fails closed until then), must reject any NotAsRoot row in a non-elevated generation, and the first Windows run is unmeasured (parallel engine wall time; `Set-TestFileReadOnly`'s MSYS `[ -w ]` probe versus `attrib +R`: replace with `(Get-Item).IsReadOnly` on Windows if it misreports).
7. The child process JSON in `scripts/run-pester-parallel.ps1` travels over stdout in the console code page on Windows, so non-ASCII row names may arrive as `?` (consistent per box, but check when generating `## windows`).
8. Deferred minor items (the temp-dir leak and the stale TIME text are done, see the progress notes; what remains is section 124).
9. `scripts/tests/check-peer-reply-citations.Tests.ps1` (about line 521) holds three raw NUL bytes inside a comment (a written escape that was interpreted, the ROADMAP §49 class); `scripts/check-control-bytes.ps1` scans only tracked `*.md` files, so the gate cannot see it, and git and grep classify the file as binary. Repair the three bytes and widen the scan to tracked `*.ps1`.
10. `scripts/run-pester-parallel.ps1` (the child summary near line 87-91) prints only ROW error messages, and a failing `BeforeAll` leaves every row with an EMPTY `ErrorRecord` while the real message sits only on the container (measured 2026-11-25 on Pester 6.2.0: a top-level `BeforeAll { throw 'boom' }` gives `failed=2`, row message empty, `$r.Containers[0].ErrorRecord` = `boom`). So when `advance-release-channel.Tests.ps1` failed all 10 rows plus its container in 1.8s on the Windows dev-scripts lane (run 44793798498, attempt 1; attempt 2 of the same commit passed), `-ShowMessages` printed the FAILED names and no cause, and the flake cannot be diagnosed from the log. Fix: capture each bad container's first `ErrorRecord` message in the summary and print it under the suite line when `-ShowMessages` is set, with a pinning row that fails a `BeforeAll` and asserts the message reaches the output. Fixed 2026-11-26 in `c651db83`, released in `clavity-v35`: the summary carries `containerMessages` and `-ShowMessages` prints `CONTAINER ERROR: <message>` above the suite's FAILED rows; three rows in `scripts/tests/run-pester-parallel.Tests.ps1` pin it (the two positive ones were measured red with the runner change reverted).

2026-10-27 progress (branch `chore/linux-hygiene`, merged in `46f4d383`): item 1 is STALE - measured, leaving jq reachable on the `New-NoJqPath` path already turns all four suites red because its postcondition throws in their setup; nothing to fix. Item 2 DONE in `fa8ddee1` (`scripts/tests/register-hash-scripts.Tests.ps1`, 11 rows; it also found that `check-register-hash-synced.ps1` accepted the hash quoted anywhere in the file, now anchored on the define line). Item 3 DONE (the yq-version rows run on Linux with a shell shim). Item 4 DONE in `0bead999` (`run-pester-parallel.ps1 -MinTests/-RequireSuite`, the Linux lane passes `-MinTests 100 -RequireSuite test-suite-registration` and has `timeout-minutes: 30`). Item 5 DONE for the observation: the whole scripts suite was run as uid 0 in a container, which found 2 unapproved root failures (fixed) and 4 NotAsRoot rows missing from the conditional list (added). Item 8 partly done: `New-NoJqPath` now removes its temp dir when its own postcondition throws. Item 9 DONE (the three NUL bytes repaired, `check-control-bytes` scans tracked `*.ps1`). Item 9 follow-up 2026-11-18: the pre-push hook glob in `lefthook.yml` still named Markdown only, so a push that changed only a `*.ps1` did not run the gate locally (CI's path filter already covered it); it now globs `**/*.ps1` and `*.ps1` too, pinned by a row in `scripts/tests/check-control-bytes.Tests.ps1`. Not simulated: a real `git push` firing the hook (lefthook's file list comes from the pushed commits); the row compares the glob with the file types the script scans.

2026-10-28 Windows session (branch `measure/windows-session`): item 6 DONE for the inventory (`## windows` written by one non-elevated run of `run-pester-parallel.ps1 -Directory scripts/tests -WriteSkipInventory`: 2359 passed, 0 failed, 9 skipped, 8 static + 1 conditional rows, no `NotAsRoot` row; the gate no longer fails closed on Windows). `Set-TestFileReadOnly`'s MSYS `[ -w ]` probe AGREES with `attrib +R` (measured with controls: writable before, blocked while `+R`, writable after `-R`; `(Get-Item).IsReadOnly` was True while set), so no change is needed. Item 7 CONFIRMED but not as `?`: with the console output code page 437 the child JSON turned an em dash (U+2014) into a hyphen (U+002D) while U+03B1 and U+00E9 survived (measured through the runner's exact transport, `& pwsh -File ... 2>&1 | Out-String` then `ConvertFrom-Json`); many row names contain an em dash. No skipped Windows row has one today, so the inventory is unaffected, but a skipped row with an em dash would be written with a hyphen and no longer match the same row on Linux. Fix shape: set `[Console]::OutputEncoding` to UTF-8 in the child (or write the result to a file). Built later, see the item 7 paragraph below.

**Closed 2026-11-28.** Item 7 shipped (`a1734639`), item 10 shipped (`c651db83`), items 1-6 and 9 are done or stale as recorded above. What remains is three small items (two from item 8 and the root-run observation), now section 124. One new observation from the root run, now part of section 124: `release-lib.Tests.ps1` "fails closed to 'unknown' ... merge-tree exits >1" returns `conflict` under the older git of an Ubuntu 24.04 container; git-version dependent, not root, not yet measured on the CI image.

2026-10-29 Windows session (branch `fix/s93-child-json-utf8`): item 7 was fixed in `a1734639` (released in `clavity-v28`). Reproduced through the real runner on the owner's box (console code page 437): a failing row named with an em dash came back as `em dash - here` and a CJK one as `cjk ?? here`, while U+03B1 and U+00E9 survived; the consequence is that a skipped row with an em dash was written to the generated inventory as `d.skip em-dash`, so the SKIP-INVENTORY gate compared a UTF-8 file with a mangled name and could answer differently per box. Three fixes were measured with an oracle that mirrors the runner's own decode (`& pwsh ... | Out-String`, the PESTER-RESULT line, `ConvertFrom-Json`) against the original as the control: `ConvertTo-Json -EscapeHandling EscapeNonAscii` in the child keeps every name exact under any parent code page and the wire pure ASCII; setting UTF-8 in the child alone is WORSE (mojibake: the em dash became U+0393 U+00C7 U+00F6); UTF-8 on both sides is exact but changes the parent's process-global console encoding. AGY-FIRST (seam `s93i7-fork`, `[VERDICT: ALIGNED]`) chose the first. Corner, measured: a lone surrogate (U+D800) comes back as U+FFFD under it, and the original already lost it across the pipe (`?`), so it is no regression and a source-file row name cannot hold one. The fix is one line in `scripts/run-pester-parallel.ps1`; `scripts/tests/run-pester-parallel.Tests.ps1` gains three rows (the child's raw stdout bytes are all ASCII; every non-ASCII failed-row name decodes exactly, with the hyphen near-miss rejected; the written inventory keeps the em dash when the runner runs under code page 437 in a throwaway pwsh), all three red on the original and green with the fix. The test file stays ASCII (the characters are built from code points). Capstone and test-audit rows: `d293f78f`, `a7dc5007` (both on `main`, in `clavity-v28`).

2026-10-29 Windows session (branch `docs/s93-partition-time`): item 8's stale run-pester-parallel time text is DONE. Measured at the top level on the owner's Windows box (Intel i3-2310M, 4 logical CPUs; pwsh 7.6.9): two solo Pester runs of `scripts/tests/run-pester-parallel.Tests.ps1`, 50 passed / 0 failed, wall 526,9 s and 515,5 s, Pester duration 519,0 s and 511,2 s, CPU 24 to 27 % just before each run; Defender and indexing were not controlled. That is neither the 55,0 s the table carried (a 2026-10-12 to 13 prototype-runner figure) nor the 240 to 270 s the second Windows handoff quoted from the Linux session, so the `_partition.md` row now carries 511,2 s with the range and the machine. Per-box, not a rule. Item 7's fix shipped (`a1734639`); the other item 8 leftovers are section 124.

### §94 — The clavity.svg wordmark names fonts a visitor's browser cannot load (formerly a local anomaly)

**Status:** SHIPPED 2026-10-29 - `6b2d0439`; the owner chose outlining; the wordmark in `site/assets/clavity.svg` is now one `<path>` drawn from Share Tech Mono (SIL OFL 1.1, the first face of the old stack), so it renders the same in every browser, with no font installed Superseded 2026-11-10: the owner removed `site/assets/clavity.svg` from the site (the outlined wordmark still did not match the hero banner's), so `profile.png` is the favicon and nav mark now.
> **Previous status:** OPEN 2026-10-26 - the owner's art; the fix is the owner's choice among outlining the text, inlining the SVG with a web font, or matching the banner's stack

Measured at triage 2026-10-26: `site/assets/clavity.svg:105` sets the "Clavity" wordmark in `font-family="'Share Tech Mono','Orbitron','Courier New',monospace"`. None of the three named faces ships with a mainstream OS, and the page loads the file through `<img>` (`site/index.html:77`), where an SVG cannot fetch web fonts (and check 5 forbids third-party loads anyway), so the wordmark renders in whichever monospace fallback the visitor has and differs from the raster banner's wordmark. The other `<text>` elements in the file use `Arial, Helvetica, sans-serif` (lines 66-85) and are not affected. Options, in rising cost: convert the wordmark text to a `<path>` in the SVG editor (no font dependency at all, the usual answer for a logo); or inline the SVG into the page so a self-hosted font under `site/assets/` can apply; or accept the fallback and change the stack to one that renders the same everywhere. The art is excluded from the checker's scope, so no test guards this.

**Built 2026-10-29.** `ShareTechMono-Regular.ttf` (google/fonts, `ofl/sharetechmono`) read with fontTools, each glyph of "Clavity" transformed to the old text box (105 units, 1 unit of letter-spacing, centred on x=824, baseline y=608; the trailing letter-spacing counts in the centring, as a browser does) and written as one path of 1.7 KB with the old fill and stroke. Rendered with cairosvg and checked by eye: the word sits where the text did. Limits stated: the old text asked for weight 700, which the face does not have, so the outline is the regular weight and is lighter than a browser's synthesized bold would have been; the banner's wordmark is an upper-case wide face, so this does NOT make the SVG match the raster banner (that was the third option, not chosen). The other `<text>` elements still name Arial and are unchanged.

### §95 — The README platform badge says Windows while the install section says cross-platform (formerly a local anomaly)

**Status:** SHIPPED 2026-10-26 - badge changed to Windows | Linux | macOS on the owner's ruling, `d6755e65`
> **Previous status:** OPEN 2026-10-26 - a one-line badge edit awaiting the owner's word on the platform claim

Measured at triage 2026-10-26: `README.md:4` is `[![Platform: Windows](https://img.shields.io/badge/Platform-Windows-lightgrey.svg)]()` while `README.md:61` says the `claude plugin` installs are "Cross-platform (Windows, Linux, macOS)". The badge sits ABOVE the HUMAN ONLY marker (line 6), so an agent may edit it, but what it claims is a product statement: the plugins install anywhere, while the two drivers' own tooling was Windows-first until the 2026-10 Linux parity work (§89, §93). Proposed text once the owner rules: `Platform-Windows%20%7C%20Linux%20%7C%20macOS` for the plugins, or two badges if the drivers' support differs from the plugins'.

### §96 — check_site.py check 6 scans text nodes only, so `claude plugin` inside an attribute value passes (formerly a local anomaly)

**Status:** SHIPPED 2026-10-26 - merged to main in `1a3c3caa` (PR #21, the attribute scan) and `def2c62b` (PR #22, the capstone and test-audit folds)
> **Previous status:** IMPLEMENTED 2026-10-26 - built on branch `fix/site-check6-attributes`: alt, title, aria-label, aria-description, placeholder, input value and meta content are each checked on their own for check 6 (capstone round 1 fold: a value never joins the text around it, and is never a sanctioned command, not even on `<code data-cmd>`); pinned by eleven tests (AGY-TEST-AUDIT round 1 added three and strengthened four, `b7e85c42`)
> **Previous status:** OPEN 2026-10-26 - tracked debt from the Pages-site capstone, stated to the owner at GREEN and not closed

Measured 2026-10-23 on copies of the real page, re-read at triage 2026-10-26: `.github/site-checks/check_site.py` collects page text in `handle_data` (the `page_text` capture), so the phrase `claude plugin` placed in an `alt`, `title`, `aria-label` or `<meta content>` value exits 0, while the same phrase in a text node outside `#install` is CHECK6. The capstone ledger row for `449f02b9..6a82a860` lists "command text inside attribute values unchecked" among the limits stated to the owner. A screen reader voices `alt` and `aria-label`, so an install command there is a rendered install line for that audience. Fix shape: in `handle_starttag`, feed the values of a fixed attribute list (`alt`, `title`, `aria-label`, `aria-description`, `content` on `<meta>`, `placeholder`, `value` on inputs) into the same capture, pinned by one test per attribute plus a control that `data-cmd` inside `#install` still passes.

### §97 — check_site.py does not check navigation carriers: form action, a ping and meta refresh (formerly a local anomaly)

**Status:** CLOSED-BY-RULING 2026-10-26 - closed by ruling, see Non-goals / accepted limitations

Measured 2026-10-23 on copies of the real page: `<form action="https://evil.example/">`, `<a ping="...">` and `<meta http-equiv="refresh" content="0;url=https://evil.example/">` all exit 0. The checker's own docstring (`.github/site-checks/check_site.py:33`) records "Form action, a ping and meta refresh are navigation and NOT checked", and the capstone ledger row for `449f02b9..6a82a860` lists them as deliberately unchecked. The guarantee check 5 makes is zero third-party LOADS on page view; none of the three fires without a user action, so they fall outside it. The page has no form and no refresh today.

### §98 — check-injected-context.ps1 resolves a `../` reference that ends in `...` differently on Windows and Linux, so the local gate is red on a green main (formerly a local anomaly)

**Status:** SHIPPED 2026-10-27 - merged to main in `46f4d383` (PR #31; fix `8f778752`, capstone fold `cb44d778`): a leaf of three or more periods is not a path candidate, so the gate agrees on both operating systems

Measured 2026-10-26 on main `4f68e8e9` (Linux, pwsh 7.6.8): the gate reports one violation, `agy-autotrain/skills/agy-curate/SKILL.md` `broken: ../../../seed/...`. The token is prose at `SKILL.md:56` ("NOT a repo-relative `../../../seed/...` path"), where `...` is an ellipsis, not a path. `Test-IsPathCandidate` admits every token that starts with `../` (`scripts/check-injected-context.ps1:474`) and `Resolve-Reference` then takes `[System.IO.Path]::GetFullPath` of it (`:630-633`). On Linux that returns `<root>/seed/...`, which no tracked path matches, so `broken`. CI runs the gate on `windows-latest` only (`.github/workflows/ci-injected-context.yml`), and on Windows .NET path normalization removes trailing periods from a segment (documented; not measured here), so the same token resolves to `<root>\seed`, a directory that holds a tracked file, and reads `ok`. The earlier observation that CI for PR #20 reported one violation while a Linux checkout reported two is this same split: the second finding was never visible to the Windows job.

Two consequences, both worth closing: a Linux maintainer cannot run the gate green on a clean main, and a `../x/...` token can hide a genuinely broken reference from the Windows job. Fix shape (not chosen here): treat a token whose leaf is all periods as not a candidate (a one-line rule beside `:474`, with a Pester row for `../a/...` on both outcomes), and consider running the gate on `ubuntu-latest` as well so OS-specific resolution is seen in CI; rewording `SKILL.md:56` alone would hide the gate defect.

**Fixed 2026-10-27.** `Test-IsPathCandidate` (`scripts/check-injected-context.ps1`) returns false for a last segment matching `^\.{3,}$`. The first draft used `^\.+$`, which also matched `.` and `..` and hid a broken `../x/..`; the capstone caught it and the fold keeps those as candidates (a fixture document now runs through the CLI to prove a broken `..`-terminated reference still exits 1). Running the gate on `ubuntu-latest` as well, which this entry suggested, was not done; the local gate is now green on Linux.

### §99 — The golden-header snapshot ring stamps slots with hex Stopwatch ticks, so the name-ordered prune can evict the NEWEST snapshot (formerly a local anomaly)

**Status:** SHIPPED 2026-10-26 - merged to main in `4745bce7` (PR #24; fix `208ef324`, capstone fold `782f7fd5`, test-audit fold `87a3c54c`): UTC `yyyyMMdd-HHmmss` plus a zero-padded counter, legacy hex-tick slots evicted before any dated slot, the just-written slot held out of the prune, pinned by fifteen ring tests
> **Previous status:** IMPLEMENTED 2026-10-26 - fixed in `208ef324` on branch `chore/anomaly-triage-2026-10-26`: UTC `yyyyMMdd-HHmmss` plus a zero-padded counter; legacy hex-tick slots are evicted before any dated slot; two new tests pin the stamp shape and the legacy-first eviction
> **Previous status:** OPEN 2026-10-26 - tracked debt from anomaly triage; shipped in clavity-v26; the two pinning tests fail or pass depending on the machine's uptime

`GoldenHeader.Commit` names each ring slot `{path}.{Stopwatch.GetTimestamp():x}{counter:x}.bak` (`clavity-dotnet/src/Clavity.Ls/GoldenHeader.cs:293`, introduced by `6f4df7ec` on 2026-10-12 in place of an InvariantCulture `yyyyMMdd-HHmmss` stamp) and prunes with `OrderByDescending(f => f, StringComparer.Ordinal).Skip(SnapshotKeep)` (`:306-307`). A hex tick count has no fixed width and restarts from a small value at every boot, so ordinal name order is neither time order nor stable across restarts: ordinal order of such strings follows their leading hex digit and their width, not their magnitude, so after a reboot or a width rollover (`0xff...f` to `0x100...0`) new slots can sort below older ones, and the prune then deletes the slot it has just written, on every commit, once the ring is full - the exact failure `Commit_prunes_the_OLDEST_slots_and_keeps_the_newest` was written to catch. Measured 2026-10-26: on a Linux box whose stamp was `1002e43028c55`, `Commit_prunes_the_ring_to_the_retention_limit` and `Commit_prunes_the_OLDEST_slots_and_keeps_the_newest` (`clavity-dotnet/tests/Clavity.Ls.Tests/CliVerbsTests.cs`) failed 3 of 3 runs (the stamp sorts below the seeded `20260101-*` names, so the real snapshot is the one evicted), while the same tests passed on CI at `bf4b9a8d` and failed on CI at `bd5989ab` eleven minutes later with no change to the product or the tests. The test comments at `CliVerbsTests.cs:243-248` still describe the one-second date stamp that no longer exists.

Fix shape (not chosen here): a fixed-width, time-ordered stamp - UTC `yyyyMMdd-HHmmss` plus a zero-padded counter suffix keeps uniqueness under rapid commits without giving up order - or sort the ring by a parsed key rather than by name; then re-read the two tests' comments against the new stamp. The fix touches shipped behaviour, so it carries the usual gates.

### §100 — Windows process-count pins and one spawn-budget row were never run on Windows, and BSD `date`/`find -mmin` were never run on a Mac (formerly buried in §70 and §75)

**Status:** SHIPPED 2026-11-28 - the Windows half merged in `d5951ca3` (PR #43) and was released; the BSD check that needs a Mac is now section 123.
**Released:** clavity-v27
> **Previous status:** OPEN 2026-10-28 - the Windows half is done on branch `measure/windows-session` (pins lowered to the measured counts, the snooze row measured at its limit of 9); only the BSD `date`/`find -mmin` check on a Mac remains, and it cannot be done without a Mac
> **Previous status:** OPEN 2026-10-27 - split out of sections 70 and 75 when they were marked SHIPPED; next step: one run of `scripts/tests/hook-spawn-budget.Tests.ps1` on the owner's Windows box, together with section 86

Two measurements the shipped fixes left behind, each stated as the entry that built the fix recorded it. (1) From section 70: the WINDOWS process counts. `$ConsultPin` in `scripts/tests/hook-spawn-budget.Rows.ps1` was NOT lowered, because the budget suite runs on Windows only, a pin below the real count would turn red there, and an agy projection of "111 to 54" was inferred (2 Windows processes per external command) and withdrawn. The pins are ceilings, so the suite stays green; re-pin them from a Windows run. (2) From section 75: the Windows spawn-budget row `worst: snooze expired + 16 recent entries` was not run, and BSD `date`/`find -mmin` semantics are read from documentation and shimmed, not run on a Mac (the snooze age now uses `find -mmin -10080`). The Windows part rode the same run as section 86. The Mac part moved to section 123.

**MEASURED 2026-10-28 (Windows 11, non-elevated; 3 runs per row, identical; boot 2).** `$ConsultPin` was re-pinned from the run, replacing the inferred ceilings: PreMcp 111 -> 65, PreAsk 114 -> 68, PreSend 117 -> 71, PostMcp 114 -> 68, PostAsk 117 -> 71, PostAwait 126 -> 80 (the agy projection of "111 to 54" in section 70 was wrong; 65 is the measurement). The whole suite was then run serially twice with the new pins: 169 passed, 0 failed, 583.5 s and 569.3 s. The row `worst: snooze expired + 16 recent entries` ran and spawns exactly 9 processes, its `-Max 9`, so it has no slack. Background load was uncontrolled (other terminals and the agy tab were open; Defender and indexing were not looked at).

### §101 — `clavity-ls start` allowed several Claudes in one folder, so a second one found the first one's work already done

**Status:** SHIPPED 2026-10-27 - merged to main in `c5113073` (PR #29; feature `6d277bd1`, capstone fold `8ab15694`, test-audit fold `af1bf376`, Windows drive fix `7cf0f0a3`): a held lock per resolved folder, taken by every `start` before it opens anything

Owner request, 2026-10-27: make `start` refuse to start in the same folder, "otherwise the first session starts work and the second finds the work implemented". Until now only `start --attach` was guarded, by the per-SESSION lock of section 65 (one Claude per agy); a plain `start` mints a fresh session id, so two ran side by side, and `clavity-ls agy` twice plus one attach to each was a SUPPORTED way to get two agy+Claude pairs in one folder (the code printed "for another Claude in this folder, run `clavity-ls agy`", and a test pinned that text). **This reverses that part of section 65 on purpose.**

**Built.** Every `start` (plain and `--attach`) takes an exclusive lock on `~/.clavity/agy-folder.<first 16 hex of sha256 of the folder's resolved path>.lock` right after the folder is decided and checked, before the log directory, the pairing doc, the agy tab or the session lock, and holds it until its Claude ends (the OS drops it on a kill too, measured for the session lock in section 65). A second `start` in the same folder exits 1 with a message that names the folder and points at `git worktree`. A lock that cannot be taken for a reason of its own (an unwritable `~/.clavity`, a file name the filesystem refuses) is reported as that reason, never as a running session (`SessionLock.TryTakeChecked`). The key resolves every symbolic link one hop at a time, for the last component AND every parent, the way `realpath` does (a link's target is spliced in before any `..` applies, so `l1 -> l2/../repo` with `l2 -> deep/sub` lands in `deep/repo`; capstone round 1 measured that collapsing the text first picks another folder), because `DirectoryInfo.ResolveLinkTarget(true)` follows only a link at the last component (MEASURED 2026-10-27 on Linux: it returns null for `/srv/linkdir/repo` when `linkdir` is the link); case is folded on Windows and macOS. `StartArgs` now resolves a relative folder against the injected current directory. The "for another Claude in this folder" hint is removed. AGY-FIRST was run on the design (verdict aligned); its advice to resolve links with `ResolveLinkTarget` was refuted by the measurement above.

**Not covered, stated so nobody assumes it.** `clavity-ls --mcp` (Claude Code started by hand) cannot be guarded: Claude Code starts it for every `claude` in the folder, even `claude mcp list` (section 65, Fork 3). `clavity-ls agy` is not guarded, since it must run while an attach starts. Windows directory junctions and mapped or UNC aliases of one folder are read through the same link API; measured 2026-10-28 (see section 103): junctions and symlinks resolve, a `subst` drive and a UNC path did not, and section 103 now resolves a `subst` drive and a loopback admin share (a real network share is still not); bind mounts are not resolved. A lock filesystem without locking (some NFS) can make an `IOException` look like a holder, because a failure counts as contention when the lock file exists afterwards. A case-sensitive macOS volume would treat two folders that differ only in case as one.

### §102 — `[13b] TRUNCATED REPLY` fired on complete `adversarial-panel-review` replies because the brief's token and the driver's token disagreed

**Status:** SHIPPED 2026-10-28 - merged in PR #35 (`b2bb1df5`): the TRUNCATED REPLY notice names the expected token and quotes the last line it saw, and the panel skill defines its terminal token

Reported by the owner from a parallel session that drives the `flux` project: the driver returned many truncated flags although agy's replies were complete and retrievable from the reply file. MEASURED 2026-10-27 over 250 distinct agy results in that project's transcripts (`~/.claude/projects/-home-user-Development-Rust-flux/*.jsonl`): 69 carried `[13b] TRUNCATED REPLY`, and 56 of those (81%) ended on a complete `[VERDICT: ...]` line; the other 12 ended mid-sentence. In the session running at the time, 8 of its 9 flags were of the first kind. `[13b] ANSWER CUT` (32 of 250, a reply over 16000 characters whose whole text is in the file) was correct and non-blocking, and is unchanged.

**Cause.** The driver requires, for `adversarial-panel-review`, a last line that starts with `PANEL VERDICT` (`DisciplineContract.cs`, `TerminalToken.IsSatisfied`, case-sensitive on purpose). The panel skill said to close every round with "a single-line PANEL VERDICT" and its pasteable clause told the driving model to demand "the terminal token", but never said what that token is for a panel. The flux model's briefs asked for a PANEL VERDICT line and ALSO for "exactly one of `[VERDICT: ALIGNED]`, `[VERDICT: NEGOTIATE - ...]`, `[VERDICT: REJECTED - ...]`" (the vocabulary of agy-first, agy-capstone and agy-test-audit, borrowed because the clause named no other), agy obeyed the second, and the driver flagged the reply. The old notice named neither the token nor the line seen, so the model could not tell the cause from a cut reply and recovered from the reply file every time; its memory recorded "every adversarial-panel agy_ask returns TRUNCATED REPLY even when complete".

**Decision (AGY-FIRST consult 2026-10-27, owner chose A + C).** Built: (A) `RecoveryNotice.TerminalDetail` adds "(expected a last line starting with 'PANEL VERDICT'; the last non-blank line was '[VERDICT: GREEN]')" to the notice, a specific hint for exactly the panel mismatch, no quoted line when the Answer is itself cut at the cap (its last line is not the reply's), and `TerminalToken.LastLine` supplies the line; (C) both plugin twins of the panel skill now carry a payload clause defining the closing line (`PANEL VERDICT: <outcome>`) and an explicit ban on demanding `[VERDICT: ...]` for a panel round, and `scripts/check-agy-discipline-skills.ps1` pins both. Rejected by the consult and by measurement of the design: accepting a `VERDICT:` line for the panel too (a reply cut right after a QUOTED verdict line would pass as complete, and a panel has no ALIGNED state; the same file records that the table once said `VERDICT:` and flagged every findings-bearing panel round), and a caller-supplied token parameter (a wrong brief would then certify itself, the compliance theatre `DisciplineContract.cs` was written to end).

**Not built, stated so nobody assumes it.** A model that never reads the skill still writes the contradictory brief once; the notice now makes the cause visible on the first flag instead of the tenth. Running flux sessions that cached the old brief wording keep flagging until the brief changes.


### §103 — The folder lock key does not resolve a `subst` drive or a UNC alias of the same folder (split out of §101)

**Status:** SHIPPED 2026-11-28 - merged to `main` (PR #47 merged, `0c378b7b`) and released; the entry still read IMPLEMENTED after the merge.
**Released:** clavity-v27
> **Previous status:** IMPLEMENTED 2026-10-28 - on Windows the key now follows the link walk with the kernel's final path (`GetFinalPathNameByHandle`), and a loopback admin share is mapped back to its drive; measured on `windows-latest`, see "Built" below
> **Previous status:** OPEN 2026-10-28 - measured on Windows: junctions and symlinks give the same key, a `subst` drive and a UNC path give a different one, so a second `clavity-ls start` through either spelling is not refused

Section 101 said Windows junctions and mapped or UNC aliases "were NOT measured". Measured 2026-10-28 (Windows 11, non-elevated, the real `FolderKey.cs` compiled with `Add-Type`, `Canonical(folder, ignoreCase: true)`; controls: a lower-case spelling and a trailing slash of the real path give the SAME key, a sibling folder gives a DIFFERENT one). Same key as the real folder: a junction as a PARENT component (`T\jct\repo`, `jct` -> `T\real`), a junction as the LAST component, and a symbolic link (creation worked without elevation on this box). NOT resolved: `subst Q: T\real` then `Q:\repo` keys as `Q:\REPO`, and `\\localhost\C$\...` (reachable without elevation) keys as `\\LOCALHOST\C$\...`. Neither is a reparse point that `DirectoryInfo.LinkTarget` reports (a `subst` drive is a DOS device mapping, a UNC path is another namespace), so the lock file names differ and two Claudes can run in one folder, which is what section 101 set out to prevent.

Fix shape (not chosen): resolve the final path of an opened directory handle (`GetFinalPathNameByHandle`; not tried here) instead of, or after, the link walk, then fold case; a UNC admin share would still key as `\\localhost\...` unless it is mapped back to a local path, so the realistic scope is the `subst` and mapped-drive cases plus a documented limit for network paths. Reopen the section 101 claim only if the owner wants these closed.

**Built 2026-10-28 (branch `fix/s103-folder-key-subst`, PR #47).** The AGY-FIRST consult (seam `s103-key-first`, `[VERDICT: ALIGNED]`) and the owner chose option A with a loopback-only UNC rule, and Windows CI as the oracle because this box is Linux. After the existing link walk, `FolderKey.Canonical` opens the folder on Windows (`CreateFile`, `FILE_READ_ATTRIBUTES` rather than `GENERIC_READ` so a folder that may be entered but not listed still opens, `FILE_FLAG_BACKUP_SEMANTICS`) and takes `GetFinalPathNameByHandle`, strips `\\?\` and `\\?\UNC\`, then folds case; before that `RewriteLoopbackAdminShare` writes `\\localhost\C$\x` and `\\127.0.0.1\C$\x` back as `C:\x`. Any failure (folder gone, access denied, missing export) keeps the lexical key, so the lock never stops a launch. Linux and macOS are unchanged. **Measured on `windows-latest`:** `A_subst_drive_gives_the_same_key_as_the_real_folder` and `A_loopback_admin_share_gives_the_same_key_as_the_real_folder` pass (570 and 168 tests green), and with the final-path step disabled those two rows, and only those, go red (568 passed, 2 failed). Not covered, stated so nobody assumes it: a real network share and this machine's own host name still key as written; `GetFinalPathNameByHandle` on a path whose volume is a ReFS or network redirector was not measured. **Test audit 2026-10-28:** the retry and failure branches of the final-path read are split out as `FolderKey.FinalPathFromQuery` and pinned on every platform with a fake query (five logic mutants, each turning its own row red). An 8.3 short name keys as its long name with or without the final-path step, because `Path.GetFullPath` already expands it (MEASURED on `windows-latest`: with only the step disabled the 8.3 row stays green, and only a mutant that disables both turns it red), so the lock file name of a short-name user never changed. `GetFinalPathNameByHandle` with `FILE_NAME_OPENED` instead of `FILE_NAME_NORMALIZED` also passes every row on that runner, an equivalent mutant there.

### §104 — The session-start notice "N unrecognised seams are not shown" grows with every off-convention seam and is never cleared (split out of §88)

**Status:** SHIPPED 2026-11-28 - merged to `main` (PR #55 merged, `6f8be1fb`) and released; the entry still read IMPLEMENTED after the merge.
**Released:** clavity-v28
> **Previous status:** IMPLEMENTED 2026-10-29 - new seams are born recognised (the four discipline skills now name the seam file with the discipline word) and the remainder line is shorter but keeps its instruction; the seams already on disk stay counted, and what rank 2 lists is unchanged (branch `fix/s104-seam-keyword`)
> **Previous status:** OPEN 2026-10-29 - raised by the AGY-FIRST consult on §88; the owner asked for a tracked entry; no option chosen

`agy-consult-recovery.sh` prints `<N> unrecognised seams are not shown. If you are resuming work you cannot see listed above, list .clavity/seams/ yourself before starting.` on every SessionStart (`clavity-dotnet/plugin/hooks/agy-consult-recovery.sh:256`). Measured 2026-10-29 on this repository: 1098 `.md` seams, 155 `-reply`, 714 with a recognised token, 229 off-convention (no token, so no marker can conclude them; the notice said 228 at the start of that session). The count only rises: seams cannot be archived without breaking 75 path citations (§88), so the line is permanent context noise here, and it grows with each new off-convention seam. It is a context cost, not a time cost.

Safe routes, from the §88 consult (none chosen): (1) make the skills write their discipline keyword into the seam file name, so new seams are recognised at the source and no hook heuristic changes; (2) shorten or rate-limit the notice wording (line 256 only). NOT safe, measured: classifying `fork` / `negotiat*` seams as `agy-first` (101 of the 229 match). A later `agy-first` marker would mark an interrupted capstone or panel negotiation concluded (`[ "$_marker" -nt "$_s" ]`, lines 173 to 175) and the recovery line would never fire for it; the hook's own rule is that a reader whose job is recovery errs loud (line 94), and the keyword classification is owner-approved (2026-10-04), so any change to it is an owner ruling plus a Pester change.

**Built 2026-10-29.** AGY-FIRST (seam `s104-notice-first`, `[VERDICT: ALIGNED]`) and the owner chose route (1) plus a trimmed remainder line that KEEPS the instruction. `agy-first`, `agy-capstone`, `agy-test-audit` and `adversarial-panel-review` (both plugin twins, byte-identical) now tell the driver to name the seam `<topic>-first.md`, `<topic>-capstone-r<N>.md`, `<topic>-test-audit.md` and `<topic>-panel-r<N>.md`, with the reason; the hook's two remainder lines read `N unrecognised seams are not shown. Resuming unlisted work? List .clavity/seams/.` (136 to 81 characters for the first, counted with a one-digit N). Two Pester rows: S104-a builds the file name each skill tells the driver to use and runs the hook on it (it must list it under that skill's own token, never as unrecognised; a distractor `<topic>.md` is still unrecognised), S104-b pins the shorter line and the surviving instruction. Five logic mutants each reddened their own row (agy-first back to `<topic>.md`, capstone naming `first`, a panel name without the word, the long wording restored, the instruction dropped), and three more after the capstone round 1 fold (the round parse broken, so `r1` degrades to `r?`; the could-not-be-named line with its instruction dropped, and with the long wording). **Limits, stated:** (a) the seams already on disk stay in the count for ever (229 on the Windows box that measured it, 22 on the Linux box, which has 71 seams in all); only the growth stops. (b) A skill is prompt guidance: a driver or human can still write a seam with any name, and it then lands in rank 2. (c) The recovery hook is read-only (the 31b zero-footprint gate), so a cross-session rate limit is not available.

The remaining owner ruling (whether the session-start list may stop backfilling unrecognised seams) moved to section 125.

### §105 — `clavity-ls start --profile <name>` sets up and launches Claude under an agent-profile profile

**Status:** SHIPPED 2026-11-28 - merged to `main` (PR #93 merged, `5a301cd1`) and released; the entry still read IMPLEMENTED after the merge.
**Released:** clavity-v29
> **Previous status:** IMPLEMENTED 2026-11-03 - `start <folder> --profile <name>` creates the profile with `agent-profile`, installs `clavity` and `superpowers` into it, and launches Claude with `CLAUDE_CONFIG_DIR` set (branch `feat/start-profile`; commits `ceac8de0` parse, `d9a6bfb6` + `c0d49450` ProfileJson readers, `3b13eb91` ProfileSetup, `8bc25a1c` + `949164d1` StartFlow wiring and bounded RunCaptured)

Spec: `docs/superpowers/specs/2026-11-03-start-profile-design.md`. Panel history: 3 agy rounds, not GREEN, builder check clean.

**Built 2026-11-03.** `--profile <name>` follows the folder (either order with `--attach`). `start` runs `agent-profile claude create`, reads the directory from `agent-profile claude doctor --json`, installs `clavity@clavity` and `superpowers@superpowers-marketplace` (adding the marketplaces if absent), enables them if disabled, then launches Claude with `CLAUDE_CONFIG_DIR`; a differing ambient value is overridden with a one-line stderr notice; a setup failure exits 1 with nothing opened; setup is serialised per profile name; the agy tab does not get the variable. The manual `CLAUDE_CONFIG_DIR` route stays documented (README EN + EL).

**Not measured when it merged:** a Windows run (that box was Linux). **Measured 2026-11-03 on Linux with the real `agent-profile` 0.1.1 and `claude`, scratch profile:** first `start --profile` ran create, doctor, then for each plugin list, marketplace list, `marketplace add`, `install <id> -y --scope user`, list, and both plugins were installed (`clavity` 0.14.0, `superpowers` 7.0.1) with `-y` and stdin not a TTY; a second run issued only create, doctor and two lists (no add, no install); six concurrent `agent-profile claude create` pairs were all safe (exit 0, one "created", one "already exists"). Not measured: the Claude launch itself (the scratch run stopped at the agy pairing wait), the install timeout path, and `install --marketplace` as a one-command replacement; plugin versions are not pinned (the latest is installed); the `agent-profile` repo-mapping fallback is an owner non-goal.

### §106 — `AgyView` reads the wall clock directly, so deadline tests wait real time and flake under load

**Status:** SHIPPED 2026-11-18 - `AgyViewOptions.TimeProvider` (default `TimeProvider.System`, so a real run is unchanged) now drives the idle-wait budget, the per-window timer, the progress and diagnostic elapsed figures, the generation clock and the boot-race deadline and poll delay (`e4bed8b0`); the windows-latest flake `AskAsync_reports_STALL_when_a_clamped_window_is_cut_short_by_the_servers_own_timeout` (run 44232436767, 2 of 3 attempts) and its clamped-no-progress sibling run on a `FakeTimeProvider` with minute-long windows and a 30 s real bound, so a timer that ignores the injected clock fails instead of passing slowly (`a34e52b6`); the boot-race test costs under a second instead of a real 10 s and still reaches the unreadable log nine times, pinned by an exact poll count (`6a5a6fe1`). Each conversion was proven by a mutant that turns it red: a real window timer, a real clock read at the budget remainder, the progress and report elapsed, the deadline check and its `>=`, the deadline start and the poll delay. The residual is section 113.
> **Previous status:** OPEN 2026-11-04 - nothing built; found by the 2026-11-04 repo review. `AgyView` computes its boot-race deadline, idle-wait budget and progress timings from `DateTime.UtcNow` (in `ConnectAndResolveAsync` and `WaitForConversationFullyIdleAsync`), so the integration tests that exercise a deadline must let real seconds pass. `Boot_race_reached_empty_then_cli_log_unreadable_keeps_waiting_for_human` failed 2 of 3 runs under heavy machine load with a 2s budget and passed 3 of 3 alone; it now uses 10s, which fixes the flake by spending 10s of every run. Next step: inject a `TimeProvider` into `AgyViewOptions`, drive the deadline from a fake in the boot-race tests (the siblings in `AgyChannelDownTests.cs` still use a real 2s budget), then drop the budgets back to something near zero.

### §107 — Findings from the 2026-11-04 repo review that were deliberately not fixed

**Status:** CLOSED-BY-RULING 2026-11-28 - closed by ruling, see Non-goals / accepted limitations
> **Previous status:** OPEN 2026-11-04 - each item below was reviewed, verified where stated, and left out of the fix commits on purpose. Pick them up individually.

- ~~`ProfileSetup` takes the per-profile lock AFTER `agent-profile claude create` and waits `NetworkTimeout` for it, although a holder can run about four network steps. Measurement on file (§105) shows concurrent creates are safe, and ten tests pin create-before-lock, so only the wait length is open.~~ Closed 2026-11-18: a second run now waits `ProfileSetup.LockWait`, the sum of every timeout `Configure` can spend under the lock (690 s today, not 120 s: a holder runs `doctor` plus, per plugin, three local and two network steps) plus a 60 s margin for the process-exit slack `BoundedProcess` adds around each step (750 s), pinned by an invariant test over the worst-case install that computes that slack from the real values. A free lock is still taken silently by a non-blocking first probe; only a contended one prints `clavity: waiting for profile ... setup` before the long wait, so the longer wait does not look like a hang. The lock is an OS-level `FileStream` (`SessionLock.cs`, `FileShare.None`), released when a holder is killed, so a crashed holder cannot strand a waiter. Not measured: concurrent `plugin install` under two real runs (§105 measured concurrent `create` only), so the lock itself stays.
- ~~The real terminal launch path in `RealStartEffects` (starting the terminal, shell and launch commands) has no behavioural test beyond `RunCaptured`.~~ Partly closed 2026-11-18: `Run` (wait, exit code, working directory, environment, arguments, a missing program) and `RunScriptHere` (the `--here` flag, the exit code) are now pinned in `clavity-dotnet/tests/Clavity.Ls.Tests/ReviewFindingsTests.cs`, each by a mutant that fails them. `OpenPosixTerminal` and `WaitForPairing` stay without a behavioural test here: they need a real terminal and a real agy pairing, not a `/bin/sh` child. These tests early-return on Windows, and CI runs the dotnet suites on Windows only (tracked as section 112 once it lands), so they are a local Linux and macOS gate, not a CI gate.

**Split 2026-11-28.** The four open bullets became their own entries: file splits (section 119), `send-keys -l` (section 120), `$TMPDIR` markers (section 121), workflow hardening and the `republish-member.yml` version check (section 122). What is left of this entry is the launch-path bullet's remainder, closed by ruling (see Non-goals).

### §108 — `agy_ask` reports `possible_modal` (stall) while agy is generating one long reply step, and the finished reply is then orphaned

**Status:** SHIPPED 2026-11-28 - merged to `main` in `b461644f` (PR #108, phases 1 and 2; candidate (d) in `7956dcea`, PR #106) and released; the entry still read OPEN after the merge.
**Released:** clavity-v30
> **Previous status:** OPEN 2026-11-06 - Phase 1 of the agreed fix built; candidate (d) chosen by the owner 2026-11-06 and built; candidates (a) to (c) not built, so the server still stalled on a peer that ignored the cap.

Found while running the AGY-CAPSTONE of the event-log branch (`feat/clavity-ls-event-log`). The ask was sent about 05:39 and returned `possible_modal` (`limit: stall`, `elapsedSeconds` 480.2) with agy at 66 steps, the last an assistant step that was not yet done. agy was producing one very long report (17.5 KB) as a single step, so no new step appeared for a whole stall window. It then finished: its reply file was written at 05:46:39, after the ask had already returned, and the chat reply followed (70 steps, idle). Candidate (d) was built in `7956dcea` (PR #106): a `> Keep your chat reply to at most 6000 characters.` payload clause in all four discipline skills of both products, pinned by `check-agy-discipline-skills.ps1`.

Why the existing rescue did not fire: `WaitForIdleWithProgressAsync` delivers a reply on a no-progress window only when `TurnEnded` holds (the last step is a DONE planner response requesting no tools). A step that is still being generated is not done, so the wait ends in `BuildModalHang(... IdleLimit.Stall)`. The stall window is the default 120 s: the plugin's `.mcp.json` sets `CLAVITY_AGY_IDLE_MAX_SECONDS` (1800) but not `CLAVITY_AGY_IDLE_STALL_SECONDS`. The hint text already names this case ("a single long step"), but nothing recovers the reply: the server's reply capture only runs on a returned reply, so the file agy wrote sat in `.clavity/scratch/agy-replies/` until the driver looked there by hand.

Candidate fixes: (b) and (d) were built, (c) in part (Phase 1's `peerFile`), (a) was not: (a) set `CLAVITY_AGY_IDLE_STALL_SECONDS` in the plugin's `.mcp.json` (read only at server start); (b) treat a last assistant step that is still generating as progress for the stall window; (c) when a discipline ask stalls, say in the `possible_modal` reply where the peer's reply file will appear; (d) tell the peer in the driver guidance to cap its chat reply and put the long analysis in the reply file. The measurement is under 'Agreed fix' below.

**Agreed fix (AGY-FIRST + AGY-NEGOTIATE with the live peer, 2026-11-06, owner asked for one agreed fix; the peer first rejected (b) and recommended (a)+(c), then ALIGNED on this).** PHASE 1 (built on branch `feat/stall-diagnostics-phase1`, no behaviour change on the happy path): the `possible_modal` reply for a DISCIPLINE ask carries `peerFile` (the deterministic path `.clavity/scratch/agy-replies/<cascade>-<n>.md`) and a `peerFileNote` saying the peer may have finished and the file is untrusted; the stall diagnostic carries the last step's raw `LastStepStatus` and `LastStepTextLength`. PHASE 2, rule fixed in advance so it cannot be bent later: if a stall report (or the standalone probe) shows the last step as an ASSISTANT step with a status other than 3, build (b) bounded by a NEW dedicated generation cap (env var, default 600 s as a placeholder to measure, NOT `IdleAbsoluteMax`); if no assistant step is visible while it generates, (b) is impossible and the fallback is (a) at 300 s. Why not (b) now: what a generating step looks like on the wire is UNVERIFIED (`clavity.proto` records only status 3 and 6; the `Status = 2` in the test fakes is invented). Why not (a) now: it delays every real hang or modal report 2.5x and the stalled generation ran between about 99 s and 459 s, so 300 s vs 600 s is not settled. **MEASURED 2026-11-06 by the probe (one ask, a fresh chat, a deliberately long uncapped essay request; 500 ms polling of `GetCascadeTrajectory`).** The generating step IS visible: at t=32.0 s a kind-15 assistant step appeared with **status 8** and an EMPTY text, stayed at length 0 for about 60 s (thinking), then streamed (the text length grew at every poll, 209 characters at t=92 to 33,084 at t=172) while the STEP COUNT stayed flat at 4, and flipped to **status 3** (DONE) at t=172.0 s. So the step lasted 140 s, longer than the 120 s window, yet that ask did NOT stall: the window boundaries fall at fixed 120 s slices from the send, and the step's first appearance counted as progress at the next boundary, so a stall needs the step to outlive the boundary after it first appears. That explains why the failure is intermittent. It also means the length of the text is NOT the signal (it is 0 while thinking); the status is. **Phase 2 rule applied:** an assistant step with a status other than 3 is visible, so (b) is buildable: treat a last step that is kind 15 with status 8 (the one verified value, not "any non-3") as progress, bounded by a NEW dedicated generation cap (env var; 600 s is a placeholder, one measured step took 140 s and the original incident's reply file was written about 459 s after the send), never by `IdleAbsoluteMax`. **PHASE 2 (b) BUILT on branch `feat/stall-diagnostics-phase1` (owner chose "build Phase 2 (b) first", 2026-11-06):** `WaitForIdleWithProgressAsync` treats a last step that is kind 15 with status 8 (`StepKind.GeneratingStatus`, matched exactly, never "any non-3") as progress past the stall window, measured from the first window that saw it generating and bounded by the new `AgyViewOptions.GenerationCap` (env `CLAVITY_AGY_GENERATION_CAP_SECONDS`, default 600 s, 0 disables); past the cap the report's `limit` is the new `generation_cap` with its own hint, and `IdleAbsoluteMax` is never overridden. Merged and released (see the status line); the 600 s default remains a placeholder to tune from real reports. The cap clock is measured from first sight and restarts for a different generating step; both are pinned by timing-based tests (a 1 s cap with 100 ms windows and a 4 s cap with 200 ms windows, so they take about 1.5 s and 5 s). **Known exposure (stated, not fixed):** what status a step has after a quota stop, a consent prompt or a dropped stream is UNMEASURED; if it stays 8, such a hang is reported up to the cap (600 s) instead of 120 s. Mitigations built: a quota stop in agy's log since the send VETOES the extension (the ask then stalls at the ordinary window, exactly as before), and the `generation_cap` hint no longer claims it is not a hang. A consent or auth prompt on a status-8 step is not detectable from the trajectory; tune the default from real reports.

**Reopen if** a real report shows the 600 s generation cap tripping on a legitimate reply or never tripping on a dead one (the default needs tuning), or if a step left at status 8 after a quota stop, a consent prompt or a dropped stream makes a real hang report up to 600 s late instead of 120 s (the exposure stated above).

### §109 — `The_rescue_also_holds_on_the_BUDGET_route_where_the_reply_lands_in_the_last_window` flaked once on CI: a second wait window appends the reply again

**Status:** SHIPPED 2026-11-17 - fixed by PR 121 (`beba2fe2`): the test's wait plan gets a trailing flat step, so a second wait window no longer appends the reply again; verified on Linux by forcing a second window (the old plan duplicated the reply, the fixed plan passes)
> **Previous status:** OPEN 2026-11-06 - found while watching CI on PR 108, a change that does not touch this path; the test failed once with `Answer` equal to `"made it\nmade it"` (expected `"made it"`), passed on re-run with no code change, and did not fail in 14 local runs under CPU load, so it is NOT reproduced and the cause below is a hypothesis read from the code. The test gives `FakeAskLs` a ONE-entry wait plan, and `FakeAskLs.WaitForConversationFullyIdle` clamps the plan index to the last entry, so EVERY window appends the same `TurnEnd("made it")` step. The test assumes the 400 ms clamped window is also the LAST one. If that window wakes a few milliseconds early the loop in `WaitForIdleWithProgressAsync` still has budget left, starts a second window, and a second reply step is appended: the `Answer` then holds the reply twice. `AgyView.cs` already documents the same knife edge for the budget label (a slightly early wakeup, measured as +5.1 ms on Windows); Linux CI was not measured. Next step, when it flakes again or with §106: give the test a plan whose later entries do NOT append (a second window then cannot duplicate) and assert the `Answer` ends with the reply, which removes the timing dependence at its source; the root-cause fix for this class of test is §106 (inject a `TimeProvider`). Owner and slot: unscheduled, take it with §106 the next time `AgyView` is refactored for a clock. Evidence: the `test` job of the PR 108 run on 2026-11-06 (its re-run passed).

### §110 — the Windows launcher's user-PATH append expands `%VAR%` entries and turns the value into REG_SZ

**Status:** SHIPPED 2026-11-18 - built as option B in `0d967571` and measured on a `windows-latest` runner with `powershell.exe` 5.1.26100 (GitHub Actions, no local Windows box needed). Before the fix the launcher turned a seeded `REG_EXPAND_SZ` `%USERPROFILE%\bin;C:\seedtools` into `REG_SZ` `C:\Users\runneradmin\bin;C:\seedtools;<dir>` (run 44325481657); after it the kind stays `ExpandString`, the existing entries survive byte-for-byte, the throwaway broadcast variable is gone and a process built from the registry resolves `clavity-ls` (run on 0d967571). A constrained-language session is refused and leaves the value untouched. The check stays as `.github/workflows/ci-launcher-user-path.yml`. Not measured: the `WM_SETTINGCHANGE` broadcast itself (taken from the .NET Framework source) and a user PATH whose entries differ by case or trailing backslash. Previous status: OPEN 2026-11-10 - owner chose the registry-direct write (option B) after an AGY-FIRST consult (seam `.clavity/seams/agent-install-decisions-first.md`, ALIGNED, both reads recommended B); to be built and measured on a real Windows box BEFORE the first Windows release of the agent-driven install, which v32 is not (Linux acceptance only).

What is wrong, verified from .NET Framework source (what `powershell.exe` runs), not from memory: `clavity-ls-launcher-lib.sh` lines 87-92 read the user PATH with `[Environment]::GetEnvironmentVariable('Path','User')` and write it back with `SetEnvironmentVariable('Path', $new, 'User')`. In `mscorlib/system/environment.cs` the user-scope read is `environmentKey.GetValue(variable)` (line 691), which `registrykey.cs:1127-1129` routes to `InternalGetValue(..., doNotExpand=false, ...)` so a `REG_EXPAND_SZ` value comes back EXPANDED (lines 1290, 1314); the write is `environmentKey.SetValue(variable, value)` (line 1007), whose kind for a string is `RegistryValueKind.String` (`registrykey.cs:1620`), that is `REG_SZ`. One append therefore rewrites a user PATH holding `%USERPROFILE%\bin` or `%JAVA_HOME%\bin` into literal paths and changes its type, silently and permanently. `dotnet/runtime` `Environment.Windows.cs` (pwsh 7) has the same shape (lines 417, 441). The lib's own comment at lines 82-85 ("keeping the existing value as it is") is therefore false today.

Agreed fix (option B): read `HKCU\Environment\Path` WITHOUT expansion (`RegistryKey.GetValue(name, default, RegistryValueOptions.DoNotExpandEnvironmentNames)`, `registrykey.cs:1167`), append the dir, write it back with `RegistryValueKind.ExpandString` (`registrykey.cs:1487`), then make new processes see it: `SetEnvironmentVariable` broadcasts `WM_SETTINGCHANGE` itself (`environment.cs:1016`, reached after any user-scope write), so setting and deleting a throwaway user variable through `[Environment]::SetEnvironmentVariable` triggers the broadcast without `Add-Type`, which Constrained Language Mode blocks (peer's unlisted option, verified from the same source). Still one PowerShell invocation per version, never `setx`. Success criterion: an existing `%USERPROFILE%\bin` entry survives the append byte-for-byte, the type stays `REG_EXPAND_SZ`, a new console window resolves `clavity-ls`. Tests: the fake `powershell.exe` rows in `clavity-ls-launcher-lib.Tests.ps1` pin the new script text; the real behaviour is measured in the owner's Windows session (`docs/handoff/windows-session-3.md` family) with a user-PATH backup first.

Decided and closed at the same consult, no work: the exit-3 no-link launch line keeps `clavity-ls.exe start <folder>` (the binary carries that name on every OS); `INSTALL.md` and `install.sh` stay in `$DevOnlyPaths` with the comment at `scripts/lib/release-lib.ps1` lines 101-105 as the rationale.

### §111 — `GoldenHeader.Commit` publishes the header and its `.sha256` sidecar in two separate steps, so a crash between them degrades the cheatsheet

**Status:** CLOSED-BY-RULING 2026-11-28 - closed by ruling, see Non-goals / accepted limitations
> **Previous status:** OPEN 2026-11-18 - found while reviewing the cheatsheet consolidation design (2026-11-17) and verified by reading `clavity-dotnet/src/Clavity.Ls/GoldenHeader.cs`: `Commit` moves the temp header over the target first, and only afterwards writes and moves the sidecar. Each move is atomic, the PAIR is not.

A crash, power loss or kill between the two moves leaves the new header beside the OLD sidecar. The reader then sees a digest mismatch and degrades: the golden header reads as 'region absent', the driver cheatsheet falls back to the compiled baseline floor, each with a warning, until `curate-commit` (or `curate-commit --cheatsheet`) is run again. Not reproduced by a real crash; the window is two file moves wide. Related, different cause: `docs/backlog/goldenheader-commit-fails-under-concurrent-writes-on-windows.md`.

**Ruled 2026-11-28 (negotiated with the live peer, owner confirmed): accept the window.** The cost is a skipped region, never an injected header nobody vouched for, and the repair is one command. Not reproduced by a real crash. See the Non-goals bullet for the affected artifacts, their exact degradation and the reopen condition. A fault-injection test that kills between the moves was never built and is not needed for an accepted window.

### §112 — the dotnet test suites run on `windows-latest` only, so every POSIX-guarded test is skipped in CI

**Status:** SHIPPED 2026-11-28 - merged to `main` in `03ada237` (PR #149; lane commit `5d9888fc`): a `test-linux` job runs the dotnet suites on `ubuntu-latest`, 1m13s on its first run.
> **Previous status:** IMPLEMENTED 2026-11-28 - built on branch `ci/s112-dotnet-linux-lane` in `5d9888fc` (a `test-linux` job on `ubuntu-latest`), awaiting merge; the first CI run on its pull request is the oracle.
> **Previous status:** OPEN 2026-11-18 - verified while reviewing the `RealStartEffects` launch-path tests: `.github/workflows/ci-dotnet.yml` sets `runs-on: windows-latest` for the `test` job (`just test`, both `Clavity.Ls.Tests` and `Clavity.Integration.Tests`), and `.github/workflows/build-dotnet.yml` only builds and smoke-tests the Linux and macOS packages; no workflow runs `dotnet test` on Linux or macOS.

Consequence: a test that begins `if (OperatingSystem.IsWindows()) return;` (the `RunCaptured`, `Run` and `RunScriptHere` rows in `clavity-dotnet/tests/Clavity.Ls.Tests/ReviewFindingsTests.cs`, and others) passes vacuously on the only CI runner, so the POSIX behaviour they pin has no CI gate; it is checked only when someone runs `just test` on Linux or macOS. The same holds for any Linux-only fix. Measured 2026-11-28 on Linux: both suites are green (930 and 249 tests); about 40 test cases (42 matches of `if (OperatingSystem.IsWindows()) return;` and its variants) early-return ON Windows, so they pass vacuously on the Windows runner and are what a Linux lane newly runs, and about a dozen early-return off Windows; re-measure when the lane lands. Not measured on CI: the added minutes and the image's behaviour (the Windows leg takes about 2.5 minutes).

Built 2026-11-28 in `5d9888fc` (design `docs/superpowers/specs/2026-11-28-roadmap-reconcile-and-prerelease-fixes-design.md`): a SEPARATE `test-linux` job on `ubuntu-latest` in `ci-dotnet.yml`, not a matrix leg, because `scripts/tests/test-count-wiring.Tests.ps1` forbids a `strategy` matrix on job `test`. `ci-dotnet.yml` now declares the `canonical_only` input, the job is gated `if: ${{ !inputs.canonical_only }}`, and the `dotnet` call in `test-count.yml` passes `canonical_only: true`, so the main-only snapshot still counts only the Windows job. The job installs `just` 1.59.0 from its release archive, checks the SHA-256 before unpacking it and compares `just --version`, and has `timeout-minutes: 30`. Three wiring rows pin it, and the install step is pinned line by line; 24 deliberately broken versions of the workflow each turn a row red (measured). Both suites are green on Linux (930 and 249 tests). Measured on the first pull request run (run 46157264885): `test-linux` passed in 1m13s next to the Windows `test` job (2m16s), so the roughly 40 POSIX test cases that returned early on Windows now run on a real Ubuntu runner; the first `test-count` run on `main` (46158595627) skipped `test-linux` and the badge rose only by the three new wiring rows.

### §113 — `AgyView`'s generation clock and the other boot-race tests still run on real time

**Status:** SHIPPED 2026-11-18 - the clock-driven tests section 106 left on real time now run on a virtual clock that starts five minutes BEFORE the real now (so a stray real-clock read can neither agree with it nor look past it), with a 30 s real bound on every await: the shared helpers and `FakeAskLs` made `internal` (`3b0c3e5d`); the generation-cap tests with exact window counts and a pump that advances only for a window parked on the server (`3f14a7ab`); the budget-gone label test, whose fake LS arms its own probe timer on the same clock so the label is decided at exactly the budget (`0f8ab8fc`); ten boot-race tests (`0642d0b3`); a stale comment (`1ef302ab`). The integration project dropped from about 30 s to 18 s. Every conversion was proven by a mutant that is RED on the converted test and, where the original could be made to show it, GREEN or weaker on the original: the generation `Since` and the cap comparison read from the real clock and its `>=` as `>` (the cap-outlived test, expected 5 calls, got 10, 2 and 6), the label's right-hand side from the real clock and its `>=` as `>`, the boot-race verdict rules, and the deadline check and poll delay on the real clock (each by the real bound). EIGHT tests stay on the real clock ON PURPOSE, each with a comment saying why: a hung handler bounded by a REAL transport deadline (`LookAsync_honors_the_boot_race_budget_..._hangs`, `Boot_race_reached_empty_whose_final_poll_is_clamped...`), a caller cancel after about 20 ms, three tests that finish on poll 1 or 3 in milliseconds, a socket connect failure in 300 ms, and a guard test with one real 150 ms window; a virtual budget would turn a real-deadline wait into a 10 minute one. A banned-API analyzer for `DateTime.UtcNow` was considered and rejected: once every site is pinned by a mutant-proven test it adds a build dependency and suppressions to a production project for no remaining benefit. Still open by design: the boot-race remaining-budget read is pinned for poll 1 only (later polls of that fake fail on the unreadable log before any RPC), so a fake that keeps answering RPCs after the clock advanced is what would pin a later poll.
> **Previous status:** OPEN 2026-11-18 - left over from section 106. The generation clock (the `generating` tuple and the cap test in `WaitForIdleWithProgressAsync`) and the right-hand side of the budget-spent label test read the injected clock, but no test drives them with a fake: only the real-clock generation-cap tests (about 1.5 s and 5 s of real time) and `AskAsync_reports_absolute_max_when_the_budget_is_GONE_even_though_the_server_ended_the_window` reach them, and only under `TimeProvider.System`, so a stray `DateTime.UtcNow` at either site would still compile (a `DateTime` converts implicitly to `DateTimeOffset`) and pass. The sibling boot-race tests in `AgyChannelDownTests.cs` and `AgyViewIntegrationTests.cs` still use a real 2 s budget.

### §114 — macOS terminal: the real-Mac check

**Status:** OPEN 2026-11-28 - the Terminal.app ladder ships after a CI-runner check only; a real Mac has not run it.

The macOS terminal ladder and the generated script were exercised on a GitHub macOS runner (live check: a throwaway `probe/macos-terminal` branch run on GitHub `macos-latest` calling the real `PosixAgyTab.TryOpen`, 3 of 3 passed; the run ids are in the pull request description); the full `clavity-ls start` command was not run on macOS. What a real Mac still has to show:

- Gatekeeper and TCC dialogs, including the one a `cd` into Documents, Desktop or Downloads can raise.
- A zsh login shell's PATH.
- `.sh` handler overrides.
- iTerm2 and other terminal bundles, through `CLAVITY_TERMINAL`.
- A second macOS version.
- agy's own macOS behaviour: its shell under zsh, Keychain auth, and pairing end to end.

Design and the decisions behind it: `docs/superpowers/specs/2026-11-27-macos-agy-terminal-design.md`.

### §115 — `clavity-ls start` never deletes its per-session files under `~/.clavity`

**Status:** OPEN 2026-11-28 - verified: no `File.Delete` exists for them; one machine accumulated 140 `.sh`, 140 `.claim` and 133 `.exited` files since 2026-10-03.

A session writes a family of files under `~/.clavity` (`start` and `clavity-ls agy` between them: `.folder` and `.alive` come from `clavity-ls agy`, `.lock` from `start --attach`), and nothing removes them: `agy-session.<id>.sh`, `.claim` (created by the generated POSIX script, `Launcher.BuildPosixScript`, or by `PosixAgyTab` when it gives up; the Windows branch of `start` calls neither, so Windows writes none), `.exited`, `.folder`, `.lock`, `.alive`, `agy-session.<id>.claim.gaveup` (the give-up marker, `SessionPaths.GaveUpFor`), and the per-session endpoint `agy-endpoint.<id>.json`. Neighbours that are NOT session files and must be protected: the shared `agy-endpoint.json` and the per-folder `agy-folder.<16 hex>.lock`. Counts on one machine since 2026-10-03: 140 `.sh`, 140 `.claim`, 133 `.exited`. Raised 2026-11-27 while reviewing the macOS terminal design. Requirements for the fix: never delete files of a running session (guard on `.exited` and claim age; never delete an endpoint younger than the retention window, which is what protects a live session where no claim, lock or alive file exists; never unlink a held `.lock` or `.alive`); reuse the `LogRetention.Prune` age model. It is shipped product behaviour, so it runs AGY-FIRST, AGY-CAPSTONE and AGY-TEST-AUDIT. Scheduled last; it may slip to 0.21.1.

### §116 — `CliRouterTests` sets the process-wide `PATH` with a hard-coded `;`

**Status:** SHIPPED 2026-11-29 - merged in `e5c75983` (PR #153; fix commits `0f9cc1cc`, `6bcb7078`, capstone folds `664ad1c4` and `c76fd199`, audit fold `a5f39d42`); Windows CI `test` job green on three runs (942 and 249 passed each): `PowerShellRegistrar.BuildStartInfo` and `StreamWith` are `internal` (`InternalsVisibleTo Clavity.Ls.Tests`), `Stream` keeps its one-argument signature, and the end-to-end test hands the child its own `PATH`. Six Linux tests pin the argument list, the override, its child-only isolation and the inherited environment; each of seven mutants (five on the arguments and override, `SetEnvironmentVariable` instead of `psi.Environment`, and a `Clear()` inside the override branch) turns a named one red; two more Linux tests prove the `Path.PathSeparator` join of `PrependPath` (a `;` mutant turns one red). The end-to-end body runs only on Windows and passed there on the three CI runs of the PR (Skipped: 0).
> **Previous status:** OPEN 2026-11-28 - verified at `clavity-dotnet/tests/Clavity.Ls.Tests/Install/CliRouterTests.cs:319` and `:332`, which set and restore `PATH` with `Environment.SetEnvironmentVariable`.

The test sets the process `PATH` with a hard-coded `;` (the `Environment.SetEnvironmentVariable` pair at the cited lines), and the code under test is `PowerShellRegistrar.Stream`, which starts a child `powershell.exe` that inherits it, so this is NOT an injected-reader problem like `FindOnPath`; any test running in parallel that reads the process `PATH` can also see the changed value. The fix needs a way to hand the child its own `PATH` (`psi.Environment["PATH"]`, joined with `Path.PathSeparator`), a small change to shipped code: extract a pure `BuildStartInfo` step from `Stream` so the override and the separator can be proved by a mutant on Linux. `RegistrarRequest` is a `readonly record struct`, so do not add a dictionary field; keep the one-argument `PowerShellStreamer` delegate. The end-to-end test returns off Windows, so its verification is the PR's Windows CI run.

### §117 — `PairingWait` says "agy's tab" although agy may run in a separate window

**Status:** OPEN 2026-11-28 - verified at `clavity-dotnet/src/Clavity.Ls/PairingWait.cs:45`: the "agy exited before pairing" message says "agy's tab, or the terminal that ran `clavity-ls agy`, shows why".

On macOS (Terminal.app opens a window) and with some Linux `CLAVITY_TERMINAL` commands there is no tab, so the hint points at something that does not exist. Lines 45 and 51-52 of `PairingWait.cs` both say "tab" (only the `:52` text is pinned today, `PairingWaitTests.cs:131`), and the same word appears in `StartFlow.cs`, `ChannelDown.cs`, `CliVerbs.cs`, `ModalGuard.cs` and both READMEs. Wording decision 2026-11-28: the platform-neutral "agy's terminal" (agy runs in a Windows Terminal tab, a Linux window and a macOS Terminal.app window), replacing the earlier draft "agy's terminal window"; add pins for the unpinned lines and update the tests that pin the old words.

### §118 — two positive-wait tests in `PosixScriptRunTests` cost about 12 s of suite wall time

**Status:** SHIPPED 2026-11-29 - merged in `e5c75983` (PR #153; fix commit `b0dbd256`, audit fold `a5f39d42` adds a test that the probe ignores a prompt-less script): the two positive tests go from 6 s each (8 s cold) to 2 s each on Linux (two runs; other load on the machine was not controlled), by a shell-builtin prompt detector with a 2 s dwell instead of the fixed 6 s. Deleting `read _` or replacing it with `sleep 1` turns both positives red; a `--here` that waits turns the two never-waits rows red. Note: this is the shell-side design, not the .NET-side streaming design described below, and it does not assert that the child exits after stdin closes. On Windows (Git Bash) the probe tests passed on all three CI runs of the PR; the per-test Windows durations were not read from the log.
> **Previous status:** OPEN 2026-11-28 - measured: `Lost_claim_with_the_claim_absent_...` and `Lost_claim_with_gaveup_present_...` each burn the full 6 s dwell of the open-stdin probe (`PosixScriptRunTests.cs`, `RunWaitProbe`).

The probe is `RunWaitProbe` in `PosixScriptRunTests.cs`: it builds on `RunShOut` (which closes .NET's stdin at once) by piping a shell subshell into the script, so the script's stdin stays open for up to about 6 s and a script sitting at "Press Enter" proves it waited; the other rows use `RunShOut` directly. Closing stdin on the prompt therefore means restructuring the helper, not flipping a flag. A shorter dwell would make the does-not-wait tests flaky on a slow start. The faster design streams stdout and, when "Press Enter to close." appears, waits a bounded dwell and asserts the child is STILL alive (a child with `read _` deleted exits right after printing the prompt, so an immediate check would race), THEN closes stdin and asserts it exits; stderr is drained asynchronously; the helper fails fast if stdout closes before the prompt. The two NEGATIVE-wait rows (`Lost_claim_without_gaveup_prints_one_line_and_does_not_wait` and the `Lost_claim_with_here_never_waits` theory, which runs twice) never print the prompt: they keep the open-stdin probe and assert the script does not wait, so they stay as they are and still prove the absence of a wait. Mutant: delete `read _`. The Windows Git Bash flush behaviour is verified by Windows CI, not assumed.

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

### §123 — BSD `find -mmin` and bash 3.2 `date +%s` were never run on a Mac (formerly §100)

**Status:** OPEN 2026-11-28 - headless, so a GitHub `macos-latest` probe on a throwaway branch can close it without the owner's Mac; deferred past the release.

Split out of section 100 when its Windows half shipped. Two lines of `agy-autotrain/hooks/agy-curate-nudge.sh` are read from documentation and shimmed, never run on a Mac: the snooze age check `find -L "$SNOOZE" -mmin -10080` (BSD `find`), and the `now=$(date +%s)` fallback taken under bash 3.2, the macOS system bash (the branch is chosen by `CLAVITY_HOOK_BASH3` and `BASH_VERSINFO`). The two-line probe needs no desktop session.

How it closes. A passing probe ships nothing, so it closes this entry with CLOSED-BY-RULING (the evidence is the `macos-latest` run id; the reopen condition is a change to either line) and a `- **§123` bullet under Non-goals, never SHIPPED against a throwaway-branch sha that would be gone. If the owner declines a probe, fold it into section 114 as a bullet naming the two lines and close this entry KILLED with the reason "folded into §114".

### §124 — Leftovers of the script-suite parity work (formerly §93)

**Status:** OPEN 2026-11-28 - dev-only `scripts/` debt split out of §93 and deferred past the dotnet release; none of it changes shipped behaviour.

Three items. (1) A `Set-ItResult -Skipped` inside a `try`/`catch` is swallowed: a test-discipline rule candidate, not written. (2) `release-lib.Tests.ps1`, the row that fails closed to 'unknown' when `merge-tree` exits above 1, returned `conflict` under the older git of an Ubuntu 24.04 container; `dev-scripts-linux` already runs that suite on `ubuntu-latest`, so measure the CI git version before changing anything. (3) `Select-Object -Unique` in the inventory merge of `scripts/run-pester-parallel.ps1` (around lines 252 and 264-265) hides a duplicate row text, but it must NOT simply be removed: the conditional-table merge relies on it for idempotency (the row 'writing twice produces a byte-identical file (idempotent)' in `scripts/tests/run-pester-parallel.Tests.ps1` pins it). A fix de-duplicates explicitly and reports the duplicate, with a mutant-proved row.

Deferred because it is dev tooling, none of it is a defect a user can hit, and the third item is not a one-line change.

### §125 — Whether the session-start seam list may stop backfilling unrecognised seams (formerly §104)

**Status:** OPEN 2026-11-28 - an owner ruling, not work; deferred past the release.

Rank 2 of `agy-consult-recovery.sh` fills whatever the 3 slots leave free (`_shown_r2`), so a repository with no open on-convention seam lists the 3 newest unrecognised seams, one per line, at every session start. Not backfilling would be the largest cut to that noise, but it changes what a recovery hook shows for a seam that may really be interrupted, and the hook's rule is that recovery errs loud, so it waits for the owner. The peer's other idea, a first-class `agy-negotiate` token, needs a fifth marker and writer; its claim that 101 of the 229 off-convention seams are negotiate seams restates the fork-or-negotiat count and is not measured for `negotiate` alone (6 of 22 on the Linux box).

### §126 — the launcher library writes one note file per released version under `bin/` and nothing ever removes them

**Status:** OPEN 2026-12-01 - verified: `clavity-ls-launcher-lib.sh` creates `.path-note.<VER>` (`:68`, `:161`), `.foreign-note.<VER>` (`:138`) and `.optout-note.<VER>` (`:184`, `:191`) and no hook removes any of them; bytes, not behaviour.

Each note is a zero-byte stamp that keeps its message to once per plugin version, so `${CLAUDE_PLUGIN_DATA}/bin/` gains up to three empty files for every release a machine installs. The fix is a prune of the stamps whose version is neither the current one nor the stamp's previous one, beside the existing version-directory prune in `fetch-clavity-ls.sh`. Found at the issue #156 capstone (round 4); it predates that change (the versioned-install work only changed where the entry point lives) and was deferred there, not fixed.

## Non-goals / accepted limitations

- **True mid-turn push to Claude Code** — none exists; long-poll `await-reply` / a bounded idle-wait is the
  pragmatic equivalent. Don't chase push.
- **Signed installers** — shipped unsigned (owner decision); SmartScreen warning documented.
- **Release-asset integrity** — companion `.sha256` + immutable pinned tag + GitHub/TLS trust; a fully compromised
  Release rewrites both (documented, accepted).
- **Same-user trust boundary** — `%USERPROFILE%`-scoped data; same-user TOCTOU accepted (cross-user/elevation
  mitigated). DPAPI/signing out of scope for this threat model.
- **Migrating classic → dotnet regresses `delegate_to_antigravity`** — dotnet provides `agy_ask` (consults), not
  autonomous code-delegation. Valid only while clavity-classic stays a maintained variant (which item 1 assumes).
- **§14 - the agy-curate crash window** (closed by ruling 2026-10-08): a crash between steps of the curate procedure, recorded in `agy-curate/SKILL.md` and deliberately not patched. Reopen if a crash is observed to lose curated content.
- **§16 - the edit-verification pattern** (closed by ruling 2026-10-08): a recorded pattern for plans, not work. Its sub-question (a permanent gate) is ruled in Branch T.
- **§20 - a mockable clock in `AgyView`** (closed by ruling 2026-10-08): not built; tracked debt 7 (the ~2 s suite tax of the widened absolute-max tests) is accepted permanently and boundary J stays. Reopen when `AgyView` is next refactored for another reason.
- **§26 - a plugin footprint analyzer** (closed by ruling 2026-10-08; reverses the 2026-09-03 acceptance): an additive feature, not built before the release; the spec `docs/superpowers/specs/2026-09-03-plugin-footprint-analyzer-design.md` is kept. Reopen as a new feature.
- **§35 - mechanised persistence of every peer reply** (closed by ruling 2026-10-08): delivered on clavity-dotnet by §74's `ReplyCapture`; clavity-classic relies on the peer-written reply file; no fold-gate (persistence does not force the reading). Reopen if a reply is lost on classic.
- **§41 - the shield PREPEND race** (closed by ruling 2026-10-08): no portable lock exists (`flock` is absent on Git Bash and macOS); the edge needs four conditions inside a sub-millisecond window. Reopen only with a failing control that demonstrates the loss.
- **§65 Forks 2 and 3 - retiring the agy-side endpoint variable; auto-pairing a plain `claude`** (closed by ruling 2026-10-08): not built; Fork 3 because `--mcp` cannot tell intent and a lock can be stolen or raced, Fork 2 because it needs the oldest supported agy checked first and buys only a cleanup.
- **item 7 (b) - the five coverage gaps backfilled onto the conveyor** (closed by ruling 2026-10-08): `docs/coverage-debt.md` tracks the gaps instead. Reopen if that file stops being maintained.
- **item 13c - does a growth-region write append or replace?** (closed by ruling 2026-10-08, answered by reading): `GoldenHeader.cs:286-287` writes a temp file then `File.Move(tmp, path, overwrite: true)` - a REPLACE; the classic writer was re-checked during normalisation. Reopen if either writer changes.
- **§15 - the spec section 3b-vs-6 ordering tension** (closed by ruling 2026-10-08): the build follows 3b; the shipped behaviour is the ruling. Reopen if the two sections are ever made to disagree in code.
- **§21 - whether the anti-wrap-up clause is sufficient** (closed by ruling 2026-10-08): the clause stays as necessary; isolating it is a quota-costing experiment. Reopen if a report is displaced despite the clause.
- **§37 - release notes from commit subjects** (closed by ruling 2026-10-08): the convention stays. Reopen on a reader complaint.
- **§58 - older clones keep CRLF until refreshed** (closed by ruling 2026-10-08): measured 2026-10-08, this clone shows only the two declared CRLF exceptions in `git ls-files --eol`; the refresh procedure stays documented. Reopen if a fresh clone shows CRLF blobs.
- **§36 - the full orphaned-tests redesign** (closed by ruling 2026-10-08): not built; the recipe fix, the exemptions and the census gate above are the closure. Reopen if a suite is found unregistered by hand, or CI and the local recipes diverge again.
- **§97 - navigation carriers in `check_site.py`** (closed by ruling 2026-10-26): `form action`, `a ping` and `meta refresh` are navigation, not page loads, and stay unchecked; the docstring says so. Reopen if the page ever gains a form or a refresh, or if the guarantee is widened from loads to navigation.
- **§111 - the header and its `.sha256` sidecar are published in two atomic moves** (closed by ruling 2026-11-28): a crash between the moves leaves the new file beside the old digest, and the reader degrades instead of trusting it. `golden-header.growth.md` reads as "region absent" (`GoldenHeader.cs:191-193`) and `curate-commit` repairs it (`curate-commit` writes only the growth file; the seed file is copied by setup and shares the read check only where a sidecar exists); `driver-cheatsheet.growth.md` falls back to the compiled `BaselineFloor` (`DriverCheatsheet.cs:143-145`) and `curate-commit --cheatsheet` repairs it. The recovery is documented in the `Commit` comment (`GoldenHeader.cs:287`) and in the warning lists of both plugin READMEs. On a first publish there is no old sidecar, so the reader takes the `Absent` branch instead (`GoldenHeader.cs:197-199`, `DriverCheatsheet.cs:140-142`), with the same degradation. The Rust variant makes the same trade. Never reproduced by a real crash. Reopen if a torn pair is observed, or if the Rust and dotnet variants adopt a journal or a single-file format.
- **§107 - `OpenPosixTerminal` and `WaitForPairing` have no behavioural test** (closed by ruling 2026-11-28): the two thin wrappers in `RealStartEffects.cs` (lines 54-62 of `clavity-dotnet/src/Clavity.Cli/RealStartEffects.cs`) need a real terminal and a real agy pairing, which a unit test cannot supply. Compensated by the `macos-latest` probe that called the real `PosixAgyTab.TryOpen` (3 of 3) and by section 114 for a real Mac; the rest of the launch path is pinned (merged in `121749b7`; the profile-lock-wait bullet of the same review merged in `de009d65`). Reopen if either wrapper gains logic beyond forwarding its arguments.
_(The former "no continuous .NET CI on `main`" limitation is resolved and has been removed: it described the
pre-monorepo, branch-per-tool world. `.github/workflows/ci-dotnet.yml` now runs `dotnet build` + `dotnet test`
on every push to `main`, and packaging ships via the unified `umbrella-release.yml` + `build-dotnet.yml`.)_

---

## Shipped — history (original 2026-06-16 roadmap)

> Provenance: authored from a real driving session (Claude driving `agy` through clavity, 2026-06-16) — 6
> review/red-team round-trips. It defined **Theme 1 (first-class blocking round-trips)** and **Theme 2 (protocol &
> docs hygiene)**, both **COMPLETE 2026-06-17** on `ckir/clavity`: `ask` (+ `--review-only`/`--no-ring`),
> `await-reply` (resolved to thread-scoped Option D), `ping`, the `membus`/agentmemory daemon client, the
> hermetic fake-endpoint harness, the deprecation of pane-scraping, and the codified REVIEW-ONLY banner. That
> effort also produced the agy capability profile + capability-aware wording protocol + the re-runnable acceptance
> suite (`docs/agy-capabilities.md`, `docs/agy-remote-control-protocol.md`, `docs/agy-test-suite.md`). Everything
> in this section is shipped; it is kept for provenance only.

---

# ghidrust

> Reverse-engineering MCP server: attaches a persistent **headless Ghidra JVM** to an AI agent and exposes
> **19 tools** (14 read/nav + 5 durable writes) over MCP stdio. Pure-Rust single binary `ghidrust`.

## What ghidrust is now

> 🔴 **VERSION STAMP CORRECTED 2026-08-06** — this section is headed *"what ghidrust is **now**"* and was
> naming a binary version **two releases stale**. The two channels are versioned separately
> (`scripts/lib/release-lib.ps1:37-38`: *"`ghidrust` here always means its BINARY channel … the ghidrust
> plugin channel versions `ghidrust/plugin/**` only"*), and each is internally consistent:
> - **Binary channel — `1.2.0`.** All three member crates carry `version = "1.2.0"`
>   (`ghidrust/crates/{ghidrust-mcp,ghidra-ipc,ghidra-worker-ctl}/Cargo.toml:3`) and
>   `ghidrust/CHANGELOG.md` heads `## 1.2.0 — 2026-08-03`.
> - **Plugin channel — `1.0.0`** (`ghidrust/plugin/plugin.json:3`).
>
> ⚠️ `ghidrust/Cargo.toml` is a **workspace** manifest and carries no package version — looking there and
> finding none proves nothing.

**SHIPPED — binary v1.2.0 · plugin v1.0.0** (the text below describes the v1.0.0 capability set, which is
still accurate; only the stamp was stale). `ghidrust serve` attaches to a **pre-analyzed, GUI-closed** Ghidra project and drives
it: decompile/navigate (`inspect_function`, `get_disassembly`, `get_xrefs`, …) plus durable, CAS-guarded
writes saved to disk (`rename`, `comment`, `set_datatype`, `set_prototype`, `set_local`). Delivered
two-channel: `ghidrust-setup-<VERSION>.exe` installs the binary→PATH; the plugin (skill + `.mcp.json`) ships
via the marketplace. Runtime prereqs: Ghidra 12.1.2 + JDK 21.

## ▶ Forward backlog (v1.1) · 🚫 **ALL THREE KILLED 2026-08-06 (out of scope: new features)**

> **last-triaged: 2026-08-06.** These are **new features**, which the open-work spec puts explicitly out of
> scope — that epic reconsiders and ranks *existing* open items, it does not admit new capability.
> Independently, all three fail **clause 1**: their absence causes no loss, crash or false diagnostic. It
> causes ghidrust to keep the documented "pre-analyze in the GUI" constraint it already ships with and
> documents honestly.
>
> ⚠️ **This is a KILL of the roadmap entries, not a judgement on the features.** ghidrust has no active
> development cycle in this repo; if one starts, these return as a v1.1 spec with their own evidence. Kept
> struck through rather than deleted — the capability sketches are the durable part.

- **`import_binary`** — create a project + import/analyze a binary (removes the "pre-analyze in the GUI"
  constraint) — the headline v1.1 feature.
- **Smart-server onboarding** — self-registering binary (`ghidrust register`), agent-driven lazy config (a
  `configure_ghidrust` MCP tool), and JIT MCP diagnostics (`ghidrust doctor` in the boot path turning bad
  config / open-GUI into actionable agent prompts). Requires new binary code (out of the v1.0 packaging).
- **Lazy-boot worker** re-architecture (paired with `import_binary`).
