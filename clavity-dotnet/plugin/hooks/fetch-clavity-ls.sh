#!/usr/bin/env bash
# Copyright (c) 2026 Costas Kirgoussios
#
# This software is licensed under the PolyForm Noncommercial License 1.0.0.
# You may obtain a copy of the License at:
# https://polyformproject.org/licenses/noncommercial/1.0.0/

# clavity-ls fetch-on-first-run (plugin-shipped). SessionStart(startup|resume|clear|compact).
#
# Downloads the platform-matched clavity-ls binary from the GitHub release into
# ${CLAUDE_PLUGIN_DATA}/versions/<VER>/clavity-ls.exe so the plugin's .mcp.json MCP server can launch it. The MCP command is one
# string per plugin version, ${CLAUDE_PLUGIN_DATA}/versions/<VER>/clavity-ls.exe (stamped at release by bump-version.ps1), on
# ALL platforms - the .exe suffix is cosmetic on a Linux ELF / macOS Mach-O and required on Windows. A version's directory is
# never rewritten once installed (issue #156, see TARGET below); ${CLAUDE_PLUGIN_DATA}/bin/clavity-ls.exe stays as the stable
# entry point for a person's terminal and the PATH launcher.
#
# This REPLACES the retired Inno installer's PATH-placement of clavity-ls. ${CLAUDE_PLUGIN_DATA} is a
# per-plugin persistent dir (survives plugin updates; cleared only on uninstall), so the download is
# genuinely first-run-only, keyed by a version stamp so a plugin upgrade re-fetches.
#
# FAIL-OPEN: any error prints a clear manual-install note to stderr and exits 0. A SessionStart hook must
# never block a session; if the fetch fails the MCP server simply will not start until clavity-ls is placed.
set +e

REPO="ckir/clavity"                         # owner/repo carrying the release assets
DATA="${CLAUDE_PLUGIN_DATA:-}"
ROOT="${CLAUDE_PLUGIN_ROOT:-}"
[ -n "$DATA" ] || exit 0                     # not a plugin context -> nothing to do
BIN_DIR="$DATA/bin"
TARGET="$BIN_DIR/clavity-ls.exe"             # the STABLE entry point (terminal / PATH launcher); see below
STAMP="$BIN_DIR/.clavity-ls.version"
# Issue #156. A single-file clavity-ls re-opens ITS OWN EXE BY PATH each time it lazily loads an assembly (dotnet/runtime
# v10.0.0 src/coreclr/vm/peimage.cpp:763-797), so replacing the file a running process started from - in place, by
# rename-aside, or by cp -f - breaks that process with a FileNotFoundException (measured; a symlink repoint does not).
# So every version lives in its OWN directory and an installed one is never touched again. The plugin's MCP server runs from
# VERBIN (its .mcp.json names the version, stamped at release); TARGET is only an entry point that leads to the current one.
# VER is only known after the manifest is read below, so VERDIR/VERBIN are set there.

