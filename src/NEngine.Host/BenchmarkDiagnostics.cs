using System.Globalization;
using NEngine.Scripting;

namespace NEngine.Host;

internal static class BenchmarkDiagnostics
{
    internal static bool Enabled => Environment.GetEnvironmentVariable("NENGINE_BENCHMARK_DIAGNOSTICS") == "1";

    internal static void Tick(string gate, string scenario, int tick, double wallMs, double kernelMs,
        double scriptMs, long endedAt = 0)
    {
        if (!Enabled) return;
        Write(PhaseLine(gate, scenario, tick, wallMs, kernelMs, scriptMs, endedAt));
    }

    internal static string PhaseLine(string gate, string scenario, int tick, double wallMs, double kernelMs,
        double scriptMs, long endedAt) => string.Create(CultureInfo.InvariantCulture,
            $"diagnostic=phase gate={gate} scenario={scenario} tick={tick} " +
            $"wall_ms={wallMs:F6} kernel_ms={kernelMs:F6} script_ms={scriptMs:F6} ended_timestamp={endedAt}");

    internal static void Owner(string gate, string scenario, int tick, int owner, ScriptTick result)
    {
        if (!Enabled) return;
        Write(OwnerLine(gate, scenario, tick, owner, result));
    }

    internal static string OwnerLine(string gate, string scenario, int tick, int owner, ScriptTick result)
    {
        var interrupt = result.WatchdogInterruptMs?.ToString("F6", CultureInfo.InvariantCulture) ?? "none";
        return string.Create(CultureInfo.InvariantCulture,
            $"diagnostic=owner gate={gate} scenario={scenario} tick={tick} owner={owner} " +
            $"wall_ms={result.WallMs:F6} used_ms={result.UsedMs:F6} limited={result.Limited} " +
            $"watchdog_timeout={result.WatchdogExpired} watchdog_limit_ms={result.WatchdogLimitMs:F6} " +
            $"watchdog_interrupt_ms={interrupt} " +
            $"error={result.Error}");
    }

    private static void Write(string line)
    {
        var directory = Environment.GetEnvironmentVariable("NENGINE_DIAGNOSTICS_DIR");
        if (directory is null) { Console.WriteLine(line); return; }
        Directory.CreateDirectory(directory);
        File.AppendAllText(Path.Combine(directory, $"benchmark-{Environment.ProcessId}.log"), line + "\n");
    }
}
