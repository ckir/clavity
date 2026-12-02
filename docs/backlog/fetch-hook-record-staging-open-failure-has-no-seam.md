# Backlog stub - no row can make the fetch hook's record staging write fail, so its cleanup branch is unpinned

**Status:** OPEN 2026-12-02 - promoted from `.clavity/local-anomalies.md` (a gap deferred at the issue #156 test audit); unscheduled.

**Raised:** 2026-12-02, AGY-TEST-AUDIT of the issue #156 review folds, gap G3 part (b). Reported, unverified by a mutant.
**Scope:** `clavity-dotnet/plugin/hooks/fetch-clavity-ls.sh` (the record write after the binary is placed) and `scripts/tests/fetch-clavity-ls.Tests.ps1`.

## The gap

The record is written as `printf '%s\n' "$_H" 2>/dev/null > "$_stage.sha" && mv -f "$_stage.sha" "$SHAREC" ... || rm -f "$_stage.sha" "$SHAREC"`.
The rename failing is pinned by an existing row. The OTHER way into the `||` branch, the open or write of the staging
file failing (for example no space left on the device), is not: `printf` is a shell builtin, so a `PATH` shim cannot make
it fail, and no fixture makes the staging path unwritable. Dropping `$SHAREC` from that `rm -f`, so that a stale record
beside the new binary survives a failed write, passes every row, and the next run would then report the new binary as
modified.

## What closes it

A seam that lets a test make the staging write fail (an environment variable naming the staging path, or the write moved
into a function the test can override), plus one row: place a binary over a stale record with the staging write failing,
and assert no record remains.