# A SessionStart hook's STDERR is not shown to the user at startup (ROADMAP section 61: a fresh install whose fetch
# failed surfaced later as a bare ENOENT from /mcp). So every outcome the user must act on is ALSO printed on
# STDOUT as the hook JSON Claude Code shows: systemMessage for the user, additionalContext for the model. jq is
# optional on this path, so escape by hand: backslash first, then double quote, then drop control characters.
# Branch 21: builtin parameter expansion instead of `sed | tr` in a command substitution (4 processes on EVERY note
# path). The C0 range 0x01-0x1f is deleted exactly as the old `tr -d '\000-\037'` did (tab and newline included, so the
# output stays ONE line); the range needs LC_ALL=C, scoped to the function so the rest of the hook keeps its locale. NUL
# cannot occur in a bash string, so 0x01 is the honest floor. The result comes back in the global _js, not on stdout.
_json_str() {
  local LC_ALL=C
  _js=${1//\\/\\\\}
  _js=${_js//\"/\\\"}
  _js=${_js//[$'\x01'-$'\x1f']/}
}
_say() {
  echo "$1" >&2
  _json_str "$1"
  printf '{"systemMessage":"%s","hookSpecificOutput":{"hookEventName":"SessionStart","additionalContext":"%s"}}\n' "$_js" "$_js"
}
# Each message is assigned to a msg* variable at the start of its own line: that is the shape the injected-context
# gate (scripts/check-injected-context.ps1, Get-HookMessages) extracts to hold every hook message to its payload
# budget and tag rules. A message passed straight to _say is invisible to it.
_note() {
  msg="[clavity-ls] $1 - install clavity-ls manually and place it at ${VERBIN:-$TARGET}"   # the MCP server runs from VERBIN (issue #156)
  _say "$msg"
}

# The PATH launcher (clavity-ls-launcher-lib.sh) speaks through the same JSON _say, never through _note: _note's
# "install clavity-ls manually" tail is wrong for a launcher failure. Sourced from this hook's OWN directory, not
# $ROOT/hooks/, so it resolves wherever the hook file lives (the test fixtures hand the hook a CLAUDE_PLUGIN_ROOT that
# holds only plugin.json). Absent lib: skipped silently. Sourcing only defines functions, so it costs no process.
# ONE JSON object per run: Claude Code reads the hook's stdout as a single object, and two concatenated ones are not JSON.
# So with _launcher_collect set (the success path) the launcher's notes are collected into _lnote and folded into the
# success message; on the stamp-current path, where nothing else is said, they go straight to _say.
_lnote=''
_launcher_say() { if [ -n "${_launcher_collect:-}" ]; then _lnote+="${_lnote:+ }$1"; else _say "$1"; fi; }
# Called on the stamp-current path and after a successful fetch, never on a failure path. FAIL-OPEN: its return code is
# ignored (the lib speaks for itself). The declare -F guard keeps an absent lib silent: an undefined function would print
# "command not found" on stderr. declare is a builtin, so the steady state still spawns nothing.
_launcher() { declare -F clavity_ls_launcher_ensure >/dev/null && clavity_ls_launcher_ensure "$TARGET" "$BIN_DIR" "$VER"; return 0; }
d=${0%[/\\]*}; [ "$d" = "$0" ] && d=.; [ -z "$d" ] && d=/
# shellcheck source=clavity-ls-launcher-lib.sh
[ -f "$d/clavity-ls-launcher-lib.sh" ] && . "$d/clavity-ls-launcher-lib.sh"

# Version from the plugin's own manifest (the release asset name embeds it).
# Branch 21: a builtin read of the first line that carries a "version" key. The regex keeps the old sed's greedy `.*`
# prefix, so the LAST "version" on that line wins, exactly as before.
VER=""
if [ -f "$ROOT/plugin.json" ]; then
  re_ver='.*"version"[[:space:]]*:[[:space:]]*"([^"]*)"'
  while IFS= read -r _l || [ -n "$_l" ]; do
    if [[ $_l =~ $re_ver ]]; then VER=${BASH_REMATCH[1]}; break; fi
  done 2>/dev/null < "$ROOT/plugin.json"
fi
[ -n "$VER" ] || { _note "could not read plugin version"; exit 0; }
VERDIR="$DATA/versions/$VER"
VERBIN="$VERDIR/clavity-ls.exe"

# Platform -> .NET RID. Branch 21: $OSTYPE/$HOSTTYPE are bash builtins set at startup, so every platform bash actually
# names costs ZERO processes (it was two uname calls on every session start); the *) arm keeps the original uname probe
# for anything exotic, byte-for-byte.
case "${OSTYPE:-}" in
  linux*)        _rid=linux-x64 ;;
  darwin*)       case "${HOSTTYPE:-}" in arm64|aarch64) _rid=osx-arm64 ;; *) _rid=osx-x64 ;; esac ;;
  msys*|cygwin*) _rid=win-x64 ;;
  *)
    _os=$(uname -s 2>/dev/null); _arch=$(uname -m 2>/dev/null)
    case "$_os" in
      Linux)   _rid=linux-x64 ;;
      Darwin)  case "$_arch" in arm64|aarch64) _rid=osx-arm64 ;; *) _rid=osx-x64 ;; esac ;;
      MINGW*|MSYS*|CYGWIN*|Windows_NT) _rid=win-x64 ;;
      *) _note "unsupported platform '${_os:-$OSTYPE}/${_arch:-$HOSTTYPE}'"; exit 0 ;;
    esac ;;
esac

