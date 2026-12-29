// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using Clavity.Ls;

namespace Clavity.Ls.Tests;

public class ModalGuardTests
{
    [Fact]
    public void Stall_report_names_both_a_modal_and_a_long_single_step()
    {
        var report = new SurfacingModalGuard().OnLsTimeout(
            "WaitForConversationFullyIdle", TimeSpan.FromSeconds(120), IdleLimit.Stall);

        Assert.Equal("WaitForConversationFullyIdle", report.Operation);
        Assert.Equal(TimeSpan.FromSeconds(120), report.Elapsed);
        Assert.Equal(IdleLimit.Stall, report.Limit);
        // F4: the stall hint must name BOTH failure causes, never modal-only.
        Assert.Contains("modal", report.Hint, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("long step", report.Hint, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CLAVITY_AGY_IDLE_STALL_SECONDS", report.Hint);
    }

    [Fact]
    public void Absolute_max_report_says_progressing_exceeded_budget_and_does_not_claim_a_modal()
    {
        var report = new SurfacingModalGuard().OnLsTimeout(
            "WaitForConversationFullyIdle", TimeSpan.FromSeconds(600), IdleLimit.AbsoluteMax);

        Assert.Equal(IdleLimit.AbsoluteMax, report.Limit);
        Assert.DoesNotContain("modal", report.Hint, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CLAVITY_AGY_IDLE_MAX_SECONDS", report.Hint);
    }

    // Issue 166: the elapsed total stood where the reader expects the window, so a 120 s stall after 600 s of work read as a
    // fixed 600 s limit.
    [Fact]
    public void Stall_report_states_the_window_and_the_total_as_separate_labelled_figures()
    {
        var report = new SurfacingModalGuard().OnLsTimeout("WaitForConversationFullyIdle", TimeSpan.FromSeconds(600.4),
            IdleLimit.Stall, new StallContext(TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(30), ServerEndedWait: true, LastStepIsFinishedTool: false));

        Assert.Contains("for the last 30 s (stall window 120 s; 600.4 s since the ask was sent)", report.Hint);
        // The server's own timeout was the limit here, so the hint must not send the operator to our window.
        Assert.Contains("raising CLAVITY_AGY_IDLE_STALL_SECONDS would not help", report.Hint);
        Assert.DoesNotContain("pauses this long, raise", report.Hint);
        Assert.DoesNotContain("between two steps", report.Hint);
    }

    [Fact]
    public void Stall_report_after_a_finished_tool_step_names_the_between_steps_case_and_drops_the_long_step_one()
    {
        var report = new SurfacingModalGuard().OnLsTimeout("WaitForConversationFullyIdle", TimeSpan.FromSeconds(600.4),
            IdleLimit.Stall, new StallContext(TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(120), ServerEndedWait: false, LastStepIsFinishedTool: true));

        Assert.Contains("between two steps", report.Hint);
        Assert.Contains("modal", report.Hint, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("running a single long step", report.Hint);
        Assert.Contains("peerFile", report.Hint);
        Assert.Contains("CLAVITY_AGY_GENERATION_CAP_SECONDS", report.Hint);   // the setting that bounds this wait
        Assert.DoesNotContain("CLAVITY_AGY_IDLE_STALL_SECONDS", report.Hint);
        Assert.Contains("Do NOT silently retry", report.Hint);
    }

    [Fact]
    public void Stall_report_without_readable_steps_claims_neither_a_lack_of_progress_nor_an_unfinished_reply()
    {
        var report = new SurfacingModalGuard().OnLsTimeout("WaitForConversationFullyIdle", TimeSpan.FromSeconds(120),
            IdleLimit.Stall, new StallContext(TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(120), false, LastStepIsFinishedTool: null));

        Assert.Contains("NOT known whether agy progressed or finished", report.Hint);
        Assert.DoesNotContain("no agy step progress", report.Hint);
        Assert.DoesNotContain("not a completed reply", report.Hint);
    }
}
