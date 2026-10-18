using System.Globalization;
using NEngine.Host;
using NEngine.Scripting;

internal readonly record struct ScenarioTickTrace(
    int Tick, double Wall, double Kernel, ScriptPhaseTiming ScriptTiming, long End, ScriptTick[] Owners)
{
    internal double Script => ScriptTiming.TotalMs;
}

// Only consumes the existing buffered measurements, after the scenario's measured loop has ended.
internal static class ScenarioTickDiagnostics
{
    internal const double TickGateMs = 1000;
    internal const double ScriptGateMs = 800;

    internal static void WriteViolations(TextWriter output, string scenario, IReadOnlyList<ScenarioTickTrace> traces,
        int warmupTicks, int processId, long timestampFrequency)
    {
        foreach (var trace in traces)
        {
            if (trace.Tick <= warmupTicks) continue;
            var wallExceeded = trace.Wall > TickGateMs;
            var scriptExceeded = trace.Script > ScriptGateMs;
            if (!wallExceeded && !scriptExceeded) continue;

            // These are timing violations, not a reinterpretation of other scenario validity checks.
            // Do not select only burst samples or correlate independently computed extrema.
            var identity = string.Create(CultureInfo.InvariantCulture,
                $" pid={processId} timestamp_frequency={timestampFrequency}");
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"diagnostic=timing-violation gate=scenario-tick scenario={scenario} tick={trace.Tick} " +
                $"wall_gate_ms={TickGateMs:F6} script_gate_ms={ScriptGateMs:F6} " +
                $"wall_exceeded={wallExceeded} script_exceeded={scriptExceeded}{identity}"));
            output.WriteLine(BenchmarkDiagnostics.PhaseLine("scenario-tick", scenario, trace.Tick,
                trace.Wall, trace.Kernel, trace.ScriptTiming, trace.End) + identity);
            for (var owner = 0; owner < trace.Owners.Length; owner++)
                output.WriteLine(BenchmarkDiagnostics.OwnerLine("scenario-tick", scenario, trace.Tick,
                    owner, trace.Owners[owner]) + identity);
        }
    }
}
