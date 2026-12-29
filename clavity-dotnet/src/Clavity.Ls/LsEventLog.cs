// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using System.Text.Json;
using System.Text.Json.Serialization;

namespace Clavity.Ls;

/// <summary>One lifecycle event of an MCP tool call. Field names are the wire contract of the event log; null fields
/// are omitted from the line. <c>call</c> is the id of the tool call the event belongs to (see
/// <see cref="LsEventLog.BeginCall"/>); an event outside a call has none.</summary>
public sealed record LsEvent(
    [property: JsonPropertyName("ts")] string Ts,
    [property: JsonPropertyName("tool")] string? Tool,
    [property: JsonPropertyName("phase")] string Phase,
    [property: JsonPropertyName("dur_ms")] long? DurMs = null,
    [property: JsonPropertyName("model")] int? Model = null,
    [property: JsonPropertyName("model_src")] string? ModelSrc = null,
    [property: JsonPropertyName("endpoint_src")] string? EndpointSrc = null,
    [property: JsonPropertyName("outcome")] string? Outcome = null,
    [property: JsonPropertyName("call")] string? Call = null,
    [property: JsonPropertyName("detail")] string? Detail = null,
    [property: JsonPropertyName("wait")] LsWait? Wait = null);

/// <summary>One wait for agy: how it ended and where agy was then. Numbers only, never step text. The step fields are omitted
/// when agy's steps could not be read after the wait.</summary>
/// <param name="Ms">How long this one wait lasted, without the probe after it (the event's <c>dur_ms</c> is the whole ask).</param>
/// <param name="EndedBy"><c>timer</c> = our stall window or budget ran out, <c>server</c> = agy's server gave up first.</param>
/// <param name="Steps">Steps in the conversation.</param>
/// <param name="NewSteps">Steps since the ask was sent, without our own message.</param>
/// <param name="LastKind">Kind of the last step (14 = user, 15 = assistant, anything else = tool).</param>
/// <param name="LastStatus">Status of the last step (3 = done, 8 = being generated).</param>
public sealed record LsWait(
    [property: JsonPropertyName("ms")] long Ms,
    [property: JsonPropertyName("ended_by")] string EndedBy,
    [property: JsonPropertyName("steps")] int? Steps = null,
    [property: JsonPropertyName("new_steps")] int? NewSteps = null,
    [property: JsonPropertyName("last_kind")] int? LastKind = null,
    [property: JsonPropertyName("last_status")] int? LastStatus = null);

/// <summary>
/// What the server DID and WHEN, kept so a misbehaving ask can be reconstructed afterwards. Three sinks, one line each:
/// <list type="bullet">
/// <item>an in-memory ring of the last <see cref="RingCapacity"/> lines, always on, handed to the caller INSIDE a
/// fault reply (see <c>AgyStatus.RecentEvents</c> and the <c>recentEvents</c> member of the error envelopes);</item>
/// <item>stderr (stdout is the MCP protocol channel and must never carry a log line);</item>
/// <item>an OPT-IN file (<see cref="LogVar"/>) for the case the ring cannot cover - the server process dying.</item>
/// </list>
/// A line holds ONLY what the schema above names: never a prompt, a reply, an endpoint file or its CSRF token.
/// Recording must never be able to fail the call it describes, so every sink failure is swallowed (the same rule as
/// <c>AgyView.Diag</c>); a file sink that fails once is dropped for the rest of the process.
/// </summary>
public sealed class LsEventLog : IDisposable
{
    /// <summary>Env var: a DIRECTORY (a per-process file is created in it) or a FILE path (appended to) the event
    /// lines are also written to. Unset = no file.</summary>
    public const string LogVar = "CLAVITY_LS_LOG";

    /// <summary>What a fault reply says in place of a log path when no file holds the call.</summary>
    public const string MemoryOnlyNote = "event log is memory-only (file disabled or dropped); no log file holds this call";

