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
# VER becomes a path component (versions/$VER), the stable link's target and part of the asset name, so it must be a plain
# version token: letters, digits and . _ + - only, starting with a letter or digit, and no "..". Anything else (a slash, a
# space, a leading dot) is refused before a path is built from it. Builtins only; LC_ALL=C makes the ranges ASCII.
_ver_ok() {
  local LC_ALL=C
  case "$1" in [!0-9A-Za-z]*|*[!0-9A-Za-z._+-]*|*..*) return 1 ;; esac
  return 0
}
_ver_ok "$VER" || { VER=""; _note "plugin manifest names an invalid version"; exit 0; }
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
# The stable-entry strategy (see the block comment below): link, or copy on Windows; CLAVITY_STABLE_ENTRY is the test seam.
_stable_mode=${CLAVITY_STABLE_ENTRY:-}
if [ -z "$_stable_mode" ]; then case "$_rid" in win-x64) _stable_mode=copy ;; *) _stable_mode='link' ;; esac; fi
if [ -f "$TARGET" ] && [ -x "$TARGET" ] && [ -x "$VERBIN" ] && [ "$_st" = "$VER" ]; then
  # A WRITABLE binary behind the stable link is the one thing this exit must not leave as it is: every later run comes out
  # here too, so nothing else would ever make it read-only (see _stable_entry for why it must be). It can come about when the
  # binary was placed by hand after its directory was removed while link and stamp stayed, or when a concurrent first install
  # renamed over it and was killed before its own chmod. All three tests are builtins, so a healthy install still starts no
  # process; the chmod runs once, on the damaged one. Not for root, to whom every file is writable (the test would be true at
  # every start and the chmod would change nothing that matters to root). On a filesystem that ignores modes it repeats.
  if [ "$_stable_mode" = link ] && [ -L "$TARGET" ] && [ -w "$VERBIN" ] && [ "${EUID:-0}" != 0 ]; then chmod a-w "$VERBIN" 2>/dev/null; fi
  _launcher; exit 0
fi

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
# (_stable_mode is set above the steady-state check, which needs it.)

# _epoch sets _E with the bash builtin (no process: hook-spawn-budget.Rows.ps1 pins this hook's process counts, and a process is
# costly under Git Bash on Windows); bash 3.2 (macOS) has no %(...)T, so it falls back to date +%s.
_epoch() { printf -v _E '%(%s)T' -1 2>/dev/null || _E=$(date +%s 2>/dev/null); }

