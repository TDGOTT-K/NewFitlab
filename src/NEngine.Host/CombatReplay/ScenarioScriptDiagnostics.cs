using System.Diagnostics;
using System.Text.Json;
using NEngine.Scripting;

namespace NEngine.Host.CombatReplay;

// Side-channel only: never add nondeterministic measurements to RPC, replay, hashes or accounting.
internal sealed class ScenarioScriptDiagnostics(string directory, string session, string operation) : IDisposable
{
    private readonly List<(int Tick, string[] Owners, ScriptTick[] Results)> ticks = [];

    internal static ScenarioScriptDiagnostics? Create(string session, string operation, bool benchmark) =>
        !benchmark && BenchmarkDiagnostics.Enabled &&
        Environment.GetEnvironmentVariable("NENGINE_SCENARIO_SCRIPT_DIAGNOSTICS") == "1" &&
        Environment.GetEnvironmentVariable("NENGINE_DIAGNOSTICS_DIR") is { Length: > 0 } directory
            ? new(directory, session, operation) : null;

    internal void Capture(int tick, string[] owners, ScriptTick[] results) => ticks.Add((tick, owners, results));

    private static object Sample(int tick, string[] owners, ScriptTick[] results)
    {
        var samples = new object[results.Length];
        for (var i = 0; i < results.Length; i++)
        {
            var result = results[i];
            samples[i] = new { owner = owners[i], result.WallMs, result.UsedMs, result.Limited, result.Error,
                result.WatchdogExpired, result.WatchdogLimitMs, result.WatchdogInterruptMs, result.Execution };
        }
        return new { tick, owners = samples };
    }

    public void Dispose()
    {
        // Flush only after all original tick/budget/outcome decisions. Keep every owner and failed sample.
        try
        {
            Directory.CreateDirectory(directory);
            var capturedAt = Stopwatch.GetTimestamp();
            var capturedUtc = DateTime.UtcNow;
            var report = new { session, operation, pid = Environment.ProcessId,
                timestampFrequency = Stopwatch.Frequency, capturedAt, capturedUtc,
                ticks = ticks.Select(t => Sample(t.Tick, t.Owners, t.Results)),
                limitations = "InterruptedAt is the first watchdog callback attempt, not confirmed V8 delivery. " +
                    "ResourceLimited is the catch-path flag (including watchdog interrupts), not proof of heap " +
                    "exhaustion. Diagnostic overhead is included; no GC/resource/host causation is established." };
            File.WriteAllText(Path.Combine(directory, $"scenario-script-{session}-{operation}.json"),
                JsonSerializer.Serialize(report));
        }
        catch (IOException) { } // Diagnostic storage failure must not replace the original step outcome.
        catch (UnauthorizedAccessException) { }
    }
}
