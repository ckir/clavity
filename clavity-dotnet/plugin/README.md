# clavity-dotnet — pair Claude with a live agy peer (Language-Server bridge)

The core dotnet plugin for clavity. It lets Claude drive a paired `agy` peer over agy's local Language Server
through three MCP tools served by the `clavity-ls` binary:

- **`agy_look`** — read agy's active conversation, bounded (no quota).
- **`agy_status`** — liveness + step count.
- **`agy_ask`** — send a message and get agy's reply (a quota-consuming, human-visible WRITE).

## What's in here

```
clavity-dotnet/
  .claude-plugin/plugin.json · plugin.json   # dual manifests (Claude + agy)
  .mcp.json                                  # registers the clavity-ls --mcp stdio server (Claude side)
  skills/ls-driving/                         # Claude: when to look vs ask + the anti-misfire protocol
  skills/ls-pairing/                         # agy: etiquette when LS-driven by a paired Claude
  skills/adversarial-panel-review/           # Claude: adversarial multi-seat review of a finished spec/plan
  skills/agy-first/                          # Claude: consult agy on a design/scope/sequencing fork before committing to it
  skills/agy-capstone/                       # Claude: rounds-until-green adversarial review of committed code before declaring done
  skills/agy-test-audit/                     # Claude: audit test-suite coverage exhaustiveness after capstone is green
  skills/open-issues/                        # Claude: capture an anomaly now, triage it later
  skills/platform-handoff/                   # Claude: hand platform-bound work (Windows, macOS, hardware) to a session that can run it, then verify its report
  skills/peer-reviewed-design/               # Claude: drive a design phase through decision forks, a peer consult per fork, measurement and owner rulings
  hooks/                                     # PreToolUse/PostToolUse/SessionStart hooks: consult guards + seam-inject, after/test-audit reminders, startup liveness/anomaly checks
  knowledge/                                 # agy-assumptions.md + agy-capabilities.md — the agy-version-current manuals
```

## Running this economically

clavity's review disciplines are multi-round by design — that's where the defects come from. But ~87%
of an agent session's token use is re-reading its own accumulated context rather than producing new
output. **Every turn re-reads everything before it**, so a review run at the end of a long session
consumes several times the tokens it would in a fresh one.

Measured on one real session — 305 turns of work at a ~380k context versus the same turns at 40k: about
**9x the tokens read, for identical work**.

- **On a subscription**, tokens are what matter: a review fired at high context burns through your usage
  window far faster, and that is what stops work mid-task. Check `/usage` before starting a long review.
- **On API billing**, that same run measured $249 against $47.

Three habits, in order of payoff:

1. **Two chats.** Implement and commit in one session. Then `/compact`, or open a fresh chat, and run
   the review there: *"run agy-capstone on `<range>`"*. Same rigor, a fraction of the tokens.
2. **Match the ceremony to the stakes.** The full harness is built for code where a missed defect is
   expensive. On a smaller project, the cheapest move is habit 1 rather than switching anything off —
   the disciplines still run, they just cost a fraction. Several of them are triggered by hooks rather
   than invoked by you, and they are not individually switchable today; a finer-grained mode is under
   consideration.
3. **Fix coverage gaps inline, for free.** Notice a missing test while implementing? Just ask for it
   then — *"add a test for that case"*. One turn. Convening a full audit to rediscover the same gap
   costs many. Save the convened audit for the gaps you *didn't* notice.

**Turning it down.** If you do need to silence the disciplines, `.no-agy` in your project root or
`~/.claude/` does it — but it is deliberately all-or-nothing, so it silences **every** one of them,
including the cheap ones. It is a last resort rather than a tuning knob; try habit 1 first. A
finer-grained mode is under consideration.

## Install / registration