# Idempotent: correct binary already present for this exact version.
# Branch 21: the stamp is read with the `read` builtin (it is written without a newline, so read returns non-zero but still
# fills _st; a missing stamp leaves it empty, which is what the old `cat 2>/dev/null` gave). 2>/dev/null precedes the <.
# Issue #156: "installed" now also needs the versioned binary the MCP server runs from. [ -x ] is a builtin: still 0 spawns.
_st=''
IFS= read -r _st 2>/dev/null < "$STAMP"
_st=${_st%$'\r'}    # a stamp edited on Windows (Notepad, Set-Content) ends in CR LF; read strips only the LF
if [ -x "$TARGET" ] && [ -x "$VERBIN" ] && [ "$_st" = "$VER" ]; then _launcher; exit 0; fi

# Point the stable entry (TARGET) at the installed versioned binary WITHOUT overwriting a file a running process may be using.
#   link (Unix; default where the platform makes real symlinks): a relative symlink, staged under a temporary name and RENAMED over
#     the entry (ln -sfn would unlink the live name first). A process started through any name for it resolves to the versioned
#     path, so repointing the link never reaches it (measured on .NET 10.0.115).
#   copy (Windows / Git Bash, where `ln -s` makes a COPY; or when a link cannot be made): copy to a staging name in the SAME
#     directory (so the rename below is atomic), move the old entry ASIDE to TARGET.old.<pid> (Windows allows renaming a
#     running exe, never deleting or overwriting it), then move the staged copy into place. A failure restores the old entry, but
#     only if nothing took its place meanwhile (a concurrent run may have installed a newer one). Anything running from the
#     moved-aside file keeps working only until it next loads an assembly - the unavoidable cost of a stable NAME - so the MCP
#     server never uses this name.
# CLAVITY_STABLE_ENTRY=link|copy forces a strategy (the tests exercise the Windows one on Linux). Returns 0 ok, 1 failed.
# The stable entry and the stamp are conveniences around an install that already succeeded, so a failure to write them has its
# own messages (never _note, whose "install clavity-ls manually" tail would contradict them). _stable_fail / _stamp_fail only
# BUILD the text: the resume path says it alone, the install path appends it to its one success message (Claude Code reads ONE
# JSON object per hook run).
_stable_fail() {
  msg_stable="[clavity-ls] Could not refresh $TARGET (a clavity-ls started from it may still be running); the plugin's MCP server runs from $VERBIN and is unaffected. Close that clavity-ls and start a new session to refresh it."
}
_stamp_fail() {
  msg_stamp="[clavity-ls] Could not record version $VER in $STAMP; the plugin's MCP server runs from $VERBIN and is unaffected, and the next session checks again."
}
_stable_mode=${CLAVITY_STABLE_ENTRY:-}
if [ -z "$_stable_mode" ]; then case "$_rid" in win-x64) _stable_mode=copy ;; *) _stable_mode='link' ;; esac; fi