    /// <summary>Size at which the file sink rolls over: the file moves to <see cref="OldPathFor"/> (replacing any
    /// earlier one) and a fresh file is started, so a log never holds more than about twice this.</summary>
    public const long MaxFileBytes = 10 * 1024 * 1024;

    /// <summary>The rollover file for <paramref name="filePath"/>: <c>clavity-ls-s1.log</c> becomes
    /// <c>clavity-ls-s1.old.log</c>, a name with no extension <c>x</c> becomes <c>x.old.log</c>.</summary>
    public static string OldPathFor(string filePath) => Path.ChangeExtension(filePath, ".old.log");

    /// <summary>How many of the most recent lines are kept in memory.</summary>
    public const int RingCapacity = 20;

    private static readonly JsonSerializerOptions Json = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly object _gate = new();
    private readonly Queue<string> _ring = new();
    private readonly TextWriter? _stderr;
    private readonly Func<DateTimeOffset> _clock;
    private readonly long _maxFileBytes;
    private string? _filePath;
    private StreamWriter? _file;
    private int _callCounter;
    // An INSTANCE field on purpose: two logs in one flow must not share a call id.
    private readonly AsyncLocal<string?> _callId = new();

    /// <param name="stderr">Where each line is echoed; null = nowhere (the in-memory default of tests).</param>
    /// <param name="filePath">Resolved file to append to (see <see cref="ResolveFilePath"/>); null = no file.</param>
    /// <param name="clock">UTC clock; injectable so a test can pin the timestamp.</param>
    /// <param name="maxFileBytes">Size at which the file is rolled over to <see cref="OldPathFor"/> (see <see cref="MaxFileBytes"/>).</param>
    public LsEventLog(
        TextWriter? stderr = null, string? filePath = null, Func<DateTimeOffset>? clock = null,
        long maxFileBytes = MaxFileBytes)
    {
        _maxFileBytes = maxFileBytes;
        _stderr = stderr;
        _filePath = filePath;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>Where the file sink writes, from the <see cref="LogVar"/> value. Unset/blank = null. An EXISTING
    /// directory, or a value ending in a path separator, is a directory: the file is
    /// <c>clavity-ls-&lt;sessionId&gt;.log</c>, or <c>clavity-ls-pid&lt;pid&gt;.log</c> when no session id is set, so two
    /// servers never share a file. Anything else is taken as the file itself.</summary>
    public static string? ResolveFilePath(string? value, string? sessionId, int pid)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var endsWithSeparator = value.EndsWith('/') || value.EndsWith('\\');
        if (!endsWithSeparator && !Directory.Exists(value)) return value;
        var name = string.IsNullOrWhiteSpace(sessionId) ? $"pid{pid}" : SafeFileName(sessionId);
        return Path.Combine(value, $"clavity-ls-{name}.log");
    }

    /// <summary>The <see cref="LogVar"/> value that turns the file sink off (compared trimmed, ignoring case).</summary>
    public const string OffValue = "off";

    /// <summary>The file sink the server uses; ON by default. Unset/blank = a file in
    /// <c>&lt;userProfileDir&gt;/.clavity/logs</c>, named as <see cref="ResolveFilePath"/> names directory files;
    /// <see cref="OffValue"/> = null (no file); an unset value with a blank <paramref name="userProfileDir"/> = null too (no relative default); anything else is exactly what <see cref="ResolveFilePath"/> makes of it.</summary>
    public static string? ResolveSink(string? envValue, string userProfileDir, string? sessionId, int pid)
    {
        if (string.IsNullOrWhiteSpace(envValue))
        {
            if (string.IsNullOrWhiteSpace(userProfileDir)) return null;
            // The trailing separator makes ResolveFilePath treat a not-yet-created directory as a directory.
            var logs = Path.Combine(userProfileDir, ".clavity", "logs") + Path.DirectorySeparatorChar;
            return ResolveFilePath(logs, sessionId, pid);
        }
        if (string.Equals(envValue.Trim(), OffValue, StringComparison.OrdinalIgnoreCase)) return null;
        return ResolveFilePath(envValue, sessionId, pid);
    }

