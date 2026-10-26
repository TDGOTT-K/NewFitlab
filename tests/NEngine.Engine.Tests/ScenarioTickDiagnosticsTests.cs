using System.Globalization;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ScenarioTickDiagnosticsTests
{
    [Theory]
    [InlineData(false, true, 1, 7, 1, false, false), InlineData(true, false, 1, 7, 1, false, false)]
    [InlineData(true, true, 2, 7, 1, false, false), InlineData(true, true, 1, 8, 1, false, false)]
    [InlineData(true, true, 1, 7, 2, false, false), InlineData(true, true, 1, 7, 1, true, false)]
    [InlineData(true, true, 1, 7, 1, false, true)]
    public void AdmissionExportKeepsSameStepOwnerDataOrReportsMissingWithoutChangingReply(
        bool enabled, bool buffered, int currentTick, long currentRevision, int count,
        bool mismatchedIdentity, bool captured)
    {
        using var file = new ChildAdmissionFile();
        var step = new StepResult("op", 7, 1, true, [],
            Enumerable.Range(1, count).Select(t => new TickRecord(t, [], [], [])).ToArray(), 123, 456, null);
        var reply = ReplayJson.Bytes(step); var run = new ScriptRunDiagnostics(2);
        run.Owners[0] = new("a", 0, 0, 0); run.Owners[1] = new("z", 0, 0, 0);
        NEngine.Scripting.ScriptTick[] results = [new(24.25, 20, true, null, "one\ntwo")
            { WatchdogLimitMs = 40, WatchdogInterruptMs = 42,
                Execution = new(0, 1, 2, 3, 4, 0.5, true, "interrupted", null, 1, "invoke")
                    { NativeReturns = new() { PrepareReturnedAt = 11, BeforeEndAt = 80,
                        InvokeCycles = new(17, 123, 0, 12, 14), SerializeCycles = new(17, null, 5, 20, 21) } } },
            new(5, 2, false, "{}", null)];
        results[0] = results[0] with { RuntimeCall = new(1, 2, 3)
            { Prepare = new(4, 5, 6, 7, 8, 9, 0, 0), Counters = new(123, null, null) } };
        AdmissionDiagnostics.Write(enabled ? file.Path : null, "session", step, currentTick, currentRevision,
            buffered ? mismatchedIdentity ? "other" : step.OpId : null, step.Revision, step.Tick,
            buffered ? run : null, results);
        Assert.Equal(reply, ReplayJson.Bytes(step));
        var request = System.Text.Json.Nodes.JsonNode.Parse(reply)!; var payload = file.Read("session", request);
        Assert.Equal(captured ? "CAPTURED" : "NOTCAPTURED", payload["status"]!.GetValue<string>());
        if (!enabled) { Assert.False(File.Exists(file.Path)); return; }
        Assert.Single(File.ReadAllLines(file.Path)); Assert.Equal("NOTCAPTURED",
            file.Read("other", request)["status"]!.GetValue<string>());
        if (!captured) { Assert.Null(payload["runLines"]); Assert.Empty(payload["owners"]!.AsArray()); return; }
        Assert.Equal(BenchmarkDiagnostics.RunLines("session", 1, run, results,
            Environment.ProcessId, System.Diagnostics.Stopwatch.Frequency),
            payload["runLines"]!.AsArray().Select(l => l!.GetValue<string>()));
        Assert.Equal(BenchmarkDiagnostics.SpanLimits, payload["spanLimits"]!.GetValue<string>());
        var owners = payload["owners"]!.AsArray();
        Assert.Equal(new[] { "a", "z" }, owners.Select(o => o!["owner"]!.GetValue<string>()));
        Assert.Equal(24.25, owners[0]!["wallMs"]!.GetValue<double>());
        Assert.Equal(5, owners[1]!["wallMs"]!.GetValue<double>());
        Assert.Equal(0.5, owners[0]!["execution"]!["speed"]!.GetValue<double>());
        Assert.Equal(11, owners[0]!["execution"]!["nativeReturns"]!["prepareReturnedAt"]!.GetValue<long>());
        Assert.Null(owners[0]!["execution"]!["nativeReturns"]!["serializeReturnedAt"]);
        var returns = owners[0]!["execution"]!["nativeReturns"]!;
        Assert.True(returns["sameCycleThread"]!.GetValue<bool>());
        Assert.Equal(123UL, returns["invokeCycles"]!["cycles"]!.GetValue<ulong>());
        Assert.Equal("CAPTURED", returns["invokeCycles"]!["status"]!.GetValue<string>());
        Assert.Equal("ERROR", returns["serializeCycles"]!["status"]!.GetValue<string>());
        Assert.Null(returns["serializeCycles"]!["cycles"]);
        Assert.Equal(5, returns["serializeCycles"]!["error"]!.GetValue<int>());
        Assert.Null(owners[1]!["execution"]!["nativeReturns"]);
        Assert.Equal("one\ntwo", owners[0]!["error"]!.GetValue<string>());
        Assert.Null(owners[1]!["watchdogInterruptMs"]);
        Assert.Contains("watchdog_limit_ms=40.000000", owners[0]!["line"]!.GetValue<string>());
    }
    // Synthetic formatter inputs, not a reproduction or reference answer for any historical failure.
    private static ScenarioTickTrace Sample(int tick, double wall, double script) =>
        new(tick, wall, 3.5, new(script - 1, 1), tick * 10000L, [new(24.25, 20, true, null, "interrupted")
        { WatchdogExpired = true, WatchdogLimitMs = 19.5, WatchdogInterruptMs = 21.75 }]);

    private static string Report(params ScenarioTickTrace[] traces)
    {
        var prior = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator = ",";
        try
        {
            using var output = new StringWriter();
            ScenarioTickDiagnostics.WriteViolations(output, "burst", traces, 10, 42, 10000000);
            return output.ToString();
        }
        finally { CultureInfo.CurrentCulture = prior; }
    }
    [Theory]
    [InlineData(10, 4000, 3500, "")]
    [InlineData(11, 3000, 2400, "")]
    [InlineData(12, 5, 2, "")]
    [InlineData(12, 3000.000001, 10, "True script_exceeded=False")]
    [InlineData(12, 20, 2400.000001, "False script_exceeded=True")]
    [InlineData(12, 3001, 2401, "True script_exceeded=True")]
    public void SelectsAllPostWarmupTimingViolationsIncludingRecharge(
        int tick, double wall, double script, string flags)
    {
        var text = Report(Sample(tick, wall, script));
        if (flags.Length == 0) { Assert.Equal("", text); return; }
        Assert.StartsWith("diagnostic=timing-violation gate=scenario-tick scenario=burst tick=12 ", text);
        Assert.Contains("wall_gate_ms=3000.000000 script_gate_ms=2400.000000 wall_exceeded=" + flags, text);
    }
    [Fact]
    public void AllViolationsKeepTheirOwnPhasesAndOwnerOrderInsteadOfIndependentMaxima()
    {
        // Tick 539 is a recharge tick, not one of the 30 burst samples (11, 31, ..., 591).
        var second = Sample(539, 2900, 2450) with { Kernel = 7, End = 999, ScriptTiming = new(20, 2430),
            Owners = [new(1, 1, false, "{}", null), new(2, 2, false, "{}", "ordinary error")] };
        var lines = Report(Sample(11, 3100, 20), Sample(12, 500, 100), second)
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(7, lines.Length);
        Assert.Contains("tick=11 wall_ms=3100.000000 kernel_ms=3.500000 script_ms=20.000000", lines[1]);
        Assert.Contains("tick=539 wall_ms=2900.000000 kernel_ms=7.000000 script_ms=2450.000000", lines[4]);
        Assert.Contains("script_run_ms=19.000000 script_publish_ms=1.000000", lines[1]);
        Assert.EndsWith("ended_timestamp=999 script_run_ms=20.000000 script_publish_ms=2430.000000 " +
            "pid=42 timestamp_frequency=10000000", lines[4]);
        Assert.Equal("diagnostic=owner gate=scenario-tick scenario=burst tick=11 owner=0 " +
            "wall_ms=24.250000 used_ms=20.000000 limited=True watchdog_timeout=True " +
            "watchdog_limit_ms=19.500000 watchdog_interrupt_ms=21.750000 " +
            "error=interrupted pid=42 timestamp_frequency=10000000", lines[2]);
        Assert.Contains("watchdog_interrupt_ms=none error= pid=42", lines[5]);
        Assert.Contains("tick=539 owner=1 wall_ms=2.000000", lines[6]);
    }
    [Theory]
    [InlineData(2399, 1, false)]
    [InlineData(1, 2399, false)]
    [InlineData(1200, 1200.000001, true)]
    public void OriginalAggregateGatesTheSumNotEitherPhase(double run, double publish, bool exceeded)
    {
        var trace = Sample(539, 900, 1) with { ScriptTiming = new(run, publish) };
        Assert.Equal(run + publish, trace.Script);
        var text = Report(trace);
        if (!exceeded) { Assert.Equal("", text); return; }
        Assert.Contains("wall_exceeded=False script_exceeded=True", text);
        Assert.Contains("script_ms=2400.000001", text);
        Assert.Contains("script_run_ms=1200.000000 script_publish_ms=1200.000001", text);
    }
    [Fact]
    public void OuterWallPairIsRetainedSeparatelyFromDelayedObservation()
    {
        var trace = Sample(137, 1131.0447, 270.4687) with { End = 30000000, WallWindow = (1234, 11311681) };
        var pair = trace.WallWindow!.Value;
        Assert.Equal(trace.Wall, (pair.EndedAt - pair.StartedAt) * 1000.0 / 10000000);
        var line = ScenarioTickDiagnostics.WallWindowLine("burst", trace, 42, 10000000);
        Assert.Contains("tick=137 pid=42 timestamp_frequency=10000000 status=CAPTURED " +
            "wall_started_at=1234 wall_ended_at=11311681 wall_ms=1131.044700 post_measure_observed_at=30000000", line);
        Assert.Contains("delayed_end_is_after_elapsed_and_frame_selection=True", line);
        Assert.Contains("wall_window_is_step_call_not_inner_phase_or_cpu=True", line);
        line = ScenarioTickDiagnostics.WallWindowLine("burst", trace with { WallWindow = null }, 42, 10000000);
        Assert.Contains("status=NOTCAPTURED post_measure_observed_at=30000000", line);
        Assert.DoesNotContain("wall_started_at=", line);
    }

    [Fact]
    public void OtherGatesKeepTheirExistingPhaseFormat()
    {
        Assert.Equal("diagnostic=phase gate=fit scenario=steady-state tick=12 " +
            "wall_ms=2.000000 kernel_ms=0.000000 script_ms=0.000000 ended_timestamp=999",
            BenchmarkDiagnostics.PhaseLine("fit", "steady-state", 12, 2, 0, 0, 999));
    }
}