# True (0) when version $1 is strictly NEWER than $2. Both must be EXACTLY major.minor.patch with 1-9 digits per part (the shape
# bump-version.ps1 and check-versions.ps1 enforce for the plugin); anything else - an empty, garbled or hostile stamp, a prerelease
# - is never "newer". Builtins only (no process, no here-string: bash 3.2 writes a here-string to $TMPDIR), a numeric compare so
# 9.9.10 beats 9.9.9, and LC_ALL=C so [0-9] is the ASCII digits whatever the locale.
_ver_gt() {
  local LC_ALL=C re='^([0-9]{1,9})\.([0-9]{1,9})\.([0-9]{1,9})$' a1 a2 a3 b1 b2 b3
  [[ $1 =~ $re ]] || return 1
  a1=$((10#${BASH_REMATCH[1]})); a2=$((10#${BASH_REMATCH[2]})); a3=$((10#${BASH_REMATCH[3]}))
  [[ $2 =~ $re ]] || return 1
  b1=$((10#${BASH_REMATCH[1]})); b2=$((10#${BASH_REMATCH[2]})); b3=$((10#${BASH_REMATCH[3]}))
  [ "$a1" -ne "$b1" ] && { [ "$a1" -gt "$b1" ]; return; }
  [ "$a2" -ne "$b2" ] && { [ "$a2" -gt "$b2" ]; return; }
  [ "$a3" -gt "$b3" ]
}

# True when stamp $1 names a NEWER version that is really installed (its binary exists) and the stable entry exists: only then may
# this older plugin run leave the stable entry and the stamp alone. A stamp naming a version that is not installed (a phantom, a
# hand edit, a pruned directory) must not pin the entry forever.
_newer_active() {
  _ver_gt "$1" "$VER" && [ -f "$TARGET" ] && [ -x "$TARGET" ] && [ -x "$DATA/versions/$1/clavity-ls.exe" ]
}

# Remove leftovers of EARLIER, dead runs. A leftover nobody can still be using is more than 10 minutes old (this hook's own timeout
# is 120 s); a younger one may be a concurrent run's in-flight file or its rollback copy, so it is left alone. Best effort: a
# running exe stays. The moved-aside entry (TARGET.old.<epoch>.<pid>) carries the epoch of the MOVE in its name, because a rename
# keeps the file's own modification time: a just-moved-aside copy of an old binary would otherwise look hours old and be swept
# from under the run that may still need it as its rollback. The staging files are written fresh, so their mtime is honest.
_sweep_stale() {
  local f e
  _epoch
  for f in "$TARGET".old.*; do
    [ -e "$f" ] || [ -L "$f" ] || continue
    e=${f##*.old.}; e=${e%%.*}
    case "$e" in ''|*[!0-9]*) rm -rf "$f" 2>/dev/null; continue ;; esac     # not a name this code writes
    [ "${#e}" -le 12 ] || { rm -rf "$f" 2>/dev/null; continue; }             # nor is this (and 10# below stops 08 being read as octal)
    case "$_E" in ''|*[!0-9]*) continue ;; esac                              # no clock: cannot judge an age, leave it
    [ $((_E - 10#$e)) -gt 600 ] && rm -rf "$f" 2>/dev/null                   # rm -rf: a directory that sat at the stable name is moved aside whole
  done
  find "$BIN_DIR" -maxdepth 1 \( -name 'clavity-ls.exe.new.*' -o -name '.clavity-ls.version.new.*' \) -mmin +10 -exec rm -f {} + 2>/dev/null
  find "$VERDIR" -maxdepth 1 -name '.clavity-ls.new.*' -mmin +10 -exec rm -f {} + 2>/dev/null
  return 0
}

# The stamp is replaced by a RENAME, never truncated in place (a concurrent reader would see an empty stamp), and a failure is
# reported to the caller instead of ignored. Returns 0 ok, 1 failed.
_stamp_write() {
  printf '%s' "$VER" 2>/dev/null > "$STAMP.new.$$" && mv -f "$STAMP.new.$$" "$STAMP" 2>/dev/null && return 0
  rm -f "$STAMP.new.$$" 2>/dev/null
  return 1
}

_stable_copy() {
  local _new="$TARGET.new.$$" _old
  _epoch; _old="$TARGET.old.$_E.$$"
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
  # A DIRECTORY at the stable name (or a symlink to one) would swallow the staged link (mv moves a source INTO a directory
  # destination) and still look executable: move it aside, whole, by the same epoch-named rule as a replaced file.
  if [ -d "$TARGET" ]; then _epoch; mv -f "$TARGET" "$TARGET.old.$_E.$$" 2>/dev/null; fi
  if [ "$_stable_mode" = link ]; then
    # The link makes VERBIN reachable through TARGET, and hooks up to 0.21.0 place their download with `cp -f "$_bin" "$TARGET"`,
    # which opens its destination for writing THROUGH a symlink: a writable VERBIN would be overwritten in place with another
    # version, and both the steady state and the resume path would then trust it. Read-only, that open fails and cp -f replaces
    # the LINK instead (measured with GNU cp; BSD cp documents the same), so the version stays what was installed and the next
    # run of this hook only re-points the entry. Done here, before the link is published, so it also covers a VERBIN this run did not
    # place (resume, a manual install). The directory stays writable: prune and the staged rename need that, not the file.
    # Not under the copy strategy: no link, nothing to protect, and on Windows a read-only attribute only hinders a delete.
    # root ignores file modes, so this does not hold for a hook run as root: the integrity record (SHAREC) is for that. Fail-open.
    # Only once the link could be STAGED (under a private name no other hook touches), and before it is renamed onto TARGET: where
    # ln -s fails (exFAT, SMB) the copy fallback below publishes no link, so VERBIN and its copy stay writable.
    rm -f "$_l" 2>/dev/null    # a reused pid may have left this name behind; ln -s would refuse it and force the copy strategy
    if ln -s "../versions/$VER/clavity-ls.exe" "$_l" 2>/dev/null; then
      chmod a-w "$VERBIN" 2>/dev/null
      if mv -f "$_l" "$TARGET" 2>/dev/null && [ -f "$TARGET" ] && [ -x "$TARGET" ]; then return 0; fi
    fi
    rm -f "$_l" 2>/dev/null
  fi
  _stable_copy
}

# Cleanup on EVERY way out, including a signal (bash runs an EXIT trap on TERM/INT/HUP): the download directory, and the lock below.
# A SIGKILL cannot be trapped; that is what the stale-lock reclaim is for.
# The variables are cleared BEFORE each action and the locks go first: a second signal can interrupt this at any point, and the
# slow delete of a download must never stand between a run and releasing the lock the next run is waiting on.
_tmp=''; _lock_held=''; _reclaim_held=''
_cleanup() {
  local _l=$_lock_held _r=$_reclaim_held _t=$_tmp
  _lock_held=''; _reclaim_held=''; _tmp=''
  [ -n "$_l" ] && rmdir "$_l" 2>/dev/null
  [ -n "$_r" ] && rmdir "$_r" 2>/dev/null
  [ -n "$_t" ] && rm -rf "$_t"
  return 0
}
trap _cleanup EXIT

# Make the stable entry and the stamp name this version, as ONE step serialized against a concurrent hook (a mkdir lock: atomic on
# every platform here). Without it two hooks of different plugin versions interleave into a stamp naming one version over an entry
# pointing at the other, which then passes the steady state forever; and a stamp read before a 30-120 s download is stale by the
# time the download ends. The stamp is therefore RE-READ under the lock. A lock older than 3 minutes (the hook's timeout is 120 s)
# belongs to a killed run and is reclaimed - by ONE contender only (a second mkdir of "$_lk.reclaim" is the mutex), or two contenders
# would each remove the lock the other had just taken. Never waits: a run that cannot take the lock skips, and the next session
# checks again. Returns 0 done, 1 stable entry failed, 2 stamp failed, 3 nothing to do (a newer version is active),
# 4 skipped (another run holds the lock: it owns the entry and the stamp, and the entry may not exist yet).
_activate() {
  local _lk="$BIN_DIR/.stable.lock" _rc=0 _got
  [ -d "$BIN_DIR" ] || mkdir -p "$BIN_DIR" 2>/dev/null
  if ! mkdir "$_lk" 2>/dev/null; then
    if [ ! -d "$_lk" ]; then
      # The attempt failed and nothing is there: its holder finished a moment after (one more try takes it), or it cannot be created at
      # all (a read-only bin/: the second attempt fails too, and that is not "held" - the entry cannot be refreshed either).
      mkdir "$_lk" 2>/dev/null || { [ -d "$_lk" ] && return 4; return 1; }
    else
      [ -n "$(find "$_lk" -maxdepth 0 -mmin +3 2>/dev/null)" ] || return 4
      if ! mkdir "$_lk.reclaim" 2>/dev/null; then
        if [ -d "$_lk.reclaim" ]; then
          [ -n "$(find "$_lk.reclaim" -maxdepth 0 -mmin +3 2>/dev/null)" ] || return 4    # a live reclaim: it owns this
          rm -rf "$_lk.reclaim" 2>/dev/null                                              # a reclaimer that was itself killed
          [ -d "$_lk.reclaim" ] && return 1                                              # ...and it cannot be removed (a read-only bin/)
          return 4
        fi
        mkdir "$_lk.reclaim" 2>/dev/null || { [ -d "$_lk.reclaim" ] && return 4; return 1; }   # same two readings as for the lock
      fi
      _reclaim_held="$_lk.reclaim"
      # Look AGAIN, inside the mutex: another contender may have reclaimed the lock - and now hold it LIVE - between this run's first look
      # and its win of the mutex. Remove only a lock that is still stale (rm -rf: a lock with something inside it is garbage, not held).
      if [ ! -d "$_lk" ]; then mkdir "$_lk" 2>/dev/null; _got=$?
      elif [ -n "$(find "$_lk" -maxdepth 0 -mmin +3 2>/dev/null)" ]; then rm -rf "$_lk" 2>/dev/null; mkdir "$_lk" 2>/dev/null; _got=$?
      else _got=1
      fi
      rmdir "$_lk.reclaim" 2>/dev/null; _reclaim_held=''
      [ "$_got" -eq 0 ] || return 4
    fi
  fi
  _lock_held=$_lk
  _st_now=''; IFS= read -r _st_now 2>/dev/null < "$STAMP"; _st_now=${_st_now%$'\r'}
  if _newer_active "$_st_now"; then _rc=3
  elif ! _stable_entry; then _rc=1
  elif ! _stamp_write; then _rc=2
  fi
  rmdir "$_lk" 2>/dev/null; _lock_held=''
  return $_rc
}

# The sha256 tool, if any (see CLAVITY_SHA_TOOLS further down, where the download is verified). command -v is a builtin.
_hash=''
for _t in ${CLAVITY_SHA_TOOLS-sha256sum shasum}; do
  case "$_t" in sha256sum|shasum) command -v "$_t" >/dev/null 2>&1 && { _hash=$_t; break; } ;; esac
done
# INTEGRITY RECORD (review fold I1, the root case). Making VERBIN read-only (see _stable_entry) stops an older hook's copy
# through the stable link, but not for root, which ignores file modes. So the run that PLACES a binary also records its sha256
# beside it, and a run that is about to activate that version again compares the two.
#   _sha_of FILE   sets _H to the file's sha256 (64 lowercase hex), or to '' when there is no tool or it failed. The file goes
#                  in on stdin, so the tool never prints (or escapes) a path.
#   _integrity_bad returns 0 ONLY when a well-formed record exists, a tool is available, and the binary's sha256 differs.
#                  No record (placed by hand as the manual-install note says, or installed with no tool), a record that is not
#                  a sha256, or no tool: the hook cannot know better and says nothing (fail-open, like everything else here).
# Checked on the resume path only: the steady state must stay free of processes, so a binary changed while the stamp still
# names this version (root, and the old hook killed between its copy and its stamp) is not seen. Stated in the plugin README.
SHAREC="$VERDIR/.clavity-ls.sha256"
_H=''
_sha_of() {
  local LC_ALL=C      # [0-9a-f] below must be the ASCII ranges: by locale collation A-E and accented letters sort inside a-f
  _H=''
  [ -n "$_hash" ] || return 0
  # 2>/dev/null precedes the <: a file that cannot be opened (unreadable, just removed) must not put a raw shell diagnostic on
  # the hook's stderr. No digest then, which the callers read as "cannot tell".
  if [ "$_hash" = sha256sum ]; then _H=$(sha256sum 2>/dev/null < "$1"); else _H=$(shasum -a 256 2>/dev/null < "$1"); fi
  _H=${_H%%[!0-9a-f]*}
  [ "${#_H}" -eq 64 ] || _H=''
  return 0
}
_integrity_bad() {
  local LC_ALL=C _want=''
  [ -n "$_hash" ] || return 1
  IFS= read -r _want 2>/dev/null < "$SHAREC"
  _want=${_want%$'\r'}
  case "$_want" in ''|*[!0-9a-f]*) return 1 ;; esac
  [ "${#_want}" -eq 64 ] || return 1
  _sha_of "$VERBIN"
  [ -n "$_H" ] || return 1
  [ "$_H" != "$_want" ]
}
_integrity_fail() {
  msg_integrity="[clavity-ls] $VERBIN is not the binary this plugin version installed: its sha256 no longer matches the one recorded at install (an older plugin version may have copied over it). The clavity-ls MCP server of this plugin version starts from that file, so do not rely on its tools until this is repaired: close every Claude Code session, delete the directory $VERDIR and start a new session to fetch it again."
}

# Resume: the versioned binary is complete (a previous run placed it and was interrupted before the stable entry or the stamp):
# nothing to download. It is never rewritten.
if [ -x "$VERBIN" ]; then
  # An OLDER plugin version running here (compact or clear in a live older session, or a rollback) must not downgrade the stable
  # entry or the stamp that a newer version activated: the stamp is what protects the newer version's directory from the prune.
  # (Checked again under the lock in _activate; this first look keeps a compact in an old session from taking the lock at all.)
  if _newer_active "$_st"; then _launcher; exit 0; fi
  # Not the binary that was installed: say so, and leave the stable entry and the stamp alone. That does NOT keep the file out
  # of use - .mcp.json starts the MCP server from VERBIN itself - which is why the message says so. It is not replaced here: a
  # server may be running from it, and replacing a running server's file is issue #156 itself. The user removes the directory
  # with no session open.
  if _integrity_bad; then _integrity_fail; _say "$msg_integrity"; exit 0; fi
  _activate
  case $? in
    1) _stable_fail; _say "$msg_stable"; exit 0 ;;
    2) _stamp_fail; _say "$msg_stamp"; exit 0 ;;
    4) exit 0 ;;
    0) rm -f "$STAMP.fail" 2>/dev/null ;;
  esac
  _launcher
  exit 0
