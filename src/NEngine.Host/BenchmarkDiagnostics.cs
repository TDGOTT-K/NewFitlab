using System.Globalization;
using System.Diagnostics;
using NEngine.Scripting;

namespace NEngine.Host;

// The scenario gate has always measured Run + Publish; retain that exact aggregate.
internal readonly record struct ScriptPhaseTiming(double RunMs, double PublishMs)
{
    internal double TotalMs => RunMs + PublishMs;
}

// Raw wall-clock spans only; parallel owner spans are not additive CPU or wait accounting.
internal sealed class ScriptRunDiagnostics(int ownerCount)
{
    internal long RunEnteredAt { get; init; } = Stopwatch.GetTimestamp();
    internal int ManagedThreadId { get; init; } = Environment.CurrentManagedThreadId;
    // Setup + snapshot, not pure serialization. These observations remain inside the original Run gate.
    // CPU reads have QPC brackets; neither their window nor their resolution equals the wall span.
    internal long SnapshotCpuBeforeReadStartedAt { get; init; } = Stopwatch.GetTimestamp();
    internal ScriptThreadCpu? SnapshotThreadCpuBefore { get; init; } = ScriptThreadCpu.Capture();
    internal long SnapshotCpuBeforeReadEndedAt { get; init; } = Stopwatch.GetTimestamp();
    internal long SnapshotCpuAfterReadStartedAt { get; set; }
    internal ScriptThreadCpu? SnapshotThreadCpuAfter { get; set; }
    internal long SnapshotCpuAfterReadEndedAt { get; set; }
    // Synchronous Run setup + serialization, including diagnostic setup; not total/live/retained heap.
    internal long SnapshotAllocatedBefore { get; } = GC.GetAllocatedBytesForCurrentThread();
    // Cumulative whole-process CPU; the counter reads are nested within, not identical to, the wall span.
    internal long ProcessCpuBefore { get; } = ProcessCpuTicks();
    internal long SnapshotAllocatedBytes { get; set; }
    internal long ProcessCpuAfterSnapshot { get; set; }
    internal long SnapshotDoneAt { get; set; }
    internal long ParallelEnteredAt { get; set; }
    internal long ParallelJoinedAt { get; set; }
    internal long ResultsDoneAt { get; set; }
    internal OwnerDelegateSpan[] Owners { get; } = new OwnerDelegateSpan[ownerCount];

    internal void CaptureSnapshotCpuAfter()
    {
        SnapshotCpuAfterReadStartedAt = Stopwatch.GetTimestamp();
        SnapshotThreadCpuAfter = ScriptThreadCpu.Capture();
        SnapshotCpuAfterReadEndedAt = Stopwatch.GetTimestamp();
    }

    internal static long ProcessCpuTicks()
    {
        using var process = Process.GetCurrentProcess();
        return process.TotalProcessorTime.Ticks;
    }
}

internal readonly record struct OwnerDelegateSpan(string Owner, long EnteredAt, long ReturnedAt, int ManagedThreadId);

internal readonly record struct BenchmarkClockAnchor(long Before, DateTime Utc, long After)
{
    internal static BenchmarkClockAnchor Capture()
    {
        var before = Stopwatch.GetTimestamp();
        var utc = DateTime.UtcNow;
        return new(before, utc, Stopwatch.GetTimestamp());
    }
}

internal static class BenchmarkDiagnostics
{
    internal const string SpanLimits = "diagnostic=span-limits managed_thread_id_is_not_os_tid=True " +
        "parallel_spans_are_not_additive=True overhead_included=True utc_bracket_is_not_exact_sync=True " +
        "string_lengths_are_chars_not_allocation_bytes=True elapsed_is_wall_not_cpu=True " +
        "snapshot_allocations_are_current_thread_only=True cpu_is_process_total_not_thread_or_wait=True " +
        "counter_windows_are_not_identical_to_wall_span=True " +
        "thread_cpu_is_not_process_cpu_or_wait=True thread_allocations_exclude_native_v8=True " +
        "thread_cpu_units_do_not_imply_resolution=True thread_cpu_can_quantize_to_zero=True " +
        "snapshot_cpu_scope_is_setup_and_snapshot_not_pure_serialization=True " +
        "snapshot_thread_cpu_excludes_other_threads=True snapshot_cpu_read_brackets_are_not_exact_wall_window=True " +
        "cpu_deltas_do_not_identify_gc_deschedule_or_wait=True " +
        "native_returns_are_managed_success_observations_not_js_subphases=True " +
        "thread_cycles_are_own_execution_not_cpu_ms_stack_or_wait=True cycle_observer_cost_included=True " +
        "before_end_precedes_gate_acquisition_not_proof_of_wait=True";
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

    internal static void Tick(string gate, string scenario, int tick, double wallMs, double kernelMs,
        ScriptPhaseTiming script, long endedAt)
    {
        if (!Enabled) return;
        Write(PhaseLine(gate, scenario, tick, wallMs, kernelMs, script, endedAt));
    }

