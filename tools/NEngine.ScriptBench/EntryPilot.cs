using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.ClearScript;
using Microsoft.ClearScript.V8;
using NEngine.Data;
using NEngine.Host.CombatReplay;

// Finite trusted native-boundary selection pilot, not a production watchdog or end-to-end benchmark.
internal static class EntryPilot
{
    internal static int Run(string path)
    {
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        var started = DateTimeOffset.UtcNow;
        var samples = new List<object>();
        var failures = new List<string>();
        string? observation = null, expected = null;
        long engineTicks = 0, engineBytes = 0, functionTicks = 0, functionBytes = 0;
        const string memory = "{\"text\":\"\\\"\\\\\\n银河🌌\",\"n\":9007199254740991}";
        var metadata = new
        {
            version = typeof(EntryPilot).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
                .InformationalVersion,
            harnessSha256 = Hash(File.ReadAllBytes(typeof(EntryPilot).Assembly.Location)),
            scriptingSha256 = Hash(File.ReadAllBytes(typeof(NEngine.Scripting.Capabilities).Assembly.Location)),
            os = RuntimeInformation.OSDescription, runtime = RuntimeInformation.FrameworkDescription,
            machine = Environment.MachineName, cpu = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER"),
            cpus = Environment.ProcessorCount, frequency = Stopwatch.Frequency,
            native = typeof(V8ScriptEngine).Assembly.GetName().Version!.ToString(),
            plan = "10 warmup pairs then20 measured pairs; old then prepared; no adaptive repetition",
            scope = "trusted source construction/native parsing only; no Game/watchdog/Step; no forcedGC"
        };
        try
        {
            var data = StaticData.LoadDefault(Directory.GetCurrentDirectory());
            var input = ScenarioTickFleet.Input(data, true) with { Scripts = null };
            var session = CombatReplaySession.Open(data, input);
            try
            {
                var scripts = (ScenarioScripts)typeof(CombatReplaySession).GetField("scripts",
                    BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session)!;
                observation = ScriptObservationJson.Text(scripts.Observation(input.Teams[0].Id));
            }
            finally { session.CloseAsync().GetAwaiter().GetResult(); }
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            using var engine = new V8ScriptEngine();
            engineTicks = Stopwatch.GetTimestamp() - start;
            engineBytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            engine.Execute("globalThis.sink=(s,m,q,b)=>globalThis.result=[s,m,q,b];");
            bytes = GC.GetAllocatedBytesForCurrentThread();
            start = Stopwatch.GetTimestamp();
            using var entry = (ScriptObject)engine.Evaluate(
                "((parse,sink)=>(s,m,q,b)=>sink(parse(s),m,q,b))(JSON.parse,sink)");
            functionTicks = Stopwatch.GetTimestamp() - start;
            functionBytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            for (var pair = -10; pair < 20; pair++)
                foreach (var prepared in new[] { false, true })
                {
                    bytes = GC.GetAllocatedBytesForCurrentThread();
                    start = Stopwatch.GetTimestamp();
                    string? source = null;
                    object[]? arguments = null;
                    if (prepared) arguments = [observation, memory, 100.0, 37.5];
                    else source = FormattableString.Invariant(
                        $"sink({observation},{Quote(memory)},100,37.5);");
                    var ready = Stopwatch.GetTimestamp();
                    var readyBytes = GC.GetAllocatedBytesForCurrentThread();
                    if (prepared) entry.Invoke(false, arguments!);
                    else engine.Execute(source!);
                    var end = Stopwatch.GetTimestamp();
                    var endBytes = GC.GetAllocatedBytesForCurrentThread();
                    var serialized = (string)engine.Evaluate("JSON.stringify(result)");
                    expected ??= serialized;
                    var equal = serialized == expected;
                    if (!equal) failures.Add($"pair={pair} prepared={prepared}: complete sink output mismatch");
                    samples.Add(new { pair, prepared, warmup = pair < 0, start, ready, end,
                        prepareTicks = ready - start, invokeTicks = end - ready, totalTicks = end - start,
                        prepareBytes = readyBytes - bytes, invokeBytes = endBytes - readyBytes,
                        totalBytes = endBytes - bytes, equal, sourceChars = source?.Length ?? 0,
                        outputSha256 = Hash(Encoding.UTF8.GetBytes(serialized)) });
                }
        }
        catch (Exception error) { failures.Add(error.ToString()); }
        JsonSerializer.Serialize(output, new { started, ended = DateTimeOffset.UtcNow, metadata,
            observation, memory, expected, engineTicks, engineBytes, functionTicks, functionBytes, samples, failures },
            new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine($"entry_pilot={path} samples={samples.Count} failures={failures.Count}");
        return failures.Count == 0 && samples.Count == 60 ? 0 : 1;
    }

    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));

    private static string Quote(string value)
    {
        var result = new StringBuilder("\"");
        foreach (var c in value)
            if (c is '"' or '\\') result.Append('\\').Append(c);
            else if (c < 32) result.Append("\\u").Append(((int)c).ToString("x4"));
            else result.Append(c);
        return result.Append('"').ToString();
    }
}
