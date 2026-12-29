// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Clavity.Ls;
using Clavity.Ls.Proto;
using Xunit;

namespace Clavity.Ls.Tests;

public class ReplyCaptureTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rc-" + Guid.NewGuid().ToString("N"));
    public void Dispose()
    {
        if (!Directory.Exists(_dir)) return;
        // git writes its object files read-only, and Windows refuses to delete those.
        foreach (var f in new DirectoryInfo(_dir).GetFiles("*", SearchOption.AllDirectories)) f.Attributes = FileAttributes.Normal;
        Directory.Delete(_dir, recursive: true);
    }

    private static CascadeStep User(string t) => new() { Kind = 14, UserInput = new CascadeUserInput { Text = t } };
    private static CascadeStep Asst(string t) => new() { Kind = 15, AssistantOutput = new CascadeAssistantOutput { Text = t } };
    private static CascadeStep Tool() => new() { Kind = 5 };

    [Fact]
    public void Writes_every_assistant_step_with_its_trajectory_index()
    {
        var (path, error) = ReplyCapture.Write(_dir, "abc-123", 40, new[] { User("q"), Asst("report"), Tool(), Asst("Noted.") });
        Assert.Null(error);
        Assert.Equal(Path.Combine(_dir, "abc-123-40.md"), path);
        Assert.Equal("----- agy step 41 -----\nreport\n----- agy step 43 -----\nNoted.\n", File.ReadAllText(path!));
    }

    [Fact]
    public void Over_the_cap_keeps_head_and_tail_and_says_how_much_was_cut()
    {
        var big = new string('h', ReplyCapture.MaxChars) + "THE-VERDICT";
        var text = ReplyCapture.Render(0, new[] { Asst(big) });
        Assert.StartsWith("----- agy step 0 -----\nhhh", text);
        Assert.EndsWith("THE-VERDICT\n", text);
        var all = "----- agy step 0 -----\n".Length + big.Length + 1;
        Assert.Contains($"\n----- cut: {all - ReplyCapture.HeadChars - ReplyCapture.TailChars} characters omitted -----\n", text);
        Assert.True(text.Length < ReplyCapture.MaxChars);
    }

    [Fact]
    public void A_failed_write_is_returned_never_thrown()
    {
        Directory.CreateDirectory(_dir);
        var blocker = Path.Combine(_dir, "a-file");
        File.WriteAllText(blocker, "x");
        var (path, error) = ReplyCapture.Write(blocker, "abc", 1, new[] { Asst("r") });   // a FILE where the dir should be
        Assert.Null(path);
        Assert.False(string.IsNullOrWhiteSpace(error));
        Assert.DoesNotContain('\n', error!);
    }

    [Fact]
    public void An_unsafe_cascade_id_is_refused()
    {
        var (path, error) = ReplyCapture.Write(_dir, "..\\evil", 1, new[] { Asst("r") });
        Assert.Null(path);
        Assert.Contains("not safe", error);
    }

    [Fact]
    public void Prune_keeps_the_newest_N_md_files_only()
    {
        Directory.CreateDirectory(_dir);
        var t0 = DateTime.UtcNow.AddHours(-1);
        for (var i = 0; i < 5; i++)
        {
            var f = Path.Combine(_dir, $"f{i}.md");
            File.WriteAllText(f, "x");
            File.SetLastWriteTimeUtc(f, t0.AddMinutes(i));
        }
        File.WriteAllText(Path.Combine(_dir, "keep.txt"), "not a capture");
        ReplyCapture.Prune(_dir, 2);
        Assert.Equal(new[] { "f3.md", "f4.md", "keep.txt" },
                     Directory.GetFiles(_dir).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray());
    }

    // ---- issue 166: files git tracks are never pruned ----

    private static void Git(string dir, params string[] args)
    {
        var psi = ReplyCapture.GitListCommand(dir);   // same scrubbed environment as the code under test
        psi.ArgumentList.Clear();
        foreach (var a in new[] { "-C", dir }.Concat(args)) psi.ArgumentList.Add(a);
        var r = BoundedProcess.Run(psi, TimeSpan.FromSeconds(30));
        Assert.True(r.ExitCode == 0, $"git {string.Join(' ', args)}: {r.StdErr}");
    }

    /// <summary>Files named prefix0..prefixN-1, each one minute newer than the one before.</summary>
    private void Md(string dir, string prefix, int count, DateTime from)
    {
        Directory.CreateDirectory(dir);
        for (var i = 0; i < count; i++)
        {
            var f = Path.Combine(dir, $"{prefix}{i}.md");
            File.WriteAllText(f, "x");
            File.SetLastWriteTimeUtc(f, from.AddMinutes(i));
        }
    }

    private static string[] Names(string dir) =>
        Directory.GetFiles(dir).Select(f => Path.GetFileName(f)!).OrderBy(n => n, StringComparer.Ordinal).ToArray();

    [Fact]
    public void Prune_never_deletes_a_tracked_file_and_does_not_count_it_toward_the_limit()
    {
        // The tracked files are the OLDEST, so the old rule deleted exactly these; and there are more of them than the limit,
        // so a rule that counted them would keep no untracked file at all. The replies sit below the repository root.
        var sub = Path.Combine(_dir, ".clavity", "scratch", "agy-replies");
        var old = DateTime.UtcNow.AddDays(-2);
        Md(sub, "tracked", 3, old);
        File.WriteAllText(Path.Combine(sub, "caf\u00e9.md"), "x");
        File.SetLastWriteTimeUtc(Path.Combine(sub, "caf\u00e9.md"), old);
        Git(_dir, "init", "-q");
        Git(_dir, "add", "-f", ".");
        Md(sub, "new", 4, DateTime.UtcNow.AddHours(-1));

        Assert.Null(ReplyCapture.Prune(sub, 2));

        Assert.Equal(new[] { "caf\u00e9.md", "new2.md", "new3.md", "tracked0.md", "tracked1.md", "tracked2.md" }, Names(sub));
    }

    [Fact]
    public void Prune_deletes_nothing_and_says_why_when_the_repository_cannot_be_read()
    {
        // A worktree-style .git FILE pointing nowhere: git exits 128 and says "not a git repository", as for no repository at all.
        Md(_dir, "f", 4, DateTime.UtcNow.AddHours(-1));
        File.WriteAllText(Path.Combine(_dir, ".git"), "gitdir: " + Path.Combine(_dir, "gone"));

        var reason = ReplyCapture.Prune(_dir, 2);

        Assert.StartsWith($"not fully pruned: {_dir}: tracked files unknown: git exited 128", reason);
        Assert.Equal(4, Directory.GetFiles(_dir, "*.md").Length);
    }

    public static TheoryData<string, Func<ProcessStartInfo, TimeSpan, CommandResult>> NoAnswer => new()
    {
        { "git missing", (_, _) => throw new System.ComponentModel.Win32Exception(2) },
        { "timeout", (_, _) => new CommandResult(-1, "", "", true) },
        { "output cut short on exit 0", (_, _) => new CommandResult(0, "", "", false, StdOutComplete: false) },
        { "refused", (_, _) => new CommandResult(128, "", "fatal: detected dubious ownership", false) },
    };

    [Theory]
    [MemberData(nameof(NoAnswer))]
    public void Without_an_answer_from_git_Prune_deletes_only_outside_a_repository(
        string _, Func<ProcessStartInfo, TimeSpan, CommandResult> run)
    {
        var inRepo = Path.Combine(_dir, "repo", "replies");
        var outside = Path.Combine(_dir, "plain");
        Md(inRepo, "f", 4, DateTime.UtcNow.AddHours(-1));
        Md(outside, "f", 4, DateTime.UtcNow.AddHours(-1));
        Directory.CreateDirectory(Path.Combine(_dir, "repo", ".git"));

        Assert.NotNull(ReplyCapture.Prune(inRepo, 2, run));
        Assert.Null(ReplyCapture.Prune(outside, 2, (_, _) => throw new InvalidOperationException("git was started")));

        Assert.Equal(4, Directory.GetFiles(inRepo).Length);
        Assert.Equal(new[] { "f2.md", "f3.md" }, Names(outside));
    }

    [Fact]
    public void A_folder_reached_through_a_symlink_into_a_repository_counts_as_inside_it()
    {
        if (OperatingSystem.IsWindows()) return;   // creating a symlink there needs a privilege the CI user may lack
        var real = Path.Combine(_dir, "mono", "pkg", "replies");
        Md(real, "f", 4, DateTime.UtcNow.AddHours(-1));
        Directory.CreateDirectory(Path.Combine(_dir, "mono", ".git"));
        Directory.CreateSymbolicLink(Path.Combine(_dir, "work"), Path.Combine(_dir, "mono", "pkg"));   // a PARENT is the link

        Assert.NotNull(ReplyCapture.Prune(Path.Combine(_dir, "work", "replies"), 2, (_, _) => new CommandResult(-1, "", "", true)));

        Assert.Equal(4, Directory.GetFiles(real).Length);
    }

    [Fact]
    public void Git_is_asked_about_the_folder_the_files_were_listed_from()
    {
        if (OperatingSystem.IsWindows()) return;   // creating a symlink there needs a privilege the CI user may lack
        // .NET drops "link/.." from a path as text; git would follow the link first and list another folder.
        var replies = Path.Combine(_dir, "a", "replies");
        Md(replies, "f", 4, DateTime.UtcNow.AddHours(-1));
        Directory.CreateDirectory(Path.Combine(_dir, "a", ".git"));
        Directory.CreateDirectory(Path.Combine(_dir, "b", "sub"));
        Directory.CreateSymbolicLink(Path.Combine(_dir, "a", "link"), Path.Combine(_dir, "b", "sub"));
        string[] asked = [];

        ReplyCapture.Prune(_dir + "/a/link/../replies", 2, (psi, _) => { asked = psi.ArgumentList.ToArray(); return new(0, "", "", false); });

        Assert.Contains(asked, a => a.EndsWith("/a/replies") && !a.Contains(".."));
    }

    [Theory]
    [InlineData("agy-replies")]
    [InlineData("scratch")]
    [InlineData(".clavity")]
    public void A_link_inside_the_workspace_never_leads_the_pruning_to_other_files(string linked)
    {
        if (OperatingSystem.IsWindows()) return;   // creating a symlink there needs a privilege the CI user may lack
        var notes = Path.Combine(_dir, "notes");
        var ws = Path.Combine(_dir, "ws");
        var replies = Path.Combine(ws, ".clavity", "scratch", "agy-replies");
        var link = replies[..(replies.IndexOf(linked, StringComparison.Ordinal) + linked.Length)];
        var target = notes + replies[link.Length..];
        Md(target, "n", ReplyCapture.Keep + 3, DateTime.UtcNow.AddHours(-1));
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        Directory.CreateSymbolicLink(link, notes);

        var reason = PeerReplyFile.PruneFolder(Path.Combine(ws, ".clavity", "scratch", "agy-replies", "c-1.md"));

        Assert.Contains("is a symbolic link", reason);
        var (path, _, status) = PeerReplyFile.Prepare(ws, "c", 1);   // nor is the peer asked to write there; no shield is read first
        Assert.Null(path);
        Assert.Contains("is a symbolic link", status);
        Assert.Equal(ReplyCapture.Keep + 3, Directory.GetFiles(target, "*.md").Length);
    }

    [Fact]
    public void A_shield_that_is_a_link_does_not_count_because_git_does_not_follow_it()
    {
        if (OperatingSystem.IsWindows()) return;   // creating a symlink there needs a privilege the CI user may lack
        Directory.CreateDirectory(Path.Combine(_dir, ".clavity"));
        File.WriteAllText(Path.Combine(_dir, "template"), "*\n");
        File.CreateSymbolicLink(Path.Combine(_dir, ".clavity", ".gitignore"), Path.Combine(_dir, "template"));

        var (path, _, status) = PeerReplyFile.Prepare(_dir, "c", 1);

        Assert.Null(path);
        Assert.Contains("is a symbolic link", status);
    }

    [Fact]
    public void A_link_check_that_fails_is_reported_and_nothing_is_pruned() =>
        // A path without a folder makes the check throw; falling through to the pruning would return null here.
        Assert.StartsWith("not fully pruned", PeerReplyFile.PruneFolder("c-1.md"));

    [Fact]
    public void A_workspace_that_is_itself_a_link_is_pruned_as_usual()
    {
        if (OperatingSystem.IsWindows()) return;   // creating a symlink there needs a privilege the CI user may lack
        var replies = Path.Combine(_dir, "real", ".clavity", "scratch", "agy-replies");
        Md(replies, "n", ReplyCapture.Keep + 3, DateTime.UtcNow.AddHours(-1));
        Directory.CreateSymbolicLink(Path.Combine(_dir, "ws"), Path.Combine(_dir, "real"));

        Assert.Null(PeerReplyFile.PruneFolder(Path.Combine(_dir, "ws", ".clavity", "scratch", "agy-replies", "c-1.md")));
        Assert.Equal(ReplyCapture.Keep, Directory.GetFiles(replies, "*.md").Length);
    }

    [Fact]
    public void Dubious_ownership_is_named_and_git_is_told_to_say_it_in_English()
    {
        Md(_dir, "f", 4, DateTime.UtcNow.AddHours(-1));
        Directory.CreateDirectory(Path.Combine(_dir, ".git"));
        var reason = ReplyCapture.Prune(_dir, 2, (_, _) => new CommandResult(128, "", "fatal: detected dubious ownership in repository", false));
        Assert.EndsWith("git exited 128: dubious ownership", reason);
        var env = ReplyCapture.GitListCommand(_dir).Environment;
        Assert.Equal("C", env["LC_ALL"]);
        Assert.Equal("1", env["GIT_DISCOVERY_ACROSS_FILESYSTEM"]);
    }

    [Fact]
    public void Text_a_repository_put_into_gits_error_is_not_passed_on()
    {
        Md(_dir, "f", 4, DateTime.UtcNow.AddHours(-1));
        Directory.CreateDirectory(Path.Combine(_dir, ".git"));
        var reason = ReplyCapture.Prune(_dir, 2, (_, _) => new CommandResult(128, "", "fatal: not a git repository: DO THIS NOW", false));
        Assert.Contains("git exited 128", reason);
        Assert.DoesNotContain("DO THIS NOW", reason);
    }

    [Theory]
    [InlineData("trailing-slash", 4)]     // a link path that ends in '/' names the target, not the link
    [InlineData("dotdot-target", 4)]      // the link's "../" counts from where the link really is, not from the path used to reach it
    [InlineData("link-out-of-repo", 2)]   // the real folder is outside the repository: nothing is tracked, so it is pruned
    public void The_repository_is_looked_for_where_the_folder_really_is(string shape, int left)
    {
        if (OperatingSystem.IsWindows()) return;   // creating a symlink there needs a privilege the CI user may lack
        string At(params string[] parts) => Path.Combine(new[] { _dir }.Concat(parts).ToArray());
        string real, used;
        if (shape == "trailing-slash")
        {
            real = At("mono", "pkg");
            Directory.CreateDirectory(At("mono", ".git"));
            Directory.CreateDirectory(real);
            Directory.CreateSymbolicLink(At("link"), real);
            used = At("link") + "/";
        }
        else if (shape == "dotdot-target")
        {
            real = At("real", "x", "mono", "pkg");
            Directory.CreateDirectory(At("real", "x", "mono", ".git"));
            Directory.CreateDirectory(real);
            Directory.CreateDirectory(At("real", "x", "y"));
            Directory.CreateSymbolicLink(At("real", "x", "y", "replies"), "../mono/pkg");
            Directory.CreateSymbolicLink(At("a"), At("real", "x", "y"));
            used = At("a", "replies");
        }
        else
        {
            real = At("outside");
            Directory.CreateDirectory(At("repo", ".git"));
            Directory.CreateDirectory(real);
            Directory.CreateSymbolicLink(At("repo", "replies"), real);
            used = At("repo", "replies");
        }
        Md(real, "f", 4, DateTime.UtcNow.AddHours(-1));

        // git fails, as it does for a refused repository and for a folder outside one.
        var reason = ReplyCapture.Prune(used, 2, (_, _) => new CommandResult(128, "", "fatal", false));

        Assert.Equal(left, Directory.GetFiles(real, "*.md").Length);
        Assert.Equal(left == 2, reason is null);
    }

    [Fact]
    public void Prune_says_so_when_surplus_files_could_not_be_deleted()
    {
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess) return;   // mode bits do not stop root
        var locked = Path.Combine(_dir, "locked");
        Md(locked, "f", 4, DateTime.UtcNow.AddHours(-1));
        File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try { Assert.Contains("2 of 2 surplus files could not be deleted", ReplyCapture.Prune(locked, 2)); }
        finally { File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
    }

    [Fact]
    public void A_tracked_file_git_lists_with_a_path_is_still_recognised()
    {
        // MEASURED by the peer: with core.worktree set to a subfolder, git exits 0 and prints "sub/f0.md" for f0.md.
        Md(_dir, "f", 4, DateTime.UtcNow.AddHours(-1));
        Directory.CreateDirectory(Path.Combine(_dir, ".git"));
        Assert.Null(ReplyCapture.Prune(_dir, 2, (_, _) => new CommandResult(0, "sub/f0.md\0", "", false)));
        Assert.Equal(new[] { "f0.md", "f2.md", "f3.md" }, Names(_dir));
    }

    [Fact]
    public void Write_passes_on_why_the_folder_was_not_pruned()
    {
        Md(_dir, "f", ReplyCapture.Keep + 1, DateTime.UtcNow.AddHours(-1));
        File.WriteAllText(Path.Combine(_dir, ".git"), "gitdir: " + Path.Combine(_dir, "gone"));
        string? reason = null;
        var (path, error) = ReplyCapture.Write(_dir, "abc", 1, new[] { Asst("r") }, r => reason = r);
        Assert.Null(error);   // the capture itself succeeded
        Assert.True(File.Exists(path));
        Assert.StartsWith("not fully pruned", reason);
    }

    [Fact]
    public void Prune_does_not_start_git_when_nothing_can_be_surplus()
    {
        Md(_dir, "f", 2, DateTime.UtcNow.AddHours(-1));
        Assert.Null(ReplyCapture.Prune(_dir, 2, (_, _) => throw new InvalidOperationException("git was started")));
        Directory.CreateDirectory(Path.Combine(_dir, ".git"));
        Assert.Null(ReplyCapture.Prune(_dir, 2, (_, _) => throw new InvalidOperationException("git was started")));
    }

    [Fact]
    public void The_git_command_carries_no_inherited_GIT_variable()
    {
        const string name = "GIT_CLAVITY_TEST_PROBE";   // names git ignores, so tests running in parallel are not affected
        const string config = "GIT_CONFIG_CLAVITY_TEST_PROBE";
        Environment.SetEnvironmentVariable(name, "1");
        Environment.SetEnvironmentVariable(config, "1");   // GIT_CONFIG_* stays: a container may set safe.directory that way
        try
        {
            Assert.Contains(config, ReplyCapture.GitListCommand(".").Environment.Keys);
            Assert.Equal(new[] { "GIT_DISCOVERY_ACROSS_FILESYSTEM" },   // the one we set ourselves
                ReplyCapture.GitListCommand(".").Environment.Keys.Where(k => k.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)
                    && !k.StartsWith("GIT_CONFIG", StringComparison.OrdinalIgnoreCase)));
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
            Environment.SetEnvironmentVariable(config, null);
        }
    }

    private static bool HasLoneSurrogate(string s)
    {
        for (var i = 0; i < s.Length; i++)
        {
            if (char.IsHighSurrogate(s[i]) && !(i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))) return true;
            if (char.IsLowSurrogate(s[i]) && !(i > 0 && char.IsHighSurrogate(s[i - 1]))) return true;
        }
        return false;
    }

    [Fact]
    public void An_emoji_straddling_the_head_cut_or_the_tail_cut_is_never_split()
    {
        // Capstone R1 BS1. Put a surrogate pair exactly across BOTH cut points: its high half is the last char the
        // head would keep, and its low half is the first char the tail would keep.
        const string emoji = "\U0001F600";
        var header = "----- agy step 0 -----\n".Length;
        var pre = new string('h', ReplyCapture.HeadChars - 1 - header);
        var mid = new string('m', 200_000);
        var text = pre + emoji + mid + emoji + new string('t', ReplyCapture.TailChars - 2);

        var rendered = ReplyCapture.Render(0, new[] { Asst(text) });

        Assert.Contains("characters omitted", rendered);
        Assert.False(HasLoneSurrogate(rendered), "the cut left half of an emoji");
        Assert.True(HasLoneSurrogate(text.Substring(0, ReplyCapture.HeadChars - header)),
                    "control: a raw cut of this very text DOES split the pair, so the row can fail");
    }

    [Fact]
    public void Clip_never_splits_a_surrogate_pair()
    {
        // Capstone R2 FA4: Clip shortens error text that ends up in the result JSON.
        var s = new string('a', 199) + "\U0001F600" + "zzz";
        var c = ReplyCapture.Clip(s, 200);
        Assert.Equal(199, c.Length);
        Assert.Equal(new string('a', 199), c);
        Assert.Equal("short", ReplyCapture.Clip("short", 200));
    }
}