    internal static string PhaseLine(string gate, string scenario, int tick, double wallMs, double kernelMs,
        ScriptPhaseTiming script, long endedAt) =>
        PhaseLine(gate, scenario, tick, wallMs, kernelMs, script.TotalMs, endedAt) +
        string.Create(CultureInfo.InvariantCulture,
            $" script_run_ms={script.RunMs:F6} script_publish_ms={script.PublishMs:F6}");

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

    internal static IEnumerable<string> RunLines(string scenario, int tick, ScriptRunDiagnostics? run,
        ScriptTick[] results, int processId, long frequency)
    {
        var identity = $"scenario={scenario} tick={tick} pid={processId} timestamp_frequency={frequency}";
        if (run is null)
        {
            yield return $"diagnostic=run-spans {identity} status=NOTCAPTURED";
            yield break;
        }
        yield return $"diagnostic=run-spans {identity} status=CAPTURED managed_thread_id={run.ManagedThreadId} " +
            $"run_entered_at={run.RunEnteredAt} snapshot_done_at={run.SnapshotDoneAt} " +
            $"parallel_entered_at={run.ParallelEnteredAt} parallel_joined_at={run.ParallelJoinedAt} " +
            $"results_done_at={run.ResultsDoneAt} snapshot_thread_allocated_bytes={run.SnapshotAllocatedBytes} " +
            $"process_cpu_before_ticks={run.ProcessCpuBefore} " +
            $"process_cpu_after_snapshot_ticks={run.ProcessCpuAfterSnapshot} " +
            $"process_cpu_ticks_per_second={TimeSpan.TicksPerSecond} " + SnapshotCpuBoundary(run);
        for (var i = 0; i < run.Owners.Length; i++)
        {
            var owner = run.Owners[i];
            var result = results[i];
            var call = result.RuntimeCall;
            var boundary = call is { } captured
                ? $"runtime_call_status=CAPTURED runtime_call_entered_at={captured.EnteredAt} " +
                    $"runtime_call_returned_at={captured.ReturnedAt} " +
                    $"runtime_managed_thread_id={captured.ManagedThreadId}"
                : "runtime_call_status=NOTCAPTURED";
            yield return $"diagnostic=owner-span {identity} owner={i} owner_id={owner.Owner} " +
                $"managed_thread_id={owner.ManagedThreadId} delegate_entered_at={owner.EnteredAt} " +
                $"delegate_returned_at={owner.ReturnedAt} {boundary} " +
                $"runtime_started_at={result.Execution.StartedAt} runtime_ended_at={result.Execution.EndedAt} " +
                ExecutionBoundary(result.Execution) + " " +
                PrepareBoundary(call?.Prepare) + (call is { } measured
                    ? " " + CounterBoundary("execution", measured.Counters) : "");
        }
    }

    private static string ExecutionBoundary(ScriptExecutionDiagnostics execution) =>
        string.Create(CultureInfo.InvariantCulture,
            $"runtime_deadline_at={execution.DeadlineAt} runtime_checked_at={execution.CheckedAt} " +
            $"runtime_interrupted_at={execution.InterruptedAt} runtime_speed={execution.Speed} " +
            $"runtime_resource_limited={execution.ResourceLimited} " +
            $"runtime_exception_type={execution.ExceptionType ?? "none"} " +
            $"runtime_exception_fatal={execution.ExceptionFatal?.ToString() ?? "none"} " +
            $"runtime_exception_at={execution.ExceptionAt?.ToString(CultureInfo.InvariantCulture) ?? "none"} " +
            $"runtime_exception_phase={execution.ExceptionPhase ?? "none"} ") +
            NativeReturnBoundary(execution.NativeReturns);

    private static string NativeReturnBoundary(ScriptNativeReturns? returns) => returns is null
        ? "native_returns_status=NOTCAPTURED"
        : "native_returns_status=CAPTURED " +
            $"native_prepare_returned_at={ReturnStamp(returns.PrepareReturnedAt)} " +
            $"native_module_returned_at={ReturnStamp(returns.ModuleReturnedAt)} " +
            $"native_invoke_returned_at={ReturnStamp(returns.InvokeReturnedAt)} " +
            $"native_serialize_returned_at={ReturnStamp(returns.SerializeReturnedAt)} " +
            $"before_watchdog_end_at={ReturnStamp(returns.BeforeEndAt)} " +
            CycleBoundary("invoke", returns.InvokeCycles) + " " + CycleBoundary("serialize", returns.SerializeCycles) +
            $" native_cycles_same_os_thread={returns.SameCycleThread?.ToString() ?? "unavailable"}";

