using System.Diagnostics;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using NEngine.Data;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;

// Explicit opt-in comparison, beside (not part of or a replacement for) the unchanged saturating gate.
internal static class FixedWorkBench
{
    internal static int Run(string outputPath)
    {
        using var output = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write);
        var started = DateTimeOffset.UtcNow;
        var ticks = new List<object>();
        var outcomes = new List<object>();
        var failures = new List<string>();
        var summaries = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        // This enables existing buffered native-return boundaries; never writes streaming diagnostics here.
        var prior = Environment.GetEnvironmentVariable("NENGINE_BENCHMARK_DIAGNOSTICS");
        Environment.SetEnvironmentVariable("NENGINE_BENCHMARK_DIAGNOSTICS", "1");
        var metadata = new
        {
            assembly = typeof(CombatReplaySession).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                !.InformationalVersion,
            hostSha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
                File.ReadAllBytes(typeof(CombatReplaySession).Assembly.Location))),
            machine = Environment.MachineName, os = RuntimeInformation.OSDescription,
            runtime = RuntimeInformation.FrameworkDescription, cpus = Environment.ProcessorCount,
            frequency = Stopwatch.Frequency, serverGc = GCSettings.IsServerGC,
            gcLatency = GCSettings.LatencyMode.ToString(), warmupTicks = ScenarioTickFleet.WarmupTicks,
            measuredTicks = ScenarioTickFleet.SampleTicks, discardedSamples = 0,
            scope = "complete production Step: Run, kernel, projection/hash, recording/accounting, Publish",
            counterScope = "process managed allocation/GC/pause counters bracket and exceed Step wall window; "
                + "exclude native/V8 allocations; GC pause total is not same-tick cause attribution",
            ownerScope = "existing successful managed return stamps; not JS subphase CPU or lock/wait evidence",
            headroom = "normalized tick quota minus charged used; base headroom may be negative with bucket",
            excluded = "open/admission/calibration, parity/hashing, sample construction, output and close",
        };
        try
        {
            var data = StaticData.LoadDefault(Directory.GetCurrentDirectory());
            foreach (var workload in FixedWorkFleet.Workloads)
            {
                try { Load(data, workload, ticks, outcomes, summaries, failures); }
                catch (Exception error) { failures.Add(workload + ": " + error); }
            }
        }
        catch (Exception error) { failures.Add(error.ToString()); }
        finally { Environment.SetEnvironmentVariable("NENGINE_BENCHMARK_DIAGNOSTICS", prior); }
        var passed = failures.Count == 0 && outcomes.Count == FixedWorkFleet.Workloads.Length;
        JsonSerializer.Serialize(output, new { schema = "fixed-work-pipeline-v1", started,
            ended = DateTimeOffset.UtcNow, metadata, ticks, outcomes, failures,
            summaries = summaries.ToString(), passed }, new JsonSerializerOptions { WriteIndented = true });
        Console.Write(summaries);
        Console.WriteLine($"fixed_work_pass={passed} ticks={ticks.Count} artifact={outputPath}");
        return passed ? 0 : 1;
    }

    private static void Load(StaticData data, string workload, List<object> ticks, List<object> outcomes,
        TextWriter summaries, List<string> failures)
    {
        var input = FixedWorkFleet.Input(data, workload);
        var session = CombatReplaySession.Open(data, input);
        var walls = new List<double>();
        var scripts = new List<double>();
        var allocations = new List<long>();
        var headrooms = new List<double>();
        ScriptPhaseTiming timing = default;
        double kernel = 0;
        session.MeasureTick = (s, k) => { timing = s; kernel = k; };
        var retained = input.Teams.Select(t => Snapshot(session, t.Id)).ToArray();
        var retainedBytes = retained.Select(ReplayJson.Bytes).ToArray();
        try
        {
            for (var tick = 1; tick <= input.DurationSeconds; tick++)
            {
                var allocated = GC.GetTotalAllocatedBytes(false);
                var collections = new[] { GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2) };
                var paused = GC.GetTotalPauseDuration();
                var cpu = ScriptRunDiagnostics.ProcessCpuTicks();
                var start = Stopwatch.GetTimestamp();
                var step = session.Step("fixed-" + tick, session.Revision, budgetMs: 30000);
                var end = Stopwatch.GetTimestamp();
                var processCpuTicks = ScriptRunDiagnostics.ProcessCpuTicks() - cpu;
                var pauseMs = (GC.GetTotalPauseDuration() - paused).TotalMilliseconds;
                var gc = new[] { GC.CollectionCount(0) - collections[0], GC.CollectionCount(1) - collections[1],
                    GC.CollectionCount(2) - collections[2] };
                var bytes = GC.GetTotalAllocatedBytes(false) - allocated;
                var wall = Stopwatch.GetElapsedTime(start, end).TotalMilliseconds;
                var measured = tick > ScenarioTickFleet.WarmupTicks;
                var owners = session.ScriptMeasurements;
                var records = JsonSerializer.SerializeToElement(step.Records.Single().Scripts, FitEvalContract.Json);
                var frame = step.Frames.Single();
                var valid = step.Completed && step.Tick == tick && owners.Length == 10
                    && frame.Entities.Count == 100 && frame.Entities.All(e => e.State == "alive")
                    && owners.All(o => !o.Limited && o.Error is null)
                    && records.EnumerateArray().All(o => o.GetProperty("fault").ValueKind == JsonValueKind.Null);
                if (!valid) failures.Add($"{workload} tick={tick}: incomplete, owner fault/timeout or fleet mismatch");
                if (measured && (wall > ScenarioTickDiagnostics.TickGateMs
                    || timing.TotalMs > ScenarioTickDiagnostics.ScriptGateMs))
                    failures.Add($"{workload} tick={tick}: original wall/script gate exceeded");
                var memories = input.Teams.Select(t =>
                {
                    var observed = session.Observe(t.Id);
                    return new { owner = t.Id, memory = observed.GetType().GetProperty("memory")!.GetValue(observed) };
                }).ToArray();
                var ownerRows = owners.Select((o, i) => FixedWorkOwner.Capture(input.Teams[i].Id, o)).ToArray();
                ticks.Add(new { workload, tick, measured, start, end, wallMs = wall, timing.RunMs,
                    timing.PublishMs, scriptMs = timing.TotalMs, kernelMs = kernel,
                    processCpuTicks, allocatedBytes = bytes, gc, pauseMs, step.Completed, step.StopReason,
                    frame.Hash, step.RecordBytes, commands = step.Records.Single().Commands, memories,
                    owners = ownerRows, records, valid,
                    snapshotMs = session.ScriptRunMeasurements is { } run
                        ? Stopwatch.GetElapsedTime(run.RunEnteredAt, run.SnapshotDoneAt).TotalMilliseconds
                        : (double?)null,
                    snapshotAllocatedBytes = session.ScriptRunMeasurements?.SnapshotAllocatedBytes });
                if (!measured) continue;
                walls.Add(wall); scripts.Add(timing.TotalMs); allocations.Add(bytes);
                headrooms.AddRange(ownerRows.Select(o => o.BaseHeadroomMs));
            }
            for (var i = 0; i < retained.Length; i++)
                if (!retainedBytes[i].AsSpan().SequenceEqual(ReplayJson.Bytes(retained[i])))
                    failures.Add(workload + ": historical published snapshot changed");
            // Avoid a second full projection/encoding allocation load between measured Steps.
            var final = input.Teams.Select(t => Snapshot(session, t.Id)).ToArray();
            foreach (var snapshot in retained.Concat(final))
                if (!ReplayJson.Bytes(snapshot).AsSpan().SequenceEqual(
                    Encoding.UTF8.GetBytes(ScriptObservationJson.Text(snapshot))))
                    failures.Add($"{workload} tick={snapshot.Time} owner={snapshot.Owner}: encoder parity");
            if (walls.Count != ScenarioTickFleet.SampleTicks) failures.Add(workload + ": sample count");
            ScenarioTickSummary.Write(summaries, workload, "tick", walls, "ms", "F6");
            ScenarioTickSummary.Write(summaries, workload, "script", scripts, "ms", "F6");
            ScenarioTickSummary.Write(summaries, workload, "allocation", allocations, "bytes", "0");
            ScenarioTickSummary.Write(summaries, workload, "base_headroom", headrooms, "ms", "F6");
            outcomes.Add(new { workload, inputHash = ReplayJson.Hash(input), data.Build, session.RuleSet.Id,
                ticks = walls.Count, finalFrameHash = session.Frames(session.Tick, session.Tick).Frames.Single().Hash,
                initialObservations = retained.Select(ReplayJson.Hash).ToArray(),
                finalObservations = final.Select(ReplayJson.Hash).ToArray() });
        }
        finally { session.CloseAsync().GetAwaiter().GetResult(); }
    }

    private static ScriptSnapshot Snapshot(CombatReplaySession session, string owner)
    {
        var observed = session.Observe(owner);
        return (ScriptSnapshot)observed.GetType().GetProperty("observation")!.GetValue(observed)!;
    }
}
