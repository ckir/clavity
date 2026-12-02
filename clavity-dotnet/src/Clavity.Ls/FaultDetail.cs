// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using System.Text;

namespace Clavity.Ls;

/// <summary>Turns an UNEXPECTED exception into a bounded, single-line, actionable description for the fault envelope
/// and the event log (issue #156: a <c>FileNotFoundException</c> with an empty message named nothing, so the cause had to
/// be inferred from timestamps). Holds only what the exception itself carries - its type, message, file name and the
/// first stack frames - never a prompt, a reply or an endpoint token.</summary>
public static class FaultDetail
{
    /// <summary>Upper bound on <see cref="Describe"/>'s result, so a fault reply and a log line stay small.</summary>
    public const int MaxLength = 1200;

    /// <summary>Upper bound on <see cref="FileNameOf"/>'s result. The fault envelope emits the file name as its own
    /// member, outside <see cref="Describe"/>'s overall cap, and a path can be thousands of characters long.</summary>
    public const int MaxFileName = 300;

    private const int MaxChain = 4;      // outermost exception plus up to three inner causes
    private const int MaxFrames = 3;      // frames kept from the OUTERMOST exception's stack
    private const int MaxMessage = 300;   // per exception

    /// <summary>The file a <see cref="FileNotFoundException"/> or <see cref="FileLoadException"/> names, or null when it
    /// names none (or is another type). Cut to <see cref="MaxFileName"/> chars.</summary>
    public static string? FileNameOf(Exception ex)
    {
        var name = ex switch
        {
            FileNotFoundException f => f.FileName,
            FileLoadException l => l.FileName,
            _ => null,
        };
        return string.IsNullOrWhiteSpace(name) ? null : TextCut.Prefix(name, MaxFileName);
    }

    /// <summary>One line: <c>Type: message [file: X]</c> for the exception and each inner cause (<c> &lt;- </c> between
    /// them), then <c>| at frame | at frame</c> from the outermost exception's stack. An empty message reads
    /// <c>(no message)</c>. With <paramref name="includeMessages"/> false the message text is left out entirely
    /// (<c>Type [file: X]</c>): that is the form the EVENT LOG records, whose schema must not carry free text. Never
    /// throws and never exceeds <see cref="MaxLength"/>.</summary>
    public static string Describe(Exception ex, bool includeMessages = true)
    {
        try
        {
            var sb = new StringBuilder();
            var depth = 0;
            for (Exception? e = ex; e is not null && depth < MaxChain; e = e.InnerException, depth++)
            {
                if (depth > 0) sb.Append(" <- ");
                sb.Append(e.GetType().Name);
                if (includeMessages)
                {
                    var msg = string.IsNullOrWhiteSpace(e.Message) ? "(no message)" : e.Message;
                    sb.Append(": ").Append(TextCut.Prefix(msg, MaxMessage));
                }
                if (FileNameOf(e) is { } file) sb.Append(" [file: ").Append(file).Append(']');
            }
            if (ex.StackTrace is { Length: > 0 } stack)
            {
                var frames = stack.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Take(MaxFrames);
                foreach (var frame in frames) sb.Append(" | ").Append(frame);
            }
            var one = sb.ToString().ReplaceLineEndings(" ");
            return TextCut.Prefix(one, MaxLength);
        }
        catch (Exception) when (ex is not null)
        {
            // Describing a fault must never be able to hide it.
            return ex.GetType().Name;
        }
    }
}
