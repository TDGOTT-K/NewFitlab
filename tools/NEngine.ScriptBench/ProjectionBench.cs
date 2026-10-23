using System.Diagnostics;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NEngine.Data;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;

// Explicit finite comparison entry point; never invoked by canonical CI or normal script-bench.
internal static class ProjectionBench
{
    internal static int Run(string revision, string path)
    {
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        var started = DateTimeOffset.UtcNow;
        var local = new List<object>();
        var ticks = new List<object>();
        var outcomes = new List<object>();
        var failures = new List<string>();
        var inputs = new List<object>();
        var snapshots = new List<object>();
        var overhead = new List<object>();
        var setup = new List<object>();
        var metadata = new
        {
            checkoutRevision = Revision(), revision,
            harnessVersion = typeof(ProjectionBench).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
            hostVersion = typeof(ReplayJson).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
            hostSha256 = Hash(File.ReadAllBytes(typeof(ReplayJson).Assembly.Location)),
            harnessSha256 = Hash(File.ReadAllBytes(typeof(ProjectionBench).Assembly.Location)),
            harnessSourceSha256 = Hash(File.ReadAllBytes("tools/NEngine.ScriptBench/ProjectionBench.cs")),
            machine = Environment.MachineName, cpu = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER"),
            os = RuntimeInformation.OSDescription, runtime = RuntimeInformation.FrameworkDescription,
            cpus = Environment.ProcessorCount, serverGc = GCSettings.IsServerGC,
            gcLatency = GCSettings.LatencyMode.ToString(), frequency = Stopwatch.Frequency,
            sourceLockSha256 = Hash(File.ReadAllBytes("data/source-lock.json")),
            environment = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>()
                .Where(e => e.Key is string key && (key.StartsWith("DOTNET_", StringComparison.Ordinal)
                    || key.StartsWith("COMPlus_", StringComparison.Ordinal)
                    || key.StartsWith("NENGINE_", StringComparison.Ordinal)))
                .ToDictionary(e => (string)e.Key, e => (string?)e.Value, StringComparer.Ordinal),
            localWindow = "current-thread allocation before timestamp through return/end timestamp",
            stepWindow = "timestamp immediately before Step through timestamp immediately after Step",
            processAllocation = "approximate total allocation outside and wider than Step timestamps",
            exclusions = "setup/calibration reported separately; output hashing, row construction, close, I/O",
            heapScope = "GetTotalMemory(false) observations, not collected live/retained size or native memory",
            plan = "30 observer;first+10 warmups+30 each Publish/Text/combined;40normal+610burst;no discards",
        };
        try
        {
            var data = Setup("data", () => StaticData.LoadDefault(Directory.GetCurrentDirectory()), setup);
            for (var i = 0; i < 30; i++)
            {
                var bytes = GC.GetAllocatedBytesForCurrentThread();
                var start = Stopwatch.GetTimestamp();
                var end = Stopwatch.GetTimestamp();
                overhead.Add(new { i, start, elapsedTicks = end - start,
                    allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - bytes });
            }
            Local(data, local, inputs, snapshots, setup);
            foreach (var burst in new[] { false, true })
                Load(data, burst, inputs, ticks, outcomes, setup);
        }
        catch (Exception error) { failures.Add(error.ToString()); }
        var pass = failures.Count == 0 && outcomes.Count == 2
            && outcomes.All(o => (bool)o.GetType().GetProperty("pass")!.GetValue(o)!);
        JsonSerializer.Serialize(output, new { started, ended = DateTimeOffset.UtcNow, metadata,
            inputs, snapshots, setup, overhead, local, ticks, outcomes, failures, pass },
            new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine($"projection_bench={path} pass={pass} ticks={ticks.Count} local={local.Count}");
        return pass ? 0 : 1;
    }

    private static void Local(StaticData data, List<object> rows, List<object> inputs, List<object> snapshots,
        List<object> setup)
    {
        var input = ScenarioTickFleet.Input(data, true) with { Scripts = null };
        var session = Setup("local-open", () => CombatReplaySession.Open(data, input), setup);
        try
        {
            var scripts = (ScenarioScripts)typeof(CombatReplaySession).GetField("scripts",
                BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session)!;
            // Bind once outside timing; both baseline and changed binaries use their production output path.
            var buffer = typeof(ScenarioScripts).GetField("observationBuffer",
                BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(scripts);
            var encode = buffer is null ? ScriptObservationJson.Text
                : buffer.GetType().GetMethod("Text", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .CreateDelegate<Func<ScriptSnapshot, string>>(buffer);
            inputs.Add(new { mode = "local", input, hash = ReplayJson.Hash(input),
                counts = session.ModuleProjectionCounts.ToString(), data.Build });
            var frame = session.InitialFrame;
            void Publish() => scripts.Publish(frame);
            void Text()
            {
                foreach (var team in input.Teams) _ = encode(scripts.Observation(team.Id));
            }
            void Complete()
            {
                Publish();
                Text();
            }
            foreach (var mode in new[] { "publish", "text", "combined" })
            {
                Action work = mode switch { "publish" => Publish, "text" => Text, _ => Complete };
                for (var i = -11; i < 30; i++)
                {
                    var bytes = GC.GetAllocatedBytesForCurrentThread();
                    var start = Stopwatch.GetTimestamp();
                    work();
                    var end = Stopwatch.GetTimestamp();
                    var allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
                    rows.Add(new { mode, i, phase = i == -11 ? "first" : i < 0 ? "warmup" : "measured",
                        start, elapsedTicks = end - start, allocatedBytes = allocated });
                }
            }
            foreach (var team in input.Teams)
            {
                var observation = scripts.Observation(team.Id);
                var text = encode(observation);
                var canonical = ReplayJson.Text(observation);
                var own = observation.Ships.Where(s => (string)s["owner"]! == team.Id).ToArray();
                snapshots.Add(new { team.Id, text, sha256 = Hash(Encoding.UTF8.GetBytes(text)),
                    canonicalSha256 = Hash(Encoding.UTF8.GetBytes(canonical)), canonicalEqual = text == canonical,
                    mapWork = ProjectionMapWork.Count(observation),
                    visible = observation.Ships.Count, own = own.Length,
                    aliveObservers = own.Count(s => (string)s["state"]! == "alive"),
                    modules = own.Sum(s => ((System.Collections.IDictionary)s["modules"]!).Count),
                    relativePairs = observation.Ships.Sum(s =>
                        ((System.Collections.IDictionary)s["relative"]!).Count) });
            }
            setup.Add(new { mode = "local-output-storage", bufferCapacity = buffer?.GetType()
                .GetProperty("Capacity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(buffer),
                path = buffer is null ? "fresh-stream" : "session-buffer" });
        }
        finally
        {
            setup.Add(new { mode = "local-before-close", heapBytes = GC.GetTotalMemory(false) });
            session.CloseAsync().GetAwaiter().GetResult();
        }
    }

    internal static void Load(StaticData data, bool burst, List<object> inputs, List<object> rows,
        List<object> outcomes, List<object> setup)
    {
        var input = ScenarioTickFleet.Input(data, burst);
        var session = Setup(burst ? "burst-open" : "normal-open", () => CombatReplaySession.Open(data, input), setup);
        inputs.Add(new { mode = "endtoend", burst, input, hash = ReplayJson.Hash(input), data.Build });
        ScriptPhaseTiming phases = default;
        double kernel = 0;
        session.MeasureTick = (s, k) => { phases = s; kernel = k; };
        var pass = true;
        var timeouts = 0;
        long shots = 0, repairs = 0;
        var focusCount = 0;
        try
        {
            for (var tick = 1; tick <= input.DurationSeconds; tick++)
            {
                var allocatedBefore = GC.GetTotalAllocatedBytes(false);
                var start = Stopwatch.GetTimestamp();
                var step = session.Step("tick-" + tick, session.Revision, budgetMs: 30000);
                var end = Stopwatch.GetTimestamp();
                var allocated = GC.GetTotalAllocatedBytes(false) - allocatedBefore;
                var wall = Stopwatch.GetElapsedTime(start, end).TotalMilliseconds;
                var frame = step.Frames.Single();
                var focus = tick > ScenarioTickFleet.WarmupTicks && (!burst
                    || (tick - 1 - ScenarioTickFleet.WarmupTicks) % ScenarioTickFleet.BurstInterval == 0);
                rows.Add(new { burst, tick, focus, start, end, wallMs = wall, scriptMs = phases.TotalMs,
                    phases.RunMs, phases.PublishMs, kernelMs = kernel, processAllocatedBytes = allocated,
                    frame.Hash, snapshotAllocatedBytes = session.ScriptRunMeasurements?.SnapshotAllocatedBytes,
                    run = session.ScriptRunMeasurements, owners = session.ScriptMeasurements,
                    snapshotMs = session.ScriptRunMeasurements is { } run
                        ? Stopwatch.GetElapsedTime(run.RunEnteredAt, run.SnapshotDoneAt).TotalMilliseconds
                        : (double?)null,
                    utcAfter = DateTimeOffset.UtcNow });
                pass &= ProjectionTimingGate.Passes(wall, phases.TotalMs);
                if (tick > ScenarioTickFleet.WarmupTicks)
                {
                    shots += frame.Events.Count(e => e.Kind == "turretShot");
                    repairs += frame.Events.Count(e => e.Kind == "repair");
                }
                if (!focus) continue;
                focusCount++;
                pass &= step.Completed && step.Tick == tick && frame.Entities.Count == 100
                    && frame.Entities.All(e => e.State == "alive");
                var owners = JsonSerializer.SerializeToElement(step.Records.Single().Scripts, FitEvalContract.Json);
                pass &= owners.GetArrayLength() == 10;
                foreach (var owner in owners.EnumerateArray())
                {
                    var isBurst = burst && owner.GetProperty("owner").GetString() == "owner-9";
                    var timeout = owner.GetProperty("fault").GetString() == "TIMEOUT";
                    pass &= owner.GetProperty("cpuUsed").GetDouble() == (isBurst ? 100 : 20)
                        && owner.GetProperty("cpuLimit").GetDouble() == 20 && timeout;
                    if (!timeout) continue;
                    timeouts++;
                    pass &= owner.GetProperty("memory").GetProperty("op").GetString() == "keep";
                    var id = owner.GetProperty("owner").GetString();
                    pass &= step.Records.Single().Commands.All(c => c.Owner != id || c.Source != "script");
                }
            }
            pass &= focusCount == 30 && shots > 0 && repairs > 0 && timeouts == 300;
            outcomes.Add(new { burst, pass, focusCount, shots, repairs, timeouts });
        }
        finally
        {
            setup.Add(new { mode = burst ? "burst-before-close" : "normal-before-close",
                heapBytes = GC.GetTotalMemory(false) });
            session.CloseAsync().GetAwaiter().GetResult();
        }
    }

    private static T Setup<T>(string mode, Func<T> work, List<object> rows)
    {
        var heapBefore = GC.GetTotalMemory(false);
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        var value = work();
        var end = Stopwatch.GetTimestamp();
        rows.Add(new { mode, start, end, elapsedTicks = end - start,
            allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - bytes,
            heapBefore, heapAfter = GC.GetTotalMemory(false) });
        return value;
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static string Revision()
    {
        using var process = Process.Start(new ProcessStartInfo("git", "rev-parse HEAD")
            { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
        var value = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();
        return value;
    }
}