    private static string CycleBoundary(string phase, ScriptThreadCycles? cycles) => cycles is { } read
        ? $"{phase}_cycle_status={read.Status} " +
            $"{phase}_cycles={read.Cycles?.ToString(CultureInfo.InvariantCulture) ?? "unavailable"} " +
            $"{phase}_cycle_error={read.Error} {phase}_cycle_os_thread={read.OsThreadId} " +
            $"{phase}_cycle_read_started_at={read.ReadStartedAt} {phase}_cycle_read_ended_at={read.ReadEndedAt}"
        : $"{phase}_cycle_status=NOTCAPTURED";

    private static string ReturnStamp(long? stamp) => stamp?.ToString(CultureInfo.InvariantCulture) ?? "unavailable";

    private static string PrepareBoundary(ScriptPrepareDiagnostics? prepare) => prepare is { } captured
        ? $"prepare_status=CAPTURED quote_entered_at={captured.QuoteEnteredAt} " +
            $"quote_returned_at={captured.QuoteReturnedAt} format_entered_at={captured.FormatEnteredAt} " +
            $"format_returned_at={captured.FormatReturnedAt} memory_length_chars={captured.MemoryLengthChars} " +
            $"observation_length_chars={captured.ObservationLengthChars} " +
            $"quoted_length_chars={captured.QuotedLengthChars} prepare_length_chars={captured.PrepareLengthChars} " +
            CounterBoundary("prepare", captured.Counters)
        : "prepare_status=NOTCAPTURED";

    private static string CounterBoundary(string prefix, ScriptWorkCounters counters)
    {
        var allocated = $"{prefix}_thread_allocated_bytes={counters.AllocatedBytes} ";
        return allocated + ThreadCpuBoundary(prefix, counters.CpuBefore, counters.CpuAfter);
    }

    private static string SnapshotCpuBoundary(ScriptRunDiagnostics run)
    {
        if (run.SnapshotCpuAfterReadEndedAt == 0) return "snapshot_thread_cpu_status=NOTCAPTURED";
        var brackets = $"snapshot_cpu_before_read_started_at={run.SnapshotCpuBeforeReadStartedAt} " +
            $"snapshot_cpu_before_read_ended_at={run.SnapshotCpuBeforeReadEndedAt} " +
            $"snapshot_cpu_after_read_started_at={run.SnapshotCpuAfterReadStartedAt} " +
            $"snapshot_cpu_after_read_ended_at={run.SnapshotCpuAfterReadEndedAt} ";
        var identity = run.SnapshotThreadCpuBefore is { } before && run.SnapshotThreadCpuAfter is { } after
            ? $" snapshot_same_os_thread={before.OsThreadId == after.OsThreadId}" : "";
        return brackets + ThreadCpuBoundary("snapshot", run.SnapshotThreadCpuBefore, run.SnapshotThreadCpuAfter)
            + identity;
    }

    private static string ThreadCpuBoundary(string prefix, ScriptThreadCpu? cpuBefore, ScriptThreadCpu? cpuAfter)
    {
        if (cpuBefore is not { } before || cpuAfter is not { } after)
            return $"{prefix}_thread_cpu_status=UNSUPPORTED";
        return $"{prefix}_thread_cpu_status=CAPTURED " +
            $"{prefix}_os_thread_before={before.OsThreadId} {prefix}_os_thread_after={after.OsThreadId} " +
            $"{prefix}_kernel_before_ticks={before.KernelTicks} {prefix}_kernel_after_ticks={after.KernelTicks} " +
            $"{prefix}_user_before_ticks={before.UserTicks} {prefix}_user_after_ticks={after.UserTicks} " +
            $"{prefix}_thread_cpu_ticks_per_second={TimeSpan.TicksPerSecond}";
    }

    internal static string AnchorLine(string scenario, string edge, BenchmarkClockAnchor anchor,
        int processId, long frequency) => string.Create(CultureInfo.InvariantCulture,
            $"diagnostic=clock-anchor scenario={scenario} edge={edge} pid={processId} " +
            $"timestamp_frequency={frequency} mono_before={anchor.Before} " +
            $"utc={anchor.Utc:O} mono_after={anchor.After}");

    internal static void Run(string scenario, int tick, ScriptRunDiagnostics? run, ScriptTick[] results)
    {
        if (!Enabled) return;
        foreach (var line in RunLines(scenario, tick, run, results, Environment.ProcessId, Stopwatch.Frequency))
            Write(line);
    }

    internal static void Anchor(string scenario, string edge, BenchmarkClockAnchor anchor)
    {
        if (!Enabled) return;
        Write(AnchorLine(scenario, edge, anchor, Environment.ProcessId, Stopwatch.Frequency));
        if (edge == "start") Write(SpanLimits);
    }

    internal static void Write(string line)
    {
        var directory = Environment.GetEnvironmentVariable("NENGINE_DIAGNOSTICS_DIR");
        if (directory is null) { Console.WriteLine(line); return; }
        Directory.CreateDirectory(directory);
        File.AppendAllText(Path.Combine(directory, $"benchmark-{Environment.ProcessId}.log"), line + "\n");
    }
}
