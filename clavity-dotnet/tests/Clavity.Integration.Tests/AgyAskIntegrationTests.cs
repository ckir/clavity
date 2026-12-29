// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using System.IO;
using System.Text;
using System.Text.Json;
using Clavity.Ls;
using Clavity.Ls.Proto;
using Clavity.Mcp;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace Clavity.Integration.Tests;

// T7 (integration, CI): AgyView.AskAsync end-to-end against an in-proc fake LS that scripts busy -> idle.
// SendUserCascadeMessage appends a user step; WaitForConversationFullyIdle waits a scripted delay, appends the
// assistant reply, then reports idle; GetCascadeTrajectory returns the running step list. AskAsync returns the
// NEW steps (reply) bounded. NOTE: BoundedView only surfaces UserInput.Text, so the fake carries the reply text
// there (real assistant-text decode is deferred per T6 scope) — this is a test-only simplification.
public class AgyAskIntegrationTests
{
    internal sealed class FakeAskLs : LanguageServerService.LanguageServerServiceBase
    {
        private readonly object _gate = new();
        private readonly List<CascadeStep> _steps;
        private readonly string _cascadeId;
        private readonly string _replyText;
        private readonly TimeSpan _idleDelay;
        private readonly FetchAvailableModelsResponse? _catalog;

        // A per-WaitFor-invocation script: window N (0-based, clamped to the last entry) appends AppendSteps
        // trajectory steps, then either goes idle (returns TimedOut=false with the reply) or blocks until the
        // client's per-window CancelAfter cancels it. Null => the legacy single-idleDelay behavior (back-compat).
        /// <param name="ServerTimesOut">Return the server's OWN inactivity timeout immediately instead of
        /// blocking until the client's window cancels. This is a real LS behaviour - the server has its own
        /// IdleInactivityTimeoutSeconds - and it is the case that separates "the budget ran out" from "the
        /// server gave up early with budget to spare".</param>
        /// <param name="AppendAfter">One extra step appended AFTER the progress steps, in a window that does NOT go
        /// idle. Carries the "turn ended but agy never went fully idle" case: a DONE, tool-less kind-15 reply while
        /// background shell tasks keep the conversation busy (measured live 2026-09-17).</param>
        public sealed record WaitStep(int AppendSteps, bool GoesIdle, bool ServerTimesOut = false, CascadeStep? AppendAfter = null);
        private readonly IReadOnlyList<WaitStep>? _waitPlan;
        private int _waitCalls;
        public int WaitCalls => _waitCalls;
        // Wait windows PARKED server-side (the "never idle this window" case). Counted after the client armed its window timer, so a
        // virtual-clock advance made once this has grown always lands on an armed timer, and never on a window that answered at once.
        private int _blockedWindows;
        public int BlockedWindows => Volatile.Read(ref _blockedWindows);
        // AGY-TEST-AUDIT 2026-08-30 (13b second pass): the stale-catalog refresh had no oracle. It needs
        // a send that FAILS with a non-Cancelled RpcException, and a way to see whether the catalog was
        // re-fetched afterwards. SETTABLE rather than a ctor flag because one test must fail a send and
        // then succeed on the next ask with the SAME view - the memoized cache lives on the view.
        public bool ThrowOnSend { get; set; }
        // The send is accepted but our user step has NOT appeared in the trajectory yet - so the last step is still
        // the PREVIOUS turn's reply. The only shape that can tell a "past our own step" guard from no guard at all.
        public bool SendAppendsNoStep { get; set; }
        private int _catalogCalls;
        public int CatalogCalls => _catalogCalls;
        private int _trajectoryCalls;
        public int TrajectoryCalls => _trajectoryCalls;
        // When true, GetCascadeTrajectory throws RpcException(Unavailable) on the PROBE call (after >=1 wait window)
        // while the pre-send before-trajectory (the first call) still succeeds. Drives the F2 probe-failure test.
        private readonly bool _throwOnProbeTrajectory;
        // Gap-3: when true, GetAvailableModels ALWAYS throws a transient RpcException(Unavailable) — regardless of
        // whether a catalog was supplied — to drive the catalog-unreachable warn-and-proceed path for a conversation
        // that already has a resolvable trajectory model.
        private readonly bool _throwCatalogUnavailable;
        // Delay applied to PROBE trajectory fetches (not the pre-send one). The limit label is decided AFTER
        // the probe returns, so this widens the window in which the budget can expire while the server - not
        // our own window timer - is what ended the wait. Without it that case cannot be constructed: the
        // clamped window always wins the race, which is exactly what an earlier probe run measured.
        private readonly TimeSpan _probeDelay;
        // ROADMAP section 113: when set, the probe delay runs on THIS clock (its own timer) instead of a real Task.Delay, so a test can
        // spend it with a virtual-clock advance. Null keeps today's behaviour for every other caller.
        private readonly TimeProvider? _time;
        private int _probeDelaysArmed;
        /// <summary>Probe delays whose timer EXISTS and is waiting (counted after the timer was created, so a virtual-clock advance made
        /// once this has grown always lands on an armed timer). Only counts when the fake was given a <c>time</c> provider.</summary>
        public int ProbeDelaysArmed => Volatile.Read(ref _probeDelaysArmed);
        // Gap-1 (idle-wait caller-cancel): signalled the instant a "never idle this window" WaitForConversationFullyIdle
        // call is genuinely BLOCKED server-side, so a test can cancel the CALLER token only once it is certain the
        // client is truly parked inside that RPC — never racing a fixed delay against cold gRPC-channel setup time.
        private readonly TaskCompletionSource _waitBlockedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task WaitBlockedSignal => _waitBlockedTcs.Task;

        public FakeAskLs(
            string cascadeId, string replyText, TimeSpan idleDelay, IEnumerable<CascadeStep> initial,
            FetchAvailableModelsResponse? catalog = null, IReadOnlyList<WaitStep>? waitPlan = null,
            bool throwOnProbeTrajectory = false, bool throwCatalogUnavailable = false,
            TimeSpan probeDelay = default, TimeProvider? time = null)
        {
            _cascadeId = cascadeId;
            _replyText = replyText;
            _idleDelay = idleDelay;
            _steps = new List<CascadeStep>(initial);
            _catalog = catalog;
            _waitPlan = waitPlan;
            _throwOnProbeTrajectory = throwOnProbeTrajectory;
            _throwCatalogUnavailable = throwCatalogUnavailable;
            _probeDelay = probeDelay;
            _time = time;
        }

        public string? LastSentText { get; private set; }
        public int? LastSentModel { get; private set; }

        // Branch 22. The conversation's workspaces (GetConversationMetadata); null => Unimplemented, as on every
        // fake before this branch, which the driver treats as "agy's workspace is unknown".
        public IReadOnlyList<string>? WorkspaceUris { get; set; }
        // Branch 22 test audit. A metadata failure that is NOT Unimplemented (a transient blip): it must cost the peer
        // file and nothing else.
        public StatusCode? MetadataFailure { get; set; }
        // Branch 22. Runs on every send with the sent text - stands in for the peer writing its reply file.
        public Action<string>? OnSend { get; set; }
        // Branch 22. Append a TOOL step after the scripted reply, so the delta ends on a tool step.
        public bool TrailingToolStep { get; set; }

        public override Task<GetConversationMetadataResponse> GetConversationMetadata(
            GetConversationMetadataRequest request, ServerCallContext context)
        {
            if (MetadataFailure is { } failure) throw new RpcException(new Status(failure, "metadata blip"));
            if (WorkspaceUris is null) throw new RpcException(new Status(StatusCode.Unimplemented, "no metadata"));
            var md = new Clavity.Ls.Proto.Metadata();
            foreach (var u in WorkspaceUris) md.Workspaces.Add(new Workspace { WorkspaceFolderAbsoluteUri = u });
            return Task.FromResult(new GetConversationMetadataResponse { Metadata = md });
        }

        public override async Task<GetCascadeTrajectoryResponse> GetCascadeTrajectory(
            GetCascadeTrajectoryRequest request, ServerCallContext context)
        {
            // The 1st call is AskAsync's pre-send before-trajectory; later calls are per-window progress probes.
            var n = Interlocked.Increment(ref _trajectoryCalls);
            if (_throwOnProbeTrajectory && n > 1)
                throw new Grpc.Core.RpcException(new Grpc.Core.Status(Grpc.Core.StatusCode.Unavailable, "probe dead"));
            if (_probeDelay > TimeSpan.Zero && n > 1)
            {
                if (_time is null)
                    await Task.Delay(_probeDelay, context.CancellationToken);
                else
                {
                    var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    using var timer = _time.CreateTimer(_ => tcs.TrySetResult(), null, _probeDelay, Timeout.InfiniteTimeSpan);
                    Interlocked.Increment(ref _probeDelaysArmed);   // AFTER the timer exists: an advance after this fires it
                    await tcs.Task.WaitAsync(context.CancellationToken);
                }
            }
            lock (_gate)
            {
                var traj = new CascadeTrajectory { CascadeId = _cascadeId };
                traj.Steps.AddRange(_steps);
                return new GetCascadeTrajectoryResponse
                {
                    Trajectory = traj,
                    NumTotalSteps = (uint)_steps.Count,
                };
            }
        }

        public override Task<SendUserCascadeMessageResponse> SendUserCascadeMessage(
            SendUserCascadeMessageRequest request, ServerCallContext context)
        {
            if (ThrowOnSend) throw new RpcException(new Status(StatusCode.Internal, "send failed"));
            lock (_gate)
            {
                LastSentText = request.Items.Count > 0 ? request.Items[0].Text : null;
                LastSentModel = request.CascadeConfig?.PlannerConfig?.RequestedModel?.Model;
                if (!SendAppendsNoStep)
                    _steps.Add(new CascadeStep { Kind = 14, UserInput = new CascadeUserInput { Text = LastSentText ?? "" } });
            }
            OnSend?.Invoke(LastSentText ?? "");
            return Task.FromResult(new SendUserCascadeMessageResponse());
        }

        public override async Task<WaitForConversationFullyIdleResponse> WaitForConversationFullyIdle(
            WaitForConversationFullyIdleRequest request, ServerCallContext context)
        {
            if (_waitPlan is null)
            {
                // Legacy behavior (back-compat for the existing tests): wait the scripted delay, then reply.
                await Task.Delay(_idleDelay, context.CancellationToken);
                lock (_gate)
                    _steps.Add(new CascadeStep { Kind = 15, AssistantOutput = new CascadeAssistantOutput { Text = _replyText } });
                return new WaitForConversationFullyIdleResponse { TimedOut = false };
            }

            var idx = Interlocked.Increment(ref _waitCalls) - 1;
            var step = _waitPlan[Math.Min(idx, _waitPlan.Count - 1)];
            lock (_gate)
            {
                for (var i = 0; i < step.AppendSteps; i++)
                    _steps.Add(new CascadeStep { Kind = 5, AssistantOutput = new CascadeAssistantOutput { Text = "progress" } });
                if (step.AppendAfter is { } after)
                    _steps.Add(after.Clone());
                if (step.GoesIdle)
                {
                    _steps.Add(new CascadeStep { Kind = 15, AssistantOutput = new CascadeAssistantOutput { Text = _replyText } });
                    if (TrailingToolStep) _steps.Add(new CascadeStep { Kind = 5 });
                    return new WaitForConversationFullyIdleResponse { TimedOut = false };
                }
            }
            if (step.ServerTimesOut)
                return new WaitForConversationFullyIdleResponse { TimedOut = true };

            // Never idle this window: block until the client's per-window CancelAfter cancels the call.
            Interlocked.Increment(ref _blockedWindows);
            _waitBlockedTcs.TrySetResult();
            await Task.Delay(Timeout.Infinite, context.CancellationToken);
            return new WaitForConversationFullyIdleResponse { TimedOut = false }; // unreachable
        }

        public override Task<GetAllCascadeTrajectoriesResponse> GetAllCascadeTrajectories(
            GetAllCascadeTrajectoriesRequest request, ServerCallContext context)
        {
            var resp = new GetAllCascadeTrajectoriesResponse();
            resp.TrajectorySummaries[_cascadeId] = new CascadeTrajectorySummary
            {
                LastModifiedTime = Google.Protobuf.WellKnownTypes.Timestamp.FromDateTimeOffset(DateTimeOffset.UtcNow),
            };
            return Task.FromResult(resp);
        }

        public override Task<GetAvailableModelsResponse> GetAvailableModels(
            FetchAvailableModelsRequest request, ServerCallContext context)
        {
            System.Threading.Interlocked.Increment(ref _catalogCalls);
            if (_throwCatalogUnavailable)
                throw new RpcException(new Status(StatusCode.Unavailable, "catalog down"));
            if (_catalog is null)
                throw new RpcException(new Status(StatusCode.Unimplemented, "older agy"));
            return Task.FromResult(new GetAvailableModelsResponse { AvailableModels = _catalog });
        }
    }