# True (0) when dotted-numeric $1 is strictly NEWER than $2; anything that is not digits and dots (an empty or hostile stamp) is
# never "newer". Builtins only: a numeric compare, so 9.9.10 beats 9.9.9 (a string compare would not).
_ver_gt() {
  local a b i x y
  case "$1$2" in ''|*[!0-9.]*) return 1 ;; esac
  [ -n "$1" ] && [ -n "$2" ] || return 1
  IFS=. read -r -a a <<< "$1"
  IFS=. read -r -a b <<< "$2"
  for i in 0 1 2; do
    x=$((10#${a[i]:-0})); y=$((10#${b[i]:-0}))
    [ "$x" -gt "$y" ] && return 0
    [ "$x" -lt "$y" ] && return 1
  done
  return 1
}

# Remove leftovers of EARLIER, dead runs. A staging or moved-aside file nobody can still be using is more than 10 minutes old (this
# hook's own timeout is 120 s); a younger one may be a concurrent run's in-flight file or its rollback copy, so it is left alone.
# Best effort: a running exe stays.
_sweep_stale() {
  find "$BIN_DIR" -maxdepth 1 \( -name 'clavity-ls.exe.old.*' -o -name 'clavity-ls.exe.new.*' -o -name '.clavity-ls.version.new.*' \) -mmin +10 -exec rm -f {} + 2>/dev/null
  find "$VERDIR" -maxdepth 1 -name '.clavity-ls.new.*' -mmin +10 -exec rm -f {} + 2>/dev/null
  return 0
}

# The stamp is replaced by a RENAME, never truncated in place (a concurrent reader would see an empty stamp), and a failure is
# reported to the caller instead of ignored. Returns 0 ok, 1 failed.
_stamp_write() {
  printf '%s' "$VER" > "$STAMP.new.$$" 2>/dev/null && mv -f "$STAMP.new.$$" "$STAMP" 2>/dev/null && return 0
  rm -f "$STAMP.new.$$" 2>/dev/null
  return 1
}

_stable_copy() {
  local _new="$TARGET.new.$$" _old="$TARGET.old.$$"
  cp -f "$VERBIN" "$_new" 2>/dev/null && chmod +x "$_new" 2>/dev/null || { rm -f "$_new" 2>/dev/null; return 1; }
  if [ -e "$TARGET" ] || [ -L "$TARGET" ]; then
    # Losing this race (a concurrent run moved the entry away first) is fine: it is gone either way. Only a failure that leaves
    # the entry in place means it is held.
    mv -f "$TARGET" "$_old" 2>/dev/null || { [ ! -e "$TARGET" ] && [ ! -L "$TARGET" ]; } || { rm -f "$_new" 2>/dev/null; return 1; }
  fi
  if mv -f "$_new" "$TARGET" 2>/dev/null; then return 0; fi
  # Placing failed: put the old entry back only if nothing has taken its place meanwhile.
  [ -e "$TARGET" ] || [ -L "$TARGET" ] || mv -f "$_old" "$TARGET" 2>/dev/null
  rm -f "$_new" 2>/dev/null
  return 1
}
_stable_entry() {
  local _l="$TARGET.new.$$"
  [ -d "$BIN_DIR" ] || mkdir -p "$BIN_DIR" 2>/dev/null
  _sweep_stale
  if [ "$_stable_mode" = link ]; then
    if ln -s "../versions/$VER/clavity-ls.exe" "$_l" 2>/dev/null && mv -f "$_l" "$TARGET" 2>/dev/null && [ -x "$TARGET" ]; then return 0; fi
    rm -f "$_l" 2>/dev/null
  fi
  _stable_copy
}

# Resume: the versioned binary is complete (a previous run placed it and was interrupted before the stable entry or the stamp):
# nothing to download. It is never rewritten.
if [ -x "$VERBIN" ]; then
  # An OLDER plugin version running here (compact or clear in a live older session, or a rollback) must not downgrade the stable
  # entry or the stamp that a newer version activated: the stamp is what protects the newer version's directory from the prune.
  if _ver_gt "$_st" "$VER" && [ -x "$TARGET" ]; then _launcher; exit 0; fi
  if ! _stable_entry; then _stable_fail; _say "$msg_stable"; exit 0; fi
  if ! _stamp_write; then _stamp_fail; _say "$msg_stamp"; exit 0; fi
  rm -f "$STAMP.fail" 2>/dev/null
  _launcher
  exit 0
fi

for _t in curl tar; do command -v "$_t" >/dev/null 2>&1 || { _note "'$_t' not found (needed to auto-fetch)"; exit 0; }; done

ASSET="clavity-ls-$_rid-$VER.tar.gz"        # produced by build-dotnet.yml for every RID

# Negative stamp: a failed lookup/download is not retried for FAIL_TTL seconds, so every startup/resume/clear/compact event in
# the window returns at once instead of paying the network timeouts again. The stamp holds epoch seconds.
# _epoch sets _E with the bash builtin (no process: hook-spawn-budget.Rows.ps1 pins this hook's process counts, and a process is
# costly under Git Bash on Windows); bash 3.2 (macOS) has no %(...)T, so it falls back to date +%s.
_epoch() { printf -v _E '%(%s)T' -1 2>/dev/null || _E=$(date +%s 2>/dev/null); }
FAIL_STAMP="$STAMP.fail"
FAIL_TTL=600
_E=''; _epoch; _now=$_E
_ft=''
IFS= read -r _ft 2>/dev/null < "$FAIL_STAMP"
case "$_ft" in ''|*[!0-9]*) _ft='' ;; esac
case "$_now" in ''|*[!0-9]*) _now='' ;; esac
if [ -n "$_ft" ] && [ -n "$_now" ] && [ "$_now" -ge "$_ft" ] && [ $((_now - _ft)) -lt "$FAIL_TTL" ]; then exit 0; fi
_fail_stamp() {
  [ -d "$DATA" ] || return 0     # never conjure a plugin data dir (a relative/odd path would litter the cwd)
  [ -d "$BIN_DIR" ] || mkdir -p "$BIN_DIR" 2>/dev/null
  _E=''; _epoch
  printf '%s\n' "$_E" 2>/dev/null > "$FAIL_STAMP"
  return 0
}

