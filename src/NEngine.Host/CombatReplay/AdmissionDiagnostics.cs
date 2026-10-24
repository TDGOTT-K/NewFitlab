using System.Text;
using NEngine.Scripting;

namespace NEngine.Host.CombatReplay;

// Private, opt-in test export. Only consumes existing buffers after StepOnWorker has returned.
internal static class AdmissionDiagnostics
{
    internal const string FileVariable = "NENGINE_ADMISSION_DIAGNOSTICS_FILE";

    internal static void Write(string? path, string sessionId, StepResult step, int currentTick,
        long currentRevision, string? bufferOperation, long bufferRevision, int bufferTick,
        ScriptRunDiagnostics? run, ScriptTick[] results)
    {
        if (path is null) return;
        var oneReturnedTick = step.Records.Count == 1 && step.Records[0].Tick == step.Tick;
        var sameCurrentStep = step.Tick == currentTick && step.Revision == currentRevision
            && step.OpId == bufferOperation && step.Revision == bufferRevision && step.Tick == bufferTick;
        var ownersMatchResults = run is not null && run.Owners.Length == results.Length;
        var missing = !oneReturnedTick ? "only-single-returned-tick-supported"
            : !sameCurrentStep ? "different-current-step"
            : run is null ? "diagnostics-disabled-or-unavailable"
            : !ownersMatchResults ? "owner-buffer-mismatch" : null;
        var captured = missing is null;
        // Reuse the existing buffer formatter, only after this operation's identity checks succeed.
        var runLines = captured
            ? BenchmarkDiagnostics.RunLines(sessionId, step.Tick, run, results,
                Environment.ProcessId, System.Diagnostics.Stopwatch.Frequency).ToArray()
            : null;
        var owners = new List<object>();
        if (captured)
        {
            for (var i = 0; i < results.Length; i++)
            {
                var result = results[i];
                owners.Add(new
                {
                    owner = run!.Owners[i].Owner,
                    line = BenchmarkDiagnostics.OwnerLine("admission", sessionId, step.Tick, i, result),
                    result.WallMs,
                    result.UsedMs,
                    result.Limited,
                    result.WatchdogExpired,
                    result.WatchdogLimitMs,
                    result.WatchdogInterruptMs,
                    result.Error,
                    execution = result.Execution,
                });
            }
        }
        var payload = new
        {
            channel = "admission-owner-v1",
            sessionId,
            step.OpId,
            step.Revision,
            step.Tick,
            recordTicks = step.Records.Select(r => r.Tick),
            status = captured ? "CAPTURED" : "NOTCAPTURED",
            // LastTicks is not a history: never relabel the latest buffer as another/cached Step's data.
            reason = missing,
            owners,
            runLines,
            spanLimits = captured ? BenchmarkDiagnostics.SpanLimits : null,
            threadCycleProbeRuntime = Environment.GetEnvironmentVariable("NENGINE_THREAD_CYCLE_PROBE") == "1"
                ? new { process = Environment.ProcessId, runtime = Environment.Version.ToString(),
                    observedAfterStepAt = System.Diagnostics.Stopwatch.GetTimestamp(),
                    serverGc = System.Runtime.GCSettings.IsServerGC,
                    gcLatency = System.Runtime.GCSettings.LatencyMode.ToString(),
                    gcConfiguration = GC.GetConfigurationVariables() } : null,
        };
        File.AppendAllText(path, Encoding.UTF8.GetString(ReplayJson.Bytes(payload)) + "\n");
    }
}
