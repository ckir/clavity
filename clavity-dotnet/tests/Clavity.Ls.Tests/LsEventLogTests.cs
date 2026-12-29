// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using System.Text.Json;
using Clavity.Ls;
using Xunit;

namespace Clavity.Ls.Tests;

// The server's event log (CLAVITY_LS_LOG + the in-memory ring). Agreed with the live peer in AGY-FIRST rounds 1-2
// (.clavity/seams/clavity-ls-logging-first.md, -r2-first.md): the ring is the zero-config trace, the file the
// crash-survivable one, and neither may ever fail the call it describes or carry a payload.
public sealed class LsEventLogTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "lsevents-" + Guid.NewGuid().ToString("N"));

    public LsEventLogTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private static readonly DateTimeOffset T0 = new(2026, 11, 6, 12, 30, 45, 123, TimeSpan.Zero);

    [Fact]
    public void A_detail_is_the_last_field_and_a_line_without_one_is_unchanged()
    {
        var log = new LsEventLog(clock: () => T0);
        log.Record("agy_status", "end", durMs: 3, outcome: "error", detail: "FileNotFoundException: x [file: Foo.dll]");
        log.Record("agy_status", "end", durMs: 3, outcome: "error");
        var lines = log.Snapshot();
        Assert.Equal(
            "{\"ts\":\"2026-11-06T12:30:45.123Z\",\"tool\":\"agy_status\",\"phase\":\"end\",\"dur_ms\":3,"
            + "\"outcome\":\"error\",\"detail\":\"FileNotFoundException: x [file: Foo.dll]\"}", lines[0]);
        Assert.DoesNotContain("detail", lines[1]);
    }

    [Fact]
    public void Inside_a_call_the_detail_still_comes_after_the_call_id_as_the_last_member()
    {
        // The test above never opens a call, so "call" is null and omitted there; swapping the two members on LsEvent compiled
        // (both are string?) and passed every test. McpTools.RunAsync always opens a call, so this is the real error-event shape.
        var log = new LsEventLog(clock: () => T0);
        var id = log.BeginCall();
        try
        {
            log.Record("agy_status", "end", durMs: 3, outcome: "error", detail: "FileNotFoundException [file: Foo.dll]");
            Assert.EndsWith($",\"call\":\"{id}\",\"detail\":\"FileNotFoundException [file: Foo.dll]\"}}", log.Snapshot()[0]);
        }
        finally { log.EndCall(); }
    }

    [Fact]
    public void A_line_is_one_json_object_with_exactly_the_declared_fields_and_no_nulls()
    {
        var log = new LsEventLog(clock: () => T0);
        log.Record("agy_ask", "end", durMs: 1500, model: 1026, modelSrc: "trajectory", endpointSrc: "file", outcome: "success");
        log.Record(null, "connect", endpointSrc: "cli.log");

        var lines = log.Snapshot();
        Assert.Equal(
            "{\"ts\":\"2026-11-06T12:30:45.123Z\",\"tool\":\"agy_ask\",\"phase\":\"end\",\"dur_ms\":1500,\"model\":1026,"
            + "\"model_src\":\"trajectory\",\"endpoint_src\":\"file\",\"outcome\":\"success\"}",
            lines[0]);
        // A null field is OMITTED, not written as null: the connect event has no tool, no duration, no outcome.
        Assert.Equal("{\"ts\":\"2026-11-06T12:30:45.123Z\",\"phase\":\"connect\",\"endpoint_src\":\"cli.log\"}", lines[1]);
    }

    [Fact]
    public void The_timestamp_is_utc_even_when_the_clock_has_an_offset()
    {
        var log = new LsEventLog(clock: () => new DateTimeOffset(2026, 11, 6, 14, 30, 45, 7, TimeSpan.FromHours(2)));
        log.Record("agy_status", "start");
        using var doc = JsonDocument.Parse(log.Snapshot()[0]);
        Assert.Equal("2026-11-06T12:30:45.007Z", doc.RootElement.GetProperty("ts").GetString());
    }

    [Fact]
    public void The_ring_keeps_the_last_twenty_lines_oldest_first()
    {
        var log = new LsEventLog();
        for (var i = 1; i <= LsEventLog.RingCapacity + 5; i++) log.Record("agy_ask", "progress", durMs: i);

        var lines = log.Snapshot();
        Assert.Equal(LsEventLog.RingCapacity, lines.Count);
        // Boundary IDENTITY, not just the count: the five oldest are gone and the order is preserved.
        var durations = lines.Select(l => JsonDocument.Parse(l).RootElement.GetProperty("dur_ms").GetInt64()).ToArray();
        Assert.Equal(Enumerable.Range(6, LsEventLog.RingCapacity).Select(i => (long)i), durations);
    }

    [Fact]
    public void A_snapshot_is_a_copy_the_server_keeps_recording_behind()
    {
        var log = new LsEventLog();
        log.Record("agy_ask", "start");
        var before = log.Snapshot();
        log.Record("agy_ask", "end", outcome: "success");
        Assert.Single(before);
        Assert.Equal(2, log.Snapshot().Count);
    }

    [Fact]
    public void Each_line_is_echoed_to_the_stderr_writer_verbatim()
    {
        var stderr = new StringWriter();
        var log = new LsEventLog(stderr, clock: () => T0);
        log.Record("agy_look", "start");
        Assert.Equal(log.Snapshot()[0] + Environment.NewLine, stderr.ToString());
    }

    private sealed class ThrowingWriter(Exception toThrow) : TextWriter
    {
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;
        public override void WriteLine(string? value) => throw toThrow;
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(ObjectDisposedException))]
    public void A_broken_stderr_never_fails_the_call_and_the_ring_still_records(Type failure)
    {
        var exception = failure == typeof(ObjectDisposedException)
            ? new ObjectDisposedException("stderr")
            : (Exception)new IOException("pipe closed");
        var log = new LsEventLog(new ThrowingWriter(exception));
        log.Record("agy_ask", "start");   // must not throw
        Assert.Single(log.Snapshot());
    }

    [Fact]
    public void The_file_sink_appends_one_line_per_event_and_creates_a_missing_directory()
    {
        var path = Path.Combine(_dir, "nested", "events.log");
        using (var log = new LsEventLog(filePath: path, clock: () => T0))
        {
            log.Record("agy_ask", "start");
            log.Record("agy_ask", "end", outcome: "success");
            // Flushed PER LINE: the lines are on disk while the server (the log) is still alive - a killed process
            // keeps its last event. Read through a second handle that shares the file.
            using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            Assert.Equal(log.Snapshot(), reader.ReadToEnd().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        }
    }

    [Fact]
    public void The_file_sink_appends_to_an_existing_file_rather_than_truncating_it()
    {
        var path = Path.Combine(_dir, "events.log");
        File.WriteAllText(path, "earlier line" + Environment.NewLine);
        using (var log = new LsEventLog(filePath: path)) log.Record("agy_ask", "start");
        var text = File.ReadAllLines(path);
        Assert.Equal("earlier line", text[0]);
        Assert.Equal(2, text.Length);
    }

    [Fact]
    public void A_file_that_cannot_be_opened_never_fails_the_call_and_stops_being_retried()
    {
        // The parent of the log path is a regular FILE, so the directory cannot be created / the file cannot be opened.
        var blocker = Path.Combine(_dir, "blocker");
        File.WriteAllText(blocker, "x");
        var log = new LsEventLog(filePath: Path.Combine(blocker, "events.log"));
        log.Record("agy_ask", "start");   // must not throw
        log.Record("agy_ask", "end", outcome: "success");
        Assert.Equal(2, log.Snapshot().Count);   // the ring is unaffected by the dead file sink
    }

    // AGY-TEST-AUDIT GAP-MG1: the test above counts ring lines, which are enqueued BEFORE the file write, so it stays
    // green even if the dead sink is retried on every call. The only observable difference is a later success.
    [Fact]
    public void A_file_sink_that_failed_to_open_is_dropped_and_not_retried_once_the_path_becomes_writable()
    {
        var blocker = Path.Combine(_dir, "blocker");
        File.WriteAllText(blocker, "x");
        var path = Path.Combine(blocker, "events.log");
        var log = new LsEventLog(filePath: path);
        log.Record("agy_ask", "start");   // fails to open, sink dropped

        File.Delete(blocker);             // the path is now creatable: a retrying sink would write here
        log.Record("agy_ask", "end", outcome: "success");

        Assert.False(Directory.Exists(blocker));
        Assert.False(File.Exists(path));
        Assert.Equal(2, log.Snapshot().Count);
    }

    // AGY-TEST-AUDIT GAP-SC1: every other row is single-threaded, so removing the lock leaves them green. Overlapping
    // asks and the progress relay do call Record from several threads.
    [Fact]
    public void Concurrent_records_keep_the_ring_bounded_and_every_file_line_whole()
    {
        var path = Path.Combine(_dir, "events.log");
        const int threads = 8, perThread = 200;
        using (var log = new LsEventLog(new StringWriter(), path))
        {
            Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, t =>
            {
                for (var i = 0; i < perThread; i++)
                {
                    log.Record("agy_ask", "progress", durMs: t * 1000 + i);
                    _ = log.Snapshot();
                }
            });

            var ring = log.Snapshot();
            Assert.Equal(LsEventLog.RingCapacity, ring.Count);
            foreach (var line in ring) JsonDocument.Parse(line).Dispose();
        }

        var lines = File.ReadAllLines(path);
        Assert.Equal(threads * perThread, lines.Length);   // none lost to a dropped sink, none merged
        foreach (var line in lines) JsonDocument.Parse(line).Dispose();   // none torn
    }

    // AGY-TEST-AUDIT GAP-CA1: the clock/format guard had no test; describing a call must never break it.
    [Fact]
    public void A_throwing_clock_never_throws_into_the_caller_and_leaves_the_log_usable()
    {
        var calls = 0;
        var log = new LsEventLog(clock: () => ++calls == 1 ? throw new InvalidOperationException("clock") : T0);
        log.Record("agy_ask", "start");   // must not throw
        Assert.Empty(log.Snapshot());     // nothing half-recorded
        log.Record("agy_ask", "end", outcome: "success");
        Assert.Single(log.Snapshot());
    }

    [Fact]
    public void A_disposed_log_keeps_recording_in_memory_but_never_reopens_its_file()
    {
        var path = Path.Combine(_dir, "events.log");
        var log = new LsEventLog(filePath: path);
        log.Record("agy_ask", "start");
        log.Dispose();
        log.Record("agy_ask", "end", outcome: "success");   // must not throw, must not write the file again
        Assert.Single(File.ReadAllLines(path));
        Assert.Equal(2, log.Snapshot().Count);
    }

    [Fact]
    public void An_unset_or_blank_value_means_no_file()
    {
        Assert.Null(LsEventLog.ResolveFilePath(null, "sess", 42));
        Assert.Null(LsEventLog.ResolveFilePath("", "sess", 42));
        Assert.Null(LsEventLog.ResolveFilePath("   ", "sess", 42));
    }

    [Fact]
    public void An_existing_directory_gets_a_file_named_for_the_session()
    {
        Assert.Equal(Path.Combine(_dir, "clavity-ls-79cececb.log"), LsEventLog.ResolveFilePath(_dir, "79cececb", 42));
    }

    [Fact]
    public void Without_a_session_id_the_file_is_named_for_the_process_so_two_servers_never_share_one()
    {
        var a = LsEventLog.ResolveFilePath(_dir, null, 111);
        var b = LsEventLog.ResolveFilePath(_dir, "  ", 222);
        Assert.Equal(Path.Combine(_dir, "clavity-ls-pid111.log"), a);
        Assert.Equal(Path.Combine(_dir, "clavity-ls-pid222.log"), b);
    }

    [Fact]
    public void A_not_yet_existing_directory_is_recognised_by_its_trailing_separator()
    {
        var dir = Path.Combine(_dir, "later") + Path.DirectorySeparatorChar;
        Assert.Equal(Path.Combine(dir, "clavity-ls-s1.log"), LsEventLog.ResolveFilePath(dir, "s1", 1));
    }

    [Fact]
    public void Anything_else_is_taken_as_the_file_itself()
    {
        var file = Path.Combine(_dir, "my-events.log");
        Assert.Equal(file, LsEventLog.ResolveFilePath(file, "s1", 1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_unset_or_blank_value_resolves_to_the_default_file_under_dot_clavity_logs(string? value)
    {
        var logs = Path.Combine(_dir, ".clavity", "logs");
        Assert.Equal(Path.Combine(logs, "clavity-ls-s1.log"), LsEventLog.ResolveSink(value, _dir, "s1", 42));
        Assert.Equal(Path.Combine(logs, "clavity-ls-pid42.log"), LsEventLog.ResolveSink(value, _dir, null, 42));
    }

    [Theory]
    [InlineData("off")]
    [InlineData("OFF")]
    [InlineData(" Off ")]
    public void Off_in_any_case_with_padding_means_no_file(string value)
    {
        Assert.Null(LsEventLog.ResolveSink(value, _dir, "s1", 42));
    }

    [Fact]
    public void An_explicit_value_behaves_exactly_as_ResolveFilePath()
    {
        var values = new[]
        {
            _dir,
            Path.Combine(_dir, "my-events.log"),
            Path.Combine(_dir, "later") + Path.DirectorySeparatorChar,
        };
        foreach (var v in values)
            Assert.Equal(LsEventLog.ResolveFilePath(v, "s1", 1), LsEventLog.ResolveSink(v, "ignored", "s1", 1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_unset_value_with_no_user_profile_means_no_file(string dir)
    {
        Assert.Null(LsEventLog.ResolveSink(null, dir, "s1", 1));
        Assert.Null(LsEventLog.ResolveSink("", dir, "s1", 1));

        // An explicit value is unaffected by a blank profile.
        var v = Path.Combine(_dir, "my-events.log");
        Assert.Equal(LsEventLog.ResolveFilePath(v, "s1", 1), LsEventLog.ResolveSink(v, dir, "s1", 1));
    }

    [Fact]
    public void The_default_resolves_to_a_file_inside_the_dir_even_when_the_dir_does_not_exist_yet()
    {
        var logs = Path.Combine(_dir, ".clavity", "logs");
        Assert.False(Directory.Exists(logs));
        Assert.Equal(Path.Combine(logs, "clavity-ls-s1.log"), LsEventLog.ResolveSink(null, _dir, "s1", 42));
        Assert.Equal(Path.Combine(logs, "clavity-ls-pid42.log"), LsEventLog.ResolveSink(null, _dir, null, 42));
    }

    [Fact]
    public void A_session_id_is_not_trusted_as_a_file_name()
    {
        var resolved = LsEventLog.ResolveFilePath(_dir, "../../etc/x", 1)!;
        Assert.Equal(_dir, Path.GetDirectoryName(resolved));   // no path component survives
        Assert.Equal("clavity-ls-.._.._etc_x.log", Path.GetFileName(resolved));   // separators replaced, dots are inert in a name
    }

    [Fact]
    public void An_event_has_no_member_that_could_carry_a_payload_or_a_secret()
    {
        // The schema IS the privacy guarantee: a prompt, a reply, an endpoint file or a CSRF token has no field to ride in.
        var members = typeof(LsEvent).GetProperties().Select(p => p.Name).OrderBy(n => n).ToArray();
        // Detail is the one free-text member, and it is only as safe as its writers. There are two:
        // - an unexpected error (issue #156) records the MESSAGE-FREE form of an exception (type chain, file name, frames);
        //   McpToolsRunAsyncTests pins that a secret in the message never reaches the log line;
        // - pruning the reply folders (issue 166) records a count, a folder path, git's exit code or the file
        //   system's error text.
        //   It handles file names only and never reads a reply, a prompt or the endpoint file.
        Assert.Equal(new[] { "Call", "Detail", "DurMs", "EndpointSrc", "Model", "ModelSrc", "Outcome", "Phase", "Tool", "Ts", "Wait" }, members);
        // The nested wait record: numbers, and one string that only ever says "timer" or "server".
        Assert.Equal(new[] { "EndedBy", "LastKind", "LastStatus", "Ms", "NewSteps", "Steps" },
            typeof(LsWait).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(new[] { "EndedBy" }, typeof(LsWait).GetProperties()
            .Where(p => p.PropertyType != typeof(long) && p.PropertyType != typeof(int?)).Select(p => p.Name));
    }

    private static string? CallOf(string line)
    {
        using var doc = JsonDocument.Parse(line);
        return doc.RootElement.TryGetProperty("call", out var c) ? c.GetString() : null;
    }

    [Fact]
    public void A_record_outside_a_call_has_no_call_member()
    {
        var log = new LsEventLog();
        log.Record("agy_ask", "start");
        Assert.Null(CallOf(log.Snapshot()[0]));
        Assert.DoesNotContain("\"call\"", log.Snapshot()[0]);
    }

    [Fact]
    public async Task BeginCall_stamps_every_following_record_in_that_flow_and_ids_are_distinct_and_pid_prefixed()
    {
        var log = new LsEventLog();
        var first = await Task.Run(() => { var id = log.BeginCall(); log.Record("agy_ask", "start"); log.Record("agy_ask", "end"); return id; });
        var second = await Task.Run(() => { var id = log.BeginCall(); log.Record("agy_ask", "start"); return id; });

        Assert.Equal($"p{Environment.ProcessId}-000001", first);
        Assert.Equal($"p{Environment.ProcessId}-000002", second);
        Assert.Equal(new[] { first, first, second }, log.Snapshot().Select(CallOf).ToArray());
        Assert.EndsWith($",\"call\":\"{first}\"}}", log.Snapshot()[0]);   // the member is LAST
    }

    [Fact]
    public void Two_logs_in_one_flow_do_not_share_a_call_id()
    {
        var a = new LsEventLog();
        var b = new LsEventLog();
        a.BeginCall();
        b.Record("agy_ask", "start");
        Assert.Null(CallOf(b.Snapshot()[0]));
        Assert.Null(b.CurrentCallId);
    }

    [Fact]
    public void EndCall_clears_the_id()
    {
        var log = new LsEventLog();
        var id = log.BeginCall();
        Assert.Equal(id, log.CurrentCallId);
        log.EndCall();
        log.Record("agy_ask", "start");
        Assert.Null(log.CurrentCallId);
        Assert.Null(CallOf(log.Snapshot()[0]));
    }

    [Fact]
    public void FilePath_is_null_without_a_sink_the_path_with_one_and_null_again_after_the_sink_fails()
    {
        Assert.Null(new LsEventLog().FilePath);

        var good = Path.Combine(_dir, "ok.log");
        using (var ok = new LsEventLog(filePath: good))
        {
            Assert.Equal(good, ok.FilePath);
            ok.Record("agy_ask", "start");
            Assert.Equal(good, ok.FilePath);
        }

        var blocker = Path.Combine(_dir, "blocker");
        File.WriteAllText(blocker, "x");
        var bad = new LsEventLog(filePath: Path.Combine(blocker, "events.log"));
        Assert.NotNull(bad.FilePath);   // configured, not yet failed
        bad.Record("agy_ask", "start");
        Assert.Null(bad.FilePath);
    }

    private string CapLogPath => Path.Combine(_dir, "clavity-ls-t.log");

    private static string Marker(int i) => $"n{i:D4}";

    [Fact]
    public void Reaching_the_cap_moves_the_file_to_old_log_and_continues_in_a_fresh_file()
    {
        var path = CapLogPath;
        var old = LsEventLog.OldPathFor(path);
        var last = 0;
        using (var log = new LsEventLog(filePath: path, maxFileBytes: 200))
        {
            while (!File.Exists(old) && last < 100) log.Record("agy_ask", "progress", outcome: Marker(++last));
        }

        Assert.True(File.Exists(old), "the cap was never reached");
        var active = File.ReadAllText(path);
        var previous = File.ReadAllText(old);
        Assert.NotEmpty(active);
        Assert.True(active.Length < previous.Length);
        Assert.Contains(Marker(1), previous);
        Assert.Contains(Marker(last), active);
    }

    [Fact]
    public void A_rollover_keeps_every_line_exactly_once_across_the_old_and_the_fresh_file()
    {
        // AGY-TEST-AUDIT MG-1: the line that triggers the rollover must land in the fresh file only, and none is lost.
        var path = CapLogPath;
        var old = LsEventLog.OldPathFor(path);
        var last = 0;
        using (var log = new LsEventLog(filePath: path, maxFileBytes: 200))
        {
            while (!File.Exists(old) && last < 100) log.Record("agy_ask", "progress", outcome: Marker(++last));
        }

        Assert.True(File.Exists(old), "the cap was never reached");
        var lines = File.ReadAllLines(old).Concat(File.ReadAllLines(path)).ToArray();
        Assert.Equal(last, lines.Length);
        for (var i = 1; i <= last; i++)
            Assert.Single(lines, l => l.Contains($"\"{Marker(i)}\"", StringComparison.Ordinal));
        Assert.DoesNotContain($"\"{Marker(last)}\"", File.ReadAllText(old));
    }

    [Fact]
    public void A_second_rollover_replaces_the_old_file()
    {
        var path = CapLogPath;
        using (var log = new LsEventLog(filePath: path, maxFileBytes: 200))
        {
            for (var i = 1; i <= 30; i++) log.Record("agy_ask", "progress", outcome: Marker(i));
        }

        Assert.Equal(2, Directory.GetFiles(_dir, "*.log").Length);
        Assert.DoesNotContain(Marker(1), File.ReadAllText(path));
        Assert.DoesNotContain(Marker(1), File.ReadAllText(LsEventLog.OldPathFor(path)));
    }

    [Fact]
    public void A_failed_rollover_drops_the_sink_and_never_fails_the_call()
    {
        var path = CapLogPath;
        Directory.CreateDirectory(LsEventLog.OldPathFor(path));   // the move target is a directory: the rollover must fail
        using var log = new LsEventLog(filePath: path, maxFileBytes: 200);

        for (var i = 1; i <= 8; i++) log.Record("agy_ask", "progress", outcome: Marker(i));   // would throw if recording could fail
        var length = new FileInfo(path).Length;
        for (var i = 9; i <= 12; i++) log.Record("agy_ask", "progress", outcome: Marker(i));

        Assert.Equal(length, new FileInfo(path).Length);
        Assert.Contains(Marker(12), log.Snapshot()[^1]);
    }

    [Fact]
    public void OldPathFor_names()
    {
        Assert.Equal("clavity-ls-s1.old.log", LsEventLog.OldPathFor("clavity-ls-s1.log"));
        Assert.Equal("x.old.log", LsEventLog.OldPathFor("x"));
    }
}
