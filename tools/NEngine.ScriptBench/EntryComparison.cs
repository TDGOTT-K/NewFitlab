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
using NEngine.Scripting;

// One opt-in finite A/B schedule. CI retains its existing separate canonical workload and gates.
internal static class EntryComparison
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
        var setup = new List<object>();
        var metadata = new
        {
            revision, harnessVersion = Version(typeof(EntryComparison)),
            scriptingVersion = Version(typeof(ScriptOwner)),
            harnessSha256 = AssemblyHash(typeof(EntryComparison)), scriptingSha256 = AssemblyHash(typeof(ScriptOwner)),
            dependencies = Directory.GetFiles(AppContext.BaseDirectory, "*.dll").Order(StringComparer.Ordinal)
                .Select(p => new { file = Path.GetFileName(p), sha256 = Hash(File.ReadAllBytes(p)) }).ToArray(),
            machine = Environment.MachineName, cpu = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER"),
            runtime = RuntimeInformation.FrameworkDescription, os = RuntimeInformation.OSDescription,
            cpus = Environment.ProcessorCount, frequency = Stopwatch.Frequency, serverGc = GCSettings.IsServerGC,
            latency = GCSettings.LatencyMode.ToString(), diagnostics = BenchmarkDiagnostics.Enabled,
            environment = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>()
                .Where(e => e.Key is string k && (k.StartsWith("DOTNET_", StringComparison.Ordinal)
                    || k.StartsWith("COMPlus_", StringComparison.Ordinal)
                    || k.StartsWith("NENGINE_", StringComparison.Ordinal)))
                .ToDictionary(e => (string)e.Key, e => (string?)e.Value, StringComparer.Ordinal),
            plan = "one process per arm;30 empty brackets;10warmups+30ticks local;40normal+610burst;A then B",
            exclusions = "input/hash/parity/row creation/output outside windows;open separate;no forcedGC",
            sourceLockSha256 = Hash(File.ReadAllBytes("data/source-lock.json")),
        };
        try
        {
            var data = StaticData.LoadDefault(Directory.GetCurrentDirectory());
            for (var i = 0; i < 30; i++)
            {
                var bytes = GC.GetAllocatedBytesForCurrentThread();
                var start = Stopwatch.GetTimestamp();
                var end = Stopwatch.GetTimestamp();
                setup.Add(new { stage = "observer", i, elapsedTicks = end - start,
                    allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - bytes });
            }
            Local(data, local, inputs, snapshots, setup);
            foreach (var burst in new[] { false, true })
                ProjectionBench.Load(data, burst, inputs, ticks, outcomes, setup);
        }
        catch (Exception error) { failures.Add(error.ToString()); }
        var pass = failures.Count == 0 && outcomes.Count == 2 && ticks.Count == 650 && local.Count == 40
            && ticks.All(o => ProjectionTimingGate.Passes((double)o.GetType().GetProperty("wallMs")!.GetValue(o)!,
                (double)o.GetType().GetProperty("scriptMs")!.GetValue(o)!))
            && outcomes.Where(o => o.GetType().GetProperty("pass") is not null)
                .All(o => (bool)o.GetType().GetProperty("pass")!.GetValue(o)!);
        JsonSerializer.Serialize(output, new { started, ended = DateTimeOffset.UtcNow, metadata,
            inputs, snapshots, setup, local, ticks, outcomes, failures, pass },
            new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine($"entry_comparison={path} pass={pass} ticks={ticks.Count} local={local.Count}");
        return pass ? 0 : 1;
    }

    private static void Local(StaticData data, List<object> rows, List<object> inputs,
        List<object> snapshots, List<object> setup)
    {
        var input = ScenarioTickFleet.Input(data, true) with { Scripts = null };
        var session = CombatReplaySession.Open(data, input);
        try
        {
            var scripts = (ScenarioScripts)typeof(CombatReplaySession).GetField("scripts",
                BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session)!;
            inputs.Add(new { mode = "local", hash = ReplayJson.Hash(input), input, data.Build });
            foreach (var team in input.Teams)
            {
                var text = ScriptObservationJson.Text(scripts.Observation(team.Id));
                snapshots.Add(new { team.Id, text, sha256 = Hash(Encoding.UTF8.GetBytes(text)) });
            }
            var snapshot = ScriptObservationJson.Text(scripts.Observation(input.Teams[0].Id));
            const string memory = "{\"text\":\"\\\"\\\\\\n银河🌌\",\"n\":9007199254740991}";
            var bundle = ReplayJson.Text(new Dictionary<string, string> { ["main.js"] = """
                module.exports.loop=()=>{Memory={raw:RawMemory.get(),
                  keys:Object.keys(Game.systems['0'].find()[0]),count:Game.systems['0'].find().length};};
                """ });
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            using var script = new ScenarioScript(bundle, 17, 0.01);
            var end = Stopwatch.GetTimestamp();
            setup.Add(new { stage = "ScenarioScript-constructor", elapsedTicks = end - start,
                allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - bytes });
            script.Commit(memory);
            for (var i = -10; i < 30; i++)
            {
                bytes = GC.GetAllocatedBytesForCurrentThread();
                start = Stopwatch.GetTimestamp();
                var result = script.Tick(snapshot, true);
                end = Stopwatch.GetTimestamp();
                var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
                rows.Add(new { i, warmup = i < 0, start, end, elapsedTicks = end - start, allocatedBytes,
                    result, snapshotChars = snapshot.Length, memoryChars = memory.Length });
                if (result.Limited || result.Error is not null || result.Serialized is null)
                    throw new InvalidOperationException($"local tick{i}: {result}");
            }
        }
        finally { session.CloseAsync().GetAwaiter().GetResult(); }
    }

    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
    private static string AssemblyHash(Type type) => Hash(File.ReadAllBytes(type.Assembly.Location));
    private static string Version(Type type) => type.Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
}
