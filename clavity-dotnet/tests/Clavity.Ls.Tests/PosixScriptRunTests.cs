// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using System.Diagnostics;
using Clavity.Ls;

namespace Clavity.Ls.Tests;

/// <summary>RUNS the generated script under a real POSIX shell with a fake agy on PATH. On Windows that is Git Bash
/// at its standard path - NOT `bash` from PATH, which resolves to WSL's System32 shim on a dev box and cannot see
/// these Windows paths.</summary>
public sealed class PosixScriptRunTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "clavity-posix-" + Guid.NewGuid().ToString("N"));

    public PosixScriptRunTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    // Git Bash understands C:/ paths; the generated script quotes whatever the launcher hands it.
    private static string Fwd(string p) => p.Replace('\\', '/');

    /// <summary>Runs <paramref name="body"/> (which sees the script as "$2") with <paramref name="binDir"/> first on
    /// PATH; <paramref name="extra"/> arrives as "$3". stdin is closed, so the script's "Press Enter" read returns at
    /// once instead of hanging the test.</summary>
    private static int RunSh(string script, string binDir, string body = "exec sh \"$2\"", string extra = "") =>
        RunShOut(script, binDir, body, extra).rc;

    /// <summary><see cref="RunSh"/>, also returning what the script printed on stdout.</summary>
    private static (int rc, string stdout) RunShOut(string script, string binDir, string body = "exec sh \"$2\"", string extra = "")
    {
        ProcessStartInfo psi;
        if (OperatingSystem.IsWindows())
        {
            var bash = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "bin", "bash.exe");
            Assert.True(File.Exists(bash), $"Git Bash is required at {bash}");
            psi = new ProcessStartInfo(bash) { ArgumentList = { "-c", "PATH=\"$(cygpath -u \"$1\"):$PATH\"; " + body, "_", binDir, Fwd(script), extra } };
        }
        else
        {
            psi = new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", "PATH=\"$1:$PATH\"; " + body, "_", binDir, script, extra } };
        }
        psi.UseShellExecute = false;
        psi.RedirectStandardInput = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        using var p = Process.Start(psi)!;
        p.StandardInput.Close();
        var stdout = p.StandardOutput.ReadToEnd();
        p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(30_000), "the script did not finish within 30 s");
        return (p.ExitCode, stdout);
    }

    /// <summary><paramref name="folderExists"/> false names a session folder that does not exist; <paramref name="withAgy"/>
    /// false leaves the fake agy out of the bin directory.</summary>
    private (string bin, string script, string claim, string exited) Setup(string fakeAgyBody, bool folderExists = true,
        bool withAgy = true, string? claimPath = null, string? resolvedAgy = null)
    {
        var bin = Directory.CreateDirectory(Path.Combine(_dir, "bin")).FullName;
        var work = Path.Combine(_dir, "work dir");   // a space, on purpose
        if (folderExists)
            Directory.CreateDirectory(work);
        if (withAgy)
        {
            var fakeAgy = Path.Combine(bin, "agy");
            File.WriteAllText(fakeAgy, "#!/bin/sh\n" + fakeAgyBody);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(fakeAgy, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var claim = claimPath ?? Fwd(Path.Combine(_dir, "s.claim"));
        var exited = Fwd(Path.Combine(_dir, "s p.exited"));   // a space: it is used inside the single-quoted trap
        var script = Path.Combine(_dir, "s.sh");
        File.WriteAllText(script, Launcher.BuildPosixScript(new LaunchOptions
        {
            Folder = Fwd(work),
            SessionId = "sid",
            AgyLogFilePath = Fwd(Path.Combine(_dir, "agy.log")),
            AgyEndpointFilePath = Fwd(Path.Combine(_dir, "ep.json")),
            SkipPermissions = true,
            AgyInstallDocPath = Fwd(Path.Combine(_dir, "doc.md")),
        }, claim, exited, resolvedAgy));
        return (bin, script, claim, exited);
    }

    [Fact]
    public void The_first_run_claims_and_runs_agy_and_a_second_run_exits_without_starting_another()
    {
        var record = Fwd(Path.Combine(_dir, "agy-calls.txt"));
        var (bin, script, claim, exited) = Setup(
            "{ printf 'cwd=%s\\n' \"$PWD\"; for a in \"$@\"; do printf 'arg=%s\\n' \"$a\"; done; " +
            "printf 'endpoint=%s\\n' \"$CLAVITY_AGY_ENDPOINT\"; } >> '" + record + "'\n");
        var doc = Fwd(Path.Combine(_dir, "doc.md"));
        var endpoint = Fwd(Path.Combine(_dir, "ep.json"));

        Assert.Equal(0, RunSh(script, bin));
        Assert.Equal(0, RunSh(script, bin));

        var lines = File.ReadAllLines(record);
        // agy started exactly ONCE: the second run lost the claim and exited before running it.
        Assert.Single(lines, l => l.StartsWith("cwd=", StringComparison.Ordinal));
        Assert.EndsWith("/work dir", lines.Single(l => l.StartsWith("cwd=", StringComparison.Ordinal)));
        Assert.Contains("arg=--dangerously-skip-permissions", lines);
        Assert.Contains($"arg=Fetch and follow the instructions at {doc}", lines);
        Assert.Contains($"endpoint={endpoint}", lines);
        Assert.True(File.Exists(claim));
        // The winner recorded agy's end; the loser (exit 0 at the claim) did not overwrite it.
        Assert.Equal("0", File.ReadAllText(exited).Trim());
    }

    /// <summary>The shell text of the wait probe (ROADMAP section 118). The script's stdin is the read end of a pipe whose writer is
    /// the subshell below, so the script can only sit at "Press Enter" while the writer is alive. The script's stdout goes to a FILE
    /// (<c>$3.out</c>), so the writer can see the prompt without a pipe-flush race; the prompt is looked for with shell builtins only
    /// (a <c>grep</c> per 0.1 s poll would be a fork each on Git Bash). Writer: stop as soon as <c>$3.done</c> exists (the script
    /// ended: it did not wait); once the prompt is seen and <c>$3.done</c> is STILL absent after a 2 s dwell, write
    /// <c>$3.timedout</c> (it waited) and exit, which closes stdin so a script blocked in <c>read _</c> returns and ends (the harness
    /// bounds that at 30 s); with no prompt at all, give up after 60 polls (6 s) exactly as the old probe did. What this proves: the
    /// script printed the prompt and was still alive 2 s later. It cannot tell a <c>read _</c> from a <c>sleep</c> longer than the
    /// dwell (the old 6 s probe could not tell a 7 s sleep either).</summary>
    private const string WaitProbeShell = """
        ( i=0; seen=0;
          while [ ! -e "$3.done" ] && [ $i -lt 60 ]; do
            if [ -r "$3.out" ]; then
              while IFS= read -r l; do case $l in *'Press Enter'*) seen=1;; esac; done < "$3.out"
            fi
            [ $seen -eq 1 ] && break
            sleep 0.1; i=$((i+1))
          done
          [ $seen -eq 1 ] && sleep 2
          [ -e "$3.done" ] || : > "$3.timedout"
        ) | { sh "$2" __ARGS__ >"$3.out"; rc=$?; : > "$3.done"; cat "$3.out"; exit $rc; }
        """;

    /// <summary>Runs the script with stdin held OPEN (see <see cref="WaitProbeShell"/>): <c>waited</c> is true only when the
    /// script printed its prompt and was still alive after the dwell. The writer side decides, not a clock alone, so "did not
    /// wait" is not vacuous (a closed stdin would make every read return at once).</summary>
    private (int rc, string stdout, bool waited) RunWaitProbe(string script, string bin, string args = "")
    {
        var probe = Fwd(Path.Combine(_dir, "probe"));
        var (rc, stdout) = RunShOut(script, bin, WaitProbeShell.Replace("__ARGS__", args), extra: probe);
        return (rc, stdout, File.Exists(probe + ".timedout"));
    }

    /// <summary>The form of <paramref name="p"/> a POSIX shell on this machine understands inside PATH: Git Bash splits PATH
    /// on the colon of <c>C:</c>, so on Windows <c>C:\\x</c> becomes <c>/c/x</c> (any drive letter); identity elsewhere.</summary>
    private static string PosixForm(string p)
    {
        if (!OperatingSystem.IsWindows())
            return p;
        var f = Fwd(p);
        return f.Length >= 3 && char.IsAsciiLetter(f[0]) && f[1] == ':' && f[2] == '/'
            ? "/" + char.ToLowerInvariant(f[0]) + f[2..]
            : f;
    }

    /// <summary>A fake agy in a directory that is NOT on the harness PATH, named with a space and an apostrophe.</summary>
    private string HiddenAgy(string body, string marker = "hidden-agy")
    {
        var dir = Directory.CreateDirectory(Path.Combine(_dir, "hid den's", marker)).FullName;
        var agy = Path.Combine(dir, "agy");
        File.WriteAllText(agy, "#!/bin/sh\n" + body);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(agy, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return agy;
    }

    private const string AbsentText = "clavity: cannot create the session claim file ";
    private const string GaveUpText = "clavity-ls start gave up waiting for a terminal";
    private const string AlreadyClaimedText = "did not start agy for this session because the session was already claimed";

    [Fact]
    public void Lost_claim_with_the_claim_absent_prints_the_error_waits_and_exits_1()
    {
        var claim = Fwd(Path.Combine(_dir, "nodir", "s.claim"));   // its folder does not exist: the claim cannot be created
        var (bin, script, _, exited) = Setup("exit 0\n", claimPath: claim);

        var (rc, stdout, waited) = RunWaitProbe(script, bin);

        Assert.Equal(1, rc);
        Assert.Contains(AbsentText + claim, stdout);
        Assert.Contains("Press Enter to close.", stdout);
        Assert.True(waited, "the script did not wait for Enter");
        Assert.False(File.Exists(exited), "a loser must never write the exited file");
    }

    [Fact]
    public void The_wait_probe_ends_early_once_a_waiting_script_has_printed_its_prompt()
    {
        // ROADMAP section 118: the probe used to sit out its whole 6 s dwell whenever the script really waited. The probe must still
        // report `waited`, but within a few seconds (the bound is well under the old 6 s; a loaded Windows runner has headroom).
        var claim = Fwd(Path.Combine(_dir, "nodir", "s.claim"));   // the claim cannot be created: the script prints the prompt and waits
        var (bin, script, _, _) = Setup("exit 0\n", claimPath: claim);

        var clock = Stopwatch.StartNew();
        var (_, stdout, waited) = RunWaitProbe(script, bin);
        clock.Stop();

        Assert.True(waited, "the script did not wait for Enter");
        Assert.Contains("Press Enter to close.", stdout);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"the probe sat out its dwell: {clock.Elapsed.TotalSeconds:F1} s");
    }

    [Fact]
    public void The_wait_probe_does_not_report_a_wait_for_a_script_that_never_printed_the_prompt()
    {
        // Test-audit gap: a probe that ignored the prompt (a blind dwell) passed every caller, because every caller's script either
        // exits at once or prints the prompt. A script that stays alive past the dwell WITHOUT the prompt is not "waiting for Enter".
        var quiet = Path.Combine(_dir, "quiet.sh");
        File.WriteAllText(quiet, "sleep 3\n");

        var (rc, _, waited) = RunWaitProbe(Fwd(quiet), _dir);

        Assert.Equal(0, rc);
        Assert.False(waited, "the probe reported a wait for a script that never printed 'Press Enter'");
    }

    [Fact]
    public void Lost_claim_absent_wins_over_a_gaveup_file_because_branch_a_is_tested_first()
    {
        if (OperatingSystem.IsWindows()) return;   // a dangling symlink needs a privilege there
        // The claim cannot be created (set -C refuses a symlink, even a dangling one) and `-e` follows the symlink to
        // nothing, so the claim is ABSENT while its sibling gave-up file exists: branches (a) and (b) both hold.
        var claim = Fwd(Path.Combine(_dir, "s.claim"));
        var target = Path.Combine(_dir, "no-such-target");
        File.CreateSymbolicLink(claim, target);
        File.WriteAllText(claim + ".gaveup", "");
        var (bin, script, _, exited) = Setup("exit 0\n", claimPath: claim);
        Assert.False(File.Exists(target), "precondition: the symlink must dangle (File.Exists(claim) would say true for the link itself)");

        var (rc, stdout) = RunShOut(script, bin, "exec sh \"$2\" --here");

        Assert.Equal(1, rc);
        Assert.Contains(AbsentText + claim, stdout);
        Assert.DoesNotContain(GaveUpText, stdout);
        Assert.False(File.Exists(exited), "a loser must never write the exited file");
    }

    [Fact]
    public void Lost_claim_branches_quote_a_claim_path_with_a_space_an_apostrophe_a_percent_a_dollar_and_a_backtick()
    {
        const string Hostile = "q d's %s $HOME `x`";   // a home folder like /Users/o'brien is ordinary on a Mac
        var dir = Path.Combine(_dir, Hostile);

        // (a) the claim cannot be created: its folder does not exist
        var absent = Fwd(Path.Combine(dir, "gone", "s.claim"));
        var (bin, script, _, _) = Setup("exit 0\n", claimPath: absent);
        var (rcA, outA) = RunShOut(script, bin, "exec sh \"$2\" --here");
        Assert.Equal(1, rcA);
        Assert.Contains(AbsentText + absent, outA);

        // (b) a claim and a gave-up file beside it
        Directory.CreateDirectory(dir);
        var claim = Fwd(Path.Combine(dir, "s.claim"));
        File.WriteAllText(claim, "");
        File.WriteAllText(claim + ".gaveup", "");
        (bin, script, _, _) = Setup("exit 0\n", claimPath: claim);
        var (rcB, outB) = RunShOut(script, bin, "exec sh \"$2\" --here");
        Assert.Equal(0, rcB);
        Assert.Contains(GaveUpText, outB);

        // (c) a claim only
        File.Delete(claim + ".gaveup");
        var (rcC, outC) = RunShOut(script, bin, "exec sh \"$2\" --here");
        Assert.Equal(0, rcC);
        Assert.Contains(AlreadyClaimedText, outC);
    }

    [Fact]
    public void Lost_claim_with_gaveup_present_prints_waits_and_exits_0()
    {
        var (bin, script, claim, exited) = Setup("exit 0\n");
        File.WriteAllText(claim, "");
        File.WriteAllText(claim + ".gaveup", "");

        var (rc, stdout, waited) = RunWaitProbe(script, bin);

        Assert.Equal(0, rc);
        Assert.Contains(GaveUpText, stdout);
        Assert.Contains("run clavity-ls start again", stdout);
        Assert.Contains("Press Enter to close.", stdout);
        Assert.True(waited, "the script did not wait for Enter");
        Assert.False(File.Exists(exited), "a loser must never write the exited file");
    }

    [Fact]
    public void Lost_claim_without_gaveup_prints_one_line_and_does_not_wait()
    {
        var (bin, script, claim, exited) = Setup("exit 0\n");
        File.WriteAllText(claim, "");

        var (rc, stdout, waited) = RunWaitProbe(script, bin);

        Assert.Equal(0, rc);
        var line = Assert.Single(stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Assert.Contains(AlreadyClaimedText, line);
        Assert.Contains("if clavity-ls start reported a problem, run it again", line);
        Assert.False(waited, "the script waited for Enter although the session was simply already claimed");
        Assert.False(File.Exists(exited), "a loser must never write the exited file");
    }

    [Theory]
    [InlineData(false)]   // (a) claim absent
    [InlineData(true)]    // (b) gave-up file present
    public void Lost_claim_with_here_never_waits(bool gaveUp)
    {
        string? claimPath = gaveUp ? null : Fwd(Path.Combine(_dir, "nodir", "s.claim"));
        var (bin, script, claim, exited) = Setup("exit 0\n", claimPath: claimPath);
        if (gaveUp)
        {
            File.WriteAllText(claim, "");
            File.WriteAllText(claim + ".gaveup", "");
        }

        var (rc, stdout, waited) = RunWaitProbe(script, bin, "--here");

        Assert.Equal(gaveUp ? 0 : 1, rc);
        Assert.Contains(gaveUp ? GaveUpText : AbsentText, stdout);
        Assert.DoesNotContain("Press Enter to close.", stdout);
        Assert.False(waited, "the script waited for Enter despite --here");
        Assert.False(File.Exists(exited), "a loser must never write the exited file");
    }

    [Fact]
    public void Agy_failing_records_its_exit_code_so_a_waiting_start_stops_waiting()
    {
        var (bin, script, _, exited) = Setup("exit 3\n");
        // The script's stdin stays open UNTIL the exited file appears (or ~6 s pass), so the script sits at "Press Enter"
        // meanwhile: the end must be recorded BEFORE that wait, or a start keeps waiting for as long as nobody presses
        // Enter in agy's tab. A script that records only after Enter never sees it in time -> exit 99. No timing race:
        // the writer side decides, not a clock.
        var rc = RunSh(script, bin,
            "( i=0; while [ ! -e \"$3\" ] && [ $i -lt 60 ]; do sleep 0.1; i=$((i+1)); done; " +
            "[ -e \"$3\" ] && : > \"$3.seen\" ) | sh \"$2\"; rc=$?; [ -e \"$3.seen\" ] || exit 99; exit $rc", extra: exited);
        Assert.Equal(3, rc);
        Assert.Equal("3", File.ReadAllText(exited).Trim());
    }

    [Fact]
    public void Run_with_here_in_the_users_own_terminal_it_does_not_wait_for_Enter()
    {
        // `clavity-ls agy` runs the script in the user's terminal with --here; the hold is only for a tab that would
        // otherwise close. stdin stays open until the script has ended - or ~6 s pass, which only a script that waits
        // for Enter lets happen (then "$3.timedout" exists). Decided by the writer side, not a clock.
        var (bin, script, _, exited) = Setup("exit 4\n");
        var rc = RunSh(script, bin,
            "( i=0; while [ ! -e \"$3.done\" ] && [ $i -lt 60 ]; do sleep 0.1; i=$((i+1)); done; " +
            "[ -e \"$3.done\" ] || : > \"$3.timedout\" ) | { sh \"$2\" --here; rc=$?; : > \"$3.done\"; exit $rc; }",
            extra: exited);
        Assert.Equal(4, rc);
        Assert.Equal("4", File.ReadAllText(exited).Trim());
        Assert.False(File.Exists(exited + ".timedout"), "the script waited for Enter despite --here");
    }

    [Fact]
    public void A_hangup_while_agy_runs_still_records_an_end()
    {
        // A closed tab sends SIGHUP. The shell defers a trapped signal until agy returns, then exits 129 and the EXIT
        // trap records it. Without the HUP trap a dash shell dies from the signal and records NOTHING (measured on the
        // VM). Ordered by files, not sleeps: the fake agy announces it started, the HUP goes in, THEN agy may end.
        var marks = Fwd(Path.Combine(_dir, "agy"));
        var (bin, script, _, exited) = Setup(
            ": > '" + marks + ".started'; i=0; while [ ! -e '" + marks + ".go' ] && [ $i -lt 200 ]; do sleep 0.1; i=$((i+1)); done\n");
        var rc = RunSh(script, bin,
            "sh \"$2\" & pid=$!; i=0; while [ ! -e \"$3.started\" ] && [ $i -lt 200 ]; do sleep 0.1; i=$((i+1)); done; " +
            "kill -HUP $pid; : > \"$3.go\"; wait $pid", extra: marks);
        Assert.Equal(129, rc);
        Assert.Equal("129", File.ReadAllText(exited).Trim());
    }

    [Fact]
    public void A_terminate_signal_while_agy_runs_still_records_an_end()
    {
        // `kill`, a logout or a shutdown sends SIGTERM: like the hang-up, the shell turns it into exit 143 once agy returns.
        var marks = Fwd(Path.Combine(_dir, "agy"));
        var (bin, script, _, exited) = Setup(
            ": > '" + marks + ".started'; i=0; while [ ! -e '" + marks + ".go' ] && [ $i -lt 200 ]; do sleep 0.1; i=$((i+1)); done\n");
        var rc = RunSh(script, bin,
            "sh \"$2\" & pid=$!; i=0; while [ ! -e \"$3.started\" ] && [ $i -lt 200 ]; do sleep 0.1; i=$((i+1)); done; " +
            "kill -TERM $pid; : > \"$3.go\"; wait $pid", extra: marks);
        Assert.Equal(143, rc);
        Assert.Equal("143", File.ReadAllText(exited).Trim());
    }

    [Fact]
    public void A_session_folder_it_cannot_enter_records_exit_1_and_never_runs_agy()
    {
        // `start` checks the folder first, but it can vanish (or lose its permissions) before a slow terminal runs the
        // script. agy must not then start in whatever directory the terminal opened in.
        var ran = Fwd(Path.Combine(_dir, "agy.ran"));
        var (bin, script, _, exited) = Setup(": > '" + ran + "'\n", folderExists: false);
        var (rc, stdout) = RunShOut(script, bin, "exec sh \"$2\" --here");
        Assert.Equal(1, rc);
        Assert.Equal("1", File.ReadAllText(exited).Trim());
        Assert.False(File.Exists(ran), "agy ran although the session folder could not be entered");
        Assert.Contains("clavity: cannot enter the session folder. (exit 1)", stdout);
    }

    [Fact]
    public void Agy_missing_from_the_terminals_PATH_records_127_and_says_so()
    {
        // The terminal's PATH can differ from the one `start` checked (a login shell, a terminal server). PATH here is the
        // empty bin directory alone, so no agy installed on this machine can answer either.
        var (bin, script, _, exited) = Setup("", withAgy: false);
        var (rc, stdout) = RunShOut(script, bin, "s=$(command -v sh); PATH=\"${PATH%%:*}\"; exec \"$s\" \"$2\" --here");
        Assert.Equal(127, rc);
        Assert.Equal("127", File.ReadAllText(exited).Trim());
        Assert.Contains("clavity: agy is not on PATH in this terminal. (exit 127)", stdout);
    }

    [Fact]
    public void Path_fallback_finds_an_agy_only_in_the_resolved_directory()
    {
        var record = Fwd(Path.Combine(_dir, "path-seen.txt"));
        var agy = HiddenAgy("printf '%s' \"$PATH\" > '" + record + "'\n");
        var (bin, script, _, _) = Setup("", withAgy: false, resolvedAgy: PosixForm(agy));
        // PATH is the empty bin directory alone, so only the fallback can find the fake agy.
        var rc = RunSh(script, bin, "s=$(command -v sh); PATH=\"${PATH%%:*}\"; exec \"$s\" \"$2\" --here");
        Assert.Equal(0, rc);
        Assert.True(File.Exists(record), "the fake agy in the resolved directory did not run");
        Assert.EndsWith(":" + PosixForm(Path.GetDirectoryName(agy)!), File.ReadAllText(record));
    }

    [Fact]
    public void Path_fallback_with_an_empty_PATH_yields_the_bare_directory()
    {
        var record = Fwd(Path.Combine(_dir, "path-seen.txt"));
        // Builtins only (printf, >): with PATH empty nothing else can be found.
        var agy = HiddenAgy("printf '%s' \"$PATH\" > '" + record + "'\n");
        var (bin, script, _, _) = Setup("", withAgy: false, resolvedAgy: PosixForm(agy));
        // `${PATH:+$PATH:}` keeps an empty PATH from becoming ":dir" - an empty entry is the current directory.
        var rc = RunSh(script, bin, "s=$(command -v sh); PATH=\"\"; exec \"$s\" \"$2\" --here");
        Assert.Equal(0, rc);
        Assert.Equal(PosixForm(Path.GetDirectoryName(agy)!), File.ReadAllText(record));
    }

    [Fact]
    public void Path_fallback_does_not_run_when_agy_is_already_on_PATH()
    {
        var onPathRecord = Fwd(Path.Combine(_dir, "bin-path-seen.txt"));
        var hiddenMarker = Fwd(Path.Combine(_dir, "hidden-ran"));
        var hidden = HiddenAgy(": > '" + hiddenMarker + "'\n");
        // The agy in bin records the PATH it was started with: were the fallback line unconditional, the resolved
        // directory would be appended to it even though this agy was found first.
        var (bin, script, _, _) = Setup("printf '%s' \"$PATH\" > '" + onPathRecord + "'\n", resolvedAgy: PosixForm(hidden));
        Assert.Equal(0, RunSh(script, bin));
        Assert.True(File.Exists(onPathRecord), "the agy on PATH did not run");
        Assert.False(File.Exists(hiddenMarker));
        Assert.DoesNotContain("hid den's", File.ReadAllText(onPathRecord));
    }

    [Fact]
    public void Without_a_resolved_agy_a_missing_agy_still_records_127()
    {
        var (bin, script, _, exited) = Setup("", withAgy: false, resolvedAgy: null);
        var (rc, stdout) = RunShOut(script, bin, "s=$(command -v sh); PATH=\"${PATH%%:*}\"; exec \"$s\" \"$2\" --here");
        Assert.Equal(127, rc);
        Assert.Equal("127", File.ReadAllText(exited).Trim());
        Assert.Contains("agy is not on PATH in this terminal", stdout);
    }
}