fi

for _t in curl tar; do command -v "$_t" >/dev/null 2>&1 || { _note "'$_t' not found (needed to auto-fetch)"; exit 0; }; done

ASSET="clavity-ls-$_rid-$VER.tar.gz"        # produced by build-dotnet.yml for every RID

# Negative stamp: a failed lookup/download is not retried for FAIL_TTL seconds, so every startup/resume/clear/compact event in
# the window returns at once instead of paying the network timeouts again. The stamp holds epoch seconds (_epoch: see above).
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
# (_hash itself is chosen above the resume path, which needs it for the integrity record.)
if [ -n "$_shaurl" ] && [ -z "$_hash" ]; then
  _note "release publishes a sha256 for $ASSET but neither sha256sum nor shasum is available to verify it; refusing to install"; exit 0
fi
_sha() { if [ "$_hash" = sha256sum ]; then sha256sum "$1"; else shasum -a 256 "$1"; fi; }

mkdir -p "$BIN_DIR" || { _note "cannot create $BIN_DIR"; exit 0; }
_tmp=$(mktemp -d 2>/dev/null) || { _note "mktemp failed"; exit 0; }   # removed by _cleanup (the EXIT trap, set above)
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
  # The sha256 of the staged file, taken BEFORE the check below: hashing reads the whole binary, and anything slow between that
  # check and the rename is time in which a concurrent run can finish its own install and have it renamed over.
  _sha_of "$_stage"
  # A stable link is ALREADY at TARGET (this version was active and its directory was removed, as the mismatch message asks; or
  # another run published it a moment ago). It will resolve to this binary the instant the rename below gives it its name, and
  # if the stamp is current no later run passes through _stable_entry to protect it. So it is read-only BEFORE it gets its name:
  # a hook killed right after the rename leaves nothing writable behind a live link. With no link there yet, _stable_entry does
  # this before it publishes one (and a filesystem without symlinks keeps a writable binary, as before).
  if [ "$_stable_mode" = link ] && [ -L "$TARGET" ]; then chmod a-w "$_stage" 2>/dev/null; fi
  # A concurrent hook (two worktrees, or startup plus resume) may have installed this version since the check at the top, and a
  # server may already run from it: never rename over it (on Windows that would fail anyway). Already there counts as placed,
  # and both the binary and its record are that run's: this one touches neither.
  if [ -x "$VERBIN" ]; then rm -f "$_stage" 2>/dev/null
  elif ! mv -f "$_stage" "$VERBIN" 2>/dev/null; then
    if [ -x "$VERBIN" ]; then rm -f "$_stage" 2>/dev/null; else rm -f "$_stage" 2>/dev/null; _note "could not place binary at $VERBIN"; exit 0; fi
  elif [ -n "$_H" ]; then
    # Only the run that placed the binary touches the record, and only after the rename: a kill in between leaves a binary with
    # no record (trusted), or beside a record left by an EARLIER binary when the user removed only that binary. That leftover is
    # compared the next time this version is activated from a stale stamp, and reported at every such start until the directory
    # is removed as the message says; while the stamp stays current nothing reads it. Never a record written for a binary that
    # did not get its name. The rename replaces such an earlier record
    # in one step; if the record cannot be written it is REMOVED, so it cannot outlive the binary it described. Staged under a
    # name the stale-staging sweep already covers. Fail-open.
    printf '%s\n' "$_H" 2>/dev/null > "$_stage.sha" && mv -f "$_stage.sha" "$SHAREC" 2>/dev/null || rm -f "$_stage.sha" "$SHAREC" 2>/dev/null
  else
    rm -f "$SHAREC" 2>/dev/null     # placed, but it could not be hashed (no tool): an earlier record would accuse a good install
  fi