    private static async Task<WebApplication> StartFakeAsync(FakeAskLs fake)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(o => o.ConfigureEndpointDefaults(lo => lo.Protocols = HttpProtocols.Http2));
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddGrpc();
        builder.Services.AddSingleton(fake);
        var app = builder.Build();
        app.MapGrpcService<FakeAskLs>();
        await app.StartAsync();
        return app;
    }

    // Gap-1 (boot-race caller-cancel): GetAllCascadeTrajectories blocks INDEFINITELY (not a fixed delay) so a
    // precise CancelAfter on the caller token deterministically lands mid-call. Mirrors the pattern already used by
    // AgyViewIntegrationTests.HangingMapFakeLs (which uses a fixed 30s delay for a different assertion — a
    // sub-boot-budget wall-clock bound). This variant needs a truly indefinite block, hence the separate class.
    private sealed class HangingDiscoveryFakeLs : LanguageServerService.LanguageServerServiceBase
    {
        // Signalled the instant this handler is genuinely blocked, so the test can cancel the caller token only
        // once it is certain AskAsync is truly parked in ConnectAndResolveAsync's discovery call — never racing a
        // fixed delay against cold gRPC-channel setup time.
        private readonly TaskCompletionSource _blockedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task BlockedSignal => _blockedTcs.Task;

        public override async Task<GetAllCascadeTrajectoriesResponse> GetAllCascadeTrajectories(
            GetAllCascadeTrajectoriesRequest request, ServerCallContext context)
        {
            _blockedTcs.TrySetResult();
            await Task.Delay(Timeout.Infinite, context.CancellationToken);
            return new GetAllCascadeTrajectoriesResponse(); // unreachable
        }
    }

    // Generic sibling of StartFakeAsync(FakeAskLs) for hosting a DIFFERENT fake service type (e.g.
    // HangingDiscoveryFakeLs). C# prefers the non-generic overload above when the argument IS a FakeAskLs, so
    // existing call sites are unaffected.
    private static async Task<WebApplication> StartFakeAsync<T>(T fake) where T : LanguageServerService.LanguageServerServiceBase
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(o => o.ConfigureEndpointDefaults(lo => lo.Protocols = HttpProtocols.Http2));
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddGrpc();
        builder.Services.AddSingleton(fake);
        var app = builder.Build();
        app.MapGrpcService<T>();
        await app.StartAsync();
        return app;
    }

    /// <summary>Write a throwaway artifact for the driver to derive an echo target from. The driver now
    /// reads the file itself, so a test that wants an echo must provide a FILE, not a string.</summary>
    private static string WriteArtifact(string dir, string content)
    {
        var path = Path.Combine(dir, "artifact-" + Guid.NewGuid().ToString("N") + ".md");
        File.WriteAllText(path, content);
        return path;
    }

    /// <summary>A workspace that passes D-shield: .clavity/.gitignore holds a bare '*'.</summary>
    private static string ShieldedWorkspace(string dir)
    {
        var root = Path.Combine(dir, "ws");
        Directory.CreateDirectory(Path.Combine(root, ".clavity"));
        File.WriteAllText(Path.Combine(root, ".clavity", ".gitignore"), "*\n");
        return root;
    }

    /// <summary>Stand-in for the peer: read the path and nonce from the request block, write <paramref name="body"/>.</summary>
    private static Action<string> PeerWrites(string body, string? nonceOverride = null) => sent =>
    {
        var lines = sent.Split('\n');
        var path = lines.Single(l => l.EndsWith(".md", StringComparison.Ordinal) && Path.IsPathRooted(l));
        var nonce = lines[^1][PeerReplyFile.NonceLinePrefix.Length..];
        File.WriteAllText(path, PeerReplyFile.NonceLinePrefix + (nonceOverride ?? nonce) + "\n\n" + body);
    };

    private const string GoodReport = "report\n\nthe last line of the artifact\n\n[VERDICT: ALIGNED]";

    private static int PortOf(WebApplication app) => new Uri(app.Urls.Single()).Port;

    private static string SetUpAgyDir(int port, out string cliLog)
    {
        var dir = Path.Combine(Path.GetTempPath(), "clavity-agyask-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        cliLog = Path.Combine(dir, "cli.log");
        File.WriteAllText(cliLog,
            $"I0628 09:29:34.284332 16268 server.go:517] Language server listening on random port at {port - 1} for HTTPS (gRPC)\n" +
            $"I0628 09:29:34.290337 16268 server.go:525] Language server listening on random port at {port} for HTTP\n");
        return dir;
    }

    [Fact]
    public async Task AskAsync_returns_answer_from_the_trailing_assistant_step()
    {
        var initial = new[] { new CascadeStep { Kind = 14, UserInput = new CascadeUserInput { Text = "original" } } };
        var fake = new FakeAskLs("conv-1", "agy reply here", TimeSpan.FromMilliseconds(50), initial);

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var reply = await view.AskAsync("please do X");

            Assert.Equal("please do X", fake.LastSentText);
            Assert.Equal("agy reply here", reply.Answer);  // the trailing assistant step
            Assert.Equal("conv-1", reply.CascadeId);
            Assert.NotEmpty(reply.Activity);               // complete record: our user step + the assistant reply
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task AskAsync_sends_only_the_raw_ask_and_withholds_the_golden_header_from_the_peer()
    {
        // T4b (audience split): the golden header is DRIVER guidance now, delivered via TryTakeGuidanceBlock —
        // it must never reach the peer over the wire.
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), Array.Empty<CascadeStep>());

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        var headerFile = Path.Combine(dir, GoldenHeader.SeedFileName);
        File.WriteAllText(headerFile, "DRIVING RULE: scope to judgment");
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, GoldenHeaderDir = dir });
            await view.AskAsync("please review");

            Assert.Equal("please review", fake.LastSentText);
            Assert.DoesNotContain("DRIVING RULE: scope to judgment", fake.LastSentText);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task Ask_withholds_the_escalation_index_from_the_peer_even_when_index_set()
    {
        // T4b (audience split): the escalation index is DRIVER guidance now (delivered via
        // TryTakeGuidanceBlock), not peer-facing content.
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), Array.Empty<CascadeStep>());

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        var headerFile = Path.Combine(dir, GoldenHeader.SeedFileName);
        File.WriteAllText(headerFile, "SEED-BODY");
        var manualsDir = Directory.CreateTempSubdirectory().FullName;
        var manualPath = Path.Combine(manualsDir, "agy-assumptions.md");
        File.WriteAllText(manualPath, "detail");
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                GoldenHeaderDir = dir,
                EscalationIndex = EscalationIndex.Build(manualsDir),   // built once, as Program.cs does
            });
            await view.AskAsync("please review");

            Assert.Equal("please review", fake.LastSentText);
            Assert.DoesNotContain("SEED-BODY", fake.LastSentText);
            Assert.DoesNotContain(manualPath, fake.LastSentText);
            Assert.DoesNotContain("escalation index", fake.LastSentText, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(dir, true);
            Directory.Delete(manualsDir, true);
        }
    }

    [Fact]
    public async Task TryTakeGuidanceBlock_returns_the_golden_header_and_escalation_index_withheld_from_the_peer()
    {
        // T4b: everything withheld from the wire above must instead surface once to the DRIVER on this channel.
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), Array.Empty<CascadeStep>());

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        var headerFile = Path.Combine(dir, GoldenHeader.SeedFileName);
        File.WriteAllText(headerFile, "SEED-BODY");
        var manualsDir = Directory.CreateTempSubdirectory().FullName;
        var manualPath = Path.Combine(manualsDir, "agy-assumptions.md");
        File.WriteAllText(manualPath, "detail");
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                GoldenHeaderDir = dir,
                EscalationIndex = EscalationIndex.Build(manualsDir),   // built once, as Program.cs does
            });
            await view.AskAsync("please review");

            var block = view.TryTakeGuidanceBlock();
            Assert.NotNull(block);
            Assert.StartsWith("[driver_guidance]", block);
            Assert.Contains(DriverCheatsheet.BaselineFloor, block);   // no cheatsheet file in this dir -> floor
            Assert.Contains("SEED-BODY", block);
            Assert.Contains(manualPath, block);
            Assert.Contains("escalation index", block, StringComparison.OrdinalIgnoreCase);

            // T4a composition-order pin: Contains alone does not pin ORDER. The canonical section order
            // (panel F5) is cheatsheet -> golden header (SEED+GROWTH) -> escalation index, so the header
            // (GROWTH) must precede the index (ESCALATION). Rust has no index, so this three-way order is
            // C#-only and was unpinned until here.
            var floorPos = block!.IndexOf(DriverCheatsheet.BaselineFloor, StringComparison.Ordinal);
            var headerPos = block.IndexOf("SEED-BODY", StringComparison.Ordinal);
            var indexPos = block.IndexOf("escalation index", StringComparison.OrdinalIgnoreCase);
            Assert.True(floorPos < headerPos && headerPos < indexPos,
                $"canonical order must be cheatsheet -> header -> escalation index; got floor@{floorPos} header@{headerPos} index@{indexPos}: {block}");

            Assert.Null(view.TryTakeGuidanceBlock());   // once-per-process: second call returns null.
        }
        finally
        {
            Directory.Delete(dir, true);
            Directory.Delete(manualsDir, true);
        }
    }

    // F1 (panel finding): the golden-header dir and the escalation index are INDEPENDENT toggles. An index with
    // no header dir configured must still ride to the driver — it must NOT be dropped just because there is no
    // golden-header dir to read a cheatsheet/header from. TryTakeGuidanceBlock does no network I/O, so a bogus
    // CliLogPath is fine here — neither AskAsync nor LookAsync is invoked.
    [Fact]
    public void TryTakeGuidanceBlock_survives_a_null_golden_header_dir_when_escalation_index_is_set()
    {
        var view = new AgyView(new AgyViewOptions
        {
            CliLogPath = "unused-in-this-test",
            GoldenHeaderDir = null,
            EscalationIndex = "## agy knowledge — escalation index\n- x",
        });

        var block = view.TryTakeGuidanceBlock();

        Assert.NotNull(block);
        Assert.Contains("## agy knowledge — escalation index\n- x", block);
    }

    // PARITY GAP CLOSED 2026-08-27. DriverCheatsheet.DegradedWarningPrefix is added to the delivered block at
    // AgyView.cs:97 so an anomalous degrade is OBSERVABLE to the driver and not merely an eprintln nobody reads
    // (panel F2). clavity-classic pins that end to end in ask_stdout_warns_when_driver_cheatsheet_is_over_cap;
    // dotnet pinned it NOWHERE — deleting line 97 reddened no dotnet test. Asked the guard-law question directly:
    // "which test goes red if I delete this?" The answer was "none", so here is one.
    [Fact]
    public void TryTakeGuidanceBlock_leads_with_the_degrade_warning_when_the_cheatsheet_GROWTH_is_unusable()
    {
        var dir = Path.Combine(Path.GetTempPath(), "clavity-degrade-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            // Present-but-empty is an ANOMALOUS degrade: the region exists and cannot be used.
            File.WriteAllText(Path.Combine(dir, DriverCheatsheet.GrowthFileName), "");
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = "unused-in-this-test",
                GoldenHeaderDir = dir,
                EscalationIndex = null,
            });

            var block = view.TryTakeGuidanceBlock();

            Assert.NotNull(block);
            Assert.Contains(DriverCheatsheet.DegradedWarningPrefix, block);
            Assert.Contains(DriverCheatsheet.BaselineFloor, block);
        }
        finally { try { Directory.Delete(dir, true); } catch { /* best effort */ } }
    }

    // Branch G (docs/backlog/cheatsheet-reaches-live-path-before-the-human-gate.md): the MEASUREMENT that opened the
    // branch, as a test. A growth file written directly to the live name - no curate-commit, no sidecar, no
    // approval - must NOT be delivered. RED on the pre-branch reader (the sentinel was delivered, degraded=false).
    [Fact]
    public void TryTakeGuidanceBlock_degrades_a_cheatsheet_GROWTH_that_lacks_a_sidecar()
    {
        var dir = Path.Combine(Path.GetTempPath(), "clavity-g-nosidecar-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, DriverCheatsheet.GrowthFileName), "- SENTINEL-G-UNAPPROVED\n");
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = "unused-in-this-test",
                GoldenHeaderDir = dir,
                EscalationIndex = null,
            });

            var block = view.TryTakeGuidanceBlock();

            Assert.NotNull(block);
            Assert.DoesNotContain("SENTINEL-G-UNAPPROVED", block);
            Assert.Contains(DriverCheatsheet.DegradedWarningPrefix, block);
            Assert.Contains(DriverCheatsheet.BaselineFloor, block);
        }
        finally { try { Directory.Delete(dir, true); } catch { /* best effort */ } }
    }

    // The sanctioned path: published through the verb, the rule is delivered with no degrade warning.
    [Fact]
    public void TryTakeGuidanceBlock_delivers_a_cheatsheet_GROWTH_published_through_curate_commit_cheatsheet()
    {
        var dir = Path.Combine(Path.GetTempPath(), "clavity-g-published-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var rc = CliVerbs.CurateCommit(dir, new MemoryStream(System.Text.Encoding.UTF8.GetBytes("- SENTINEL-G-PUBLISHED\n")), TextWriter.Null, cheatsheet: true);
            Assert.Equal(0, rc);
            // The delivered block carries BOTH regions (golden header and cheatsheet), so a block-contains assertion
            // alone cannot see a mis-route (measured in the dry run: the swapped-target mutant left this row green).
            // Pin the LOCATION: the cheatsheet file and its sidecar exist, the golden-header growth does not.
            Assert.True(File.Exists(Path.Combine(dir, DriverCheatsheet.GrowthFileName) + ".sha256"));
            Assert.False(File.Exists(GoldenHeader.GrowthPath(dir)));
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = "unused-in-this-test",
                GoldenHeaderDir = dir,
                EscalationIndex = null,
            });

            var block = view.TryTakeGuidanceBlock();

            Assert.NotNull(block);
            Assert.Contains("SENTINEL-G-PUBLISHED", block);
            Assert.Contains(DriverCheatsheet.BaselineFloor, block); // test-audit MG-1: growth is APPENDED to the floor
            Assert.DoesNotContain(DriverCheatsheet.DegradedWarningPrefix, block);
        }
        finally { try { Directory.Delete(dir, true); } catch { /* best effort */ } }
    }

    // F1: with NEITHER source present, there is nothing to deliver, so the block stays null (and — per the
    // existing once-per-process contract — this bail-out must not itself consume the delivery gate, though that
    // is covered by the once-per-process assertion above; here we just pin the null result).
    [Fact]
    public void TryTakeGuidanceBlock_returns_null_when_neither_header_dir_nor_escalation_index_is_set()
    {
        var view = new AgyView(new AgyViewOptions
        {
            CliLogPath = "unused-in-this-test",
            GoldenHeaderDir = null,
            EscalationIndex = null,
        });

        Assert.Null(view.TryTakeGuidanceBlock());
    }

    [Fact]
    public void Driver_guidance_block_has_a_documented_inherent_bound()
    {
        // F3: no explicit total cap; the composed block is bounded because every section is. Pin the arithmetic
        // so a future per-region cap bump forces re-examination of the bound instead of silently growing the
        // delivered block. cheatsheet <= DriverCheatsheet.MaxBytes; header <= GoldenHeader.MaxBytes (combined);
        // escalation index < 1 KiB by construction; warning + separators < 256 B.
        //
        // RE-EXAMINED AND RAISED 34 KiB -> 50 KiB on 2026-08-27. This tripwire did exactly its job: raising
        // GoldenHeader.MaxBytes from 16 to 32 KiB turned it red, which is the forced re-examination, not an
        // obstacle to route around. New arithmetic: 16384 + 32768 + 1024 + 256 = 50,432 B (49.25 KiB).
        //
        // WHAT THE BOUND IS FOR, restated because the number alone does not carry it: this block is prepended
        // to EVERY ask, once per process, so the bound is the worst-case TOKEN charge on the user's agent in
        // every session — roughly 12k tokens at 50 KiB. It is not a memory-safety limit. Raise it only with a
        // measured reason, and record the reason here rather than only in a commit message.
        const int indexBound = 1024;
        const int warningAndSeparators = 256;
        var inherent = DriverCheatsheet.MaxBytes + GoldenHeader.MaxBytes + indexBound + warningAndSeparators;
        Assert.True(inherent <= 50 * 1024, $"driver-guidance inherent bound grew to {inherent} B; re-examine panel finding F3");
    }

    [Fact]
    public async Task AskAsync_returns_reply_when_agy_progresses_across_several_stall_windows()
    {
        // The regression this whole change exists to fix: agy still advancing across windows must NOT be abandoned.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false), // window 1: +1 step, window elapses
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false), // window 2: +1 step, elapses
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),  // window 3: idle -> reply
        };
        var fake = new FakeAskLs("conv-1", "final answer", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero, // unbounded: prove progress alone carries the wait
            });
            var reply = await view.AskAsync("do a long thing");
            Assert.Equal("final answer", reply.Answer);
            Assert.Equal(3, fake.WaitCalls); // 2 progress windows + 1 idle
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_reports_liveness_once_per_elapsed_window_with_a_monotonic_value()
    {
        // The wait can outlast an MCP client's tool-call timeout, and before this it ran SILENT — the client saw
        // nothing between send and reply. This pins the observable contract of the liveness reports:
        //   1. one report per ELAPSED window (a window that goes idle produces none — nothing to report),
        //   2. Window strictly increasing, because the MCP progress contract requires the relayed value to increase
        //      and neither step count can carry that (a window with no agy activity leaves both unchanged),
        //   3. NewSteps discounting our own injected user step, so "0 new steps" means agy really did nothing.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false), // window 1 elapses: +1 step
            new FakeAskLs.WaitStep(AppendSteps: 2, GoesIdle: false), // window 2 elapses: +2 more
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),  // goes idle: NO report for this one
        };
        var fake = new FakeAskLs("conv-1", "final answer", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var progress = new CollectingProgress<AgyWaitProgress>();
            var reply = await view.AskAsync("do a long thing", progress: progress);

            Assert.Equal("final answer", reply.Answer);

            var reports = progress.Reports;
            Assert.Equal(2, reports.Count);                       // two ELAPSED windows, not three waits

            Assert.Equal(1, reports[0].Window);                   // monotonic, 1-based
            Assert.Equal(2, reports[1].Window);
            Assert.Equal(1, reports[0].NewSteps);                 // +1, our own user step discounted
            Assert.Equal(3, reports[1].NewSteps);                 // +1 then +2, cumulative

            // TotalSteps pinned to its EXACT value, not merely to being larger than the previous one. The empty
            // initial trajectory plus our injected Kind-14 user step makes total 1, then +1 and +2 give 2 and 4.
            // A `>` comparison is satisfied by ANY increasing quantity: swapping `total` for `window` at
            // AgyView.cs:292 yields 1 and 2, still strictly increasing, so the old assertion stayed green while
            // the field reported the wrong number entirely (AGY-TEST-AUDIT gap 3).
            Assert.Equal(2, reports[0].TotalSteps);
            Assert.Equal(4, reports[1].TotalSteps);

            // Elapsed is asserted only for being POPULATED, which is the assertion that can actually fail. An
            // earlier `Elapsed >= Elapsed` comparison between two reports was removed and its removal was right -
            // Elapsed is DateTime.UtcNow - start sampled later each iteration, so that ordering held BY
            // CONSTRUCTION and no mutation could break it. This is a DIFFERENT claim: that the field carries a
            // real duration at all. Hardcoding TimeSpan.Zero at AgyView.cs:292 passed every assertion in this
            // suite before this line existed (AGY-TEST-AUDIT gap 2).
            Assert.True(reports[0].Elapsed > TimeSpan.Zero, "Elapsed must carry a real duration, not a placeholder");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_reports_the_final_window_of_a_wait_that_is_about_to_stall()
    {
        // A stalling wait must report the window it died on — that last report is what says WHERE it stopped. If the
        // report were emitted only on the keep-waiting branch, a stall would produce zero reports and the operator
        // would learn nothing from the one case they most need to diagnose.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(120),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var progress = new CollectingProgress<AgyWaitProgress>();
            await Assert.ThrowsAsync<AgyModalHangException>(() => view.AskAsync("stall me", progress: progress));

            var reports = progress.Reports;
            Assert.Single(reports);
            Assert.Equal(1, reports[0].Window);
            Assert.Equal(0, reports[0].NewSteps);   // agy did nothing: the +1 discount is what makes this 0, not 1
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_survives_a_progress_sink_that_throws()
    {
        // Reporting is observational. A caller whose sink throws must not thereby convert a working ask into a
        // failure — the reply is the product, the report is a courtesy.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),
        };
        var fake = new FakeAskLs("conv-1", "final answer", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var sink = new ThrowingProgress();
            var reply = await view.AskAsync("do a long thing", progress: sink);
            Assert.Equal("final answer", reply.Answer);
            // Without this the test is VACUOUS: delete the report call and the sink never throws, nothing is
            // swallowed, and the assertion above still passes. Capstone R3 found exactly that.
            Assert.True(sink.Invocations > 0, "the sink must actually have been invoked for the swallow to mean anything");
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Throws on every report AND counts them. The count is load-bearing: a test that only asserts the
    /// ask succeeded would pass on a build that stopped reporting entirely, because a sink that is never called
    /// never throws and nothing is swallowed. Asserting Invocations &gt; 0 is what makes it able to fail.</summary>
    private sealed class ThrowingProgress : IProgress<AgyWaitProgress>
    {
        public int Invocations;
        public void Report(AgyWaitProgress value)
        {
            Interlocked.Increment(ref Invocations);
            throw new InvalidOperationException("sink is broken");
        }
    }

    /// <summary>Throws a cancellation the sink generated for its OWN reasons - an internal transport timeout -
    /// while the caller's token stays live. TaskCanceledException DERIVES from OperationCanceledException, which is
    /// exactly why a type-based filter got this wrong.</summary>
    private sealed class SinkTimesOutProgress : IProgress<AgyWaitProgress>
    {
        public int Invocations;
        public void Report(AgyWaitProgress value)
        {
            Interlocked.Increment(ref Invocations);
            throw new TaskCanceledException("the sink's own transport timed out");
        }
    }

    /// <summary>Cancels the caller's token and then throws a genuine cancel WRAPPED in an AggregateException, the
    /// shape a sink produces when it bridges async with .Result/.Wait(). A type-based filter swallowed this.</summary>
    private sealed class CancelsCallerThenThrowsWrapped(CancellationTokenSource cts) : IProgress<AgyWaitProgress>
    {
        public void Report(AgyWaitProgress value)
        {
            cts.Cancel();
            throw new AggregateException(new OperationCanceledException("wrapped by a .Result bridge"));
        }
    }

    [Fact]
    public async Task AskAsync_swallows_a_sinks_OWN_cancellation_when_the_caller_did_not_cancel()
    {
        // Capstone R2: a sink whose internal transport times out throws TaskCanceledException, which DERIVES from
        // OperationCanceledException. The earlier type-based filter let that escape and failed a perfectly live ask
        // on a cancellation that never happened. Keying on the caller's token is what makes this swallowable.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),
        };
        var fake = new FakeAskLs("conv-1", "final answer", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var sink = new SinkTimesOutProgress();
            var reply = await view.AskAsync("do a long thing", progress: sink);
            Assert.Equal("final answer", reply.Answer);
            Assert.True(sink.Invocations > 0, "the sink must actually have been invoked for the swallow to mean anything");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_surfaces_a_CLEAN_cancellation_when_the_sink_throws_after_the_caller_cancelled()
    {
        // Capstone R2, the other direction: when the caller HAS cancelled, nothing the sink throws may hide it -
        // including a cancel WRAPPED in an AggregateException, which is what a sink bridging async with .Result
        // produces and which the earlier type-based filter swallowed outright.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),
        };
        var fake = new FakeAskLs("conv-1", "final answer", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            using var cts = new CancellationTokenSource();
            // A caller who cancels must get a CANCELLATION - never the sink's crash. The sink here cancels the
            // caller's token and then throws an AggregateException; that throw must be swallowed like any other, and
            // the cancellation must reach the caller through the loop's own linked windowCts. An earlier version of
            // this test asserted the AggregateException ESCAPED, which enforced exactly the F3 violation capstone R3
            // identified: a cancelled ask faulting with an unrelated exception instead of cancelling.
            var ex = await Record.ExceptionAsync(() => view.AskAsync(
                "do a long thing", progress: new CancelsCallerThenThrowsWrapped(cts), cancellationToken: cts.Token));

            // The shape a caller-cancel takes here is the file's ESTABLISHED one, asserted the same way the existing
            // "propagates a caller cancel" tests assert it: gRPC surfaces a cancelled call as RpcException{Cancelled}
            // wrapping an OperationCanceledException, so both forms are legitimate. Naming only one would make this
            // test brittle against which layer happens to observe the cancel first.
            Assert.NotNull(ex);
            Assert.IsNotType<AggregateException>(ex);   // the sink's throw must NOT be what reaches the caller
            Assert.True(ex is OperationCanceledException or RpcException { StatusCode: StatusCode.Cancelled },
                $"a cancelled ask must surface a cancellation, not the sink's crash; got: {ex}");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_stalls_after_exactly_one_window_when_agy_makes_no_progress()
    {
        // F5 regression guard: a dead agy (no steps after our send) stalls at 1x the window, NOT 2x. If lastProgress
        // were seeded with `before` (not before+1), the caller's own injected user step would read as progress and
        // push the stall to a second window.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => view.AskAsync("hello"));
            Assert.Equal(IdleLimit.Stall, ex.Report.Limit);
            Assert.Equal(1, fake.WaitCalls); // exactly ONE window
            // Absorbed diagnostic coverage from the old timeout test: agy produced nothing.
            Assert.NotNull(ex.Diagnostic);
            Assert.Equal(0, ex.Diagnostic!.NewAgySteps);
            Assert.Equal("user", ex.Diagnostic.LastStepClass);
            // R5 F10 guard: the diagnostic is built from the probe we already fetched — pre-send before-trajectory
            // + the one probe ONLY, no redundant third fetch (pre-F10 code did before+probe+diagnostic = 3).
            Assert.Equal(2, fake.TrajectoryCalls);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_reports_absolute_max_when_agy_progresses_forever_past_the_budget()
    {
        // agy advances every window and never idles -> the absolute-max backstop stops it with limit=absolute_max.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false) }; // reused every window
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                // Scaled up 5x from 100ms/250ms. The RATIO is what this test needs (a budget worth ~3 windows);
                // the MAGNITUDE is what keeps it honest on a loaded machine. `lastProbe` starts null at
                // AgyView.cs:234 and the budget check at :240-244 runs on the FIRST iteration, before any probe -
                // so if the process stalls for longer than the whole budget between AgyView.cs:232 and :242 (a GC
                // pause or thread-pool starvation on busy CI), the ask throws with a NULL diagnostic and the
                // Assert.NotNull below fails for a reason that has nothing to do with the behaviour under test.
                // At 250ms that needed only a quarter-second hiccup. This is a flake this test's OLD assertions
                // could not have: they checked only Limit, which is AbsoluteMax on that early path too.
                IdleStallWindow = TimeSpan.FromMilliseconds(500),
                IdleAbsoluteMax = TimeSpan.FromMilliseconds(1500), // exhausts after ~3 windows
            });
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => view.AskAsync("runaway"));
            Assert.Equal(IdleLimit.AbsoluteMax, ex.Report.Limit);
            // The diagnostic is the WHOLE operator payload on a runaway: it is the only thing that says where agy
            // was when the budget killed it. The stall test above asserts all of this; this one asserted only the
            // Limit, so dropping the probe left the suite green while handing the operator a blind hang exception -
            // the one failure they most need to debug (AGY-TEST-AUDIT gap 4).
            //
            // ROUTE MATTERS: there are TWO absolute-max throws and this test reaches only ONE. agy progresses in
            // every window here, so the no-progress branch at AgyView.cs:323 is unreachable; this exits at the
            // loop-top budget check, AgyView.cs:244, which passes `lastProbe`. Measured, not assumed: mutating
            // :323 to BuildModalHang(null, ...) leaves this test GREEN, and mutating :244 turns it red. The peer
            // that found this gap cited :323 - the finding was real, the line was the wrong one of the two, and
            // the sibling route is pinned by the budget-clamped test below.
            Assert.NotNull(ex.Diagnostic);
            // The semantic INVERSE of the stall case, which pins NewAgySteps == 0 and LastStepClass "user": here
            // agy really was advancing, and the last thing it did was a Kind-5 tool step, never our own user step.
            // An exact NewAgySteps count would be timing-bound (how many 100ms windows fit a 250ms budget);
            // "agy advanced at all" is both stable and the claim that distinguishes this path from a stall.
            Assert.True(ex.Diagnostic!.NewAgySteps > 0, "a runaway advanced; 0 new steps would be the STALL case");
            Assert.Equal("tool", ex.Diagnostic.LastStepClass);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_reports_absolute_max_not_stall_when_a_budget_clamped_window_finds_no_progress()
    {
        // agy panel round 3 guard: window 1 progresses (resets the stall window), then the absolute-max budget
        // clamps window 2 to the short remainder, which elapses with NO progress. The label MUST be absolute_max
        // (the budget was the binding cap), NOT stall (which would tell the operator to raise the wrong knob).
        // This FAILS on the pre-fix code, which threw Stall unconditionally in the no-progress branch.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false), // window 1: progresses
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false), // window 2 (budget-clamped): no progress
        };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            // ROADMAP section 106: the clock is VIRTUAL. The ratio that MAKES this test what it is - window 1 fits inside the
            // budget and window 2 is clamped to the remainder - is kept (10 min / 15 min, the old 1000 ms / 1500 ms times 600), and
            // nothing now depends on how long an RPC round trip takes: the fake clock moves only on Advance. The windows are
            // minutes on purpose: a production timer that ignored the injected clock would need real minutes, so VirtualClock.RealBound
            // expires and the test fails, instead of passing after a real second. The fake starts at the real now because its
            // default (the year 2000) would make a stray read of the real clock look "past" every fake deadline.
            var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
            var progress = new CollectingProgress<AgyWaitProgress>();
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                TimeProvider = time,
                IdleStallWindow = TimeSpan.FromMinutes(10),
                IdleAbsoluteMax = TimeSpan.FromMinutes(15), // window 1 (10 min) < 15 min; window 2 clamps to the 5 min remainder
            });
            var ask = view.AskAsync("progress then quit", progress: progress);
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 1); time.Advance(TimeSpan.FromMinutes(10));   // window 1 ends by OUR timer, and progressed
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 2); time.Advance(TimeSpan.FromMinutes(5));    // window 2 was clamped to the 5 min remainder: this elapses it
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => ask.WaitAsync(VirtualClock.RealBound));
            Assert.Equal(IdleLimit.AbsoluteMax, ex.Report.Limit);
            // Exact under a virtual clock: the report's elapsed (AgyView BuildModalHang) and each progress report's elapsed
            // are the clock reads the budget arithmetic used, so a read of the wrong clock cannot hide behind a tolerance.
            Assert.Equal(TimeSpan.FromMinutes(15), ex.Report.Elapsed);
            Assert.Equal(new[] { TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(15) }, progress.Reports.Select(r => r.Elapsed));
            // The SECOND absolute-max route (AgyView.cs:323, the no-progress branch, which passes `probe`). Its
            // sibling above covers :244 only, and a fix applied to one route while the other kept shipping a
            // blind diagnostic is precisely the half-fix this suite keeps re-learning.
            //
            // The exact count holds because the plan is exactly two windows, so agy contributes exactly one step.
            // That is a claim about the PLAN, not an unconditional one: a stall longer than the whole budget
            // would exit at :244 before this route is reached, and then neither the count nor the route would be
            // what this test names. The widened budget above is what makes that a theoretical case rather than a
            // CI flake - the earlier version of this comment called it "deterministic" flatly, which was wrong.
            Assert.NotNull(ex.Diagnostic);
            Assert.Equal(1, ex.Diagnostic!.NewAgySteps);
            Assert.Equal("tool", ex.Diagnostic.LastStepClass);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_reports_STALL_when_a_clamped_window_is_cut_short_by_the_servers_own_timeout()
    {
        // The other half of the limit rule, and the case that makes the rule non-trivial. Window 2 IS budget-
        // clamped, but the server returns its own inactivity timeout immediately instead of the window running
        // to its end - so the budget did NOT run out and there is still time left. The honest label is Stall.
        //
        // This is what forces the label to depend on BOTH "the budget was the binding cap" AND "the window
        // actually elapsed". A fix that keyed on the clamp alone would report absolute_max here, sending the
        // operator to raise a budget that was never the thing that stopped the wait.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false),                        // window 1: progresses
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, ServerTimesOut: true),  // window 2: server quits early
        };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            // ROADMAP section 106: this test failed 2 of 3 attempts on the windows-latest runner with `absolute_max` (CI run
            // 44232436767). With real 1000 ms / 1500 ms windows it tolerated only 500 ms of RPC overhead across three round
            // trips before the label test read the real clock past the budget. The clock is VIRTUAL now, so the label depends on
            // what the test advanced, never on how slow the runner was. 10 min / 15 min keep the old ratio (window 2 clamps to the
            // remainder); minutes rather than milliseconds so that a timer which ignored the injected clock fails by VirtualClock.RealBound
            // instead of passing slowly; the fake starts at the real now because its default (year 2000) would make a stray read
            // of the real clock look "past" every fake deadline.
            var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                TimeProvider = time,
                IdleStallWindow = TimeSpan.FromMinutes(10),
                IdleAbsoluteMax = TimeSpan.FromMinutes(15), // window 2 clamps to the 5 min remainder
            });
            var ask = view.AskAsync("server quits early");
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 1);   // window 1 is parked server-side, so the client already armed its timer
            time.Advance(TimeSpan.FromMinutes(10));         // window 1 ends and progressed; window 2 is clamped and the server quits at once
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => ask.WaitAsync(VirtualClock.RealBound));
            Assert.Equal(IdleLimit.Stall, ex.Report.Limit);
            // The fake clock moves only on Advance, so at the label it reads exactly 10 min: 10 min >= 15 min is false, whatever the runner did.
            Assert.Equal(TimeSpan.FromMinutes(10), ex.Report.Elapsed);
            Assert.NotNull(ex.Diagnostic);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_reports_absolute_max_when_the_stall_window_equals_the_budget_exactly()
    {
        // ROADMAP section 106 test audit (gap G1). The window is clamped when `remaining <= stallWindow`, and the boundary is
        // EQUAL: with stall window == budget the very first window has remaining == stallWindow, so the budget IS the binding
        // cap and a window that elapses with no progress must say absolute_max (the operator's knob is the budget, not the stall
        // window). A real clock can never construct that equality - a real elapsed time is never exactly zero - so before the
        // virtual clock `<=` could become `<` unseen. With `<` the window is not clamped and the label falls through to stall.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) };   // no progress, never idle
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                TimeProvider = time,
                IdleStallWindow = TimeSpan.FromMinutes(10),
                IdleAbsoluteMax = TimeSpan.FromMinutes(10),   // EQUAL to the stall window
            });
            var ask = view.AskAsync("stall equals budget");
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 1);
            time.Advance(TimeSpan.FromMinutes(10));           // the clamped window elapses; nothing progressed
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => ask.WaitAsync(VirtualClock.RealBound));
            Assert.Equal(IdleLimit.AbsoluteMax, ex.Report.Limit);
            Assert.Equal(TimeSpan.FromMinutes(10), ex.Report.Elapsed);
            Assert.Equal(1, fake.WaitCalls);                  // the budget ended the wait: no second window
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Wraps a FakeTimeProvider so that every TIMER fires <c>early</c> before its due time on the shared clock: the clock a
    /// read sees is then still short of the moment the timer claims (a slightly-early wakeup, the Windows ~15 ms timer resolution).</summary>
    private sealed class EarlyWakeTimeProvider(FakeTimeProvider inner, TimeSpan early) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => inner.GetUtcNow();
        public override long GetTimestamp() => inner.GetTimestamp();
        public override long TimestampFrequency => inner.TimestampFrequency;
        public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            => inner.CreateTimer(callback, state, dueTime > early ? dueTime - early : dueTime, period);
    }

    [Fact]
    public async Task AskAsync_reports_absolute_max_when_the_clamped_window_timer_fires_before_the_clock_reaches_the_budget()
    {
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) };   // no progress, never idle
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var (time, _) = VirtualClock.NewClock();
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                TimeProvider = new EarlyWakeTimeProvider(time, TimeSpan.FromSeconds(1)),
                IdleStallWindow = TimeSpan.FromMinutes(10),
                IdleAbsoluteMax = TimeSpan.FromMinutes(10),
            });
            var ask = view.AskAsync("early wakeup");
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 1);
            time.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(1));   // our window timer fires, the clock is 1 s short
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => ask.WaitAsync(VirtualClock.RealBound));
            Assert.Equal(IdleLimit.AbsoluteMax, ex.Report.Limit);
            Assert.Equal(TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(1), ex.Report.Elapsed);
            Assert.Equal(1, fake.WaitCalls);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_ends_without_another_window_when_the_budget_is_spent_exactly_at_the_loop_top()
    {
        // ROADMAP section 106 test audit (gap G2). The loop-top budget check is `remaining <= Zero`: when the elapsed time EQUALS
        // the budget the wait ends there, with no further window. With `<` an exactly-spent budget starts one more zero-length
        // window (a timer of zero cancels at once, the server is asked again, the probe reports again). The virtual clock is what
        // makes "exactly spent" constructible. The progress reports are the deterministic signal: one per window that ran. (The
        // fake's wait counter is not: a zero-length window may be cancelled before the request reaches the handler.)
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false) };   // progresses in every window, never idle
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
            var progress = new CollectingProgress<AgyWaitProgress>();
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                TimeProvider = time,
                IdleStallWindow = TimeSpan.FromMinutes(10),
                IdleAbsoluteMax = TimeSpan.FromMinutes(10),
            });
            var ask = view.AskAsync("budget spent exactly", progress: progress);
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 1);
            time.Advance(TimeSpan.FromMinutes(10));           // window 1 ends, progressed; the budget is now spent to the tick
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => ask.WaitAsync(VirtualClock.RealBound));
            Assert.Equal(IdleLimit.AbsoluteMax, ex.Report.Limit);
            Assert.Equal(TimeSpan.FromMinutes(10), ex.Report.Elapsed);
            Assert.Single(progress.Reports);                  // exactly one window reported; none after the budget was spent
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_reports_absolute_max_when_the_budget_is_GONE_even_though_the_server_ended_the_window()
    {
        // The case the clamp-and-elapsed rule gets wrong on its own. Window 2 IS budget-clamped, the SERVER
        // ends it early (so windowElapsed is false), and by the time the label is decided the budget has
        // nonetheless run out. Telling the operator "stall" here sends them to raise CLAVITY_AGY_IDLE_STALL_
        // SECONDS when the budget is the thing that is exhausted and only CLAVITY_AGY_IDLE_MAX_SECONDS can
        // help - the same mislabel, one case over.
        //
        // The probe delay is what makes this constructible at all. The label is decided AFTER the probe
        // returns, so a slow probe is what lets the budget expire while the server, not our window timer,
        // ended the wait. An earlier attempt without it measured limit=absolute_max for the wrong reason: the
        // clamped window won the race and windowElapsed was true, so the branch under test never ran.
        //
        // ROADMAP section 113: the clock is VIRTUAL (the old 500 / 1000 / 300 ms, scaled to minutes and with the arithmetic chosen so
        // the budget is spent EXACTLY, not "about"). The probe delay is a timer on the fake's own clock, so spending it is an advance.
        // Arithmetic, stall window 5 min / budget 10 min / probe delay 2.5 min:
        //   window 1  waits 5 (not clamped: remaining 10 > 5), progresses; probe delay 1 -> elapsed 7.5
        //   window 2  remaining 2.5 <= 5 -> CLAMPED to 2.5; server returns its own timeout at once (windowElapsed false, elapsed 7.5);
        //             probe delay 2 -> elapsed 10.0 >= 10. Budget gone, windowElapsed false: ONLY the label's right-hand side
        //             `(_time.GetUtcNow() - start) >= absoluteMax` can say absolute_max here.
        // Mutants: that right-hand side read from the real clock (the virtual clock starts five minutes before the real one and `start`
        // is a virtual read, so the real read gives about 5 minutes against a 10 minute budget), or `>=` made `>` (elapsed is EXACTLY
        // the budget), or dropped: each reports stall.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, ServerTimesOut: true),
        };
        var (time, _) = VirtualClock.NewClock();
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan,
                                 probeDelay: TimeSpan.FromMinutes(2.5), time: time);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                TimeProvider = time,
                IdleStallWindow = TimeSpan.FromMinutes(5),
                IdleAbsoluteMax = TimeSpan.FromMinutes(10),
            });
            var ask = view.AskAsync("budget gone");
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 1);
            time.Advance(TimeSpan.FromMinutes(5));       // window 1 ends by OUR timer and progressed
            await AwaitProbeDelayAsync(fake, ask, 1);
            time.Advance(TimeSpan.FromMinutes(2.5));     // probe delay 1 spent: elapsed 7.5
            await AwaitProbeDelayAsync(fake, ask, 2);    // window 2 (clamped to 2.5) was answered at once by the server
            time.Advance(TimeSpan.FromMinutes(2.5));     // probe delay 2 spent: elapsed exactly 10 = the budget
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => ask.WaitAsync(VirtualClock.RealBound));
            Assert.Equal(IdleLimit.AbsoluteMax, ex.Report.Limit);
            // The PRECONDITION, exact: the budget is gone to the tick, so this cannot pass for the wrong reason (it would be pinning a
            // bug if the budget were not exhausted at the decision).
            Assert.Equal(TimeSpan.FromMinutes(10), ex.Report.Elapsed);
            Assert.Equal(2, fake.ProbeDelaysArmed);
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Wait until the fake has ARMED probe delay number <paramref name="count"/> (its timer exists), failing fast with the ask's
    /// own exception when the ask ends first, and ending in OperationCanceledException at <see cref="VirtualClock.RealBound"/>.</summary>
    private static async Task AwaitProbeDelayAsync(FakeAskLs fake, Task ask, int count)
    {
        using var cts = new CancellationTokenSource(VirtualClock.RealBound);
        while (fake.ProbeDelaysArmed < count)
        {
            if (ask.IsCompleted)
            {
                await ask;   // rethrows ITS exception when it faulted
                throw new InvalidOperationException($"the ask finished before probe delay {count} was armed");
            }
            await Task.Delay(5, cts.Token);
        }
    }

    [Fact]
    public async Task AskAsync_fast_idle_returns_immediately_in_one_window()
    {
        // Happy path unchanged: the server reports idle on the first window -> reply, no stall machinery.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "quick", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog }); // defaults; unused (idles immediately)
            var reply = await view.AskAsync("hi");
            Assert.Equal("quick", reply.Answer);
            Assert.Equal(1, fake.WaitCalls);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_long_single_step_stalls_with_a_hint_naming_both_modal_and_long_step()
    {
        // F4 owned-tradeoff guard: a single long step holds the step count static -> stall, same as a true modal.
        // The hint names BOTH causes; the sent message is left intact (non-destructive).
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => view.AskAsync("compile the world"));
            Assert.Equal(IdleLimit.Stall, ex.Report.Limit);
            Assert.Contains("modal", ex.Report.Hint, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("long step", ex.Report.Hint, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("compile the world", fake.LastSentText);
        }
        finally { Directory.Delete(dir, true); }
    }

    // ---- Turn ended, but agy never went FULLY idle (live 2026-09-17: four `rg` commands with no path blocked on
    // stdin, auto-backgrounded, and held the conversation busy for 24 minutes after the reply step was DONE; the ask
    // returned possible_modal and the finished reply was never delivered). Wire facts in clavity.proto (status = 4,
    // assistant_output.tool_calls = 7).

    private const int DoneStatus = 3;

    /// <summary>A DONE planner step that requests NO tools: agy's turn is over.</summary>
    private static CascadeStep TurnEnd(string text) => new()
    {
        Kind = 15,
        Status = DoneStatus,
        AssistantOutput = new CascadeAssistantOutput { Text = text },
    };

    /// <summary>A planner step identical to <see cref="TurnEnd"/> except for ONE field, so each control isolates it.</summary>
    private static CascadeStep TurnEndWithToolCall(string text)
    {
        var s = TurnEnd(text);
        s.AssistantOutput.ToolCalls.Add(new CascadeToolCall());
        return s;
    }

    private static CascadeStep TurnEndNotDone(string text)
    {
        var s = TurnEnd(text);
        s.Status = 2; // any non-DONE value: the step is still generating
        return s;
    }

    private static FakeAskLs.WaitStep[] EndsTurnThenNeverIdles(CascadeStep last) => new[]
    {
        new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false, AppendAfter: last), // window 1: work + the reply step
        new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),                    // then: background tasks, no steps, never idle
    };

    [Fact]
    public async Task AskAsync_DELIVERS_the_reply_when_the_turn_ended_but_background_tasks_keep_agy_from_going_fully_idle()
    {
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(),
                                 waitPlan: EndsTurnThenNeverIdles(TurnEnd("the finished panel reply")));
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var reply = await view.AskAsync("review it");
            Assert.Equal("the finished panel reply", reply.Answer);
            Assert.True(reply.PeerStillBusy, "a reply rescued from a not-fully-idle conversation must SAY so");
            Assert.Equal(2, fake.WaitCalls); // one window to see the reply, one with no progress to confirm the turn is over
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_reply_that_went_fully_idle_normally_is_NOT_flagged_PeerStillBusy()
    {
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "quick", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var reply = await new AgyView(new AgyViewOptions { CliLogPath = cliLog }).AskAsync("hi");
            Assert.Equal("quick", reply.Answer);
            Assert.False(reply.PeerStillBusy);
        }
        finally { Directory.Delete(dir, true); }
    }

    // DISTRACTORS: each differs from the rescued case by exactly ONE property, and each must still stall. A rescue
    // that fired on any of them would hand the caller a half-finished turn as if it were the answer.
    public static TheoryData<string> NotATurnEnd => new() { "tool-call", "not-done", "tool-kind" };

    [Theory]
    [MemberData(nameof(NotATurnEnd))]
    public async Task A_last_step_that_is_NOT_a_turn_end_still_stalls(string variant)
    {
        var last = variant switch
        {
            "tool-call" => TurnEndWithToolCall("thinking, then calling a tool"),
            "not-done" => TurnEndNotDone("still generating"),
            // A DONE, tool-less step carrying reply-shaped output that is NOT a planner step: only the kind check rejects it.
            "tool-kind" => new CascadeStep { Kind = 21, Status = DoneStatus, AssistantOutput = new CascadeAssistantOutput { Text = "x" } },
            _ => throw new ArgumentOutOfRangeException(nameof(variant)),
        };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(),
                                 waitPlan: EndsTurnThenNeverIdles(last));
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
                GenerationCap = TimeSpan.Zero,   // no extra wait after a finished tool step (issue 166)
            });
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => view.AskAsync("review it"));
            Assert.Equal(IdleLimit.Stall, ex.Report.Limit);
        }
        finally { Directory.Delete(dir, true); }
    }

    // ---- ROADMAP section 108 Phase 1: what the stall report says about the last step, and where the reply will be ----

    private static async Task<AgyModalHangException> StallAsync(
        CascadeStep? last, string? expectTerminal = null, Action<FakeAskLs>? arrange = null, string? dirOverride = null,
        LsEventLog? events = null)
    {
        var plan = last is null
            ? new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) }
            : EndsTurnThenNeverIdles(last);
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        arrange?.Invoke(fake);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
                GenerationCap = TimeSpan.Zero,   // a stall at the first quiet window, whatever the last step is
                Events = events ?? new LsEventLog(),
            });
            return await Assert.ThrowsAsync<AgyModalHangException>(
                () => view.AskAsync("review it", expectTerminal: expectTerminal));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_stall_on_a_not_done_assistant_step_reports_its_raw_status_and_text_length()
    {
        // The step the peer is generating when the window expires: status 2 (the fake's non-DONE value) and 16 characters.
        var ex = await StallAsync(TurnEndNotDone("still generating"));
        Assert.NotNull(ex.Diagnostic);
        Assert.Equal(2, ex.Diagnostic!.LastStepStatus);
        Assert.Equal("still generating".Length, ex.Diagnostic.LastStepTextLength);
    }

    [Fact]
    public async Task A_stall_reports_the_status_of_whatever_the_last_step_is_not_a_constant()
    {
        // Control with DIFFERENT values: a DONE tool-kind step (status 3) holding 1 character of assistant output. A
        // diagnostic that hard-coded the not-done case above would fail here.
        var last = new CascadeStep { Kind = 21, Status = DoneStatus, AssistantOutput = new CascadeAssistantOutput { Text = "x" } };
        var ex = await StallAsync(last);
        Assert.Equal(DoneStatus, ex.Diagnostic!.LastStepStatus);
        Assert.Equal(1, ex.Diagnostic.LastStepTextLength);
    }

    [Fact]
    public async Task A_stall_whose_last_step_is_our_own_user_step_has_no_assistant_text_length()
    {
        // The dead-agy case: nothing after our injected user step. The text length is ASSISTANT text only.
        var ex = await StallAsync(last: null);
        Assert.Equal("user", ex.Diagnostic!.LastStepClass);
        Assert.Null(ex.Diagnostic.LastStepTextLength);
    }

    // Issue 166: the hint names the between-steps case only when the last step is a tool step that already finished.
    [Theory]
    [InlineData(21, DoneStatus, true)]
    [InlineData(21, 8, false)]            // a tool step in any other state may still be running
    [InlineData(15, 2, false)]            // an assistant step is never a tool step
    [InlineData(14, DoneStatus, false)]   // nor is a user step
    public async Task A_stall_hint_names_the_between_steps_case_only_after_a_finished_tool_step(int kind, int status, bool named)
    {
        var ex = await StallAsync(new CascadeStep { Kind = kind, Status = status });
        Assert.Equal(IdleLimit.Stall, ex.Report.Limit);
        Assert.Equal(named, ex.Report.Hint.Contains("between two steps"));
        Assert.Contains("(stall window 0.15 s; ", ex.Report.Hint);   // the configured window reached the hint
    }

    [Fact]
    public async Task A_stalled_discipline_ask_names_the_peer_reply_file()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var ex = await StallAsync(TurnEndNotDone("still generating"), expectTerminal: "VERDICT:",
                f => f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri });
            Assert.Equal(Path.Combine(ws, ".clavity", "scratch", "agy-replies", "conv-1-0.md"), ex.PeerFile);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_stall_hint_reports_the_last_wait_not_the_whole_ask()
    {
        // Issue 166's own shape: progress first, then one silent window. 600 s silent of 1200 s in total.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),
        };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                TimeProvider = time,
                IdleStallWindow = TimeSpan.FromMinutes(10),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var ask = view.AskAsync("progress then silence");
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 1); time.Advance(TimeSpan.FromMinutes(10));
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 2); time.Advance(TimeSpan.FromMinutes(10));
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => ask.WaitAsync(VirtualClock.RealBound));
            Assert.Contains("for the last 600 s (stall window 600 s; 1200 s since the ask was sent)", ex.Report.Hint);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_stall_after_the_servers_own_timeout_reports_that_short_wait_and_not_our_window()
    {
        // The clock never moves during window 2, so the last wait is 0 s while the window is 600 s.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, ServerTimesOut: true),
        };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                TimeProvider = time,
                IdleStallWindow = TimeSpan.FromMinutes(10),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var ask = view.AskAsync("server quits early");
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 1); time.Advance(TimeSpan.FromMinutes(10));
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => ask.WaitAsync(VirtualClock.RealBound));
            Assert.Contains("for the last 0 s (stall window 600 s; 600 s since the ask was sent)", ex.Report.Hint);
            Assert.Contains("CLAVITY_AGY_IDLE_STALL_SECONDS would not help", ex.Report.Hint);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_link_swapped_in_during_the_ask_does_not_lead_the_pruning_to_other_files()
    {
        if (OperatingSystem.IsWindows()) return;   // creating a symlink there needs a privilege the CI user may lack
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var ws = ShieldedWorkspace(dir);
            fake.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri };
            var notes = Directory.CreateDirectory(Path.Combine(dir, "notes")).FullName;
            for (var i = 0; i < ReplyCapture.Keep + 3; i++) File.WriteAllText(Path.Combine(notes, $"note-{i}.md"), "x");
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog, TimeProvider = time, IdleStallWindow = TimeSpan.FromMinutes(1), IdleAbsoluteMax = TimeSpan.Zero,
            });

            var ask = view.AskAsync("review it", expectTerminal: "VERDICT:");
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 1);
            var replies = Path.Combine(ws, ".clavity", "scratch", "agy-replies");
            Directory.Delete(replies);   // created by the ask, still empty
            Directory.CreateSymbolicLink(replies, notes);
            time.Advance(TimeSpan.FromMinutes(1));
            await Assert.ThrowsAsync<AgyModalHangException>(() => ask.WaitAsync(VirtualClock.RealBound));

            Assert.Equal(ReplyCapture.Keep + 3, Directory.GetFiles(notes).Length);
            Assert.Single(view.Events.Snapshot(), l => l.Contains("is a symbolic link"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task The_reported_wait_leaves_out_the_time_the_probe_after_it_took()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, ServerTimesOut: true) };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(),
            waitPlan: plan, probeDelay: TimeSpan.FromSeconds(20), time: time);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, TimeProvider = time, IdleAbsoluteMax = TimeSpan.Zero });
            var ask = view.AskAsync("slow probe");
            var deadline = DateTime.UtcNow + VirtualClock.RealBound;
            while (fake.ProbeDelaysArmed == 0 && !ask.IsCompleted && DateTime.UtcNow < deadline) await Task.Delay(5);
            time.Advance(TimeSpan.FromSeconds(20));
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => ask.WaitAsync(VirtualClock.RealBound));
            Assert.Equal(0, ex.Wait!.Ms);
            Assert.Equal(TimeSpan.FromSeconds(20), ex.Report.Elapsed);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]    // agy's steps could not be read: the wait is still logged, without step fields
    public async Task A_stall_logs_what_ended_the_wait_and_where_agy_was(bool probeFails)
    {
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, ServerTimesOut: true) };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(),
            waitPlan: plan, throwOnProbeTrajectory: probeFails);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var log = new LsEventLog();
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, Events = log, IdleAbsoluteMax = TimeSpan.Zero });
            await McpTools.AgyAsk(view, "stalls", new CollectingProgress<ProgressNotificationValue>());

            var end = System.Text.Json.JsonDocument.Parse(log.Snapshot()[^1]).RootElement;
            Assert.Equal("possible_modal_stall", end.GetProperty("outcome").GetString());
            var wait = end.GetProperty("wait");
            Assert.Equal("server", wait.GetProperty("ended_by").GetString());
            Assert.True(wait.GetProperty("ms").GetInt64() < 60_000);   // the last wait, not our 120 s window
            Assert.Equal(!probeFails, wait.TryGetProperty("last_kind", out _));
            Assert.Equal(!probeFails, wait.TryGetProperty("steps", out _));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Deleted_reply_files_are_logged_with_their_number_and_folder()
    {
        var fake = new FakeAskLs("conv-1", "VERDICT: ok", TimeSpan.Zero, Array.Empty<CascadeStep>());
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var ws = ShieldedWorkspace(dir);
            fake.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri };
            var peer = Directory.CreateDirectory(Path.Combine(ws, ".clavity", "scratch", "agy-replies")).FullName;
            var capture = Directory.CreateDirectory(Path.Combine(dir, "captures")).FullName;
            for (var i = 0; i < ReplyCapture.Keep + 2; i++)
                foreach (var d in new[] { peer, capture }) File.WriteAllText(Path.Combine(d, $"old-{i}.md"), "x");
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, ReplyCaptureDir = capture });

            await view.AskAsync("review it", expectTerminal: "VERDICT:");

            var details = view.Events.Snapshot().Select(l => System.Text.Json.JsonDocument.Parse(l).RootElement)
                .Where(e => e.GetProperty("phase").GetString() == "prune").Select(e => e.GetProperty("detail").GetString()).ToArray();
            Assert.Equal(new[] { $"3 deleted: {capture}", $"2 deleted: {peer}" }, details);   // the capture folder also got this ask's file
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_delivered_discipline_reply_says_that_the_peer_folder_could_not_be_pruned()
    {
        var fake = new FakeAskLs("conv-1", "VERDICT: ok", TimeSpan.Zero, Array.Empty<CascadeStep>());
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var ws = ShieldedWorkspace(dir);
            fake.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri };
            var replies = Directory.CreateDirectory(Path.Combine(ws, ".clavity", "scratch", "agy-replies")).FullName;
            for (var i = 0; i <= ReplyCapture.Keep; i++) File.WriteAllText(Path.Combine(replies, $"old-{i}.md"), "x");
            File.WriteAllText(Path.Combine(ws, ".git"), "gitdir: " + Path.Combine(ws, "gone"));
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });

            var reply = await view.AskAsync("review it", expectTerminal: "VERDICT:");

            Assert.StartsWith($"not fully pruned: {replies}: ", reply.NotPruned);
            Assert.Single(view.Events.Snapshot(), l => l.Contains("\"prune_skip\""));   // pruned once, not again in the finally
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_delivered_reply_says_that_the_capture_folder_could_not_be_pruned()
    {
        var fake = new FakeAskLs("conv-1", "done", TimeSpan.Zero, Array.Empty<CascadeStep>());
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var capture = Directory.CreateDirectory(Path.Combine(dir, "captures")).FullName;
            for (var i = 0; i < ReplyCapture.Keep; i++) File.WriteAllText(Path.Combine(capture, $"old-{i}.md"), "x");
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, ReplyCaptureDir = capture });
            Assert.Null((await view.AskAsync("one")).NotPruned);   // no repository: pruned as always, and nothing to say

            File.WriteAllText(Path.Combine(capture, ".git"), "gitdir: " + Path.Combine(dir, "gone"));
            for (var i = 0; i < ReplyCapture.Keep; i++) File.WriteAllText(Path.Combine(capture, $"more-{i}.md"), "x");
            var reply = await view.AskAsync("two");

            Assert.StartsWith($"not fully pruned: {capture}: ", reply.NotPruned);
            Assert.Single(view.Events.Snapshot(), l => l.Contains("\"prune_skip\""));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData(true)]    // issue 166: the oldest replies are committed, so all of them survive the ask
    [InlineData(false)]   // control: the same files, no repository - the ask prunes down to the newest Keep
    public async Task A_discipline_ask_never_deletes_committed_reply_files(bool committed)
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var replies = Directory.CreateDirectory(Path.Combine(ws, ".clavity", "scratch", "agy-replies")).FullName;
            for (var i = 0; i < ReplyCapture.Keep + 5; i++)
            {
                var f = Path.Combine(replies, $"old-{i}.md");
                File.WriteAllText(f, "x");
                File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddDays(-1).AddMinutes(i));
            }
            if (committed)
            {
                foreach (var args in new[] { new[] { "init", "-q" }, new[] { "add", "-f", ".clavity/scratch/agy-replies" } })
                {
                    var psi = ReplyCapture.GitListCommand(ws);
                    psi.ArgumentList.Clear();
                    foreach (var a in new[] { "-C", ws }.Concat(args)) psi.ArgumentList.Add(a);
                    Assert.Equal(0, BoundedProcess.Run(psi, TimeSpan.FromSeconds(30)).ExitCode);
                }
            }

            await StallAsync(TurnEndNotDone("still generating"), expectTerminal: "VERDICT:",
                f => f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri });

            Assert.Equal(committed ? ReplyCapture.Keep + 5 : ReplyCapture.Keep, Directory.GetFiles(replies, "*.md").Length);
        }
        finally
        {
            // git writes its object files read-only, and Windows refuses to delete those.
            foreach (var f in new DirectoryInfo(dir).GetFiles("*", SearchOption.AllDirectories)) f.Attributes = FileAttributes.Normal;
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task An_ask_that_could_not_prune_the_reply_folder_records_why()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var replies = Directory.CreateDirectory(Path.Combine(ws, ".clavity", "scratch", "agy-replies")).FullName;
            for (var i = 0; i <= ReplyCapture.Keep; i++) File.WriteAllText(Path.Combine(replies, $"old-{i}.md"), "x");
            File.WriteAllText(Path.Combine(ws, ".git"), "gitdir: " + Path.Combine(ws, "gone"));   // a repository git cannot read
            var events = new LsEventLog();

            await StallAsync(TurnEndNotDone("still generating"), expectTerminal: "VERDICT:",
                f => f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri }, events: events);

            Assert.Equal(ReplyCapture.Keep + 1, Directory.GetFiles(replies, "*.md").Length);
            var skip = Assert.Single(events.Snapshot(), l => l.Contains("\"prune_skip\""));
            Assert.Contains("git exited 128", skip);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_stalled_ordinary_ask_names_no_peer_file_even_when_a_workspace_is_known()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var ex = await StallAsync(TurnEndNotDone("still generating"), expectTerminal: null,
                f => f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri });
            Assert.Null(ex.PeerFile);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_stalled_discipline_ask_with_no_known_workspace_names_no_peer_file()
    {
        var ex = await StallAsync(TurnEndNotDone("still generating"), expectTerminal: "VERDICT:");
        Assert.Null(ex.PeerFile);
    }

    // ---- ROADMAP section 108 Phase 2 (b): a visibly generating assistant step keeps the wait alive, bounded by the cap ----

    private const int GeneratingStatus = 8;   // measured by the 2026-11-06 probe; the ONE verified non-done value of an assistant step

    private static CascadeStep Generating(string text, int kind = 15, int status = GeneratingStatus) => new()
    {
        Kind = kind,
        Status = status,
        AssistantOutput = new CascadeAssistantOutput { Text = text },
    };

    /// <summary>Window 0 appends the step and does not go idle; window 1 changes nothing (the step count is FLAT, which is what
    /// the count-based stall test cannot see); the optional last window goes idle with the reply.</summary>
    private static FakeAskLs.WaitStep[] GeneratingThen(CascadeStep step, bool finishes) => finishes
        ? new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, AppendAfter: step),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),
        }
        : new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, AppendAfter: step),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),
        };

    // ROADMAP section 113: the generation clock is VIRTUAL. Every duration the callers pass is the old real one times 600 (100 ms
    // is 1 minute, 150 ms 1.5 minutes, 200 ms 2 minutes, a 400 ms cap 4 minutes, ...), so every ratio the tests rely on is kept and
    // the windows are exact: the pump advances `stall` once per window the fake receives, so a window ends by OUR timer, at a
    // moment the test chose, never "about 100 ms later". The fake starts five minutes before the real now (VirtualClock.NewClock), so
    // a generation clock read from the REAL clock can neither agree with the virtual one nor look past a fake deadline: a stall
    // window of minutes means a timer that ignored the injected clock fails by RealBound instead of passing after a real second.
    private static async Task<(FakeAskLs Fake, AskReply? Reply, AgyModalHangException? Hang)> AskGeneratingAsync(
        FakeAskLs.WaitStep[] plan, TimeSpan generationCap, TimeSpan absoluteMax, TimeSpan stall,
        bool quotaLineBeforeAsk = false, bool quotaLineDuringAsk = false)
    {
        var fake = new FakeAskLs("conv-1", "the reply", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            if (quotaLineBeforeAsk) File.AppendAllText(cliLog, QuotaLine);                       // before the mark: must NOT veto
            if (quotaLineDuringAsk) fake.OnSend = _ => File.AppendAllText(cliLog, QuotaLine);    // after the mark: MUST veto
            var (time, _) = VirtualClock.NewClock();
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                TimeProvider = time,
                IdleStallWindow = stall,
                IdleAbsoluteMax = absoluteMax,
                GenerationCap = generationCap,
            });
            var ask = view.AskAsync("write a long essay");
            await VirtualClock.PumpWindowsAsync(fake, ask, time, stall);
            try { return (fake, await ask.WaitAsync(VirtualClock.RealBound), null); }
            catch (AgyModalHangException ex) { return (fake, null, ex); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_visibly_generating_assistant_step_keeps_the_wait_alive_past_the_stall_window()
    {
        // Window 0: the step appears (count grows = progress). Window 1: NOTHING changes in the count, but the last step is
        // status 8. Without the extension that is a stall at window 1; with it the wait goes on and window 2 delivers.
        var (fake, reply, hang) = await AskGeneratingAsync(
            GeneratingThen(Generating("partial"), finishes: true), TimeSpan.FromHours(5), TimeSpan.Zero, stall: TimeSpan.FromMinutes(1.5));
        Assert.Null(hang);
        Assert.EndsWith("the reply", reply!.Answer);   // the ask waited for window 2 and delivered the final reply
        // Exact: plan windows 0 (step appears), 1 (flat, kept alive by the generating step), 2 (idle) = 3 calls; the cap (5 h) is never reached.
        Assert.Equal(3, fake.WaitCalls);
    }

    [Fact]
    public async Task With_the_generation_cap_disabled_the_same_flat_count_is_a_stall_at_the_second_window()
    {
        // The CONTROL for the test above: the identical plan with the extension off. This is what proves the test above
        // exercises the extension and not some other path that happens to deliver.
        var (fake, reply, hang) = await AskGeneratingAsync(
            GeneratingThen(Generating("partial"), finishes: true), TimeSpan.Zero, TimeSpan.Zero, stall: TimeSpan.FromMinutes(1.5));
        Assert.Null(reply);
        Assert.Equal(IdleLimit.Stall, hang!.Report.Limit);
        Assert.Equal(2, fake.WaitCalls);   // window 0 progressed (the step count grew), window 1 is flat with no extension: stall
    }

    [Fact]
    public async Task A_generating_step_that_outlives_the_cap_is_reported_with_its_own_limit_label()
    {
        var (fake, reply, hang) = await AskGeneratingAsync(
            GeneratingThen(Generating("partial"), finishes: false), TimeSpan.FromMinutes(4), TimeSpan.Zero, stall: TimeSpan.FromMinutes(1));
        Assert.Null(reply);
        Assert.Equal(IdleLimit.GenerationCap, hang!.Report.Limit);
        Assert.Equal("generation_cap", hang.Report.Limit);                 // the wire value
        Assert.Contains("CLAVITY_AGY_GENERATION_CAP_SECONDS", hang.Report.Hint);
        Assert.Equal(GeneratingStatus, hang.Diagnostic!.LastStepStatus);   // the report says what it saw
        // ROADMAP section 113, exact on a virtual clock (cap 4 min, window 1 min; the old 400 ms / 100 ms times 600). The step appears in
        // window 0, so the first probe is at t = 1 min and the generation clock starts there (elapsed 0). Each later window ends 1 min on:
        // window 1 probes at elapsed 1, window 2 at 2, window 3 at 3, window 4 at 4, and `>=` makes 4 >= 4 SPENT: five calls, the fifth
        // ends the ask. `>=` mutated to `>` spends it one window later (six calls). A generation clock read from the REAL clock (which is
        // five minutes ahead of the virtual one) disagrees by those five minutes: the cap spent at first sight when the comparison reads it
        // (two calls), spent only after ten calls when the start does. The old InRange(4, 12) could not tell any of these apart.
        Assert.Equal(5, fake.WaitCalls);                                    // it kept waiting, and it is BOUNDED
    }

    [Theory]
    [InlineData(15, 2)]    // the invented value the earlier fakes used: not a verified generating status
    [InlineData(15, 6)]    // killed background tasks: must not extend the wait
    [InlineData(15, 0)]    // no status at all
    [InlineData(21, 8)]    // status 8 on a TOOL step is not "the reply is being written"
    [InlineData(14, 8)]    // nor on a user step
    public async Task Only_a_kind_15_step_with_status_8_extends_the_wait(int kind, int status)
    {
        var (fake, reply, hang) = await AskGeneratingAsync(
            GeneratingThen(Generating("x", kind, status), finishes: true), TimeSpan.FromHours(5), TimeSpan.Zero, stall: TimeSpan.FromMinutes(1.5));
        Assert.Null(reply);
        Assert.Equal(IdleLimit.Stall, hang!.Report.Limit);
        Assert.Equal(2, fake.WaitCalls);
    }

    [Fact]
    public async Task The_generation_cap_is_measured_from_the_first_window_that_saw_the_step_generating_not_from_the_send()
    {
        // AGY-CAPSTONE r2 MG-1. Twelve progress-only windows (12 minutes at a 1 minute stall window) pass BEFORE the generating
        // step first appears; the cap is 10 minutes (the old 1000 ms / 100 ms times 600). Measured from the SEND the cap would already be
        // spent at first sight (13 minutes in) and the ask would end in generation_cap; measured from first sight (correct) two
        // windows follow (one flat at elapsed 1, then the idle one) and the reply is delivered. Mutants: the clock started at the send
        // (`generating = (total, start)`) ends in generation_cap. The real-clock mutants do not fail HERE (the five-minute offset leaves
        // the cap unspent on both sides of this plan); the cap-outlived test's exact count catches them.
        var plan = Enumerable.Range(0, 12).Select(_ => new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false))
            .Concat(new[]
            {
                new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, AppendAfter: Generating("partial")),
                new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),
                new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),
            }).ToArray();
        var (fake, reply, hang) = await AskGeneratingAsync(plan, TimeSpan.FromMinutes(10), TimeSpan.Zero, stall: TimeSpan.FromMinutes(1));
        Assert.Null(hang);
        Assert.EndsWith("the reply", reply!.Answer);
        Assert.Equal(15, fake.WaitCalls);   // exact: 12 progress windows + the generating window + one flat window + the idle window
    }

    [Fact]
    public async Task The_generation_clock_restarts_when_a_different_step_starts_generating()
    {
        // AGY-CAPSTONE r2 MG-1 / the case ROADMAP section 108 declared untested. Step A appears at window 0; step B (a DIFFERENT
        // step count) appears at window 10; then 13 flat windows follow and the idle one. ROADMAP section 113: virtual time, stall window
        // 2 minutes and cap 44 minutes (the old 200 ms / 4400 ms times 600). A first appears at the probe after window 0 (t = 2 min),
        // B at the probe after window 10 (t = 22 min), and the last flat probe is after window 23 (t = 48 min). From A that probe is
        // 46 minutes in: SPENT (>= 44), so a clock that does NOT restart on a new generating step ends in generation_cap. From B it is
        // 26 minutes in: alive, and the idle window 24 delivers the reply. Only a clock that RESTARTS on a new step delivers it.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, AppendAfter: Generating("step A")) }
            .Concat(Enumerable.Range(0, 9).Select(_ => new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false)))
            .Concat(new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, AppendAfter: Generating("step B")) })
            .Concat(Enumerable.Range(0, 13).Select(_ => new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false)))
            .Concat(new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) }).ToArray();
        var (fake, reply, hang) = await AskGeneratingAsync(plan, TimeSpan.FromMinutes(44), TimeSpan.Zero, stall: TimeSpan.FromMinutes(2));
        Assert.Null(hang);
        Assert.EndsWith("the reply", reply!.Answer);
        Assert.Equal(1 + 9 + 1 + 13 + 1, fake.WaitCalls);
    }

    [Fact]
    public async Task A_quota_stop_in_agys_log_since_the_send_vetoes_the_extension_and_the_ask_stalls_at_the_ordinary_window()
    {
        // An exhausted peer may leave its step marked generating; the extension must not delay that report by the whole cap.
        var (fake, reply, hang) = await AskGeneratingAsync(
            GeneratingThen(Generating("partial"), finishes: true), TimeSpan.FromHours(5), TimeSpan.Zero, stall: TimeSpan.FromMinutes(1.5), quotaLineDuringAsk: true);
        Assert.Null(reply);
        Assert.Equal(IdleLimit.Stall, hang!.Report.Limit);
        Assert.Equal(2, fake.WaitCalls);
    }

    [Fact]
    public async Task A_quota_stop_from_BEFORE_the_send_does_not_veto_the_extension()
    {
        // The mark is taken at the send, so an old stop in the same log is not this ask's.
        var (fake, reply, hang) = await AskGeneratingAsync(
            GeneratingThen(Generating("partial"), finishes: true), TimeSpan.FromHours(5), TimeSpan.Zero, stall: TimeSpan.FromMinutes(1.5), quotaLineBeforeAsk: true);
        Assert.Null(hang);
        Assert.EndsWith("the reply", reply!.Answer);
        Assert.Equal(3, fake.WaitCalls);
    }

    [Fact]
    public async Task The_generation_cap_hint_does_not_claim_it_is_not_a_hang()
    {
        // A step stuck in the generating state (a blocked prompt, a dropped stream) is indistinguishable from a long reply.
        var (_, _, hang) = await AskGeneratingAsync(
            GeneratingThen(Generating("partial"), finishes: false), TimeSpan.FromMinutes(3), TimeSpan.Zero, stall: TimeSpan.FromMinutes(1));
        Assert.DoesNotContain("NOT a hang", hang!.Report.Hint);
        Assert.Contains("stuck", hang.Report.Hint);
        Assert.Contains("agy_look", hang.Report.Hint);
    }

    [Fact]
    public async Task A_generating_step_from_BEFORE_our_send_does_not_extend_the_wait()
    {
        // ROADMAP section 113: stays on the REAL clock on purpose: it is not a caller of AskGeneratingAsync and ends in the very first 150 ms window (WaitCalls == 1), so there is no window arithmetic for jitter to disturb.
        // The PREVIOUS turn's last step is still generating and our own user step has not appeared yet, so the last step is
        // not ours to wait on. A check that looked at the last step without the past-our-own-step guard would treat it as
        // our reply being written and wait on it; the correct answer is the ordinary stall at the first window.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),
        };
        var fake = new FakeAskLs("conv-1", "the reply", TimeSpan.Zero, new[] { Generating("old turn") }, waitPlan: plan)
        {
            SendAppendsNoStep = true,
        };
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
                GenerationCap = TimeSpan.FromSeconds(30),
            });
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => view.AskAsync("new ask"));
            Assert.Equal(IdleLimit.Stall, ex.Report.Limit);
            Assert.Equal(1, fake.WaitCalls);
        }
        finally { Directory.Delete(dir, true); }
    }

    // ---- Issue 166: a finished tool step is not the end of a turn; agy is working out its next step ----

    [Fact]
    public async Task A_pause_after_a_finished_tool_step_is_waited_out_and_the_reply_is_delivered()
    {
        // The reported case: windows of 2 min, last step kind 21 status 3, the reply 228 s after the old stall report.
        var plan = GeneratingThen(Generating("", kind: 21, status: DoneStatus), finishes: false)
            .Append(new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false))
            .Append(new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true)).ToArray();
        var (fake, reply, hang) = await AskGeneratingAsync(plan, TimeSpan.FromMinutes(10), TimeSpan.Zero, stall: TimeSpan.FromMinutes(2));
        Assert.Null(hang);
        Assert.EndsWith("the reply", reply!.Answer);
        Assert.Equal(4, fake.WaitCalls);
    }

    [Theory]
    [InlineData(4, false, 5)]   // the step is seen at 1 min; 4 min later the limit is spent
    [InlineData(0, false, 2)]   // extension off: a stall at the first quiet window, as before
    [InlineData(300, true, 2)]  // a quota stop: waiting longer cannot help
    public async Task A_pause_after_a_finished_tool_step_is_still_reported_as_a_stall_in_the_end(int capMinutes, bool quotaStop, int waits)
    {
        var (fake, reply, hang) = await AskGeneratingAsync(
            GeneratingThen(Generating("", kind: 21, status: DoneStatus), finishes: false), TimeSpan.FromMinutes(capMinutes), TimeSpan.Zero,
            stall: TimeSpan.FromMinutes(1), quotaLineDuringAsk: quotaStop);
        Assert.Null(reply);
        Assert.Equal(IdleLimit.Stall, hang!.Report.Limit);
        Assert.Contains("CLAVITY_AGY_GENERATION_CAP_SECONDS", hang.Report.Hint);
        Assert.DoesNotContain("raise CLAVITY_AGY_IDLE_STALL_SECONDS", hang.Report.Hint);
        Assert.Equal(waits, fake.WaitCalls);
    }

    [Fact]
    public async Task A_budget_that_runs_out_during_the_pause_does_not_claim_that_agy_is_not_stuck()
    {
        var (_, reply, hang) = await AskGeneratingAsync(
            GeneratingThen(Generating("", kind: 21, status: DoneStatus), finishes: false), TimeSpan.FromHours(10), TimeSpan.FromMinutes(5),
            stall: TimeSpan.FromMinutes(1));
        Assert.Null(reply);
        Assert.Equal(IdleLimit.AbsoluteMax, hang!.Report.Limit);
        Assert.DoesNotContain("NOT a hang", hang.Report.Hint);
        Assert.Contains("CLAVITY_AGY_IDLE_MAX_SECONDS", hang.Report.Hint);
        Assert.Contains("Do NOT silently retry", hang.Report.Hint);
    }

    [Fact]
    public async Task A_server_that_ends_every_wait_at_once_does_not_cause_a_busy_loop()
    {
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, AppendAfter: Generating("", kind: 21, status: DoneStatus)),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, ServerTimesOut: true),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),
        };
        var fake = new FakeAskLs("conv-1", "the reply", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog, TimeProvider = time, IdleStallWindow = TimeSpan.FromMinutes(1), IdleAbsoluteMax = TimeSpan.Zero,
            });
            var ask = view.AskAsync("quick server");
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 1);
            time.Advance(TimeSpan.FromMinutes(1));
            await VirtualClock.AwaitWindowAsync(fake, ask, window: 2);
            await Task.Delay(300);                 // real time: enough for a busy loop to reach window 3
            Assert.Equal(2, fake.WaitCalls);
            var deadline = DateTime.UtcNow + VirtualClock.RealBound;
            while (!ask.IsCompleted && DateTime.UtcNow < deadline) { time.Advance(TimeSpan.FromSeconds(1)); await Task.Delay(5); }
            Assert.EndsWith("the reply", (await ask).Answer);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task The_generation_cap_never_overrides_the_absolute_max()
    {
        // The black hole the peer warned about: a generating step must not buy more than the total budget.
        var (_, reply, hang) = await AskGeneratingAsync(
            GeneratingThen(Generating("partial"), finishes: false), TimeSpan.FromHours(10), TimeSpan.FromMinutes(5), stall: TimeSpan.FromMinutes(1));
        Assert.Null(reply);
        Assert.Equal(IdleLimit.AbsoluteMax, hang!.Report.Limit);
    }

    [Fact]
    public void The_default_generation_cap_is_600_seconds_and_names_its_env_var()
    {
        Assert.Equal(TimeSpan.FromSeconds(600), new AgyViewOptions { CliLogPath = "x" }.GenerationCap);
        Assert.Equal("CLAVITY_AGY_GENERATION_CAP_SECONDS", AgyEnvironment.GenerationCapSecondsVar);
    }

    [Fact]
    public async Task A_turn_end_from_BEFORE_our_send_does_not_count_as_the_reply()
    {
        // The PREVIOUS turn's reply is a perfect turn-end step. If agy never even picks up our message, the last step
        // is our own user step - but a check that looked past it (or at the wrong index) would return the OLD reply.
        // SendAppendsNoStep makes the old reply the LAST step, so only the index guard stands between it and the caller.
        var initial = new[] { new CascadeStep { Kind = 14, UserInput = new CascadeUserInput { Text = "earlier ask" } },
                              TurnEnd("the PREVIOUS turn's answer") };
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, initial, waitPlan: plan) { SendAppendsNoStep = true };
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => view.AskAsync("new ask"));
            Assert.Equal(IdleLimit.Stall, ex.Report.Limit);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task The_rescue_also_holds_on_the_BUDGET_route_where_the_reply_lands_in_the_last_window()
    {
        // The loop-top absolute-max throw passes the LAST PROBE, which here is the one that saw the reply arrive.
        // A rescue wired only into the no-progress branch would leave this route shipping possible_modal.
        // Window 1 is clamped to the whole 400ms budget (stall window 1000ms), appends the reply, and the next
        // iteration finds the budget gone.
        // The trailing flat step matters: the fake REUSES its last plan entry for every later window, so a lone
        // AppendAfter entry re-appends the reply on any second window. Windows' CancelAfter can wake a few ms before
        // the precise clock says the budget is spent, which opens exactly such a sliver window - and the reply came
        // back as "made it\nmade it" (CI ci-dotnet 43593716442, 43596737808).
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, AppendAfter: TurnEnd("made it")),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),
        };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(1000),
                IdleAbsoluteMax = TimeSpan.FromMilliseconds(400),
            });
            var reply = await view.AskAsync("review it");
            Assert.Equal("made it", reply.Answer);
            Assert.True(reply.PeerStillBusy);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AgyAsk_appends_a_PEER_STILL_BUSY_block_naming_the_background_task_cause()
    {
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(),
                                 waitPlan: EndsTurnThenNeverIdles(TurnEnd("done")));
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var result = await McpTools.AgyAsk(view, "review it", new CollectingProgress<ProgressNotificationValue>());
            using (var doc = JsonDocument.Parse(((TextContentBlock)result.Content[0]).Text))
            {
                Assert.Equal("done", doc.RootElement.GetProperty("Answer").GetString());
                Assert.True(doc.RootElement.GetProperty("PeerStillBusy").GetBoolean());
            }
            var texts = result.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            var block = Assert.Single(texts, t => t.Contains("[PEER STILL BUSY]"));
            Assert.Contains("background", block, StringComparison.OrdinalIgnoreCase);
        }
        finally { Directory.Delete(dir, true); }
    }

    private const string QuotaLine =
        "E1001 21:09:09.531891  308834 errorreport.go:224] generating and executing: RESOURCE_EXHAUSTED (code 429): Individual quota reached. Please upgrade your subscription to increase your limits. Resets in 24m5s.\n";
    private const string QuotaSentence = "Individual quota reached. Please upgrade your subscription to increase your limits. Resets in 24m5s.";

    // ROADMAP section 66. A tool-ended turn with a named discipline is exactly what flags [13b] TRUNCATED REPLY today.
    private static async Task<(CallToolResult Result, string[] Texts)> AskToolEndedTurn(bool quotaDuringAsk, bool quotaBeforeAsk, bool toolEnded = true)
    {
        var fake = new FakeAskLs("conv-1", "partial work", TimeSpan.Zero, Array.Empty<CascadeStep>(),
                                 waitPlan: new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) })
        { TrailingToolStep = toolEnded };
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            if (quotaBeforeAsk) File.AppendAllText(cliLog, QuotaLine);                        // before the mark: must NOT count
            if (quotaDuringAsk) fake.OnSend = _ => File.AppendAllText(cliLog, QuotaLine);     // after the mark: must count
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var result = await McpTools.AgyAsk(view, "review it", new CollectingProgress<ProgressNotificationValue>(), discipline: "agy-capstone");
            return (result, result.Content.OfType<TextContentBlock>().Select(b => b.Text).ToArray());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_quota_stop_written_to_agys_log_during_the_ask_is_named_instead_of_a_truncated_reply()
    {
        var (_, texts) = await AskToolEndedTurn(quotaDuringAsk: true, quotaBeforeAsk: false);
        var block = Assert.Single(texts, t => t.StartsWith("[PEER QUOTA STOP]"));
        Assert.Contains("Resets in 24m5s", block);
        Assert.Contains("could not generate", block);                       // the NO-ANSWER wording (the turn ended on a tool step)
        Assert.DoesNotContain(texts, t => t.StartsWith("[13b] TRUNCATED REPLY"));
        using var doc = JsonDocument.Parse(texts[0]);
        Assert.Equal(QuotaSentence, doc.RootElement.GetProperty("QuotaStop").GetString());
    }

    [Fact]
    public async Task A_quota_stop_after_partial_prose_says_the_Answer_was_produced_before_the_stop()
    {
        // toolEnded: false -> the delta ends on assistant prose ("partial work"), so Answer is NOT empty: the other wording branch.
        var (_, texts) = await AskToolEndedTurn(quotaDuringAsk: true, quotaBeforeAsk: false, toolEnded: false);
        var block = Assert.Single(texts, t => t.StartsWith("[PEER QUOTA STOP]"));
        Assert.Contains("The Answer above was produced before the stop", block);
        Assert.DoesNotContain("could not generate", block);
    }

    [Fact]
    public async Task A_quota_line_written_before_the_ask_started_is_not_this_asks_stop()
    {
        var (_, texts) = await AskToolEndedTurn(quotaDuringAsk: false, quotaBeforeAsk: true);
        Assert.DoesNotContain(texts, t => t.StartsWith("[PEER QUOTA STOP]"));
        Assert.Contains(texts, t => t.StartsWith("[13b] TRUNCATED REPLY"));      // today's behaviour, unchanged
        using var doc = JsonDocument.Parse(texts[0]);
        Assert.False(doc.RootElement.TryGetProperty("QuotaStop", out _));
    }

    [Fact]
    public async Task AskAsync_probe_failure_fails_toward_stall_without_a_second_trajectory_call()
    {
        // F2 (agy panel round 4): when the per-window progress probe (GetCascadeTrajectory) throws, the loop must
        // fail-toward possible_modal(stall) with a NULL diagnostic and make NO second trajectory call. The pre-fix
        // code called BuildModalHangAsync -> BuildTimeoutDiagnosticAsync -> a 2nd GetCascadeTrajectory which, on the
        // just-failed channel, would fail again and ESCAPE the loop as an uncaught RpcException -> channel_down,
        // silently violating F2. On the buggy code this test throws RpcException (not AgyModalHangException) and
        // TrajectoryCalls == 3, so it fails.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) }; // window elapses -> probe fires
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(),
            waitPlan: plan, throwOnProbeTrajectory: true);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(120),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => view.AskAsync("probe dies"));
            Assert.Equal(IdleLimit.Stall, ex.Report.Limit);
            Assert.Null(ex.Diagnostic);             // fail-toward stall with a null diagnostic (no 2nd network hit)
            Assert.Contains("NOT known whether agy progressed", ex.Report.Hint);   // nothing was read, so nothing is claimed
            Assert.DoesNotContain("pauses this long", ex.Report.Hint);             // ...nor is a longer window advised
            Assert.Equal(2, fake.TrajectoryCalls);  // pre-send before-trajectory + the failing probe ONLY
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_propagates_a_caller_cancel_during_the_idle_wait_never_possible_modal()
    {
        // Gap-1 (idle-wait): the fake blocks forever in WaitForConversationFullyIdle, so AskAsync is parked in
        // WaitForIdleWithProgressAsync. Cancelling the CALLER token must propagate a cancellation, not become
        // possible_modal(stall). A LONG stall window ensures the stall machinery does not fire before we cancel.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromSeconds(30),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            using var cts = new CancellationTokenSource();
            var ask = view.AskAsync("cancel me", cancellationToken: cts.Token);
            // Cancel only once the fake proves AskAsync is genuinely parked in the idle-wait RPC — never race a
            // fixed delay against cold gRPC-channel setup time (which, on a loaded machine, can itself exceed a
            // few hundred ms and would otherwise land the cancel on an EARLIER call instead of the intended one).
            await fake.WaitBlockedSignal.WaitAsync(TimeSpan.FromSeconds(10));
            cts.Cancel();
            var ex = await Record.ExceptionAsync(() => ask);
            Assert.NotNull(ex);
            Assert.IsNotType<AgyModalHangException>(ex); // NOT reclassified as possible_modal
            Assert.True(ex is OperationCanceledException or RpcException { StatusCode: StatusCode.Cancelled }, $"unexpected: {ex}");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_propagates_a_caller_cancel_during_the_boot_race()
    {
        // ROADMAP section 113: stays on the REAL clock on purpose: the caller cancels after about 20 ms; the 30 s budget is only an upper bound that is never reached.
        // Gap-1 (boot-race / capstone F1): the fake's GetAllCascadeTrajectories blocks forever, so AskAsync is
        // parked in ConnectAndResolveAsync. Cancelling the CALLER token must propagate as a cancellation, never be
        // swallowed into channel_down/LsDiscoveryException. A LONG BootRaceTimeout keeps the boot-race deadline
        // from firing before we cancel.
        var discoveryFake = new HangingDiscoveryFakeLs();
        await using var app = await StartFakeAsync(discoveryFake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                BootRaceTimeout = TimeSpan.FromSeconds(30),
                BootRacePollInterval = TimeSpan.FromMilliseconds(50),
            });
            using var cts = new CancellationTokenSource();
            var ask = view.AskAsync("cancel me", cancellationToken: cts.Token);
            // Same determinism fix as the idle-wait test above: cancel only once we're certain AskAsync is truly
            // parked in the discovery call, not racing cold gRPC-channel setup time.
            await discoveryFake.BlockedSignal.WaitAsync(TimeSpan.FromSeconds(10));
            cts.Cancel();
            var ex = await Record.ExceptionAsync(() => ask);
            Assert.NotNull(ex);
            Assert.IsNotType<AgyModalHangException>(ex);
            Assert.IsNotType<LsDiscoveryException>(ex); // must THROW a cancellation, not the channel_down cause
            Assert.True(ex is OperationCanceledException or RpcException { StatusCode: StatusCode.Cancelled }, $"unexpected: {ex}");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AgyAsk_serializes_the_possible_modal_payload_when_agy_stalls()
    {
        // Gap-2: McpTools.AgyAsk must serialize {status:"possible_modal", limit:"stall", hint:..., ...} when the
        // idle-wait stalls. The stall-machinery tests above call AgyView.AskAsync directly, bypassing McpTools'
        // JSON serialization entirely — this pins the actual wire shape Claude parses (a rename of status/limit
        // would break Claude's possible_modal handling loop, but would NOT fail any AgyView-level test).
        // Placed here (not McpToolsIntegrationTests.cs) because that file's FakeLs.WaitForConversationFullyIdle
        // always returns immediately (TimedOut = false) and cannot be made to stall; FakeAskLs's waitPlan can.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false) };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(120),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var result = await McpTools.AgyAsk(view, "stall me", new CollectingProgress<ProgressNotificationValue>());
            var text = ((TextContentBlock)result.Content[0]).Text;
            using var doc = JsonDocument.Parse(text);
            Assert.Equal("possible_modal", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal("stall", doc.RootElement.GetProperty("limit").GetString());
            Assert.False(string.IsNullOrEmpty(doc.RootElement.GetProperty("hint").GetString()));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AgyAsk_relays_each_wait_report_to_the_MCP_sink_carrying_the_WINDOW_as_the_progress_value()
    {
        // The ADAPTER, which nothing pinned. McpTools.AgyAsk converts each AgyWaitProgress into the
        // ProgressNotificationValue an MCP client actually receives, and that conversion had no test at all: all
        // seven McpTools.AgyAsk call sites in this suite pass `new CollectingProgress<...>()` INLINE as a
        // throwaway and never read it back, so nothing could observe what was relayed (AGY-TEST-AUDIT gap 1).
        // Placed here rather than in McpToolsIntegrationTests.cs for the same reason the possible_modal test above
        // is: that file's FakeLs cannot be made to wait, and no wait means no progress to relay.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false), // window 1 elapses: +1 step
            new FakeAskLs.WaitStep(AppendSteps: 2, GoesIdle: false), // window 2 elapses: +2 more
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),  // goes idle: NO report for this one
        };
        var fake = new FakeAskLs("conv-1", "final answer", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            var relayed = new CollectingProgress<ProgressNotificationValue>();
            var result = await McpTools.AgyAsk(view, "do a long thing", relayed);

            Assert.Contains("final answer", Assert.IsType<TextContentBlock>(result.Content[0]).Text);

            var reports = relayed.Reports;
            Assert.Equal(2, reports.Count);   // one per ELAPSED window; the idle one relays nothing

            // Progress carries WINDOW. This must be asserted on BOTH reports to mean anything: on the first the
            // window (1) and the new-step count (1) coincide, so one report cannot tell the two apart. The second
            // separates all three candidates - window 2, new steps 3, total steps 4 - so mapping Progress to
            // either step count at McpTools.cs:37 turns this line red. Monotonicity alone would not: all three of
            // those sequences increase, which is why the MCP "must increase" rule is not by itself evidence that
            // the right field was chosen.
            Assert.Equal(1f, reports[0].Progress);
            Assert.Equal(2f, reports[1].Progress);

            // The step counts ride in the human-readable Message, where they are informative without having to be
            // monotonic - that split is the reason Window exists as a separate field at all.
            Assert.Contains("1 new step(s)", reports[0].Message);
            Assert.Contains("3 new step(s)", reports[1].Message);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_proceeds_with_the_trajectory_model_when_the_catalog_is_transiently_unreachable()
    {
        // Gap-3: an EXISTING conversation already has a resolvable trajectory model (source: trajectory), so the
        // catalog is consulted only for deprecation VALIDATION, not required. When GetAvailableModels throws a
        // transient/dead RpcException (Unavailable, not Unimplemented/Cancelled), ResolveSendModelAsync must WARN to
        // Diagnostics and PROCEED with the trajectory model rather than failing the ask (F2 first-block broad catch,
        // AgyView.cs ~line 436-441). Reuses the trajectory-model fake pattern from
        // AskAsync_sends_the_conversations_own_model_from_the_trajectory, with a catalog that always throws.
        var initial = new[]
        {
            new CascadeStep
            {
                Kind = 15,
                Metadata = new CortexStepMetadata { GeneratorModel = 1016 },
                UserInput = new CascadeUserInput { Text = "prior assistant turn" },
            },
        };
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), initial, throwCatalogUnavailable: true);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        var diagnostics = new StringWriter();
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, Diagnostics = diagnostics });
            var reply = await view.AskAsync("please do X"); // must SUCCEED despite the catalog being unreachable.

            Assert.Equal(1016, fake.LastSentModel);
            Assert.Equal("ok", reply.Answer);
            var diagText = diagnostics.ToString();
            Assert.Contains("WARNING", diagText);
            Assert.Contains("catalog", diagText);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_FAILED_send_invalidates_the_model_catalog_so_the_next_ask_refetches()
    {
        // AGY-TEST-AUDIT 2026-08-30, second pass. The catalog is memoized per LS session and the ONLY
        // thing that drops it is InvalidateCatalog() on a non-Cancelled RpcException from the send - a
        // stale cache may have approved a now-deprecated model id. MEASURED: deleting that call left the
        // integration suite at 81/81, so the self-healing behaviour had no oracle at all.
        // THE ORACLE IS A COUNT, NOT A MESSAGE, because the refresh is invisible in the reply: it shows
        // up only as a second GetAvailableModels round trip on the NEXT ask.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        // A catalog with a DEFAULT: an empty one makes ResolveSendModelAsync throw before the send is
        // ever reached, which would fail this row for a reason that has nothing to do with the refresh.
        var catalog = new FetchAvailableModelsResponse { DefaultAgentModelId = "gemini-3.1-flash" };
        catalog.Models["gemini-3.1-flash"] = new ModelDetails { Model = 1042 };
        var fake = new FakeAskLs("conv-1", "reply", TimeSpan.Zero, Array.Empty<CascadeStep>(),
                                 catalog: catalog, waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });

            await view.AskAsync("first");
            var afterFirst = fake.CatalogCalls;
            Assert.True(afterFirst >= 1, "precondition: the first ask must consult the catalog at least once");

            // THE PASSING CONTROL. A second successful ask must NOT refetch - otherwise the assertion
            // below would hold even with InvalidateCatalog() deleted, and the row would be vacuous.
            await view.AskAsync("second");
            Assert.Equal(afterFirst, fake.CatalogCalls);

            // Now fail a send. Internal is deliberately NOT Cancelled: a caller-cancel is not a
            // stale-catalog signal and must NOT drop the cache (capstone F3).
            fake.ThrowOnSend = true;
            await Assert.ThrowsAsync<RpcException>(() => view.AskAsync("third"));
            fake.ThrowOnSend = false;

            await view.AskAsync("fourth");
            Assert.True(fake.CatalogCalls > afterFirst,
                "the failed send must have invalidated the catalog, so this ask refetches it");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task StatusAsync_reports_idle_when_probe_returns_fast()
    {
        var fake = new FakeAskLs("conv-1", "x", TimeSpan.Zero, Array.Empty<CascadeStep>()); // idle resolves immediately
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var st = await view.StatusAsync();
            Assert.Equal("idle", st.State);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task StatusAsync_reports_working_when_probe_outlasts_the_deadline()
    {
        var fake = new FakeAskLs("conv-1", "x", TimeSpan.FromSeconds(5), Array.Empty<CascadeStep>()); // never idle in 300ms
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var st = await view.StatusAsync();
            Assert.Equal("working", st.State);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task StatusAsync_reports_working_from_the_LOCAL_in_flight_map_not_from_the_probe()
    {
        // AGY-TEST-AUDIT 2026-08-30, second pass. There are TWO routes to the string "working" and only
        // one was tested. StatusAsync_reports_working_when_probe_outlasts_the_deadline drives the PROBE
        // route with a slow fake; the LOCAL fast path - `if (_inFlight.ContainsKey(conversationId))` -
        // had no row at all. MEASURED: neutering it left the integration suite at 81/81.
        // WHY THE FIXTURE DISCRIMINATES, which is the whole point. The probe here resolves IDLE
        // immediately (idleDelay TimeSpan.Zero), so the probe route would answer "idle". Only the
        // in-flight map can answer "working". Remove the fast path and this row gets "idle" and reds -
        // whereas a slow-probe fixture would answer "working" by the other route and prove nothing.
        // The wait plan blocks (GoesIdle: false) so the ask is still in flight when status is asked, and
        // WaitBlockedSignal is what makes that certain rather than racing a sleep against channel setup.
        // TWO WINDOWS, AND THE SECOND IS WHAT MAKES THIS DISCRIMINATE. The probe calls the SAME
        // WaitForConversationFullyIdle the ask does (LsClient.ProbeIdleAsync, 300ms deadline), so with a
        // single blocking entry the plan is clamped and the PROBE blocks too - answering "working" by the
        // other route and proving nothing. MEASURED: the first version of this row did exactly that and
        // the mutant PASSED. Window 0 blocks (the ask stays in flight); window 1 goes idle (the probe
        // answers "idle"). Only the in-flight map can now produce "working".
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),
                           new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "x", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            using var cts = new CancellationTokenSource();
            var askTask = view.AskAsync("long one", timeout: TimeSpan.FromSeconds(30),
                                        cancellationToken: cts.Token);
            await fake.WaitBlockedSignal;   // the ask is genuinely parked inside the RPC

            var st = await view.StatusAsync();
            Assert.Equal("working", st.State);

            cts.Cancel();
            try { await askTask; } catch { /* the ask is torn down deliberately; its outcome is not this row */ }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task StatusAsync_keeps_reporting_working_until_the_LAST_overlapping_ask_ends()
    {
        // The in-flight marker is a per-conversation REFERENCE COUNT. With a plain set, the first ask to end cleared the
        // marker while the second still ran, and status said "idle" in the middle of a turn.
        // Same discriminating shape as the row above: calls 0 and 1 block (the two asks), call 2 - the probe, if the local
        // marker did not answer first - goes idle, so only the marker can produce "working" once ask A is gone.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),
                           new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),
                           new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "x", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            using var ctsA = new CancellationTokenSource();
            using var ctsB = new CancellationTokenSource();
            var askA = view.AskAsync("first", timeout: TimeSpan.FromSeconds(60), cancellationToken: ctsA.Token);
            await fake.WaitBlockedSignal;   // A is parked inside the RPC
            var askB = view.AskAsync("second", timeout: TimeSpan.FromSeconds(60), cancellationToken: ctsB.Token);
            var give = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            while (fake.WaitCalls < 2 && DateTime.UtcNow < give) await Task.Delay(20);
            Assert.True(fake.WaitCalls >= 2, "the second ask never reached the wait");

            ctsA.Cancel();
            try { await askA; } catch { /* torn down deliberately */ }

            var st = await view.StatusAsync();
            Assert.Equal("working", st.State);   // B is still in flight

            ctsB.Cancel();
            try { await askB; } catch { /* torn down deliberately */ }
        }
        finally { Directory.Delete(dir, true); }
    }

    private sealed class ThrowingWriter : StringWriter
    {
        public override void WriteLine(string? value) => throw new IOException("diagnostics sink is full");
    }

    private sealed class MisprogrammedWriter : StringWriter
    {
        public override void WriteLine(string? value) => throw new InvalidOperationException("a bug in a custom sink");
    }

    private sealed class FaultingWriter(Exception fault) : StringWriter
    {
        public override void WriteLine(string? value) => throw fault;
    }

    [Fact]
    public async Task AskAsync_does_not_hide_a_programming_error_thrown_by_a_diagnostics_sink()
    {
        // Capstone Branch C R4: Diag swallows only what a SINK can produce (I/O, disposed, access, not-supported). A
        // programming error in a custom sink must still surface, else the guard hides real bugs. A blanket catch in
        // Diag turns this row green-for-the-wrong-reason: the ask would succeed and nothing would be thrown.
        var initial = new[]
        {
            new CascadeStep
            {
                Kind = 15,
                Metadata = new CortexStepMetadata { GeneratorModel = 1016 },
                UserInput = new CascadeUserInput { Text = "prior assistant turn" },
            },
        };
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), initial);

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, Diagnostics = new MisprogrammedWriter() });
            var thrown = await Assert.ThrowsAnyAsync<Exception>(() => view.AskAsync("please do X"));

            // The sink's exception, itself or as an inner cause - never silently swallowed.
            Exception? e = thrown;
            while (e is not null && e is not InvalidOperationException) e = e.InnerException;
            Assert.IsType<InvalidOperationException>(e);
            Assert.Equal("a bug in a custom sink", e.Message); // the sink's own throw, not an unrelated one
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task AskAsync_survives_a_diagnostics_sink_that_throws()
    {
        // Backlog agyview-diagnostics-writes-are-unguarded: the Diagnostics write is advisory and must never
        // fail the ask it describes. Same scenario as the trajectory-model row, but with a sink that throws.
        var initial = new[]
        {
            new CascadeStep
            {
                Kind = 15,
                Metadata = new CortexStepMetadata { GeneratorModel = 1016 },
                UserInput = new CascadeUserInput { Text = "prior assistant turn" },
            },
        };
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), initial);

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, Diagnostics = new ThrowingWriter() });
            await view.AskAsync("please do X");

            Assert.Equal(1016, fake.LastSentModel);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData(typeof(ObjectDisposedException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(NotSupportedException))]
    public async Task AskAsync_survives_each_non_io_sink_fault_that_Diag_names(Type faultType)
    {
        // Test-audit Branch C: Diag's `when` clause names FOUR sink faults and the row above pins only IOException.
        // One row per remaining type, so dropping any single `or X` from the clause reds a NAMED row instead of
        // leaving the suite green (the ask would then fail on a closed / read-only / unsupported sink).
        var fault = (Exception)Activator.CreateInstance(faultType, "sink fault")!;
        var initial = new[]
        {
            new CascadeStep
            {
                Kind = 15,
                Metadata = new CortexStepMetadata { GeneratorModel = 1016 },
                UserInput = new CascadeUserInput { Text = "prior assistant turn" },
            },
        };
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), initial);

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, Diagnostics = new FaultingWriter(fault) });
            await view.AskAsync("please do X");

            Assert.Equal(1016, fake.LastSentModel);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task AskAsync_sends_the_conversations_own_model_from_the_trajectory()
    {
        var initial = new[]
        {
            new CascadeStep
            {
                Kind = 15,
                Metadata = new CortexStepMetadata { GeneratorModel = 1016 },
                UserInput = new CascadeUserInput { Text = "prior assistant turn" },
            },
        };
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), initial);

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        var diagnostics = new StringWriter();
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, Diagnostics = diagnostics });
            await view.AskAsync("please do X");

            Assert.Equal(1016, fake.LastSentModel);                       // the conversation's model, not 1037.
            Assert.Contains("driving with model 1016 (source: trajectory)", diagnostics.ToString());
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task AskAsync_falls_back_to_legacy_model_for_a_new_conversation()
    {
        // No prior model in the trajectory -> the Task-3 fallback is the legacy const (Tasks 4-6 add the default).
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), Array.Empty<CascadeStep>());

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        var diagnostics = new StringWriter();
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, Diagnostics = diagnostics });
            await view.AskAsync("hi");

            Assert.Equal(LsClient.LegacyFallbackModelId, fake.LastSentModel);
            Assert.Contains("source: legacy", diagnostics.ToString());
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task AskAsync_uses_agy_default_for_a_new_conversation_when_catalog_is_available()
    {
        // Default key maps to 1042 (NOT LegacyFallbackModelId/1037), so a pass proves the default path ran.
        var catalog = new FetchAvailableModelsResponse { DefaultAgentModelId = "gemini-3.1-flash" };
        catalog.Models["gemini-3.1-pro-high"] = new ModelDetails { Model = 1037 };
        catalog.Models["gemini-3.1-flash"] = new ModelDetails { Model = 1042 };
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), Array.Empty<CascadeStep>(), catalog);

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        var diagnostics = new StringWriter();
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, Diagnostics = diagnostics });
            await view.AskAsync("first message");

            Assert.Equal(1042, fake.LastSentModel);                  // agy's default, resolved from the catalog.
            Assert.Contains("source: default", diagnostics.ToString());
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task AskAsync_throws_loud_deadlock_error_when_the_conversations_model_was_removed()
    {
        // Trajectory says the conversation ran 9999, but the live catalog no longer lists it (deprecated).
        var initial = new[]
        {
            new CascadeStep { Kind = 15, Metadata = new CortexStepMetadata { GeneratorModel = 9999 } },
        };
        var catalog = new FetchAvailableModelsResponse { DefaultAgentModelId = "k" };
        catalog.Models["k"] = new ModelDetails { Model = 1037 };       // 9999 is NOT present
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), initial, catalog);

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var ex = await Assert.ThrowsAsync<AgyModelUnavailableException>(() => view.AskAsync("go"));
            Assert.Contains("pick a new model AND send a message", ex.Message);
            Assert.Null(fake.LastSentModel);                          // never sent.
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task AskAsync_throws_when_new_conversation_and_catalog_has_no_default()
    {
        var emptyCatalog = new FetchAvailableModelsResponse();        // reachable, but no default / no models
        var fake = new FakeAskLs("conv-1", "ok", TimeSpan.FromMilliseconds(50), Array.Empty<CascadeStep>(), emptyCatalog);

        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var ex = await Assert.ThrowsAsync<AgyModelUnavailableException>(() => view.AskAsync("go"));
            Assert.Contains("no default model", ex.Message);
            Assert.Null(fake.LastSentModel);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task AskAsync_flags_TerminalTokenMissing_when_the_discipline_named_a_token_and_the_reply_lacks_it()
    {
        // The end-to-end half of the spec's demand. The unit test proves the oracle; this proves the WIRING
        // - that AskAsync actually consults it and surfaces the verdict on the reply.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "a full review with no terminal token", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var reply = await view.AskAsync("review it", expectTerminal: "VERDICT:");
            Assert.True(reply.TerminalTokenMissing);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_does_NOT_flag_when_the_reply_ends_with_the_expected_token()
    {
        // The passing control. Without it the row above is satisfied by a check that flags EVERYTHING.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "findings here\n\n[VERDICT: ALIGNED]", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var reply = await view.AskAsync("review it", expectTerminal: "VERDICT:");
            Assert.False(reply.TerminalTokenMissing);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_flags_EchoMissing_when_the_reply_never_quotes_the_artifact_s_last_line()
    {
        // The plan's draft of Evaluate13b COMPUTED echoMissing and then returned a record carrying only
        // the other two flags - the echo would have shipped permanently false. Deleting the assignment
        // again is invisible to every other row, so without this pair the fix has no oracle.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "Review complete.\n\n[VERDICT: ALIGNED]", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var reply = await view.AskAsync("review it", expectEcho: "the last line of the artifact");
            Assert.True(reply.EchoMissing);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_does_NOT_flag_EchoMissing_when_the_reply_quotes_that_line()
    {
        // The passing control: without it the row above is satisfied by a check that flags everything.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "findings\n\nECHO: the last line of the artifact\n\n[VERDICT: ALIGNED]",
                                 TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var reply = await view.AskAsync("review it", expectEcho: "the last line of the artifact");
            Assert.False(reply.EchoMissing);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AgyAsk_appends_a_TRUNCATED_block_when_the_terminal_token_is_missing()
    {
        // Without this the detector is inert: the flag is set and no caller ever sees it.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "a review with no token", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var result = await McpTools.AgyAsk(view, "review it",
                new CollectingProgress<ProgressNotificationValue>(), discipline: "agy-capstone");
            var texts = result.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            Assert.Contains(texts, t => t.Contains("[13b] TRUNCATED REPLY"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AgyAsk_appends_an_ECHO_MISSING_block_when_the_reply_never_echoes()
    {
        // AGY-TEST-AUDIT 2026-08-30, second pass. The FLAG was pinned and the BLOCK was not.
        // AskAsync_flags_EchoMissing_... asserts reply.EchoMissing is true, and the sibling block one
        // branch up (TRUNCATED REPLY) has three Assert.Contains rows - but ECHO MISSING appeared in this
        // suite ONLY inside DoesNotContain assertions. The suite pinned the block's ABSENCE and never its
        // PRESENCE, so the emission could be deleted outright and nothing would notice.
        // MEASURED: replacing the else-if condition with `false` left the integration suite at 81/81.
        // Same shape as AgyAsk_appends_a_TRUNCATED_block_...: without this the detector is inert - the
        // flag is set and no caller ever sees it.
        // THE REPLY CARRIES ITS TERMINAL TOKEN DELIBERATELY. TerminalTokenMissing is checked FIRST and
        // this is an else-if, so a reply missing the token would take the branch above and this row would
        // pass on the wrong block. The artifact supplies a last line the reply never quotes.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "Review complete.\n\n[VERDICT: ALIGNED]", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var result = await McpTools.AgyAsk(view, "review it",
                new CollectingProgress<ProgressNotificationValue>(), discipline: "agy-capstone",
                artifactPath: WriteArtifact(dir, "notes\nthe last line of the artifact\n"));
            var texts = result.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            Assert.Contains(texts, t => t.Contains("[13b] ECHO MISSING"));
            // The block that must NOT have fired: proves the else-if took THIS arm and not the one above.
            Assert.DoesNotContain(texts, t => t.Contains("[13b] TRUNCATED REPLY"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AgyAsk_appends_NO_13b_block_when_the_reply_is_complete()
    {
        // The passing control. Without it, a check that appends the warning ALWAYS satisfies the row above.
        //
        // A FULLY compliant consult now means BOTH signals were available and both were satisfied: a
        // terminal token AND an echo of the artifact's last substantive line. The consult that supplies no
        // echo target is legitimately told so (see the NO ECHO row), so this control supplies one.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "findings\n\nthe last line of the artifact\n\n[VERDICT: ALIGNED]",
                                 TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var result = await McpTools.AgyAsk(view, "review it",
                new CollectingProgress<ProgressNotificationValue>(),
                discipline: "agy-capstone",
                artifactPath: WriteArtifact(dir, "notes\nthe last line of the artifact\n"));
            var texts = result.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            Assert.DoesNotContain(texts, t => t.Contains("[13b]"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Only_ONE_13b_block_is_emitted_when_several_verdicts_fire_at_once()
    {
        // MUTATION-AUDIT ROW. The blocks are if/else-if on purpose - a truncated reply is usually also
        // an un-echoed and a small one, and emitting all of them makes the verdicts compete for the
        // reader's attention until the operator skims past all of them. Turning the else-if into
        // independent ifs left every other row green, so the design decision had no oracle.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "a review with no token", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            // BOTH deterministic verdicts fire: no terminal token AND no echo of the artifact's last line.
            var result = await McpTools.AgyAsk(view, "review it",
                new CollectingProgress<ProgressNotificationValue>(),
                discipline: "agy-capstone",
                artifactPath: WriteArtifact(dir, "notes\nthe last line of the artifact\n"));
            var texts = result.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();

            var only = Assert.Single(texts, t => t.Contains("[13b]"));
            Assert.Contains("[13b] TRUNCATED REPLY", only);   // the STRONGEST verdict is the one shown
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_FAILED_ask_does_not_surface_the_PREVIOUS_ask_s_13b_verdict()
    {
        // CAPSTONE R1 FINDING (State Corruptor), verified and STRONGER than reported. The peer flagged
        // AgyView.LastReply as a concurrency race on a singleton - Program.cs:44 does register AgyView as
        // a singleton, so that is real. But the defect is reachable SINGLE-THREADED and needs no race at
        // all: RunAsync catches the exception and returns an error payload, while LastReply still holds
        // the PREVIOUS ask's verdicts - so a failed ask reports a truncation verdict about a reply that
        // does not exist. A deterministic control beats a timing-dependent one.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),    // ask 1 succeeds, and is FLAGGED
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false),   // ask 2 stalls -> modal hang
        };
        var fake = new FakeAskLs("conv-1", "a review with no token", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });

            var first = await McpTools.AgyAsk(view, "review it",
                new CollectingProgress<ProgressNotificationValue>(), discipline: "agy-capstone");
            var firstTexts = first.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            Assert.Contains(firstTexts, t => t.Contains("[13b] TRUNCATED REPLY"));   // precondition

            var second = await McpTools.AgyAsk(view, "review it again",
                new CollectingProgress<ProgressNotificationValue>(), discipline: "agy-capstone");
            var secondTexts = second.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            // ASSERT NO VERDICT, not "no 13b block at all". A verdict is a claim ABOUT A REPLY, and the
            // second ask produced none, so none of the three may appear. NO ECHO is a fact about the ASK
            // and is legitimately present either way - blanket-asserting its absence would pin an
            // unrelated design into this row and break it the next time a notice is added.
            Assert.DoesNotContain(secondTexts, t => t.Contains("TRUNCATED REPLY"));
            Assert.DoesNotContain(secondTexts, t => t.Contains("ECHO MISSING"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AgyAsk_warns_ECHO_WEAK_when_the_echo_target_cannot_discriminate()
    {
        // CAPSTONE R1 fold, re-pointed by the R8 trim. The driver now READS the artifact, so the weak
        // case is a weak FILE rather than a weak string a caller typed: a source file whose tail is all
        // punctuation yields no line that could prove anything. Silently skipping would leave the
        // operator believing the check ran.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "a review", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var weak = await McpTools.AgyAsk(view, "review it",
                new CollectingProgress<ProgressNotificationValue>(),
                discipline: "agy-capstone", artifactPath: WriteArtifact(dir, "}\n```\n---\n"));
            var weakTexts = weak.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            Assert.Contains(weakTexts, t => t.Contains("[13b] ECHO WEAK"));
            // And it must NOT also be reported as a missing echo - the target is the problem, not the peer.
            Assert.DoesNotContain(weakTexts, t => t.Contains("[13b] ECHO MISSING"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AgyAsk_does_NOT_warn_ECHO_WEAK_for_a_substantive_target()
    {
        // The passing control: without it a predicate that calls every target weak satisfies the row above
        // and disables the echo check everywhere while looking diligent.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "a review", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var ok = await McpTools.AgyAsk(view, "review it",
                new CollectingProgress<ProgressNotificationValue>(),
                discipline: "agy-capstone",
                artifactPath: WriteArtifact(dir, "notes\nthe last line of the artifact\n"));
            var okTexts = ok.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            Assert.DoesNotContain(okTexts, t => t.Contains("[13b] ECHO WEAK"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_discipline_consult_that_OMITS_the_echo_target_is_told_so()
    {
        // CAPSTONE R2 FINDING (Mechanism Gamer), verified: the ECHO WEAK guard only fired when expectEcho
        // was NON-NULL, so an agent that simply omitted the parameter bypassed the strongest signal in
        // total silence. That is the same fail-open shape the UNCHECKED notice was created to close for
        // `discipline` - a guard you can skip by not talking to it. Omission stays LEGAL (a design
        // question has no artifact to echo); it just stops being invisible.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "findings\n\n[VERDICT: ALIGNED]", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var result = await McpTools.AgyAsk(view, "review it",
                new CollectingProgress<ProgressNotificationValue>(), discipline: "agy-capstone");
            var texts = result.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            Assert.Contains(texts, t => t.Contains("[13b] NO ECHO"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AgyAsk_appends_UNCHECKED_when_no_discipline_is_named()
    {
        // The loud-omission block gets its OWN oracle rather than being observed incidentally by an
        // unrelated guidance row. A caller that names no discipline must be TOLD the checks did not run -
        // a check that was never turned on, and said nothing about it, is the same failure as one that
        // can be turned off.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "an ordinary answer", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var result = await McpTools.AgyAsk(view, "hello",
                new CollectingProgress<ProgressNotificationValue>());
            var texts = result.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            var notice = Assert.Single(texts, t => t.Contains("[13b] UNCHECKED"));
            // It must NAME the disciplines, or the operator cannot act on it.
            Assert.Contains("adversarial-panel-review", notice);
            Assert.Contains("agy-capstone", notice);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task The_UNCHECKED_notice_is_shown_ONCE_per_session_not_on_every_ask()
    {
        // R8 TRIM. Every other UNCHECKED row builds a FRESH AgyView, so none of them can see a latch at
        // all - the change would have shipped untested, which is the exact vacuity this review kept
        // finding. agy_ask serves ordinary questions too, and a block on every one of those is how an
        // operator learns to skip [13b] entirely.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),
        };
        var fake = new FakeAskLs("conv-1", "an ordinary answer", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });

            var first = await McpTools.AgyAsk(view, "hello",
                new CollectingProgress<ProgressNotificationValue>());
            Assert.Contains(first.Content.OfType<TextContentBlock>().Select(b => b.Text),
                            t => t.Contains("[13b] UNCHECKED"));

            var second = await McpTools.AgyAsk(view, "hello again",
                new CollectingProgress<ProgressNotificationValue>());
            Assert.DoesNotContain(second.Content.OfType<TextContentBlock>().Select(b => b.Text),
                                  t => t.Contains("[13b] UNCHECKED"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task An_UNKNOWN_discipline_is_reported_UNCHECKED_rather_than_silently_accepted()
    {
        // A mistyped discipline is the realistic failure - "agy_capstone", "capstone", a stale name. It
        // must not look identical to a clean consult, which is exactly what returning a guessed token
        // would produce.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "a review with no token", TimeSpan.Zero,
                                 Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var result = await McpTools.AgyAsk(view, "review it",
                new CollectingProgress<ProgressNotificationValue>(), discipline: "agy_capstone");
            var texts = result.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            Assert.Contains(texts, t => t.Contains("[13b] UNCHECKED"));
            Assert.DoesNotContain(texts, t => t.Contains("[13b] TRUNCATED REPLY"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task AskAsync_with_NO_expectation_never_flags()
    {
        // Every non-discipline ask goes through this path. If it flagged, agy_ask would report truncation
        // on ordinary questions forever.
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", "just an answer", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog });
            var reply = await view.AskAsync("hello");
            Assert.False(reply.TerminalTokenMissing);
            Assert.False(reply.EchoMissing);
        }
        finally { Directory.Delete(dir, true); }
    }

    // ---- Branch 22 (ROADMAP section 74) ----

    private static async Task<(AskReply Reply, FakeAskLs Fake)> AskOnce(
        string replyText, string dir, Action<FakeAskLs>? arrange = null, string? captureDir = null,
        string? expectTerminal = "VERDICT:", string? expectEcho = "the last line of the artifact")
    {
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", replyText, TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        arrange?.Invoke(fake);
        await using var app = await StartFakeAsync(fake);
        var agyDir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, ReplyCaptureDir = captureDir });
            return (await view.AskAsync("review it", expectTerminal: expectTerminal, expectEcho: expectEcho), fake);
        }
        finally { Directory.Delete(agyDir, true); }
    }

    private static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "b22-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    [Fact]
    public async Task A_long_complete_reply_keeps_its_verdict_although_Answer_is_cut()
    {
        var dir = TempDir();
        try
        {
            var text = new string('x', BoundedView.AskMaxStepChars + 500) + "\n\n" + GoodReport;
            var (r, _) = await AskOnce(text, dir, captureDir: Path.Combine(dir, "cap"));
            Assert.True(r.AnswerTruncated);
            Assert.False(r.TerminalTokenMissing);   // D3: checked on the untruncated run
            Assert.False(r.EchoMissing);
            Assert.Equal("chat", r.CheckedSource);
            Assert.NotNull(r.ReplyFile);
            var captured = File.ReadAllText(r.ReplyFile!);
            Assert.StartsWith("----- agy step ", captured);
            Assert.EndsWith("[VERDICT: ALIGNED]\n", captured);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_failed_capture_never_fails_the_ask()
    {
        var dir = TempDir();
        try
        {
            var blocker = Path.Combine(dir, "a-file");
            File.WriteAllText(blocker, "x");
            var (r, _) = await AskOnce(GoodReport, dir, captureDir: blocker);
            Assert.Equal(GoodReport, r.Answer);
            Assert.Null(r.ReplyFile);
            Assert.False(string.IsNullOrWhiteSpace(r.CaptureError));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task No_capture_dir_means_no_ReplyFile_and_no_CaptureError()
    {
        var dir = TempDir();
        try
        {
            var (r, _) = await AskOnce(GoodReport, dir);
            Assert.Null(r.ReplyFile);
            Assert.Null(r.CaptureError);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_discipline_ask_requests_a_peer_file_inside_agy_s_workspace()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var (r, fake) = await AskOnce(GoodReport, dir, f => f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri });
            var expectedPath = Path.Combine(ws, ".clavity", "scratch", "agy-replies", "conv-1-0.md");
            Assert.StartsWith("review it\n\n---\nREPLY FILE", fake.LastSentText);
            Assert.Contains("\n" + expectedPath + "\n", fake.LastSentText);   // the peer WAS asked, at this path
            Assert.Matches("agy-reply-nonce: [0-9a-f]{32}$", fake.LastSentText);
            Assert.Null(r.PeerFile);          // ...but the healthy result does not carry it (owner ruling, capstone R2 CA1)
            Assert.Null(r.PeerFileStatus);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task An_ordinary_ask_is_sent_raw_even_when_a_workspace_is_known()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var (r, fake) = await AskOnce(GoodReport, dir, f => f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri },
                                          expectTerminal: null, expectEcho: null);
            Assert.Equal("review it", fake.LastSentText);
            Assert.Null(r.PeerFile);
            Assert.Null(r.CheckedSource);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("no-shield", ".gitignore")]
    [InlineData("two-workspaces", "2 workspaces")]
    [InlineData("no-metadata", "unknown")]
    public async Task No_peer_file_is_requested_when_D_root_or_D_shield_says_no(string shape, string why)
    {
        var dir = TempDir();
        try
        {
            var ws = shape == "no-shield" ? Directory.CreateDirectory(Path.Combine(dir, "bare")).FullName : ShieldedWorkspace(dir);
            var uri = new Uri(ws).AbsoluteUri;
            // A FLAGGED reply ("Noted." has no verdict): the status is dropped on a healthy reply (capstone R2 CA1).
            var (r, fake) = await AskOnce("Noted.", dir, f => f.WorkspaceUris = shape switch
            {
                "two-workspaces" => new[] { uri, uri },
                "no-metadata" => null,
                _ => new[] { uri },
            });
            Assert.Equal("review it", fake.LastSentText);
            Assert.Null(r.PeerFile);
            Assert.True(r.TerminalTokenMissing);
            Assert.Contains(why, r.PeerFileStatus);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_transient_metadata_failure_costs_the_peer_file_and_not_the_ask()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            // A FLAGGED reply keeps the status (it is dropped on a healthy one); the ask must still come back as a reply.
            var (r, fake) = await AskOnce("Noted.", dir, f =>
            {
                f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri };
                f.MetadataFailure = StatusCode.Internal;
            });
            Assert.Equal("review it", fake.LastSentText);
            Assert.Null(r.PeerFile);
            Assert.True(r.TerminalTokenMissing);
            Assert.Contains("unknown", r.PeerFileStatus);
            Assert.Contains("metadata blip", r.PeerFileStatus);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task The_peer_file_rescues_a_reply_whose_chat_copy_failed()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var (r, _) = await AskOnce("Noted.", dir, f =>
            {
                f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri };
                f.OnSend = PeerWrites(GoodReport);
            });
            Assert.False(r.TerminalTokenMissing);
            Assert.False(r.EchoMissing);
            Assert.Equal("peer-file", r.CheckedSource);
            Assert.Equal(GoodReport, r.Answer);   // the text that passed is the text the driver receives (agy F4)
            Assert.False(r.TurnEndedOnToolStep);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_rescued_tool_ended_turn_is_complete_but_REPORTED()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var (r, _) = await AskOnce(GoodReport, dir, f =>
            {
                f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri };
                f.OnSend = PeerWrites(GoodReport);
                f.TrailingToolStep = true;
            });
            Assert.Equal("peer-file", r.CheckedSource);
            Assert.True(r.TurnEndedOnToolStep);
            Assert.False(r.TerminalTokenMissing);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_rescued_Answer_is_bounded_like_a_chat_Answer()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var body = new string('y', BoundedView.AskMaxStepChars + 10) + "\n\n" + GoodReport;
            var (r, _) = await AskOnce("Noted.", dir, f =>
            {
                f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri };
                f.OnSend = PeerWrites(body);
            });
            Assert.Equal("peer-file", r.CheckedSource);
            Assert.Equal(BoundedView.AskMaxStepChars, r.Answer!.Length);
            Assert.True(r.AnswerTruncated);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("wrong-nonce", "nonce")]
    [InlineData("fails-too", "failed the completeness checks")]
    public async Task A_peer_file_that_cannot_be_trusted_leaves_the_chat_verdict(string shape, string why)
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var (r, _) = await AskOnce("Noted.", dir, f =>
            {
                f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri };
                f.OnSend = shape == "wrong-nonce" ? PeerWrites(GoodReport, nonceOverride: new string('0', 32))
                                                  : PeerWrites("report without a token");
            });
            Assert.True(r.TerminalTokenMissing);
            Assert.Equal("chat", r.CheckedSource);
            Assert.Equal("Noted.", r.Answer);
            Assert.Contains(why, r.PeerFileStatus);
            Assert.NotNull(r.PeerFile);       // flagged: the agent is sent to the peer file by name
        }
        finally { Directory.Delete(dir, true); }
    }

    private static async Task<(List<string> Texts, JsonElement Json)> AgyAskOnce(string replyText, string dir,
        Action<FakeAskLs>? arrange = null, string? captureDir = null, string? discipline = "agy-capstone")
    {
        var plan = new[] { new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true) };
        var fake = new FakeAskLs("conv-1", replyText, TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        arrange?.Invoke(fake);
        await using var app = await StartFakeAsync(fake);
        var agyDir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, ReplyCaptureDir = captureDir });
            var result = await McpTools.AgyAsk(view, "review it", new CollectingProgress<ProgressNotificationValue>(),
                discipline: discipline, artifactPath: WriteArtifact(dir, "notes\nthe last line of the artifact\n"));
            var texts = result.Content.OfType<TextContentBlock>().Select(b => b.Text).ToList();
            return (texts, JsonDocument.Parse(texts[0]).RootElement.Clone());
        }
        finally { Directory.Delete(agyDir, true); }
    }

    [Fact]
    public async Task TRUNCATED_names_the_capture_file_and_the_order()
    {
        var dir = TempDir();
        try
        {
            var (texts, json) = await AgyAskOnce("a review with no token", dir, captureDir: Path.Combine(dir, "cap"));
            var block = Assert.Single(texts, t => t.Contains("[13b]"));
            Assert.StartsWith("[13b] TRUNCATED REPLY", block);
            Assert.Contains($"(1) read the last 200 lines of {json.GetProperty("ReplyFile").GetString()}", block);
            Assert.Contains("re-ask at most once", block);
            Assert.DoesNotContain("Recover with agy_look or re-ask", block);
        }
        finally { Directory.Delete(dir, true); }
    }

    // The false flag the flux sessions saw on adversarial-panel-review: the peer obeyed a brief that demanded the [VERDICT: ...] vocabulary
    // of the other disciplines, so a complete reply ended on a bracket line the panel contract does not accept. The notice must say so.
    [Fact]
    public async Task TRUNCATED_on_a_panel_ask_names_PANEL_VERDICT_and_the_line_it_saw()
    {
        var dir = TempDir();
        try
        {
            var (texts, _) = await AgyAskOnce("seat reports\n\n[VERDICT: GREEN]\n", dir, discipline: "adversarial-panel-review");
            var block = Assert.Single(texts, t => t.Contains("[13b]"));
            Assert.StartsWith("[13b] TRUNCATED REPLY: the terminal token this discipline requires", block);
            Assert.Contains("'PANEL VERDICT'", block);
            Assert.Contains("'[VERDICT: GREEN]'", block);
            Assert.Contains("fix the brief", block);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task TRUNCATED_on_a_capstone_ask_names_VERDICT_and_the_line_it_saw()
    {
        var dir = TempDir();
        try
        {
            var (texts, _) = await AgyAskOnce("a review with no token", dir);
            var block = Assert.Single(texts, t => t.Contains("[13b]"));
            Assert.Contains("'VERDICT:'", block);
            Assert.Contains("'a review with no token'", block);
            Assert.DoesNotContain("fix the brief", block);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task ECHO_MISSING_names_the_order_too()
    {
        var dir = TempDir();
        try
        {
            var (texts, _) = await AgyAskOnce("Review complete.\n\n[VERDICT: ALIGNED]", dir, captureDir: Path.Combine(dir, "cap"));
            var block = Assert.Single(texts, t => t.Contains("[13b]"));
            Assert.StartsWith("[13b] ECHO MISSING", block);
            Assert.Contains("Recover in this order: (1) read the last 200 lines of ", block);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task With_no_file_at_all_the_notice_names_agy_look_for_a_short_reply_only()
    {
        var dir = TempDir();
        try
        {
            var (texts, _) = await AgyAskOnce("a review with no token", dir);
            Assert.Contains(texts, t => t.StartsWith("[13b] TRUNCATED REPLY") && t.Contains("agy_look, for a SHORT reply only"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_passing_but_cut_Answer_gets_the_ANSWER_CUT_pointer()
    {
        var dir = TempDir();
        try
        {
            var text = new string('x', BoundedView.AskMaxStepChars + 500) + "\n\n" + GoodReport;
            var (texts, json) = await AgyAskOnce(text, dir, captureDir: Path.Combine(dir, "cap"));
            var block = Assert.Single(texts, t => t.Contains("[13b]"));
            Assert.StartsWith("[13b] ANSWER CUT", block);
            Assert.Contains(json.GetProperty("ReplyFile").GetString()!, block);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_rescue_is_announced_not_silent()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var (texts, json) = await AgyAskOnce("Noted.", dir, f =>
            {
                f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri };
                f.OnSend = PeerWrites(GoodReport);
            });
            var block = Assert.Single(texts, t => t.Contains("[13b]"));
            Assert.StartsWith("[13b] RESCUED FROM PEER FILE", block);
            Assert.Equal("peer-file", json.GetProperty("CheckedSource").GetString());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_rescued_Answer_cut_never_splits_a_surrogate_pair()
    {
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            const string emoji = "\U0001F600";
            var body = new string('y', BoundedView.AskMaxStepChars - 1) + emoji + "\n\n" + GoodReport;
            var (r, _) = await AskOnce("Noted.", dir, f =>
            {
                f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri };
                f.OnSend = PeerWrites(body);
            });
            Assert.Equal("peer-file", r.CheckedSource);
            Assert.True(r.AnswerTruncated);
            Assert.False(char.IsHighSurrogate(r.Answer![^1]));
            Assert.Equal(BoundedView.AskMaxStepChars - 1, r.Answer.Length);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_timeout_diagnostic_summary_cut_never_splits_a_surrogate_pair()
    {
        // Capstone R2 FA3: BuildTimeoutDiagnostic keeps the last step's first 500 characters. A Kind-5 step with user
        // text is not a turn end, so the second window (server times out, no progress) throws Stall with the diagnostic.
        var longStep = new CascadeStep
        {
            Kind = 5,
            UserInput = new CascadeUserInput { Text = new string('p', 499) + "\U0001F600" + new string('q', 20) },
        };
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, AppendAfter: longStep),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: false, ServerTimesOut: true),
        };
        var fake = new FakeAskLs("conv-1", "unused", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, IdleStallWindow = TimeSpan.FromMilliseconds(300) });
            var ex = await Assert.ThrowsAsync<AgyModalHangException>(() => view.AskAsync("stall me"));
            Assert.Equal(new string('p', 499), ex.Diagnostic!.LastStepSummary);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_healthy_discipline_reply_carries_no_file_pointers()
    {
        // Owner ruling 2026-10-07 (capstone R2 CA1): option 3.
        var dir = TempDir();
        try
        {
            var ws = ShieldedWorkspace(dir);
            var (r, fake) = await AskOnce(GoodReport, dir, f => f.WorkspaceUris = new[] { new Uri(ws).AbsoluteUri },
                                          captureDir: Path.Combine(dir, "cap"));
            Assert.StartsWith("review it\n\n---\nREPLY FILE", fake.LastSentText);   // the capture and the request both happened
            Assert.True(Directory.GetFiles(Path.Combine(dir, "cap"), "*.md").Length == 1);
            Assert.Equal("chat", r.CheckedSource);
            Assert.Null(r.ReplyFile);
            Assert.Null(r.PeerFile);
            Assert.Null(r.PeerFileStatus);
            var json = System.Text.Json.JsonSerializer.Serialize(r);
            Assert.DoesNotContain("ReplyFile", json);
            Assert.DoesNotContain("PeerFile", json);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task An_ordinary_ask_keeps_ReplyFile_because_nothing_else_can_flag_a_displaced_report()
    {
        var dir = TempDir();
        try
        {
            var (r, _) = await AskOnce("Noted.", dir, captureDir: Path.Combine(dir, "cap"), expectTerminal: null, expectEcho: null);
            Assert.NotNull(r.ReplyFile);
            Assert.True(File.Exists(r.ReplyFile));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_flagged_discipline_reply_keeps_ReplyFile_and_a_capture_error_survives_a_healthy_one()
    {
        var dir = TempDir();
        try
        {
            var (flagged, _) = await AskOnce("Noted.", dir, captureDir: Path.Combine(dir, "cap"));
            Assert.True(flagged.TerminalTokenMissing);
            Assert.NotNull(flagged.ReplyFile);

            var blocker = Path.Combine(dir, "a-file");
            File.WriteAllText(blocker, "x");
            var (healthy, _) = await AskOnce(GoodReport, dir, captureDir: blocker);
            Assert.False(healthy.TerminalTokenMissing);
            Assert.Null(healthy.ReplyFile);
            Assert.False(string.IsNullOrWhiteSpace(healthy.CaptureError));   // a failure signal is never hidden
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_reply_missing_ONLY_its_terminal_token_keeps_ReplyFile()
    {
        // The echo line is present, so the echo check passes: the TOKEN guard is the only thing that can keep the pointer.
        // (A reply like "Noted." fails both checks, and the echo guard alone would hide a broken token guard.)
        var dir = TempDir();
        try
        {
            var (r, _) = await AskOnce("report\n\nthe last line of the artifact", dir, captureDir: Path.Combine(dir, "cap"));
            Assert.True(r.TerminalTokenMissing);
            Assert.False(r.EchoMissing);
            Assert.NotNull(r.ReplyFile);
        }
        finally { Directory.Delete(dir, true); }
    }

    // AGY-FIRST clavity-ls-logging: the server's event log, driven end to end through a real view against the fake LS.
    [Fact]
    public async Task A_healthy_status_poll_records_its_events_but_carries_no_ring_in_its_reply()
    {
        var fake = new FakeAskLs("conv-1", "x", TimeSpan.Zero, Array.Empty<CascadeStep>());
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var log = new LsEventLog();
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, Events = log });
            var json = await McpTools.AgyStatus(view);

            using var doc = System.Text.Json.JsonDocument.Parse(json);
            // OMITTED, not null: a routine pre-fire poll is byte-for-byte what it was before the event log existed.
            Assert.False(doc.RootElement.TryGetProperty("RecentEvents", out _));
            var events = log.Snapshot().Select(l => System.Text.Json.JsonDocument.Parse(l).RootElement.Clone()).ToArray();
            Assert.Equal(new[] { "start", "connect", "end" }, events.Select(e => e.GetProperty("phase").GetString()).ToArray());
            Assert.Equal("cli.log", events[1].GetProperty("endpoint_src").GetString());
            Assert.Equal("success", events[2].GetProperty("outcome").GetString());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task An_ask_records_the_model_it_drives_with_and_where_that_came_from()
    {
        var initial = new[] { new CascadeStep { Kind = 14, UserInput = new CascadeUserInput { Text = "original" } } };
        var fake = new FakeAskLs("conv-1", "agy reply here", TimeSpan.FromMilliseconds(50), initial);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var log = new LsEventLog();
            var view = new AgyView(new AgyViewOptions { CliLogPath = cliLog, Events = log });
            await McpTools.AgyAsk(view, "please do X", new CollectingProgress<ProgressNotificationValue>());

            var events = log.Snapshot().Select(l => System.Text.Json.JsonDocument.Parse(l).RootElement.Clone()).ToArray();
            var model = Assert.Single(events, e => e.GetProperty("phase").GetString() == "model");
            Assert.Equal("agy_ask", model.GetProperty("tool").GetString());
            Assert.True(model.GetProperty("model").GetInt32() > 0);
            Assert.False(string.IsNullOrEmpty(model.GetProperty("model_src").GetString()));
            Assert.Equal("start", events[0].GetProperty("phase").GetString());
            Assert.Equal("success", events[^1].GetProperty("outcome").GetString());
            // No payload: neither the prompt nor the reply text may appear anywhere in the ring.
            Assert.DoesNotContain(log.Snapshot(), l => l.Contains("please do X") || l.Contains("agy reply here"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_long_ask_records_one_progress_event_per_elapsed_window_with_the_elapsed_time()
    {
        // The silent gap of a long wait is the thing the log exists to explain: each elapsed window leaves a line.
        var plan = new[]
        {
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 1, GoesIdle: false),
            new FakeAskLs.WaitStep(AppendSteps: 0, GoesIdle: true),
        };
        var fake = new FakeAskLs("conv-1", "final answer", TimeSpan.Zero, Array.Empty<CascadeStep>(), waitPlan: plan);
        await using var app = await StartFakeAsync(fake);
        var dir = SetUpAgyDir(PortOf(app), out var cliLog);
        try
        {
            var log = new LsEventLog();
            var view = new AgyView(new AgyViewOptions
            {
                CliLogPath = cliLog,
                Events = log,
                IdleStallWindow = TimeSpan.FromMilliseconds(150),
                IdleAbsoluteMax = TimeSpan.Zero,
            });
            await McpTools.AgyAsk(view, "do a long thing", new CollectingProgress<ProgressNotificationValue>());

            var progress = log.Snapshot().Select(l => System.Text.Json.JsonDocument.Parse(l).RootElement.Clone())
                .Where(e => e.GetProperty("phase").GetString() == "progress").ToArray();
            Assert.Equal(2, progress.Length);   // two ELAPSED windows; the window that went idle reports nothing
            Assert.All(progress, e => Assert.Equal("agy_ask", e.GetProperty("tool").GetString()));
            Assert.True(progress[0].GetProperty("dur_ms").GetInt64() >= 100);   // the stall window is 150 ms
            Assert.True(progress[1].GetProperty("dur_ms").GetInt64() >= progress[0].GetProperty("dur_ms").GetInt64());
            var waits = progress.Select(e => e.GetProperty("wait")).ToArray();
            Assert.All(waits, w => Assert.Equal("timer", w.GetProperty("ended_by").GetString()));
            Assert.Equal(new[] { 1, 2 }, waits.Select(w => w.GetProperty("new_steps").GetInt32()));
            Assert.Equal(5, waits[1].GetProperty("last_kind").GetInt32());
        }
        finally { Directory.Delete(dir, true); }
    }
}
