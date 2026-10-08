using System.Diagnostics;
using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host;

/// <summary>Compile + evaluate wall time, excluding static loading and input parsing.</summary>
public static class FitBenchmark
{
    public const int WarmupFits = 5;
    public const int MeasurementFits = 21;
    public const int MaximumDiscardedSamples = 1;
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

/// <summary>Mean after discarding at most one slowest sample; repeated stalls still contribute to the gate.</summary>
public sealed class FitBenchmarkResult
{
    public FitBenchmarkResult(double[] times)
    {
        Array.Sort(times);
        // Retain at least one measurement for short sample sets.
        var discarded = Math.Min(FitBenchmark.MaximumDiscardedSamples, times.Length - 1);
        var retained = times.Length - discarded;
        var total = 0.0;
        for (var i = 0; i < retained; i++)
        {
            total += times[i];
        }
        TrimmedMeanMilliseconds = total / retained;
    }

    /// <summary>Average milliseconds per fit with only the slowest sample excluded.</summary>
    public double TrimmedMeanMilliseconds { get; }
    public bool Passed => TrimmedMeanMilliseconds < FitBenchmark.MaximumMilliseconds;
}
