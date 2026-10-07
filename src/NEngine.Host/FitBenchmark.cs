using System.Diagnostics;
using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host;

/// <summary>Compile + evaluate wall time, excluding static loading and input parsing.</summary>
public static class FitBenchmark
{
    public const int WarmupFits = 5;
    public const int MeasurementFits = 21;
    public const double MaximumMilliseconds = 10; // ARCHITECTURE 8; no environment override.

    public static FitBenchmarkResult Measure(StaticData data, FitInput fit)
    {
        for (var i = 0; i < WarmupFits; i++) FitCompiler.Compile(data, fit).Evaluate();
        var times = new double[MeasurementFits];
        for (var i = 0; i < times.Length; i++)
        {
            var start = Stopwatch.GetTimestamp();
            FitCompiler.Compile(data, fit).Evaluate();
            times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        return new(times);
    }
}

/// <summary>The median rejects isolated scheduler stalls; consistently slow fits still fail.</summary>
public sealed class FitBenchmarkResult
{
    public FitBenchmarkResult(double[] times)
    {
        Array.Sort(times);
        var middle = times.Length / 2;
        MedianMilliseconds = times.Length % 2 == 0
            ? (times[middle - 1] + times[middle]) / 2
            : times[middle];
    }

    public double MedianMilliseconds { get; }
    public bool Passed => MedianMilliseconds < FitBenchmark.MaximumMilliseconds;
}
