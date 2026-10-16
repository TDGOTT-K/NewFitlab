using System.Globalization;
using System.Text.Json;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Scripting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ScriptDiagnosticTests
{
    [Fact]
    public void Scenario_context_escapes_raw_faults_and_preserves_owner_step_and_process_identity()
    {
        var raw = "raw\r\n\"fault\"\t" + new string('x', 4096);
        var runtime = new ScriptTick(9.5, 20, true, null, raw)
        {
            ExceptionKind = ScriptExceptionKind.Interrupted, ResourceLimited = true,
            ExceptionType = "Microsoft.ClearScript.ScriptInterruptedException", ErrorDetails = raw,
            ExceptionIsFatal = false,
            QuotaMs = 20, CalibrationSpeed = 2, ManagedThreadId = 17,
            StartedAt = 100, Deadline = 200, InterruptedAt = 202, WatchdogEndedAt = 204,
            EndedAt = 205, DeadlineReachedAtEnd = true, WatchdogExpired = true,
            WatchdogLimitMs = 10, WatchdogInterruptMs = 10.2
        };
        var sample = new ScenarioScriptDiagnostic("owner\n9", runtime, 4.1262, "TIMEOUT", [raw]);
        var prior = CultureInfo.CurrentCulture;
        try
        {
            var comma = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            comma.NumberFormat.NumberDecimalSeparator = ",";
            CultureInfo.CurrentCulture = comma;
            var line = BenchmarkDiagnostics.ScenarioOwnerLine("session", "step", 1, 9, sample);
            Assert.DoesNotContain('\n', line);
            Assert.DoesNotContain('\r', line);
            Assert.Contains("wall_ms=9.500000 used_ms=20.000000 limited=True", line);
            Assert.Contains("exception_kind=Interrupted resource_limited=True", line);
            Assert.Contains("watchdog_limit_ms=10.000000 watchdog_interrupt_ms=10.200000", line);
            Assert.Contains("quota_ms=20 calibration_speed=2 timestamp_frequency=", line);
            Assert.Contains("started_timestamp=100 deadline_timestamp=200 interrupt_timestamp=202", line);
            Assert.Contains("watchdog_end_timestamp=204 deadline_reached_at_end=True ended_timestamp=205", line);
            using var json = JsonDocument.Parse(line[(line.IndexOf("context_json=", StringComparison.Ordinal) + 13)..]);
            var context = json.RootElement;
            Assert.Equal("session", context.GetProperty("sessionId").GetString());
            Assert.Equal("step", context.GetProperty("stepOpId").GetString());
            Assert.Equal(1, context.GetProperty("tick").GetInt32());
            Assert.Equal("owner\n9", context.GetProperty("owner").GetString());
            Assert.Equal(Environment.ProcessId, context.GetProperty("processId").GetInt32());
            Assert.Equal(17, context.GetProperty("managedThreadId").GetInt32());
            Assert.Equal(4.1262, context.GetProperty("calibrationMs").GetDouble());
            Assert.Equal(CpuCalibration.ReferenceMs, context.GetProperty("calibrationReferenceMs").GetDouble());
            Assert.Equal("TIMEOUT", context.GetProperty("fault").GetString());
            Assert.Equal(raw, context.GetProperty("rawError").GetString());
            Assert.Equal(raw, context.GetProperty("errorDetails").GetString());
            Assert.Equal(runtime.ExceptionType, context.GetProperty("exceptionType").GetString());
            Assert.False(context.GetProperty("exceptionIsFatal").GetBoolean());
            Assert.Equal(raw, context.GetProperty("logs")[0].GetString());
        }
        finally { CultureInfo.CurrentCulture = prior; }
    }

    [Fact]
    public void Benchmark_context_preserves_exception_details_and_process_identity()
    {
        const string raw = "fatal\r\n\"fault\"";
        var runtime = new ScriptTick(8, 20, true, null, raw)
        {
            ExceptionKind = ScriptExceptionKind.Fatal, ResourceLimited = true, ManagedThreadId = 31,
            ExceptionType = "Microsoft.ClearScript.ScriptEngineException", ExceptionIsFatal = true,
            ErrorDetails = raw
        };
        var line = BenchmarkDiagnostics.OwnerLine("script-engine", "base", 2, 9, runtime);
        Assert.DoesNotContain('\n', line);
        Assert.DoesNotContain('\r', line);
        Assert.Contains("gate=script-engine scenario=base tick=2 owner=9", line);
        Assert.Contains("exception_kind=Fatal resource_limited=True", line);
        using var json = JsonDocument.Parse(line[(line.IndexOf("context_json=", StringComparison.Ordinal) + 13)..]);
        var context = json.RootElement;
        Assert.Equal(Environment.ProcessId, context.GetProperty("processId").GetInt32());
        Assert.Equal(31, context.GetProperty("managedThreadId").GetInt32());
        Assert.Equal(raw, context.GetProperty("rawError").GetString());
        Assert.Equal(raw, context.GetProperty("errorDetails").GetString());
        Assert.Equal(runtime.ExceptionType, context.GetProperty("exceptionType").GetString());
        Assert.True(context.GetProperty("exceptionIsFatal").GetBoolean());
    }

    [Fact]
    public void Deadline_only_and_resource_only_facts_do_not_imply_an_interrupt_attempt()
    {
        var deadline = new ScriptTick(21, 20, true, null, null)
            { WatchdogExpired = true, DeadlineReachedAtEnd = true };
        var resource = deadline with { WatchdogExpired = false, DeadlineReachedAtEnd = false,
            ResourceLimited = true, ExceptionKind = ScriptExceptionKind.Fatal, Error = "fatal" };
        foreach (var result in new[] { deadline, resource })
        {
            var line = BenchmarkDiagnostics.ScenarioOwnerLine("s", "op", 1, 0,
                new("owner0", result, 8.2524, "TIMEOUT", []));
            Assert.Contains("watchdog_interrupt_ms=none", line);
            Assert.Contains("interrupt_timestamp=0", line);
            Assert.Contains($"watchdog_timeout={result.WatchdogExpired}", line);
            Assert.Contains($"resource_limited={result.ResourceLimited}", line);
            Assert.Contains($"exception_kind={result.ExceptionKind}", line);
        }
    }
}
