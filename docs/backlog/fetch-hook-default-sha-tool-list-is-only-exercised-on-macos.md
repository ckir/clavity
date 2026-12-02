# Backlog stub - no fetch-hook row fails if `shasum` is dropped from the default sha256 tool list

**Status:** OPEN 2026-12-02 - promoted from `.clavity/local-anomalies.md`; closes when the macOS handoff session (M1) has run the fetch suite; unscheduled otherwise.

**Raised:** 2026-12-01, AGY-CAPSTONE round 2 of the issue #156 review folds. Reported, unverified by a mutant.
**Scope:** `clavity-dotnet/plugin/hooks/fetch-clavity-ls.sh` (the `CLAVITY_SHA_TOOLS` default) and `scripts/tests/fetch-clavity-ls.Tests.ps1`.

## The gap

The hook finds a sha256 tool from the list `${CLAVITY_SHA_TOOLS-sha256sum shasum}`. Every Linux and Windows host has
`sha256sum`, so it is always found first; the rows that exercise `shasum` set `CLAVITY_SHA_TOOLS` themselves. A change
that dropped `shasum` from the DEFAULT list would therefore pass every row on those hosts, and a macOS host (which has
`shasum` and no `sha256sum`) would silently lose the integrity record and its check.

## What closes it

Either run the fetch suite on macOS (`docs/handoff/macos-session.md`, M1 - the default list is what a stock macOS host
exercises), or add a row that runs the hook with `PATH` reduced to a `shasum` shim and `CLAVITY_SHA_TOOLS` unset, and
asserts the record is written. The second is a test of the default list itself and works on any host.