else
  rm -f "$_stage" 2>/dev/null; _note "could not place binary at $VERBIN"; exit 0
fi
# The stamp is written only once the stable entry points at the new binary; if either fails the next run resumes from VERBIN
# without downloading again (see Resume above), and the one success message below says what could not be done.
_fail_note=''
_activate; _arc=$?
case $_arc in
  1) _stable_fail; _fail_note=${msg_stable#"[clavity-ls] "} ;;
  2) _stamp_fail; _fail_note=${msg_stamp#"[clavity-ls] "} ;;
  # Another run holds the activation lock and will publish the link. If this run's rename landed on that run's binary after it
  # had made it read-only, the file now at VERBIN is this run's writable one: make it read-only here too (see _stable_entry).
  4) [ "$_stable_mode" = link ] && chmod a-w "$VERBIN" 2>/dev/null ;;
esac
rm -f "$FAIL_STAMP" 2>/dev/null
# Prune version directories older than a week, except the current one, the stamp's before and after this run, and the three NEWEST
# by modification time (a session on an older release may outlive a hotfix: its directory must survive more than one install).
# A process started from an old version needs its directory until it exits, so age (not "everything but current") is the rule;
# a delete of a directory in use fails harmlessly on Windows. On Linux and macOS it SUCCEEDS, and a clavity-ls still running from
# that directory then fails as in issue #156: accepted (it needs a session open for over a week across three newer installs) and
# stated in the plugin README. Install tail only: the steady state never gets here. Fail-open.
# The stamp is read AGAIN here: _activate may have returned before reading it, and it may have moved since the start of this run.
_st_now=''; IFS= read -r _st_now 2>/dev/null < "$STAMP"; _st_now=${_st_now%$'\r'}
# ls -1tp marks directories with a trailing slash, so a stray FILE in versions/ cannot take one of the three slots; an empty
# list (ls failed) prunes nothing.
# shellcheck disable=SC2010  # the names are x.y.z directories this hook created; they are only compared, never used as a path from ls
_keep=$(ls -1tp "$DATA/versions" 2>/dev/null | grep '/$' | head -n 3)
if [ -n "$_keep" ]; then
  find "$DATA/versions" -mindepth 1 -maxdepth 1 -type d -mtime +7 ! -name "$VER" ! -name "${_st:-.}" ! -name "${_st_now:-.}" -print 2>/dev/null |
    while IFS= read -r _d; do
      case "
$_keep
" in *"
${_d##*/}/
"*) ;; *) rm -rf "$_d" 2>/dev/null ;; esac
    done
fi
msg_ok="[clavity-ls] fetched $ASSET -> $VERBIN. If the clavity-ls MCP server failed to start in this session, run /mcp and reconnect it."
msg_unverified="[clavity-ls] fetched $ASSET -> $VERBIN, installed UNVERIFIED: the release publishes no .sha256 asset to check it against. If the clavity-ls MCP server failed to start in this session, run /mcp and reconnect it."
# The launcher step is for an entry that exists: not when another run owns it and it may not exist yet (rc 4), and not when it could not be made (rc 1).
[ "$_arc" -eq 4 ] || [ "$_arc" -eq 1 ] || { _launcher_collect=1; _launcher; _launcher_collect=; }
if [ "$_unverified" -eq 1 ]; then _say "$msg_unverified${_lnote:+ $_lnote}${_fail_note:+ $_fail_note}"; else _say "$msg_ok${_lnote:+ $_lnote}${_fail_note:+ $_fail_note}"; fi
exit 0
