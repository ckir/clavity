// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using System.Text.Json.Serialization;

namespace Clavity.Ls;

/// <summary>The typed reply from agy_ask. Answer = the trailing assistant prose (null if the delta ended on a
/// non-assistant step — read Activity). Activity = the COMPLETE step record (nothing dropped), head-truncated.</summary>
public sealed record AskReply(
    string CascadeId,
    string? Answer,
    IReadOnlyList<ActivityItem> Activity,
    bool AnswerTruncated,
    bool ActivityTruncated,
    // 13b. Both default to false so every existing construction site and test is unaffected. Both are
    // DETERMINISTIC verdicts about the reply's structure - there is no statistical flag here any more.
    // There was briefly a third, heuristic flag here; it and the archive behind it were removed.
    bool TerminalTokenMissing = false,
    // The peer did not quote the artifact's last substantive line near its verdict: it never reached the
    // end, or never read the artifact at all.
    bool EchoMissing = false,
    // agy's turn ENDED (its last step is a DONE planner response requesting no tools) but the conversation never
    // went fully idle - background tasks, typically shell commands that never exited, were still running. The
    // reply is delivered anyway instead of a possible_modal that strands it (live 2026-09-17). NOT a 13b verdict:
    // it is a fact about the peer's state, so agy_status keeps saying "working" until those tasks end.
    bool PeerStillBusy = false,
    // ROADMAP section 74 (Branch 22). Every field below is omitted from the JSON while unset, and the driver's context
    // is what that protects. ReplyFile: the server's capture of every assistant step of this ask (C-capture), null when
    // the capture is off or failed - then CaptureError says why. CheckedSource: "chat" or "peer-file" - which text
    // passed or failed the [13b] checks; null when no discipline was named. TurnEndedOnToolStep: the delta ended on a
    // tool step, so Answer is null by design. PeerFile: the reply file the peer was asked to write (C-request).
    // PeerFileStatus: why no peer file was requested, or why the requested one was not used.
    // COST (measured, real paths): an ORDINARY ask carries ReplyFile, +98 characters - no check runs there, so nothing
    // else could flag a displaced report. A HEALTHY discipline ask drops ReplyFile, PeerFile and PeerFileStatus
    // (AgyView.DropFilePointersWhenHealthy, owner ruling, capstone R2 CA1) and costs +23. A flagged ask keeps them all.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ReplyFile = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CaptureError = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CheckedSource = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool TurnEndedOnToolStep = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PeerFile = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PeerFileStatus = null,
    // ROADMAP section 66: agy's own quota-stop sentence, read from its log for THIS ask; null on every ordinary reply.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? QuotaStop = null,
    // Backlog item ask-silently-follows-conversation-switch: the trajectory CascadeId of the last DELIVERED reply, set only when
    // THIS ask went to a different conversation than that reply did (the server follows the most recently active one). Null on the
    // first ask of a process, on an unchanged conversation and on every non-switch, so an ordinary reply carries no extra key.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PreviousCascadeId = null,
    // Issue 166: why a reply folder still holds surplus files (git could not say which are tracked, a link leads
    // to it, or a delete failed). It grows
    // on every ask until that is fixed, so the reply says it; null on every ordinary reply.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NotPruned = null);

/// <summary>One summarized step of the reply delta. Summary = bounded prose for assistant/user steps, else null.</summary>
public sealed record ActivityItem(int Kind, string Label, string? Summary);

/// <summary>On agy_ask timeout: where agy was. NewAgySteps discounts the injected user step; LastStepClass splits
/// a slow tool (don't abandon) from a true hang.</summary>
public sealed record TimeoutDiagnostic(
    int TotalSteps, int NewAgySteps, int LastStepKind, string LastStepClass, string? LastStepSummary,
    int? LastStepStatus = null, int? LastStepTextLength = null);

/// <summary>On a dead/failed clavity-ls -> agy channel: the underlying gRPC failure. StatusCode = the gRPC
/// StatusCode name (e.g. "Unavailable"), or the concrete exception type name ("ObjectDisposed"/"LsDiscovery")
/// when no RpcException is available; Detail = the failure detail/message. Never "Unknown" while a real cause
/// exists (F4).</summary>
public sealed record ChannelDiagnostic(string StatusCode, string Detail);

/// <summary>agy_status result. State = idle | working | unknown, or one of the FAULT states
/// channel_down | resource_exhausted | auth_failed | invalid_request (see <see cref="ChannelDown.StatusFor"/>, which is
/// the single source of truth — add a state there and here together). Diagnostic + Hint are populated on every FAULT
/// state alike (they all come from the same catch, which carries the diagnostic) and are null on every healthy state;
/// additive, so existing consumers are unaffected — F7. Consumers must treat "State names a fault" rather than
/// "State == channel_down" as the test for a populated Diagnostic. RecentEvents (the event log's ring, oldest first) rides
/// the same fault path and is OMITTED from the JSON on every healthy state (unlike Diagnostic and Hint, which are written as
/// null), so a routine pre-fire poll is byte-for-byte what it was before the event log existed. LogPath (the live log
/// file) or LogNote (the file is off or dropped; never both) and CallId ride the fault path the same way.</summary>
public sealed record AgyStatus(
    string CascadeId, int TotalSteps, string State, int LastStepKind,
    ChannelDiagnostic? Diagnostic = null, string? Hint = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? RecentEvents = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? LogPath = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? LogNote = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CallId = null);

/// <summary>Maps agy step kinds to a label + a coarse class. 14=user, 15=assistant, everything else = tool
/// (the spec's "tool" + "unknown" both fail-safe to slow). Built from the captured trajectory golden.</summary>
public static class StepKind
{
    public const int UserKind = 14;
    public const int AssistantKind = 15;

    /// <summary>CascadeStep.status value of a finished step (clavity.proto field 4, wire-verified 2026-09-17).</summary>
    public const int DoneStatus = 3;

    /// <summary>CascadeStep.status value of a kind-15 assistant step that is still being GENERATED. Measured by a read-only
    /// probe on 2026-11-06 (ROADMAP section 108): 8 from the step's first appearance (with EMPTY text for about 60 s while
    /// the model thinks), the text then streaming while the step COUNT stays flat, flipping to 3 when done. It is the one
    /// verified non-done value for an assistant step, so it is matched exactly, never as "any non-3".</summary>
    public const int GeneratingStatus = 8;

    public static string Class(int kind) => kind switch
    {
        UserKind => "user",
        AssistantKind => "assistant",
        _ => "tool",
    };

    public static string Label(int kind) => kind switch
    {
        UserKind => "user",
        AssistantKind => "assistant",
        _ => $"step {kind}",
    };
}
