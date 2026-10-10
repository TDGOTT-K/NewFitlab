using System.Diagnostics;
using Microsoft.ClearScript.V8;

namespace NEngine.Scripting;

internal static class CpuCalibration
{
    internal const int Iterations = 8_000_000;
    // i7-12700H Windows x64 reference; workload median, not a new or relaxed budget.
    internal const double ReferenceMs = 8.252400;
    // Fixed JS numeric workload: side effects and returned checksum prevent dead-code elimination.
    internal const string Workload = """
        let checksum = 0;
        function work(n) {
            let x = 0x12345678, sum = 0;
            for (let i = 0; i < n; i++) {
                x = (Math.imul(x, 1664525) + 1013904223) | 0;
                sum += (x >>> 0) / 4294967296;
            }
            checksum = sum;
            return sum;
        }
        """;

    internal static double Measure()
    {
        using var engine = new V8ScriptEngine();
        engine.Execute(Workload);
        using var script = engine.Compile($"work({Iterations})");
        for (var i = 0; i < 7; i++) engine.Evaluate(script);
        var samples = new double[9];
        for (var i = 0; i < samples.Length; i++)
        {
            var start = Stopwatch.GetTimestamp();
            engine.Evaluate(script);
            samples[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        Array.Sort(samples);
        return samples[samples.Length / 2];
    }
}
