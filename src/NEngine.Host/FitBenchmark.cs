using System.Diagnostics;
using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host;

/// <summary>Steady-state compile + evaluate wall time, excluding static loading and input parsing.</summary>
public static class FitBenchmark
{
    // Fixed workload/time criterion, never warm up until samples pass. See ARCHITECTURE 8 and issue #454.
    public const int WarmupFits = 512;
    public const double WarmupMilliseconds = 2000;
    public const int MeasurementFits = 21;
    public const int MaximumDiscardedSamples = 1;
    public const double MaximumMilliseconds = 10; // ARCHITECTURE 8; no environment override.
    public const double MaximumFirstMilliseconds = 170; // Predetermined calibration + headroom: ARCHITECTURE 8.

    public static FitBenchmarkResult Measure(StaticData data, FitInput fit)
    {
        var warmupStart = Stopwatch.GetTimestamp();
        for (var i = 0; i < WarmupFits || Stopwatch.GetElapsedTime(warmupStart).TotalMilliseconds < WarmupMilliseconds;
            i++)
            FitCompiler.Compile(data, fit).Evaluate();
        var times = new double[MeasurementFits];
        var timestamps = BenchmarkDiagnostics.Enabled ? new long[times.Length] : null;
        for (var i = 0; i < times.Length; i++)
        {
            var start = Stopwatch.GetTimestamp();
            FitCompiler.Compile(data, fit).Evaluate();
            times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (timestamps is not null) timestamps[i] = Stopwatch.GetTimestamp();
        }
        if (BenchmarkDiagnostics.Enabled)
            for (var i = 0; i < times.Length; i++)
                BenchmarkDiagnostics.Tick("fit", "steady-state", i + 1, times[i], 0, 0, timestamps![i]);
        return new(times);
    }

    /// <summary>First Compile + Evaluate in a fresh default-runtime process; no compiler warm-up.</summary>
    public static double MeasureFirst(StaticData data, FitInput fit)
    {
        var diagnostics = BenchmarkDiagnostics.Enabled;
        var anchor = diagnostics ? BenchmarkClockAnchor.Capture() : default;
        var before = diagnostics ? FirstFitCounters.Capture() : default;
        var start = Stopwatch.GetTimestamp();
        var compiled = FitCompiler.Compile(data, fit);
        // The sole in-window diagnostic read; no counter sampling, formatting or I/O here.
        var compiledAt = diagnostics ? Stopwatch.GetTimestamp() : 0;
        compiled.Evaluate();
        var endedAt = Stopwatch.GetTimestamp();
        var after = diagnostics ? FirstFitCounters.Capture() : default;
        var elapsed = Stopwatch.GetElapsedTime(start, endedAt).TotalMilliseconds;
        BenchmarkDiagnostics.Tick("fit", "first", 1, elapsed, 0, 0, endedAt);
        if (diagnostics)
        {
            BenchmarkDiagnostics.Anchor("fit-first", "before-fit", anchor);
            FirstFitDiagnostics.Write(start, compiledAt, endedAt, before, after);
        }
        return elapsed;
    }
}

/// <summary>Discard at most one slowest sample; gate the mean and maximum of the retained measurements.</summary>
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
        RetainedMaximumMilliseconds = times[retained - 1];
    }

    /// <summary>Average milliseconds per fit with only the slowest sample excluded.</summary>
    public double TrimmedMeanMilliseconds { get; }
    /// <summary>The slowest retained fit prevents a second over-limit sample from being averaged away.</summary>
    public double RetainedMaximumMilliseconds { get; }
    public bool Passed => TrimmedMeanMilliseconds < FitBenchmark.MaximumMilliseconds
        && RetainedMaximumMilliseconds < FitBenchmark.MaximumMilliseconds;
}
