// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using System.Diagnostics;
using System.Text;
using Clavity.Ls.Proto;

namespace Clavity.Ls;

/// <summary>ROADMAP section 74, C-capture: the server writes the FULL text of every assistant step of an ask's delta to
/// a file, so a reply the [13b] checks flag - or an Answer cut at 16 000 characters - can be read whole without a
/// re-ask. Every failure is RETURNED, never thrown: a capture must never fail the ask (spec panel R1, CA1).</summary>
public static class ReplyCapture
{
    /// <summary>Largest capture, in characters. Over it the head and the tail are kept - the verdict sits at the end.</summary>
    public const int MaxChars = 1024 * 1024;
    public const int HeadChars = 768 * 1024;
    public const int TailChars = 128 * 1024;

    /// <summary>Files kept per directory - a COUNT, not an age: a long session would defeat an age rule (D-prune).</summary>
    public const int Keep = 50;

    public static (string? Path, string? Error) Write(string dir, string cascadeId, int firstStepIndex, IReadOnlyList<CascadeStep> delta,
        Action<string>? notPruned = null)
    {
        try
        {
            if (!IsSafeName(cascadeId)) return (null, $"cascade id '{Clip(cascadeId)}' is not safe in a file name");
            var text = Render(firstStepIndex, delta);
            Directory.CreateDirectory(dir);
            var path = System.IO.Path.Combine(dir, $"{cascadeId}-{firstStepIndex}.md");
            File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return (path, null);
        }
        catch (Exception ex)
        {
            return (null, OneLine(ex));
        }
        finally
        {
            if (Prune(dir, Keep) is { } reason) notPruned?.Invoke(reason);   // after every write ATTEMPT (D-prune)
        }
    }

