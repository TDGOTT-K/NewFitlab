using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using NEngine.Host.CombatReplay;
using NEngine.Scripting;

namespace NEngine.Host;

internal static class BenchmarkDiagnostics
{
    private static readonly object WriteGate = new();
    internal static bool Enabled => Environment.GetEnvironmentVariable("NENGINE_BENCHMARK_DIAGNOSTICS") == "1";

    internal static void Tick(string gate, string scenario, int tick, double wallMs, double kernelMs,
        double scriptMs, long endedAt = 0)
    {
        if (!Enabled) return;
        Write(string.Create(CultureInfo.InvariantCulture,
            $"diagnostic=phase gate={gate} scenario={scenario} tick={tick} " +
            $"wall_ms={wallMs:F6} kernel_ms={kernelMs:F6} script_ms={scriptMs:F6} ended_timestamp={endedAt}"));
    }

    internal static void Owner(string gate, string scenario, int tick, int owner, ScriptTick result)
    {
        if (!Enabled) return;
        Write(OwnerLine(gate, scenario, tick, owner, result));
    }

    internal static string OwnerLine(string gate, string scenario, int tick, int owner, ScriptTick result)
    {
        var context = JsonSerializer.Serialize(new { processId = Environment.ProcessId,
            managedThreadId = result.ManagedThreadId, rawError = result.Error, errorDetails = result.ErrorDetails,
            exceptionType = result.ExceptionType, exceptionIsFatal = result.ExceptionIsFatal });
        return $"diagnostic=owner gate={gate} scenario={scenario} tick={tick} owner={owner} "
            + Measurements(result) + $" error_json={JsonSerializer.Serialize(result.Error)} context_json={context}";
    }

    internal static void ScenarioOwners(string sessionId, string opId, int tick,
        ScenarioScriptDiagnostic[] owners, string gate = "scenario-step", string scenario = "live")
    {
        if (!Enabled) return;
        for (var index = 0; index < owners.Length; index++)
        {
            var line = ScenarioOwnerLine(sessionId, opId, tick, index, owners[index], gate, scenario);
            try { Write(line, true); }
            // Fall back to stderr with the same facts; never replace the step result or engine exception.
            catch (IOException exception) { WriteFailure(line, exception); }
            catch (UnauthorizedAccessException exception) { WriteFailure(line, exception); }
        }
    }

    internal static string ScenarioOwnerLine(string sessionId, string opId, int tick, int index,
        ScenarioScriptDiagnostic sample, string gate = "scenario-step", string scenario = "live")
    {
        // JSON escapes raw faults, owner names and logs without truncating or breaking the physical log line.
        var context = JsonSerializer.Serialize(new { sessionId, stepOpId = opId, tick, owner = sample.Owner,
            processId = Environment.ProcessId, managedThreadId = sample.Runtime.ManagedThreadId,
            calibrationMs = sample.CalibrationMs,
            calibrationReferenceMs = CpuCalibration.ReferenceMs, fault = sample.Fault,
            rawError = sample.Runtime.Error, errorDetails = sample.Runtime.ErrorDetails,
            exceptionType = sample.Runtime.ExceptionType, exceptionIsFatal = sample.Runtime.ExceptionIsFatal,
            logs = sample.Logs });
        return $"diagnostic=owner gate={gate} scenario={scenario} tick={tick} owner={index} "
            + Measurements(sample.Runtime) + $" context_json={context}";
    }

    private static string Measurements(ScriptTick result)
    {
        var interrupt = result.WatchdogInterruptMs?.ToString("F6", CultureInfo.InvariantCulture) ?? "none";
        return string.Create(CultureInfo.InvariantCulture,
            $"wall_ms={result.WallMs:F6} used_ms={result.UsedMs:F6} limited={result.Limited} " +
            $"watchdog_timeout={result.WatchdogExpired} watchdog_limit_ms={result.WatchdogLimitMs:F6} " +
            $"watchdog_interrupt_ms={interrupt} exception_kind={result.ExceptionKind} " +
            $"resource_limited={result.ResourceLimited} quota_ms={result.QuotaMs:R} " +
            $"calibration_speed={result.CalibrationSpeed:R} timestamp_frequency={Stopwatch.Frequency} " +
            $"started_timestamp={result.StartedAt} deadline_timestamp={result.Deadline} " +
            $"interrupt_timestamp={result.InterruptedAt} watchdog_end_timestamp={result.WatchdogEndedAt} " +
            $"deadline_reached_at_end={result.DeadlineReachedAtEnd} ended_timestamp={result.EndedAt}");
    }

    private static void Write(string line, bool protocol = false)
    {
        lock (WriteGate)
        {
            var directory = Environment.GetEnvironmentVariable("NENGINE_DIAGNOSTICS_DIR");
            if (directory is null) { (protocol ? Console.Error : Console.Out).WriteLine(line); return; }
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, $"benchmark-{Environment.ProcessId}.log"), line + "\n");
        }
    }

    private static void WriteFailure(string line, Exception exception)
    {
        lock (WriteGate)
        {
            Console.Error.WriteLine($"diagnostic=write-failed error={exception}");
            Console.Error.WriteLine(line);
        }
    }
}
