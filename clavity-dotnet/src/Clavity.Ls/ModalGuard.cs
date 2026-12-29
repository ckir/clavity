// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



namespace Clavity.Ls;

/// <summary>Why an idle-wait gave up: <see cref="Stall"/> (no step progress within the stall window) vs
/// <see cref="AbsoluteMax"/> (agy kept progressing but exceeded the absolute budget). The wire value carried in
/// the possible_modal `limit` field.</summary>
public static class IdleLimit
{
    public const string Stall = "stall";
    public const string AbsoluteMax = "absolute_max";

    /// <summary>The peer's assistant step was visibly still being generated (so the wait kept going past the stall window)
    /// but it outlived the dedicated generation cap. Its own label so the operator is sent to the right knob.</summary>
    public const string GenerationCap = "generation_cap";
}

/// <summary>What a bounded LS wait timing out tells Claude. The shipped guard does NO inspection — clavity does
/// not bake a desktop/browser automation probe into the binary (spec scope §6); it SURFACES the signal and Claude
/// inspects the agy tab at runtime (e.g. via flaui-mcp). <see cref="Limit"/> distinguishes a stall from the
/// absolute-max backstop.</summary>
public sealed record ModalGuardReport(string Operation, TimeSpan Elapsed, string Hint, string Limit);

/// <summary>What a stall report needs beyond the total elapsed time (issue 166).</summary>
/// <param name="Window">The configured stall window.</param>
/// <param name="LastWait">How long the last wait really lasted.</param>
/// <param name="ServerEndedWait">The server ended that wait with its own inactivity timeout, before the window was over: a longer
/// window would not have helped.</param>
/// <param name="LastStepIsFinishedTool">agy's last step already finished and is not a reply, so agy may simply not have shown its
/// next one yet. Null when agy's steps could not be read after the wait: then nothing is known about progress.</param>
public readonly record struct StallContext(TimeSpan Window, TimeSpan LastWait, bool ServerEndedWait, bool? LastStepIsFinishedTool);

/// <summary>Invoked when a bounded LS wait times out (a possible terminal-modal hang, or the absolute-max
/// backstop). A seam: the real inspection is deferred to Claude's runtime, so the shipped impl only produces a
/// hint keyed to <paramref name="limit"/> (<see cref="IdleLimit"/>).</summary>
public interface IModalGuard
{
    ModalGuardReport OnLsTimeout(string operation, TimeSpan elapsed, string limit, StallContext? stall = null);
}

/// <summary>Default guard: produces a hint telling Claude what happened + which knob to turn; performs NO
/// inspection itself.</summary>
public sealed class SurfacingModalGuard : IModalGuard
{
    public ModalGuardReport OnLsTimeout(string operation, TimeSpan elapsed, string limit, StallContext? stall = null)
    {
        var hint = limit == IdleLimit.GenerationCap
            ? $"agy's reply step was still marked as being generated on '{operation}' (status 8, kept alive past the stall window) " +
              $"but it outlived the generation cap ({elapsed} total). Most likely a very long single reply, but a step stuck in " +
              "that state (a blocked consent or auth prompt, a dropped stream) looks exactly the same, so do not assume either: " +
              "check agy_status and agy_look and the agy tab, and for a discipline ask read the peerFile this reply names. Raise " +
              "CLAVITY_AGY_GENERATION_CAP_SECONDS for legitimately long replies (0 disables the extension)."
            : limit == IdleLimit.AbsoluteMax && stall is { LastStepIsFinishedTool: true }
            ? $"the absolute wait budget ran out on '{operation}' ({elapsed} total) while agy's last step was a finished one that is " +
              "not a reply. agy may still be working out its next step, or be stuck (a consent, auth or quota prompt): check " +
              "agy_status, agy_look and the agy tab, and read the peerFile if this reply names one. Raise " +
              "CLAVITY_AGY_IDLE_MAX_SECONDS (0 disables the cap) for long reviews. Do NOT silently retry."
            : limit == IdleLimit.AbsoluteMax
            ? $"agy was still making progress on '{operation}' but exceeded the absolute wait budget ({elapsed} total). " +
              "This is NOT a hang — raise CLAVITY_AGY_IDLE_MAX_SECONDS (or set it to 0 to disable " +
              "the cap) for long reviews, or investigate a runaway if agy never stops producing steps."
            : StallHint(operation, elapsed, stall);
        return new ModalGuardReport(operation, elapsed, hint, limit);
    }

    private static string StallHint(string operation, TimeSpan elapsed, StallContext? stall)
    {
        const string modal = "stuck on a terminal modal (auth-refresh / quota / consent)";
        const string background = "holding a background task that never exited";
        // Every figure is labelled, and all use one format: a bare total here read as the limit (issue 166).
        var when = stall is { } c
            ? $"for the last {Seconds(c.LastWait)} s (stall window {Seconds(c.Window)} s; {Seconds(elapsed)} s since the ask was sent)"
            : $"within the stall window ({Seconds(elapsed)} s since the ask was sent)";
        var what = stall switch
        {
            { LastStepIsFinishedTool: null } =>
                $"agy's steps could not be read after waiting on '{operation}' {when}, so it is NOT known whether agy progressed " +
                $"or finished. The channel may have dropped, OR agy may be {modal}.",
            { LastStepIsFinishedTool: true } =>
                $"no new agy step on '{operation}' {when}. agy's last step already finished and is not a reply: agy may be between " +
                $"two steps and still working (its next step not visible yet), OR running an earlier step in parallel, OR {modal}, " +
                $"OR {background} - the step-count signal cannot distinguish them.",
            _ =>
                $"no agy step progress on '{operation}' {when}. agy may be {modal}, OR running a single long step (a big compile / " +
                $"test / subagent that emits no intermediate step), OR {background} (a finished turn would have been delivered, so " +
                "here agy's last step is not a completed reply) - the step-count signal cannot distinguish them.",
        };
        var knob = stall is { LastStepIsFinishedTool: null } ? ""   // nothing was measured, so no setting can be advised
            : stall is { LastStepIsFinishedTool: true }
            ? "agy_ask waits up to CLAVITY_AGY_GENERATION_CAP_SECONDS for the step after a finished one (0 = no extra wait, and none " +
              "after a quota stop); raise that if agy regularly needs longer. "
            : stall is { ServerEndedWait: true }
            ? "agy's server ended this wait with its own inactivity timeout, so raising CLAVITY_AGY_IDLE_STALL_SECONDS would not help. "
            : "If your workload regularly pauses this long, raise CLAVITY_AGY_IDLE_STALL_SECONDS. ";
        return $"{what} Check agy_status, and read the peerFile if this reply names one: agy may still finish. Inspect agy (agy_look " +
               "for its last step; e.g. flaui-mcp for the tab - but confirm the tab is THIS workspace's agy). " +
               $"{knob}Do NOT silently retry.";
    }

    /// <summary>Invariant culture: the hint is read by an agent, and a comma decimal would look like a thousands separator.</summary>
    private static string Seconds(TimeSpan t) =>
        t.TotalSeconds.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
