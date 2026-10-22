using System.Diagnostics;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NEngine.Data;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;

/// <summary>Opt-in Text-to-Text comparison; never called by the scenario benchmark or its gates.</summary>
internal static class ObservationEncoderBench
{
    internal const int WarmupPairs = 10;
    internal const int SamplePairs = 30;
    private const string Baseline = "2dca72f5b5f1178ab14d9174bedd1218e9cc4657";
    private const string Direct = "e35066d6d6ba2fcbd28b97b2a4f3f61c97d5631c";

    internal static int Run(string inputPath, string outputPath)
    {
        // A retained result must never be overwritten by an accidental repeat invocation.
        using var output = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write);
        var started = DateTimeOffset.UtcNow;
        var samples = new List<Sample>();
        var failures = new List<string>();
        var inputs = new List<InputIdentity>();
        var summaries = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        var revision = Revision();
        var fixture = File.ReadAllBytes(inputPath);
        using var sdk = JsonDocument.Parse(File.ReadAllBytes("global.json"));
        var metadata = new
        {
            revision, historicalBaseline = Baseline, historicalDirect = Direct,
            hostAssembly = typeof(ReplayJson).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                !.InformationalVersion,
            hostAssemblySha256 = Hash(File.ReadAllBytes(typeof(ReplayJson).Assembly.Location)),
            inputPath, inputSha256 = Hash(fixture),
            pinnedSdk = sdk.RootElement.GetProperty("sdk").GetProperty("version").GetString(),
            sourceLockSha256 = Hash(File.ReadAllBytes("data/source-lock.json")),
            machine = Environment.MachineName, os = RuntimeInformation.OSDescription,
            architecture = RuntimeInformation.ProcessArchitecture.ToString(),
            runtime = RuntimeInformation.FrameworkDescription, cpus = Environment.ProcessorCount,
            stopwatchFrequency = Stopwatch.Frequency, serverGc = GCSettings.IsServerGC,
            gcLatencyMode = GCSettings.LatencyMode.ToString(),
            environment = Settings(),
            warmupPairsPerOwner = WarmupPairs, samplePairsPerOwner = SamplePairs,
            owners = new[] { "red", "blue" }, order = "all warmups red then blue; samples red then blue, old then new",
            dispatch = "same Func<ScriptSnapshot,string>.Invoke; no reflection; explicitly typed old generic",
            elapsedWindow = "GetTimestamp before delegate invocation through string return or exception",
            allocationWindow = "current-thread allocation before first timestamp through after final timestamp",
            excluded = "input/open/Observe/close, delegate binding, parity/UTF8/hash, records, I/O and summaries",
            scope = "encoder-only; no Step/Run/Publish schedule, forced GC, extra threads or percentage gate",
        };
        try
        {
            var input = JsonSerializer.Deserialize<ScenarioInput>(fixture, FitEvalContract.Json)!;
            var data = StaticData.LoadDefault(Directory.GetCurrentDirectory());
            var snapshots = Snapshots(data, input);
            // Both delegates have identical statically typed argument and complete string-return boundaries.
            Func<ScriptSnapshot, string> old = ReplayJson.Text<ScriptSnapshot>;
            Func<ScriptSnapshot, string> direct = ScriptObservationJson.Text;
            var expected = new string[snapshots.Length];
            for (var owner = 0; owner < snapshots.Length; owner++)
            {
                for (var warmup = 0; warmup < WarmupPairs; warmup++)
                {
                    var canonical = old(snapshots[owner]);
                    var changed = direct(snapshots[owner]);
                    if (!Encoding.UTF8.GetBytes(canonical).AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(changed)))
                        failures.Add($"warmup owner={snapshots[owner].Owner} pair={warmup}: UTF8 mismatch");
                    expected[owner] = canonical;
                }
                inputs.Add(new(snapshots[owner].Owner, data.Build, Hash(Encoding.UTF8.GetBytes(expected[owner])),
                    expected[owner]));
            }
            for (var owner = 0; owner < snapshots.Length; owner++)
            {
                for (var pair = 0; pair < SamplePairs; pair++)
                {
                    Capture(old, "ReplayJson.Text<ScriptSnapshot>", snapshots[owner], pair, expected[owner], samples);
                    Capture(direct, "ScriptObservationJson.Text", snapshots[owner], pair, expected[owner], samples);
                }
            }
            foreach (var group in samples.GroupBy(s => (s.Owner, s.Encoder)))
            {
                var label = group.Key.Owner + "/" + group.Key.Encoder;
                ScenarioTickSummary.Write(summaries, label, "encoder", group.Select(s => s.ElapsedTicks).ToList(),
                    "ticks", "0");
                ScenarioTickSummary.Write(summaries, label, "encoder", group.Select(s => s.AllocatedBytes).ToList(),
                    "bytes", "0");
            }
        }
        catch (Exception error)
        {
            // Preserve setup/warmup failures too; never retry the comparison or fabricate missing samples.
            failures.Add(error.ToString());
        }
        var passed = failures.Count == 0 && samples.Count == 2 * 2 * SamplePairs
            && samples.All(s => s.Equal && s.Error is null);
        var artifact = new { schema = "observation-encoder-comparison-v1", startedUtc = started,
            endedUtc = DateTimeOffset.UtcNow, metadata, inputs, samples, failures,
            summaries = summaries.ToString(), passed };
        JsonSerializer.Serialize(output, artifact, new JsonSerializerOptions { WriteIndented = true });
        output.Flush();
        Console.WriteLine(summaries.ToString());
        Console.WriteLine($"encoder_comparison_pass={passed} samples={samples.Count} artifact={outputPath}");
        return passed ? 0 : 1;
    }

    private static ScriptSnapshot[] Snapshots(StaticData data, ScenarioInput input)
    {
        var session = CombatReplaySession.Open(data, input);
        try
        {
            // Observe returns the already published immutable ScriptSnapshot; no substitute DTO or serializer.
            return new[] { "red", "blue" }.Select(owner =>
            {
                var observed = session.Observe(owner);
                return (ScriptSnapshot)observed.GetType().GetProperty("observation")!.GetValue(observed)!;
            }).ToArray();
        }
        finally { session.CloseAsync().GetAwaiter().GetResult(); }
    }

    private static void Capture(Func<ScriptSnapshot, string> encode, string name, ScriptSnapshot snapshot,
        int pair, string expected, List<Sample> samples)
    {
        string? text = null;
        Exception? failure = null;
        var before = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        try { text = encode(snapshot); }
        catch (Exception error) { failure = error; }
        var end = Stopwatch.GetTimestamp();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        // Encoding/checking/retaining outputs and constructing sample records are outside both windows.
        var bytes = text is null ? [] : Encoding.UTF8.GetBytes(text);
        var equal = text is not null && bytes.AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(expected));
        samples.Add(new(samples.Count, snapshot.Owner, pair, name, start, end - start, allocated,
            bytes.Length, Hash(bytes), equal, failure?.ToString()));
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static string Revision()
    {
        using var git = Process.Start(new ProcessStartInfo("git", "rev-parse HEAD")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        var result = git.StandardOutput.ReadToEnd().Trim();
        git.WaitForExit();
        if (git.ExitCode != 0) throw new InvalidOperationException("Cannot identify measured revision.");
        return result;
    }

    private static Dictionary<string, string?> Settings() => new[]
    {
        "PROCESSOR_IDENTIFIER", "DOTNET_ROOT", "DOTNET_TieredCompilation", "DOTNET_gcServer",
        "DOTNET_gcConcurrent", "COMPlus_TieredCompilation", "COMPlus_gcServer", "COMPlus_gcConcurrent",
        "NENGINE_BENCHMARK_DIAGNOSTICS", "NENGINE_DIAGNOSTICS_DIR", "NENGINE_STATIC",
    }.ToDictionary(name => name, Environment.GetEnvironmentVariable, StringComparer.Ordinal);

    private sealed record InputIdentity(string Owner, int SdeBuild, string OutputSha256, string CanonicalText);
    private sealed record Sample(int Sequence, string Owner, int Pair, string Encoder, long StartedAt,
        long ElapsedTicks, long AllocatedBytes, int Utf8Bytes, string OutputSha256, bool Equal, string? Error);
}
