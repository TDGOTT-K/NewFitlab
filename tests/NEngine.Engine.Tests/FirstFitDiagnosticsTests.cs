using System.Globalization;
using NEngine.Host;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FirstFitDiagnosticsTests
{
    [Fact]
    public void SyntheticSpansKeepSameFitPhasesAndSeparateCounterReadWindows()
    {
        // Synthetic formatter inputs only: no startup launch, compiler warm-up or latency sample.
        var prior = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator = ",";
        string[] lines;
        try
        {
            lines = FirstFitDiagnostics.Lines(10000, 31000, 65000,
                new(10, 9999, 300, 10, 4, 1, 100), new(65001, 66000, 900, 12, 5, 2, 175),
                42, 10000000).ToArray();
        }
        finally { CultureInfo.CurrentCulture = prior; }
        Assert.Equal(5, lines.Length);
        Assert.Contains("pid=42 timestamp_frequency=10000000 started_at=10000 compiled_at=31000 " +
            "ended_at=65000 compile_ms=2.100000 evaluate_ms=3.400000 wall_ms=5.500000", lines[0]);
        Assert.Contains("edge=before read_started_at=10 read_ended_at=9999 process_cpu_ticks=300", lines[1]);
        Assert.Contains("edge=after read_started_at=65001 read_ended_at=66000 process_cpu_ticks=900", lines[2]);
        Assert.EndsWith("process_cpu_ticks=600 gen0=2 gen1=1 gen2=1 gc_pause_ticks=75 " +
            "counter_ticks_per_second=10000000", lines[3]);
        Assert.Contains("midpoint_timestamp_overhead_included=True counters_outside_measured_interval=True", lines[4]);
        Assert.Contains("counter_reads_nonatomic=True counter_window_wider_than_fit=True", lines[4]);
        Assert.Contains("gc_counts_are_collections_not_pause_durations=True", lines[4]);
        Assert.Contains("gc_pause_is_cumulative_not_phase_attribution=True", lines[4]);
    }
}
