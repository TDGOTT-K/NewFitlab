using System.Reflection;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Scripting;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection(typeof(ScriptTimingCollection))]
public sealed class ScenarioRunSpanTests
{
    // Host internals stay private; its formatters are also linked into this test assembly.
    private static T Read<T>(object value, string name) => (T)value.GetType()
        .GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(value)!;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunCaptureKeepsOrdinalOwnerSlotsAndNestedAbsoluteSpans(bool enabled)
    {
        var prior = Environment.GetEnvironmentVariable("NENGINE_BENCHMARK_DIAGNOSTICS");
        Environment.SetEnvironmentVariable("NENGINE_BENCHMARK_DIAGNOSTICS", enabled ? "1" : null);
        try
        {
            var teams = new[] { new ScenarioTeam("z", "Z", "#444"), new ScenarioTeam("a", "A", "#444") };
            var fit = CombatReplaySessionTests.Fit("[Rifter, spans]\n");
            IReadOnlyDictionary<string, string> bundle = new Dictionary<string, string>
                { ["main.js"] = "module.exports.loop=()=>{RawMemory.set('spans');console.log('retained');};" };
            var session = CombatReplaySession.Open(Shared.Data, new(17, 1, teams,
                teams.Select(t => new ScenarioShip(t.Id, t.Id, t.Id, fit)).ToArray(),
                Scripts: teams.ToDictionary(t => t.Id, _ => bundle)), new(Shared.Data) { ScriptSpeed = 0.01 });
            try
            {
                var snapshot = Read<object>(session.Observe("a"), "observation");
                var text = (string)typeof(ReplayJson).GetMethod("Text", BindingFlags.Static | BindingFlags.NonPublic)!
                    .MakeGenericMethod(snapshot.GetType()).Invoke(null, [snapshot])!;
                Assert.Equal(System.Text.Encoding.UTF8.GetString(ReplayJson.Bytes(snapshot)), text);
                var step = session.Step("spans", 0, budgetMs: 30000);
                Assert.Empty(Assert.Single(step.Records).Commands);
                using var records = System.Text.Json.JsonDocument.Parse(ReplayJson.Bytes(step.Records[0].Scripts));
                foreach (var record in records.RootElement.EnumerateArray())
                {
                    Assert.Null(record.GetProperty("fault").GetString());
                    Assert.Equal("spans", record.GetProperty("memory").GetProperty("value").GetString());
                    Assert.Equal("retained", record.GetProperty("logs")[0].GetString());
                }
                var raw = Read<object?>(session, "ScriptRunMeasurements");
                if (!enabled) { Assert.Null(raw); return; }
                Assert.NotNull(raw);
                Assert.True(Read<long>(raw, "SnapshotAllocatedBytes") > 0);
                Assert.True(Read<long>(raw, "ProcessCpuAfterSnapshot") >= Read<long>(raw, "ProcessCpuBefore"));
                var cpuEdges = new[] { "RunEnteredAt", "SnapshotCpuBeforeReadStartedAt",
                    "SnapshotCpuBeforeReadEndedAt", "SnapshotCpuAfterReadStartedAt", "SnapshotCpuAfterReadEndedAt",
                    "SnapshotDoneAt" }.Select(n => Read<long>(raw, n)).ToArray();
                Assert.Equal(cpuEdges.Order(), cpuEdges);
                if (OperatingSystem.IsWindows())
                {
                    var before = Read<ScriptThreadCpu>(raw, "SnapshotThreadCpuBefore");
                    var after = Read<ScriptThreadCpu>(raw, "SnapshotThreadCpuAfter");
                    Assert.NotEqual(0U, before.OsThreadId); Assert.Equal(before.OsThreadId, after.OsThreadId);
                    Assert.True(after.KernelTicks >= before.KernelTicks && after.UserTicks >= before.UserTicks);
                }
                var phases = new[] { "RunEnteredAt", "SnapshotDoneAt", "ParallelEnteredAt",
                    "ParallelJoinedAt", "ResultsDoneAt" }.Select(n => Read<long>(raw, n)).ToArray();
                Assert.Equal(phases.Order(), phases);
                var owners = Read<Array>(raw, "Owners");
                var results = Read<ScriptTick[]>(session, "ScriptMeasurements");
                Assert.Equal(2, owners.Length);
                for (var i = 0; i < owners.Length; i++)
                {
                    var owner = owners.GetValue(i)!;
                    Assert.Equal(i == 0 ? "a" : "z", Read<string>(owner, "Owner"));
                    var call = Assert.IsType<ScriptRuntimeCallDiagnostics>(results[i].RuntimeCall);
                    Assert.Equal(Read<int>(owner, "ManagedThreadId"), call.ManagedThreadId);
                    long[] nested = [phases[2], Read<long>(owner, "EnteredAt"), call.EnteredAt,
                        results[i].Execution.StartedAt, results[i].Execution.EndedAt, call.ReturnedAt,
                        Read<long>(owner, "ReturnedAt"), phases[3]];
                    Assert.Equal(nested.Order(), nested); // No assertion about other owners' scheduling order.
                }
            }
            finally { await session.CloseAsync(); }
        }
        finally { Environment.SetEnvironmentVariable("NENGINE_BENCHMARK_DIAGNOSTICS", prior); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RuntimeCallCaptureIsOptionalAndDoesNotReplaceOwnerWorkClock(bool enabled)
    {
        using var script = new ScenarioScript("{\"main.js\":\"module.exports.loop=()=>{};\"}", 17, 0.1);
        var tick = script.Tick("{\"time\":0,\"owner\":\"a\",\"ships\":[]}", enabled);
        Assert.Equal(enabled, tick.Execution.NativeReturns is not null);
        Assert.Equal(System.Diagnostics.Stopwatch.GetElapsedTime(tick.Execution.StartedAt,
            tick.Execution.EndedAt).TotalMilliseconds, tick.WallMs);
        if (!enabled) { Assert.Null(tick.RuntimeCall); return; }
        var call = Assert.IsType<ScriptRuntimeCallDiagnostics>(tick.RuntimeCall);
        Assert.True(call.EnteredAt <= tick.Execution.StartedAt);
        Assert.True(tick.Execution.EndedAt <= call.ReturnedAt);
        Assert.Equal(Environment.CurrentManagedThreadId, call.ManagedThreadId);
    }

    [Fact]
    public void BufferedContextKeepsViolationAndAdjacentRecoveryTicksWithClockBrackets()
    {
        // Synthetic timestamps/violation, not a reproduction or clock reconstruction of main507.
        var utc = new DateTime(2026, 10, 18, 16, 0, 0, DateTimeKind.Utc);
        var start = new BenchmarkClockAnchor(10, utc, 12);
        var end = new BenchmarkClockAnchor(990, utc.AddSeconds(1), 992);
        var traces = Enumerable.Range(505, 5).Select(t => new ScenarioTickTrace(t,
            t == 507 ? 3001 : 1, 0, new(1, 0), 999, []) { Run = new(0), WallWindow = (10, 900) }).ToArray();
        using var output = new StringWriter();
        Assert.Equal("", output.ToString());
        ScenarioTickDiagnostics.WriteRunContext(output, "burst", traces, 10, 42, 10000000, start, end);
        var text = output.ToString();
        Assert.Contains("status=CAPTURED wall_started_at=10 wall_ended_at=900", text);
        Assert.Contains("post_measure_observed_at=999", text);
        Assert.Contains("edge=start pid=42 timestamp_frequency=10000000 mono_before=10", text);
        Assert.Contains("utc=2026-10-18T16:00:00.0000000Z mono_after=12", text);
        Assert.Contains("edge=end pid=42 timestamp_frequency=10000000 mono_before=990", text);
        foreach (var tick in new[] { 506, 507, 508 }) Assert.Contains($"tick={tick} ", text);
        foreach (var tick in new[] { 505, 509 }) Assert.DoesNotContain($"tick={tick} ", text);
        Assert.Contains("managed_thread_id_is_not_os_tid=True", text);
        Assert.Contains("parallel_spans_are_not_additive=True overhead_included=True", text);
        Assert.Contains("utc_bracket_is_not_exact_sync=True", text);
        using var passing = new StringWriter();
        ScenarioTickDiagnostics.WriteRunContext(passing, "burst", traces.Take(2).ToArray(),
            10, 42, 10000000, start, end);
        Assert.Equal("", passing.ToString());
    }

    [Fact]
    public void MissingCaptureIsExplicitAndAnchorRetainsRawBracketNotExactSynchronization()
    {
        var line = Assert.Single(BenchmarkDiagnostics.RunLines("burst", 1, null, [], 42, 10000000));
        Assert.Contains("status=NOTCAPTURED", line);
        Assert.DoesNotContain("run_entered_at=0", line);
        var anchor = BenchmarkClockAnchor.Capture();
        Assert.True(anchor.Before <= anchor.After);
        Assert.Equal(DateTimeKind.Utc, anchor.Utc.Kind);
        var run = new ScriptRunDiagnostics(1);
        run.SnapshotAllocatedBytes = 1234;
        run.ProcessCpuAfterSnapshot = run.ProcessCpuBefore + 5678;
        var counters = BenchmarkDiagnostics.RunLines("burst", 3, run, [], 42, 10000000).First();
        Assert.Contains("snapshot_thread_allocated_bytes=1234", counters);
        Assert.Contains($"process_cpu_before_ticks={run.ProcessCpuBefore}", counters);
        Assert.Contains($"process_cpu_after_snapshot_ticks={run.ProcessCpuAfterSnapshot}", counters);
        Assert.Contains("process_cpu_ticks_per_second=10000000", counters);
        run.Owners[0] = new("z", 10, 20, 7);
        var owner = BenchmarkDiagnostics.RunLines("burst", 3, run,
            [new(1, 1, false, "{}", null)], 42, 10000000).Last();
        Assert.Contains("owner=0 owner_id=z managed_thread_id=7", owner);
        Assert.Contains("runtime_call_status=NOTCAPTURED", owner);
        Assert.DoesNotContain("runtime_call_entered_at=0", owner);
    }

    [Fact]
    public void SnapshotCpuFormatterRetainsRawBracketsIdentityAndUnsupportedNotZero()
    {
        var run = new ScriptRunDiagnostics(0) { SnapshotCpuBeforeReadStartedAt = 10,
            SnapshotCpuBeforeReadEndedAt = 12, SnapshotCpuAfterReadStartedAt = 90, SnapshotCpuAfterReadEndedAt = 93,
            SnapshotThreadCpuBefore = new(7, 100, 200), SnapshotThreadCpuAfter = new(7, 100, 356) };
        var line = BenchmarkDiagnostics.RunLines("burst", 225, run, [], 42, 10000000).Single();
        Assert.Contains("tick=225 pid=42 timestamp_frequency=10000000", line);
        Assert.Contains("snapshot_cpu_before_read_started_at=10 snapshot_cpu_before_read_ended_at=12 " +
            "snapshot_cpu_after_read_started_at=90 snapshot_cpu_after_read_ended_at=93", line);
        Assert.Contains("snapshot_thread_cpu_status=CAPTURED snapshot_os_thread_before=7 snapshot_os_thread_after=7 " +
            "snapshot_kernel_before_ticks=100 snapshot_kernel_after_ticks=100 snapshot_user_before_ticks=200 " +
            "snapshot_user_after_ticks=356 snapshot_thread_cpu_ticks_per_second=10000000 snapshot_same_os_thread=True",
            line);
        run.SnapshotThreadCpuAfter = new(8, 100, 356);
        Assert.Contains("snapshot_same_os_thread=False",
            BenchmarkDiagnostics.RunLines("burst", 225, run, [], 42, 10000000).Single());
        run = new ScriptRunDiagnostics(0) { SnapshotThreadCpuBefore = null, SnapshotCpuAfterReadEndedAt = 93 };
        line = BenchmarkDiagnostics.RunLines("burst", 225, run, [], 42, 10000000).Single();
        Assert.Contains("snapshot_thread_cpu_status=UNSUPPORTED", line);
        Assert.DoesNotContain("snapshot_kernel_before_ticks=", line);
        run.SnapshotCpuAfterReadEndedAt = 0;
        Assert.Contains("snapshot_thread_cpu_status=NOTCAPTURED",
            BenchmarkDiagnostics.RunLines("burst", 225, run, [], 42, 10000000).Single());
        Assert.Contains("thread_cpu_can_quantize_to_zero=True", BenchmarkDiagnostics.SpanLimits);
        Assert.Contains("snapshot_cpu_scope_is_setup_and_snapshot_not_pure_serialization=True",
            BenchmarkDiagnostics.SpanLimits);
        Assert.Contains("cpu_deltas_do_not_identify_gc_deschedule_or_wait=True", BenchmarkDiagnostics.SpanLimits);
    }

    [Fact]
    public void OwnerOutputRetainsCapturedWatchdogAndExceptionContextIncludingNulls()
    {
        var run = new ScriptRunDiagnostics(1);
        run.Owners[0] = new("a", 1, 100, 7);
        var execution = new ScriptExecutionDiagnostics(10, 90, 40, 80, 45,
            0.25, true, "ScriptInterruptedException", false, 60, "execute");
        var tick = new ScriptTick(1, 1, true, null, "interrupted") { Execution = execution };
        var line = BenchmarkDiagnostics.RunLines("burst", 3, run, [tick], 42, 10000000).Last();
        Assert.Contains("runtime_started_at=10 runtime_ended_at=90 runtime_deadline_at=40 " +
            "runtime_checked_at=80 runtime_interrupted_at=45 runtime_speed=0.25 " +
            "runtime_resource_limited=True runtime_exception_type=ScriptInterruptedException " +
            "runtime_exception_fatal=False runtime_exception_at=60 runtime_exception_phase=execute", line);
        tick = tick with { Execution = execution with
            { ExceptionType = null, ExceptionFatal = null, ExceptionAt = null, ExceptionPhase = null } };
        line = BenchmarkDiagnostics.RunLines("burst", 3, run, [tick], 42, 10000000).Last();
        Assert.Contains("runtime_exception_type=none runtime_exception_fatal=none " +
            "runtime_exception_at=none runtime_exception_phase=none", line);
        Assert.Contains("native_returns_status=NOTCAPTURED", line);
        Assert.DoesNotContain("invoke_cycle_", line); Assert.DoesNotContain("serialize_cycle_", line);
        tick = tick with { Execution = execution with { NativeReturns = new()
            { PrepareReturnedAt = 11, ModuleReturnedAt = 12, BeforeEndAt = 70 } } };
        line = BenchmarkDiagnostics.RunLines("burst", 3, run, [tick], 42, 10000000).Last();
        Assert.Contains("native_returns_status=CAPTURED native_prepare_returned_at=11 " +
            "native_module_returned_at=12 native_invoke_returned_at=unavailable " +
            "native_serialize_returned_at=unavailable before_watchdog_end_at=70", line);
        tick.Execution.NativeReturns!.InvokeReturnedAt = 13; tick.Execution.NativeReturns.SerializeReturnedAt = 14;
        line = BenchmarkDiagnostics.RunLines("burst", 3, run, [tick], 42, 10000000).Last();
        Assert.Contains("native_invoke_returned_at=13 native_serialize_returned_at=14", line);
    }

    [Theory]
    [InlineData(0, "NOTCAPTURED", "NOTCAPTURED", "unavailable")]
    [InlineData(1, "CAPTURED", "NOTCAPTURED", "unavailable")]
    [InlineData(2, "ERROR", "CAPTURED", "True")]
    [InlineData(3, "CAPTURED", "ERROR", "True")]
    [InlineData(4, "CAPTURED", "CAPTURED", "False")]
    [InlineData(5, "CAPTURED", "CAPTURED", "True")]
    public void CycleFormatterRetainsRawSuccessErrorMissingAndThreadIdentity(
        int mode, string invokeStatus, string serializeStatus, string sameThread)
    {
        var run = new ScriptRunDiagnostics(1); run.Owners[0] = new("a", 1, 100, 7);
        var returns = new ScriptNativeReturns
        {
            InvokeCycles = mode == 0 ? null : new(17, mode == 2 ? null : 0UL, mode == 2 ? 5 : 0, 12, 14),
            SerializeCycles = mode < 2 ? null : new(mode == 4 ? 18U : 17U,
                mode == 3 ? null : 456UL, mode == 3 ? 6 : 0, 19, 20)
        };
        var tick = new ScriptTick(1, 1, false, "{}", null)
            { Execution = new() { NativeReturns = returns } };
        var line = BenchmarkDiagnostics.RunLines("session", 3, run, [tick], 42, 10000000).Last();
        Assert.Contains("scenario=session tick=3 pid=42 timestamp_frequency=10000000 owner=0 owner_id=a", line);
        Assert.Contains($"invoke_cycle_status={invokeStatus}", line);
        Assert.Contains($"serialize_cycle_status={serializeStatus}", line);
        Assert.EndsWith($"native_cycles_same_os_thread={sameThread} prepare_status=NOTCAPTURED", line);
        if (mode != 0) Assert.Contains($"invoke_cycles={(mode == 2 ? "unavailable" : "0")} " +
            $"invoke_cycle_error={(mode == 2 ? 5 : 0)} invoke_cycle_os_thread=17 " +
            "invoke_cycle_read_started_at=12 invoke_cycle_read_ended_at=14", line);
        if (mode >= 2) Assert.Contains($"serialize_cycles={(mode == 3 ? "unavailable" : "456")} " +
            $"serialize_cycle_error={(mode == 3 ? 6 : 0)} serialize_cycle_os_thread={(mode == 4 ? 18 : 17)} " +
            "serialize_cycle_read_started_at=19 serialize_cycle_read_ended_at=20", line);
        Assert.Contains("thread_cycles_are_own_execution_not_cpu_ms_stack_or_wait=True",
            BenchmarkDiagnostics.SpanLimits);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrepareCapturePreservesPrimitiveStringsAndCountsCharsWithoutGeneratedSource(bool enabled)
    {
        const string memory = "\"\\\n\u0001😀";
        const string observation = "{\"time\":0,\"owner\":\"a\",\"ships\":[]}";
        using var script = new ScenarioScript("{\"main.js\":\"module.exports.loop=()=>{};\"}", 17, 0.1);
        script.Commit(memory);
        var tick = script.Tick(observation, enabled);
        using var output = System.Text.Json.JsonDocument.Parse(tick.Serialized!);
        Assert.Equal(memory, output.RootElement.GetProperty("memory").GetString());
        var run = new ScriptRunDiagnostics(1);
        run.Owners[0] = new("a", 1, long.MaxValue, Environment.CurrentManagedThreadId);
        var line = BenchmarkDiagnostics.RunLines("burst", 218, run, [tick], 42, 10000000).Last();
        Assert.Equal(enabled, tick.RuntimeCall.HasValue);
        Assert.Contains(enabled ? "prepare_status=CAPTURED" : "prepare_status=NOTCAPTURED", line);
        if (!enabled) { Assert.DoesNotContain("quote_entered_at=", line); return; }
        var call = Assert.IsType<ScriptRuntimeCallDiagnostics>(tick.RuntimeCall);
        var span = Assert.IsType<ScriptPrepareDiagnostics>(call.Prepare);
        Assert.True(span.Counters.AllocatedBytes > 0);
        Assert.True(call.Counters.AllocatedBytes >= 0);
        foreach (var (prefix, counters) in new[] { ("prepare", span.Counters), ("execution", call.Counters) })
        {
            Assert.Contains($"{prefix}_thread_allocated_bytes={counters.AllocatedBytes}", line);
            if (!OperatingSystem.IsWindows())
            {
                Assert.Null(counters.CpuBefore); Assert.Null(counters.CpuAfter);
                Assert.Contains($"{prefix}_thread_cpu_status=UNSUPPORTED", line);
                continue;
            }
            var before = Assert.IsType<ScriptThreadCpu>(counters.CpuBefore);
            var after = Assert.IsType<ScriptThreadCpu>(counters.CpuAfter);
            Assert.NotEqual(0U, before.OsThreadId);
            Assert.Equal(before.OsThreadId, after.OsThreadId);
            Assert.Equal(span.Counters.CpuBefore!.Value.OsThreadId, before.OsThreadId);
            Assert.True(after.KernelTicks >= before.KernelTicks && after.UserTicks >= before.UserTicks);
            Assert.Contains($"{prefix}_os_thread_before={before.OsThreadId}", line);
            Assert.Contains($"{prefix}_thread_cpu_ticks_per_second=10000000", line);
        }
        long[] ordered = [span.QuoteEnteredAt, span.QuoteReturnedAt, span.FormatEnteredAt,
            span.FormatReturnedAt, call.EnteredAt, tick.Execution.StartedAt, tick.Execution.EndedAt, call.ReturnedAt];
        Assert.Equal(ordered.Order(), ordered);
        Assert.Equal(Environment.CurrentManagedThreadId, call.ManagedThreadId);
        Assert.Equal((memory.Length, observation.Length, 0, 0),
            (span.MemoryLengthChars, span.ObservationLengthChars, span.QuotedLengthChars, span.PrepareLengthChars));
        foreach (var field in new[] { $"quote_entered_at={span.QuoteEnteredAt}",
            $"quote_returned_at={span.QuoteReturnedAt}", $"format_entered_at={span.FormatEnteredAt}",
            $"format_returned_at={span.FormatReturnedAt}", $"memory_length_chars={memory.Length}",
            $"observation_length_chars={observation.Length}", "quoted_length_chars=0",
            $"prepare_length_chars={span.PrepareLengthChars}" }) Assert.Contains(field, line);
    }
}
