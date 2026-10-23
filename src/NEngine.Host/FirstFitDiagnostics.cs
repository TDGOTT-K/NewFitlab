using System.Diagnostics;
using System.Globalization;

namespace NEngine.Host;

// These non-atomic reads bracket the entire first fit, not its individual phases.
internal readonly record struct FirstFitCounters(long ReadStartedAt, long ReadEndedAt, long ProcessCpuTicks,
    int Gen0, int Gen1, int Gen2, long PauseTicks)
{
    internal static FirstFitCounters Capture()
    {
        var start = Stopwatch.GetTimestamp();
        var cpu = ScriptRunDiagnostics.ProcessCpuTicks();
        var gen0 = GC.CollectionCount(0);
        var gen1 = GC.CollectionCount(1);
        var gen2 = GC.CollectionCount(2);
        var pause = GC.GetTotalPauseDuration().Ticks;
        return new(start, Stopwatch.GetTimestamp(), cpu, gen0, gen1, gen2, pause);
    }
}

internal static class FirstFitDiagnostics
{
    internal const string Limits = "diagnostic=fit-first-limits " +
        "midpoint_timestamp_overhead_included=True counters_outside_measured_interval=True " +
        "counter_reads_nonatomic=True counter_window_wider_than_fit=True " +
        "cpu_is_process_total_not_thread_or_wait=True cpu_units_do_not_imply_resolution=True " +
        "gc_counts_are_collections_not_pause_durations=True " +
        "gc_pause_is_cumulative_not_phase_attribution=True no_scheduler_or_pagefault_attribution=True";

    internal static void Write(long start, long compiledAt, long endedAt,
        FirstFitCounters before, FirstFitCounters after)
    {
        foreach (var line in Lines(start, compiledAt, endedAt, before, after,
            Environment.ProcessId, Stopwatch.Frequency)) BenchmarkDiagnostics.Write(line);
    }

    // Pure formatting permits focused coverage without another fresh-process benchmark launch.
    internal static IEnumerable<string> Lines(long start, long compiledAt, long endedAt,
        FirstFitCounters before, FirstFitCounters after, int processId, long frequency)
    {
        var identity = $"gate=fit scenario=first pid={processId} timestamp_frequency={frequency}";
        yield return string.Create(CultureInfo.InvariantCulture,
            $"diagnostic=fit-first-spans {identity} started_at={start} compiled_at={compiledAt} " +
            $"ended_at={endedAt} compile_ms={(compiledAt - start) * 1000.0 / frequency:F6} " +
            $"evaluate_ms={(endedAt - compiledAt) * 1000.0 / frequency:F6} " +
            $"wall_ms={(endedAt - start) * 1000.0 / frequency:F6}");
        yield return CounterLine(identity, "before", before);
        yield return CounterLine(identity, "after", after);
        yield return string.Create(CultureInfo.InvariantCulture,
            $"diagnostic=fit-first-counter-deltas {identity} " +
            $"process_cpu_ticks={after.ProcessCpuTicks - before.ProcessCpuTicks} " +
            $"gen0={after.Gen0 - before.Gen0} gen1={after.Gen1 - before.Gen1} gen2={after.Gen2 - before.Gen2} " +
            $"gc_pause_ticks={after.PauseTicks - before.PauseTicks} " +
            $"counter_ticks_per_second={TimeSpan.TicksPerSecond}");
        yield return Limits;
    }

    private static string CounterLine(string identity, string edge, FirstFitCounters counters) =>
        $"diagnostic=fit-first-counters {identity} edge={edge} read_started_at={counters.ReadStartedAt} " +
        $"read_ended_at={counters.ReadEndedAt} process_cpu_ticks={counters.ProcessCpuTicks} " +
        $"gen0={counters.Gen0} gen1={counters.Gen1} gen2={counters.Gen2} gc_pause_ticks={counters.PauseTicks}";
}
