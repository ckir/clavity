// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using System.Text.Json;
using Clavity.Ls;
using Clavity.Mcp;
using Xunit;

namespace Clavity.Integration.Tests;

// ROADMAP section 71 (a): the two exception classes RunAsync let escape to the SDK, which turned them into the generic
// "An error occurred invoking 'agy_ask'." with the cause visible only in the server log (observed twice 2026-10-04,
// after a /model switch). Each now comes back as a typed JSON status that carries its message.
public class McpToolsRunAsyncTests
{
    private static JsonElement Run(Exception toThrow)
    {
        var json = McpTools.RunAsync<object>("agy_ask", new LsEventLog(), () => throw toThrow).GetAwaiter().GetResult();
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    [Fact]
    public void A_model_unavailable_exception_is_a_typed_status_carrying_its_hint()
    {
        var root = Run(new AgyModelUnavailableException("model 'gemini-x' is deprecated; run /model in the agy tab"));
        Assert.Equal("model_unavailable", root.GetProperty("status").GetString());
        Assert.Contains("run /model", root.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException), "the catalog answered with no models")]
    [InlineData(typeof(IOException), "disk full")]
    public void Any_other_exception_is_a_typed_error_naming_its_type_and_message(Type type, string message)
    {
        // Two different types, so an implementation that hardcodes one type name cannot pass both.
        var root = Run((Exception)Activator.CreateInstance(type, message)!);
        Assert.Equal("error", root.GetProperty("status").GetString());
        Assert.Equal(type.Name, root.GetProperty("exception").GetString());
        Assert.Equal(message, root.GetProperty("message").GetString());
    }

    [Fact]
    public async Task An_unexpected_file_error_names_the_file_and_the_failing_frame_in_the_envelope_and_the_log()
    {
        // Issue #156: FileNotFoundException with an empty message and no file name was undiagnosable.
        var events = new LsEventLog();
        var json = await McpTools.RunAsync<object>("agy_status", events, () =>
            throw new FileNotFoundException("", "Grpc.Net.Client.dll"));
        var root = JsonDocument.Parse(json).RootElement;
        Assert.Equal("error", root.GetProperty("status").GetString());
        Assert.Equal("FileNotFoundException", root.GetProperty("exception").GetString());
        Assert.Equal("", root.GetProperty("message").GetString());   // the legacy members are unchanged
        Assert.Equal("Grpc.Net.Client.dll", root.GetProperty("fileName").GetString());
        var detail = root.GetProperty("detail").GetString()!;
        Assert.Contains("(no message)", detail);
        Assert.Contains("Grpc.Net.Client.dll", detail);
        // The end event carries the message-free detail, so a session log alone identifies the cause.
        var end = events.Snapshot().Single(l => l.Contains("\"phase\":\"end\""));
        Assert.Contains("\"outcome\":\"error\"", end);
        Assert.Contains("FileNotFoundException [file: Grpc.Net.Client.dll]", end);
    }

    [Fact]
    public async Task A_secret_in_the_exception_message_reaches_the_envelope_but_never_the_event_log()
    {
        // The event-log schema is a privacy guarantee (LsEventLogTests pins its members); detail may only be message-free.
        var events = new LsEventLog();
        var json = await McpTools.RunAsync<object>("agy_ask", events, () =>
            throw new InvalidOperationException("prompt: SECRET-TOKEN-123"));
        Assert.Contains("SECRET-TOKEN-123", json.Substring(0, json.IndexOf("recentEvents", StringComparison.Ordinal)));
        var end = events.Snapshot().Single(l => l.Contains("\"phase\":\"end\""));
        Assert.DoesNotContain("SECRET-TOKEN-123", end);
        Assert.Contains("\"detail\":", end);
    }

    [Fact]
    public async Task The_new_members_come_after_every_existing_one()
    {
        var json = await McpTools.RunAsync<object>("agy_ask", new LsEventLog(), () => throw new IOException("disk full"));
        Assert.True(json.IndexOf("\"recentEvents\"", StringComparison.Ordinal) < json.IndexOf("\"detail\"", StringComparison.Ordinal));
        Assert.True(json.IndexOf("\"callId\"", StringComparison.Ordinal) < json.IndexOf("\"detail\"", StringComparison.Ordinal)
            || !json.Contains("\"callId\""));
    }

    [Fact]
    public async Task A_file_error_appends_fileName_then_detail_after_every_existing_member_in_order()
    {
        // The test above uses an IOException (no file name), so it never saw fileName's position; fileName moved into the body
        // or placed after detail left every test green while breaking "existing members keep their order, new ones are appended".
        var json = await McpTools.RunAsync<object>("agy_status", new LsEventLog(), () =>
            throw new FileNotFoundException("", "Grpc.Net.Client.dll"));
        var names = JsonDocument.Parse(json).RootElement.EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Equal(new[] { "status", "exception", "message", "recentEvents", "logNote", "callId", "fileName", "detail" }, names);
    }

    [Fact]
    public void An_error_without_a_file_has_a_detail_but_no_fileName_member()
    {
        var root = Run(new InvalidOperationException("no models"));
        Assert.False(root.TryGetProperty("fileName", out _));
        Assert.Contains("no models", root.GetProperty("detail").GetString());
    }

    [Fact]
    public void A_cancelled_grpc_call_still_propagates()
    {
        // RpcException{Cancelled} is what a cancelled gRPC call surfaces as; ChannelDown excludes it and so must the new arm.
        var cancelled = new Grpc.Core.RpcException(new Grpc.Core.Status(Grpc.Core.StatusCode.Cancelled, "cancelled by the caller"));
        Assert.Throws<Grpc.Core.RpcException>(() => Run(cancelled));
    }

    [Fact]
    public void A_caller_cancellation_still_propagates()
    {
        // The SDK rethrows a cancellation the client asked for; swallowing it would report "error" on a cancelled ask.
        Assert.ThrowsAny<OperationCanceledException>(() => Run(new OperationCanceledException()));
    }

    [Fact]
    public void A_channel_down_cause_wrapped_in_model_unavailable_stays_channel_down()
    {
        // ChannelDown.IsChannelDown accepts an AgyModelUnavailableException whose INNER cause is channel-down
        // (ChannelDown.cs); the new arm must sit AFTER that catch so the richer diagnosis still wins.
        var inner = new Grpc.Core.RpcException(new Grpc.Core.Status(Grpc.Core.StatusCode.Unavailable, "refused"));
        var root = Run(new AgyModelUnavailableException("model check failed", inner));
        Assert.NotEqual("model_unavailable", root.GetProperty("status").GetString());
        Assert.True(root.TryGetProperty("diagnostic", out _));
    }
}