# Locate the asset on whatever release carries it (deterministic by exact name; no 'latest' guess).
_json=$(curl -fsSL --connect-timeout 5 --max-time 30 -H "Accept: application/vnd.github+json" "https://api.github.com/repos/$REPO/releases?per_page=100" 2>/dev/null) \
  || { _fail_stamp; _note "release lookup failed (offline?)"; exit 0; }
if command -v jq >/dev/null 2>&1; then
  _url=$(printf '%s' "$_json"    | jq -r --arg a "$ASSET"        '[.[].assets[]?|select(.name==$a)|.browser_download_url]|first // empty')
  _shaurl=$(printf '%s' "$_json" | jq -r --arg a "$ASSET.sha256" '[.[].assets[]?|select(.name==$a)|.browser_download_url]|first // empty')
else
  # Branch 21: builtin, anchored to the download-url FIELD with the asset's dots escaped and the closing quote required.
  # The old `grep -o "https://[^\"]*/$ASSET"` matched UNANCHORED, so it also matched the PREFIX of the .sha256 URL - a
  # release listing the checksum first made it pick the wrong place (measured 2026-10-07 with a fake curl that logs URLs).
  _re_asset=${ASSET//./\\.}
  re_url='"browser_download_url"[[:space:]]*:[[:space:]]*"(https://[^"]*/'$_re_asset')"'
  re_sha='"browser_download_url"[[:space:]]*:[[:space:]]*"(https://[^"]*/'$_re_asset'\.sha256)"'
  _url=''; _shaurl=''
  [[ $_json =~ $re_url ]] && _url=${BASH_REMATCH[1]}
  [[ $_json =~ $re_sha ]] && _shaurl=${BASH_REMATCH[1]}
fi
[ -n "$_url" ] || { _note "no release asset named $ASSET on $REPO"; exit 0; }

# Pick the sha256 tool: sha256sum, else shasum -a 256 (macOS ships only the latter), else none. A release that PUBLISHES a checksum
# but a machine that cannot compute one is refused outright (installing an unverifiable binary defeats the checksum); no stamp is
# written, so a later session retries once a hasher exists.
# CLAVITY_SHA_TOOLS (default "sha256sum shasum") lists the tools to try, in order. Setting it can only REMOVE tools, which makes
# the hook refuse a checksummed release; it can never skip a verification. The tests use it to stand in for a machine with neither.
_hash=''
for _t in ${CLAVITY_SHA_TOOLS-sha256sum shasum}; do
  case "$_t" in sha256sum|shasum) command -v "$_t" >/dev/null 2>&1 && { _hash=$_t; break; } ;; esac
done
if [ -n "$_shaurl" ] && [ -z "$_hash" ]; then
  _note "release publishes a sha256 for $ASSET but neither sha256sum nor shasum is available to verify it; refusing to install"; exit 0
fi
_sha() { if [ "$_hash" = sha256sum ]; then sha256sum "$1"; else shasum -a 256 "$1"; fi; }

mkdir -p "$BIN_DIR" || { _note "cannot create $BIN_DIR"; exit 0; }
_tmp=$(mktemp -d 2>/dev/null) || { _note "mktemp failed"; exit 0; }
trap 'rm -rf "$_tmp"' EXIT
curl -fsSL --connect-timeout 5 --max-time 90 "$_url" -o "$_tmp/$ASSET" 2>/dev/null || { _fail_stamp; _note "download failed: $_url"; exit 0; }

# Verify sha256. A published checksum that cannot be fetched or does not match REFUSES the install (nothing placed, no version
# stamp, so a later session retries). Only a release with NO checksum asset installs unverified, and says so.
_unverified=0
if [ -n "$_shaurl" ]; then
  curl -fsSL --connect-timeout 5 --max-time 30 "$_shaurl" -o "$_tmp/$ASSET.sha256" 2>/dev/null \
    || { _fail_stamp; _note "could not download the sha256 for $ASSET ($_shaurl); refusing to install an unverified binary"; exit 0; }
  _want=$(awk '{print $1}' "$_tmp/$ASSET.sha256"); _got=$(_sha "$_tmp/$ASSET" | awk '{print $1}')
  [ "$_want" = "$_got" ] || { _note "sha256 mismatch for $ASSET (want $_want got $_got); refusing"; exit 0; }