    private static string SafeFileName(string raw)
    {
        var bad = Path.GetInvalidFileNameChars();
        return new string(raw.Select(c => Array.IndexOf(bad, c) >= 0 ? '_' : c).ToArray());
    }

    /// <summary>Starts a call: allocates its id (<c>p&lt;pid&gt;-&lt;n, six digits&gt;</c>, unique per process), makes it
    /// the id every following <see cref="Record"/> in this async flow carries, and returns it.</summary>
    public string BeginCall()
    {
        var id = $"p{Environment.ProcessId}-{Interlocked.Increment(ref _callCounter):D6}";
        _callId.Value = id;
        return id;
    }

    /// <summary>Marks the end of the current call: later records in this flow carry no id.</summary>
    public void EndCall() => _callId.Value = null;

    /// <summary>The id <see cref="BeginCall"/> gave the call this flow is in; null outside a call.</summary>
    public string? CurrentCallId => _callId.Value;

    /// <summary>The file the sink is writing (or will write); null with no file, after the sink failed, or after
    /// <see cref="Dispose"/>.</summary>
    public string? FilePath
    {
        get { lock (_gate) return _filePath; }
    }

    /// <summary>The formatted line for <paramref name="e"/>: one JSON object, no trailing newline.</summary>
    public static string Format(LsEvent e) => JsonSerializer.Serialize(e, Json);

    public void Record(
        string? tool, string phase, long? durMs = null, int? model = null, string? modelSrc = null,
        string? endpointSrc = null, string? outcome = null, string? detail = null, LsWait? wait = null)
    {
        string line;
        try
        {
            line = Format(new LsEvent(
                _clock().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
                tool, phase, durMs, model, modelSrc, endpointSrc, outcome, CurrentCallId, detail, wait));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return;   // describing the call must never be able to break it
        }

        lock (_gate)
        {
            _ring.Enqueue(line);
            while (_ring.Count > RingCapacity) _ring.Dequeue();
            Echo(line);
            Append(line);
        }
    }

    /// <summary>The ring, oldest first. A copy: the caller may keep it while the server keeps recording.</summary>
    public IReadOnlyList<string> Snapshot()
    {
        lock (_gate) return _ring.ToArray();
    }

    private void Echo(string line)
    {
        if (_stderr is null) return;
        try { _stderr.WriteLine(line); }
        catch (Exception ex) when (IsSinkFailure(ex)) { /* advisory only: a closed or broken stderr */ }
    }

    private void Append(string line)
    {
        if (_filePath is null) return;
        try
        {
            if (_file is null) Open();
            if (_file!.BaseStream.Length >= _maxFileBytes)
            {
                // One rollover generation: the previous .old.log is replaced. Any failure here drops the sink below.
                _file.Dispose();
                File.Move(_filePath, OldPathFor(_filePath), overwrite: true);
                Open();
            }
            _file.WriteLine(line);
        }
        catch (Exception ex) when (IsSinkFailure(ex))
        {
            // A full disk, a locked or read-only path: drop the sink for the rest of the process rather than retry
            // on every call. The ring and stderr keep working.
            _filePath = null;
            try { _file?.Dispose(); } catch (Exception) { /* already failed */ }
            _file = null;
        }
    }

    private void Open()
    {
        var path = _filePath!;
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
        // ReadWrite|Delete: an operator tailing or rotating the file must not be locked out, nor lock US out.
        var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        _file = new StreamWriter(stream) { AutoFlush = true };   // flush per line: a killed process keeps its last event
    }

    private static bool IsSinkFailure(Exception ex) => ex is IOException or ObjectDisposedException
        or UnauthorizedAccessException or NotSupportedException or ArgumentException or System.Security.SecurityException;

    public void Dispose()
    {
        lock (_gate)
        {
            try { _file?.Dispose(); } catch (Exception) { /* closing a failed sink */ }
            _file = null;
            _filePath = null;   // a disposed log must not quietly reopen its file on the next Record
        }
    }
}