The plugin fetches the platform-matched `clavity-ls` binary on first session start into
`${CLAUDE_PLUGIN_DATA}/versions/<version>/clavity-ls.exe`. Each version has its own directory that is never rewritten once
installed, because a running single-file `clavity-ls` re-opens its own exe by path and fails (`FileNotFoundException`) if that file
is replaced under it (issue #156); versions older than a week are pruned, except the current one, the one the version stamp names, and the three newest. The stable
`${CLAUDE_PLUGIN_DATA}/bin/clavity-ls.exe` is only an entry point to the current version (a symlink on Linux/macOS, a copy on
Windows) for a terminal and the PATH launcher; on Windows a `clavity-ls` started from that name before an upgrade can fail once
it next loads an assembly, so restart it after upgrading.

Three limits of that layout, on every platform:

- **The first session after each upgrade may start without the MCP server.** `.mcp.json` names the new version's
  directory, which does not exist until the session-start hook has downloaded that version. If Claude Code starts the server
  before the hook finishes, the server fails to start in that session (the order is Claude Code's, and has not been
  measured). The hook's message says when it fetched a binary: run `/mcp` and reconnect `clavity-ls`, or start a new
  session. Before the versioned layout an upgrade kept running the previous binary until the hook replaced it; a first
  install has always had this gap.

- **The upgrade from 0.21.0 or older is a one-time break for a running server.** Those versions ran the MCP server from
  `bin/clavity-ls.exe` itself, and the first hook with the versioned layout replaces that file (with a symlink on Linux/macOS, by
  renaming it aside on Windows). A `clavity-ls` still running from it can fail with `FileNotFoundException` the next time it
  loads an assembly. Restart the session (or run `/mcp` and reconnect) after that upgrade; later upgrades do not touch a
  running server's file.
- **A server that outlives the prune loses its file on Linux and macOS.** Pruning deletes a version directory that is older
  than a week and is not the current one, the stamped one or one of the three newest. Windows refuses to delete a file in use,
  so nothing happens there; Linux and macOS delete it, and a `clavity-ls` still running from that directory then fails the same
  way. It takes a session left open for more than a week across at least three newer installs. Restart that session.

On Linux and macOS the installed binary is made read-only before the stable entry links to it. Plugin versions up to 0.21.0 place
their download by copying onto `bin/clavity-ls.exe`, which would otherwise write through that link into the newer version's
directory (after a downgrade, for example); with a read-only target the copy replaces the link instead, and the next session on the
newer version points it back. A binary found writable behind that link at a later session start (placed by hand, for example)
is made read-only then.

That does not stop root, which ignores file modes. So the hook also records the sha256 of each binary it installs
(`versions/<version>/.clavity-ls.sha256`) and compares it whenever it is about to activate that version again, for example on
returning to it after a downgrade. If they differ it says so and leaves the stable entry and the version stamp alone; it does not
replace the file, because a server may still be running from it. The plugin's MCP server starts from that file regardless, so do
not rely on its tools until this is repaired. Close every Claude Code session, delete `${CLAUDE_PLUGIN_DATA}/versions/<version>` and
start a new session to fetch it again (the hook's message names that directory in full; note it before closing the session,
because `CLAUDE_PLUGIN_DATA` is not set in your own terminal). The check does not run at a session start where the version stamp is already current
(that path starts no process), needs `sha256sum` or `shasum`, and skips a binary with no record (one you placed by hand).

Golden-header injection +
the permanent-learning loop are the optional **agy-autotrain** add-on; this core plugin works without it.

> **superpowers prerequisite (auto-fire only).** The agy disciplines (agy-first / agy-capstone) AUTO-FIRE via
> a superpowers SessionStart/PreToolUse hook. superpowers is required only for that auto-fire; without it the
> disciplines stay manually invokable (`agy-first` / `agy-capstone`). A boot-time notice tells you if it is
> not detected as enabled.

Ships via `claude plugin` from this repository's marketplace:

```
claude plugin marketplace add ckir/clavity
claude plugin install clavity@clavity
```

See [`clavity-dotnet/README.md`](../README.md) for the Quick Start. Upgrading from the retired
`clavity-dotnet-setup-<VERSION>.exe` installer? See
[`docs/migrating-from-the-inno-installers.md`](../../docs/migrating-from-the-inno-installers.md).

## MCP configuration

`.mcp.json` (Claude side) registers `clavity-ls` as a stdio MCP server:

```json
{
  "mcpServers": {
    "clavity-ls": {
      "command": "${CLAUDE_PLUGIN_DATA}/versions/<version>/clavity-ls.exe",
      "args": ["--mcp"],
      "env": {
        "CLAVITY_AGY_IDLE_MAX_SECONDS": "1800",
        "CLAUDE_PLUGIN_ROOT": "${CLAUDE_PLUGIN_ROOT}"
      }
    }
  }
}
```

Claude starts this process automatically once the plugin is enabled and the binary has been fetched - an
integrator does not invoke `--mcp` by hand. At runtime the server reads `CLAVITY_AGY_LOG` and
`CLAVITY_SESSION_ID` (set by `clavity-ls start` for that session), `CLAVITY_GOLDEN_HEADER` (an optional
override), and `CLAVITY_AGY_IDLE_MAX_SECONDS` - the env block above raises the idle-wait ceiling from its
600s default to 1800s, so a long review consult is not abandoned mid-answer. An MCP `env` block is read
only when the server process starts, so changing it takes a reconnect, not a restart of the consult. See
[`../README.md#configuration`](../README.md#configuration) for the full list.

## Troubleshooting

- **Install/uninstall refuses with "Claude Code is running."** Close Claude Code completely, then
  re-run. A running Claude Code reconciles its plugin registry from `settings.json` and clobbers a
  concurrent registration write (`CliRouter.cs`).
- **"No compatible agent (Claude Code / agy) found."** Neither agent was detected on this machine —
  install Claude Code or agy first, then re-run `clavity-ls install`.
- **`agy_ask` returns a `[PEER QUOTA STOP]` block.** agy's quota ran out during that ask (the text is agy's own,
  with its reset countdown). Only for an agy that `clavity start` / `clavity agy` launched; with a hand-started agy a
  quota stop still shows as a truncated reply - look at the agy tab. Wait for the reset; retrying earlier has been observed to push it further out.
- **`agy_ask` returns `model_unavailable` or `error`.** The `message` field carries the cause; `error` also names
  the exception type. These replace the generic "An error occurred invoking 'agy_ask'." for faults inside the tool.
- **`agy_ask` is refused with "missing required argument", "unknown argument" or "must be string".** The call used a
  wrong argument name (case-sensitive: `message`, `discipline`, `artifactPath`) or a value of the wrong JSON type;
  nothing reached agy. Fix the name or the type.
- **`agy_status` / `agy_look` / `agy_ask` returns `channel_down` (`StatusCode` `LsDiscovery`: "agy Language Server not reachable").** There is
  no paired agy to talk to: it is still starting, has exited, or was never started for this session. Start it with
  `clavity-ls start <folder>` (or `clavity-ls agy` plus `start --attach`) and retry once agy has paired.
- **`agy_status` / `agy_ask` returns `waiting_for_human`.** agy is up but has no conversation yet.
  Start or continue the agy session yourself; do not loop-retry.
- **`agy_ask` returns `possible_modal`.** The idle-wait hit its timeout — agy may be stuck on a
  terminal modal (auth-refresh / quota / consent), or the turn is simply still running. Compare
  `agy_status`'s `TotalSteps` to before the ask fired: if it advanced, agy is working — wait, don't
  retry. Otherwise inspect the agy tab (e.g. with flaui-mcp) before retrying.
- **`agy_ask`'s `Answer` field is `null`.** Not an error and not an empty reply — agy tool-terminated
  the turn (e.g. it wrote its verdict, then did a trailing tool step and yielded). Read the last
  assistant step in `Activity` instead; only re-ask if `Activity` has no assistant step or was
  truncated.
- **"No valid send-model can be resolved."** The conversation's last-*executed* model was deprecated,
  or a brand-new conversation has no default. Send a message in the agy tab with the model you want
  selected — switching agy's model dropdown alone does not update what clavity reads, only sending
  does.
- **`CLAVITY_GOLDEN_HEADER now names a DIRECTORY, but '<path>' looks like a file`** (stderr warning
  on `--mcp` startup). The env var must point at the `.clavity`-style directory, not a file inside it.
- **`golden-header region at <path> is <N>B, over the 32768B cap — skipped`** (stderr warning). One
  region file (SEED or GROWTH) is over the 32 KiB per-file cap; that region is skipped, the other
  still injects if present and under cap. Trim the offending file.
- **`golden-header sidecar at <path> is <N>B, over the 1024B cap — skipped`** (stderr warning). The
  region's `.sha256` sidecar is itself over its 1 KiB cap — too large to hold a plausible digest, so
  it is never read. The region is skipped, same as an over-cap region. Delete the stray sidecar or
  re-commit the region so it is rewritten.
- **`golden-header region at <path> did not match its .sha256 sidecar — skipped`** (stderr warning).
  The sidecar is an integrity check, not a security control — it just no longer matches the region's
  content, typically a hand-edited header, a torn write, or filesystem corruption. The region is
  skipped. Re-commit the region (`curate-commit`, or reinstall the SEED) so header and sidecar are
  regenerated together; do not hand-edit either file.
- **`golden-header at <dir> exceeds the 32768B cap — injection skipped`** (stderr warning). What's
  about to be injected — either the legacy pre-split `golden-header.md` alone, or SEED+GROWTH
  combined — is over the 32 KiB cap. For the legacy-file case, nothing is injected. For the
  SEED+GROWTH case this fires together with the next warning, which states the actual outcome.
- **`combined golden-header at <dir> exceeds the 32768B cap — dropping GROWTH, keeping SEED`**
  (stderr warning). SEED and GROWTH each fit under 32 KiB alone but their combination doesn't;
  GROWTH is dropped for this injection and only SEED is used. Trim GROWTH (e.g. via `agy-curate`'s
  promotion rubric) to fit the remaining budget.
- **`driver-cheatsheet GROWTH exceeds 16384 bytes; using baseline floor`** (stderr warning). The learned
  cheatsheet at `%USERPROFILE%\.clavity\driver-cheatsheet.growth.md` is over its 16 KiB cap, so it is ignored
  and the shipped baseline is injected instead. Your curated additions stop reaching agy until you
  trim it — the only symptom otherwise is that learned rules quietly stop applying.
- **`driver-cheatsheet GROWTH has no .sha256 sidecar (it was not published through curate-commit --cheatsheet); using baseline floor`**
  (stderr warning; the delivered block also leads with the degrade prefix). The growth file was written by
  something other than `clavity-ls curate-commit --cheatsheet` - a hand edit, or a drain from before 2026-10-10,
  when `agy-curate` wrote this file before its human gate. Review the content and republish it through the
  verb; until then only the shipped baseline is injected. `did not match its .sha256 sidecar` is the same
  outcome for a file edited after it was published, or for a publish interrupted between the file move and the sidecar write (the warning is `has no .sha256 sidecar` on a first publish, `did not match` on a republish) - re-running the verb repairs it.
- **`driver-cheatsheet GROWTH read failed: <error>`** (stderr warning). Same outcome as above, from an I/O
  error rather than size (the classic variant words this one as `clavity: driver-cheatsheet GROWTH
  unreadable (<error>); using baseline floor`). An ABSENT cheatsheet is normal and silent — the
  baseline floor is the shipped default, not an error.

## Hook ownership

A discipline hook has exactly one owner. Once a hook ships in a plugin, the plugin is its sole owner:
your personal registration of a **same-named** hook is retired. Retirement means **removing that
registration** — the file may stay on disk, since only registration determines execution.

**Retiring a collision is not the same as giving up your own seams.** If your personal hook does more
than the shipped one, deleting it silently costs you that extra behaviour. Do this instead: rename it
(e.g. `agy-legacy-seams.sh`), delete the arms the shipped hook already covers, register it under the new
name, and keep the rest. A renamed hook with non-overlapping behaviour is not a collision.

**The check matches filenames, not behaviour — know its limit.** A renamed hook that still duplicates a
shipped arm will fire alongside the shipped one and will NOT be reported, because nothing compares what
the two scripts do. Trimming the overlapping arms is yours to get right; the release checklist says how
to verify it. This is a deliberate escape hatch for legitimate extra seams, not a loophole to keep a
duplicate quietly alive.

Turning a shipped hook off is done with the `.no-agy` kill-switch, which is **global — it silences every
agy discipline, not one hook**. There is deliberately no per-hook off switch: a selective, silent disable
is the failure mode this rule exists to prevent. **One documented exception: the ownership check itself
still runs under `.no-agy`** and reports that personal registrations remain, so the kill-switch cannot be
used to hide an override.

Iterating on a hook locally is done by running the script directly against a synthetic payload —
`echo '{"cwd":"."}' | bash <hook>` — never by shadowing the shipped copy.

**A hook must not run from `.clavity/`.** That directory is the agy peer's sanctioned write area: every
review-only brief hands it `.clavity/scratch/` to write in. A hook registered from there executes whatever
the peer may have written, so the startup check reports any hook command in your user, project or
project-local `settings.json` that runs from `.clavity/`, even under `.no-agy`. Move such a script out of
`.clavity/` or remove its registration.