else
  _unverified=1
fi

tar -C "$_tmp" -xzf "$_tmp/$ASSET" 2>/dev/null || { _note "extract failed for $ASSET"; exit 0; }
# The archive ships the binary under its NATIVE name: clavity-ls.exe from win-x64, clavity-ls from every
# other RID. Releases up to clavity-v20 normalised every RID to clavity-ls, so accept both, then glob.
_bin="$_tmp/clavity-ls.exe"; [ -f "$_bin" ] || _bin="$_tmp/clavity-ls"
# The downloaded asset (clavity-ls-<rid>-<ver>.tar.gz) and its .sha256 sit in this SAME directory and match clavity-ls*: without the
# two -name exclusions an archive with no binary member got ITSELF installed as the binary (and the version stamp then stopped retries).
[ -f "$_bin" ] || _bin=$(find "$_tmp" -maxdepth 2 -type f -name 'clavity-ls*' ! -name "$ASSET" ! -name "$ASSET.sha256" | head -1)
[ -f "$_bin" ] || { _note "archive $ASSET contained no clavity-ls binary"; exit 0; }
chmod +x "$_bin" 2>/dev/null
# Place into the version's OWN directory under a staging name in that same directory, then rename: a process started a moment
# later never sees a partial file, and an installed version is never overwritten (we only get here when VERBIN is not executable).
mkdir -p "$VERDIR" 2>/dev/null || { _note "cannot create $VERDIR"; exit 0; }
_stage="$VERDIR/.clavity-ls.new.$$"
if cp -f "$_bin" "$_stage" 2>/dev/null && chmod +x "$_stage" 2>/dev/null; then
  # A concurrent hook (two worktrees, or startup plus resume) may have installed this version since the check at the top, and a
  # server may already run from it: never rename over it (on Windows that would fail anyway). Already there counts as placed.
  if [ -x "$VERBIN" ]; then rm -f "$_stage" 2>/dev/null
  elif ! mv -f "$_stage" "$VERBIN" 2>/dev/null; then
    if [ -x "$VERBIN" ]; then rm -f "$_stage" 2>/dev/null; else rm -f "$_stage" 2>/dev/null; _note "could not place binary at $VERBIN"; exit 0; fi
  fi
else
  rm -f "$_stage" 2>/dev/null; _note "could not place binary at $VERBIN"; exit 0
fi
# The stamp is written only once the stable entry points at the new binary; if either fails the next run resumes from VERBIN
# without downloading again (see Resume above), and the one success message below says what could not be done.
_fail_note=''
if _ver_gt "$_st" "$VER" && [ -x "$TARGET" ]; then
  :   # a NEWER version is the active one (this is an older plugin session, or a rollback): this version's binary is installed for
      # its own MCP server, but the stable entry and the stamp stay with the newer one (see Resume above)
elif _stable_entry; then
  _stamp_write || { _stamp_fail; _fail_note=${msg_stamp#"[clavity-ls] "}; }
else
  _stable_fail; _fail_note=${msg_stable#"[clavity-ls] "}
fi
rm -f "$FAIL_STAMP" 2>/dev/null
# Prune version directories older than a week, never the current one or the one the stamp named before this run. A process
# started from an old version needs its directory until it exits, so age (not "everything but current") is the rule; a delete
# of a directory in use fails harmlessly on Windows. Install tail only: the steady state never gets here. Fail-open.
find "$DATA/versions" -mindepth 1 -maxdepth 1 -type d -mtime +7 ! -name "$VER" ! -name "${_st:-.}" -exec rm -rf {} + 2>/dev/null
msg_ok="[clavity-ls] fetched $ASSET -> $VERBIN. If the clavity-ls MCP server failed to start in this session, run /mcp and reconnect it."
msg_unverified="[clavity-ls] fetched $ASSET -> $VERBIN, installed UNVERIFIED: the release publishes no .sha256 asset to check it against. If the clavity-ls MCP server failed to start in this session, run /mcp and reconnect it."
_launcher_collect=1; _launcher; _launcher_collect=
if [ "$_unverified" -eq 1 ]; then _say "$msg_unverified${_lnote:+ $_lnote}${_fail_note:+ $_fail_note}"; else _say "$msg_ok${_lnote:+ $_lnote}${_fail_note:+ $_fail_note}"; fi
exit 0