    /// <summary>Each assistant step with text, preceded by <c>----- agy step &lt;index&gt; -----</c>, where index is the
    /// step's position in the trajectory (<paramref name="firstStepIndex"/> + its position in the delta).</summary>
    public static string Render(int firstStepIndex, IReadOnlyList<CascadeStep> delta)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < delta.Count; i++)
        {
            if (delta[i].Kind != StepKind.AssistantKind) continue;
            var t = delta[i].AssistantOutput?.Text;
            if (string.IsNullOrEmpty(t)) continue;
            sb.Append("----- agy step ").Append(firstStepIndex + i).Append(" -----\n").Append(t);
            if (!t.EndsWith('\n')) sb.Append('\n');
        }
        var all = sb.ToString();
        if (all.Length <= MaxChars) return all;
        var head = TextCut.Prefix(all, HeadChars);
        var tailStart = TextCut.SuffixStart(all, all.Length - TailChars);
        var omitted = tailStart - head.Length;
        return string.Concat(head, $"\n----- cut: {omitted} characters omitted -----\n", all.AsSpan(tailStart));
    }

    /// <summary>How long git may take to list the tracked files. It runs only when there is something to delete.</summary>
    public static readonly TimeSpan GitTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Delete all but the newest <paramref name="keep"/> <c>*.md</c> files that git does NOT track (issue 166: a user
    /// may commit replies with <c>git add -f</c>, and deleting those is data loss the consult guard then blames on the peer).
    /// Tracked files are never deleted and do not count toward <paramref name="keep"/>. Best-effort: never throws. Returns
    /// null, or the reason why surplus files are still there.</summary>
    public static string? Prune(string dir, int keep, Func<ProcessStartInfo, TimeSpan, CommandResult>? run = null)
    {
        try
        {
            if (!Directory.Exists(dir)) return null;
            var files = new DirectoryInfo(dir).GetFiles("*.md");
            if (files.Length <= keep) return null;   // nothing can be surplus, so git is not asked
            var (tracked, refusal) = TrackedNames(dir, run ?? BoundedProcess.Run);
            if (tracked is null) return NotPruned(dir, refusal!);
            var surplus = files
                .Where(f => !tracked.Contains(f.Name.Normalize()))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .ThenByDescending(f => f.Name, StringComparer.Ordinal)
                .Skip(keep);
            var failed = 0;
            Exception? last = null;
            foreach (var f in surplus)
            {
                try { f.Delete(); } catch (Exception ex) { failed++; last = ex; /* best-effort */ }
            }
            return last is null ? null : NotPruned(dir, $"{failed} surplus files could not be deleted: {OneLine(last)}");
        }
        catch (Exception ex)
        {
            return NotPruned(dir, OneLine(ex));   // best-effort: pruning never fails the ask
        }
    }

    /// <summary>Names the folder: two are pruned, and the reader has to know which one keeps growing.</summary>
    private static string NotPruned(string dir, string why) => Clip($"not pruned: {dir}: {why}", 600);

    /// <summary>The names git tracks in <paramref name="dir"/>, or null with the reason when that cannot be known. Whether the
    /// folder is inside a repository is decided by looking for a <c>.git</c>, never by git's answer: exit code 128 means both
    /// "no repository" and "repository refused" (dubious ownership), and git says "not a git repository" for a broken
    /// <c>.git</c> file too. Outside a repository git is not started. A repository that has no <c>.git</c> above the folder
    /// (a bare one used with --work-tree) is not recognised.</summary>
    private static (HashSet<string>? Names, string? Refusal) TrackedNames(
        string dir, Func<ProcessStartInfo, TimeSpan, CommandResult> run)
    {
        if (!HasGitAncestor(new DirectoryInfo(System.IO.Path.GetFullPath(dir)), 0)) return ([], null);
        string failure;
        try
        {
            var r = run(GitListCommand(dir), GitTimeout);
            if (r is { ExitCode: 0, TimedOut: false, StdOutComplete: true })
                // Last path segment, case-insensitive, normalized: a wrong match only keeps a file, a missed one deletes a
                // committed file. A core.worktree setting can make git print a path instead of a bare name.
                return (r.StdOut.Split('\0', StringSplitOptions.RemoveEmptyEntries)
                    .Select(n => n[(n.LastIndexOf('/') + 1)..].Normalize()).ToHashSet(StringComparer.OrdinalIgnoreCase), null);
            failure = r.TimedOut ? "git timed out"
                : !r.StdOutComplete ? "git's output was cut short"
                : $"git exited {r.ExitCode}: {r.StdErr.Trim().ReplaceLineEndings(" ")}";
        }
        catch (Exception ex)
        {
            failure = OneLine(ex);   // git is not installed or cannot be started
        }
        return (null, "tracked files unknown: " + failure);
    }

    /// <summary><c>git ls-files -z</c> in <paramref name="dir"/>. Inherited <c>GIT_*</c> variables are removed: with GIT_DIR set git
    /// lists paths from the repository root and still exits 0, so no name would match. fsmonitor is off because its daemon can
    /// hold stdout open.</summary>
    public static ProcessStartInfo GitListCommand(string dir)
    {
        var psi = new ProcessStartInfo("git") { StandardOutputEncoding = Encoding.UTF8 };
        foreach (var a in new[] { "-c", "core.fsmonitor=false", "-C", dir, "ls-files", "-z" }) psi.ArgumentList.Add(a);
        foreach (var k in psi.Environment.Keys.Where(k => k.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)).ToList())
            psi.Environment.Remove(k);
        return psi;
    }

    /// <summary>Whether the folder or any parent holds a <c>.git</c>, also behind each symlink on the way: git follows them.</summary>
    private static bool HasGitAncestor(DirectoryInfo dir, int links)
    {
        if (links > 40) return true;   // a link cycle: assume a repository, so nothing is deleted
        for (var d = dir; d is not null; d = d.Parent)
        {
            var git = System.IO.Path.Combine(d.FullName, ".git");
            if (Directory.Exists(git) || File.Exists(git)) return true;   // a FILE in a worktree or submodule
            if (d.LinkTarget is not null && d.ResolveLinkTarget(returnFinalTarget: false) is DirectoryInfo target
                && HasGitAncestor(target, links + 1)) return true;
        }
        return false;
    }

    /// <summary>A cascade id becomes part of a file name, so only ASCII letters, digits and '-' are accepted.</summary>
    public static bool IsSafeName(string s) => s.Length is > 0 and <= 100 && s.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    public static string OneLine(Exception ex) => Clip($"{ex.GetType().Name}: {ex.Message}".ReplaceLineEndings(" "));

    public static string Clip(string s, int max = 200) => TextCut.Prefix(s, max);
}
