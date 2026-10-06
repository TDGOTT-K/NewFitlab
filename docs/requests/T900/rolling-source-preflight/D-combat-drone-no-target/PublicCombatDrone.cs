using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

internal static class PublicCombatDrone
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, Converters = { new BitsConverter() }
    };

    public static int Main(string[] args)
    {
        var root = Path.GetFullPath(args[0]);
        var loads = new List<object>();
        AppDomain.CurrentDomain.AssemblyLoad += (_, e) => loads.Add(Identity(e.LoadedAssembly));
        try
        {
            Write(root, "runtime-before.json", Runtime());
            var store = Store(root);
            var observations = new List<object>();
            var success = true;
            foreach (var id in new[] { "baseline", "natural-level1", "natural-level3", "natural-level5" })
            {
                var input = File.ReadAllBytes(Path.Combine(root, "requests", id + ".json"));
                var directory = Path.Combine(root, "observations", id);
                Directory.CreateDirectory(directory);
                EveFitAnalysis? analysis = null;
                EveCompiledFit? compiled = null;
                Exception? analyzeFailure = null;
                Exception? compileFailure = null;
                // Separate unmodified public calls; no new-engine Plan, Capture or synthesized graph.
                try
                {
                    var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input));
                    analysis = new EveFitting(store, useAnalysisCache: false).Analyze(request);
                }
                catch (Exception error) { analyzeFailure = error; }
                try
                {
                    var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input));
                    compiled = new EveFitting(store, useAnalysisCache: false).Compile(request);
                }
                catch (Exception error) { compileFailure = error; }
                Write(directory, "analysis.json", analysis);
                Write(directory, "compile-analysis.json", compiled?.Analysis);
                Write(directory, "failures.json", new
                {
                    Analyze = Failure(analyzeFailure), Compile = Failure(compileFailure)
                });
                EveFittingGraphSnapshot? snapshot = null;
                IReadOnlyDictionary<string, DogmaTrace>? traces = null;
                IReadOnlyDictionary<string, DogmaTrace>? exported = null;
                DogmaModifier[] edges = [];
                Exception? exportFailure = null;
                try
                {
                    if (compiled is not null)
                    {
                        snapshot = compiled.ExportGraph();
                        traces = compiled.EvaluateBase();
                        exported = snapshot.EvaluateBase(snapshot.Source);
                        edges = snapshot.Graph.Modifiers.Where(e => e.EffectId == 1730).ToArray();
                    }
                }
                catch (Exception error) { exportFailure = error; }
                Write(directory, "snapshot.json", snapshot);
                Write(directory, "base-traces.json", traces);
                Write(directory, "exported-base-traces.json", exported);
                Write(directory, "1730-edges.json", edges);
                Write(directory, "export-failure.json", Failure(exportFailure));
                var coverage = analysis?.Coverage.Where(c => c.EffectId == 1730).ToArray();
                Write(directory, "1730-coverage.json", coverage);
                var source = snapshot?.Graph.Items.SingleOrDefault(i => i.Id == "skill.24241");
                var sourceTraces = traces?.Where(t => t.Key.StartsWith("skill.24241/", StringComparison.Ordinal))
                    .ToDictionary(t => t.Key, t => t.Value);
                Write(directory, "292-scaling-observation.json", new
                {
                    source, sourceTraces,
                    levelEdges = snapshot?.Graph.Modifiers.Where(m => m.EffectId == 146).ToArray(),
                    label = "ACTUAL FINAL GRAPH AND PUBLIC TRACES; NO CALCULATED EXPECTATION"
                });
                var rootBits = snapshot?.EvaluationKeys.Select(key => new
                {
                    key, compiled = Bits(traces![key].Value), exported = Bits(exported![key].Value)
                }).ToArray();
                Write(directory, "all-root-bits.json", rootBits);
                var fullTracesAgree = traces is not null && exported is not null
                    && JsonSerializer.Serialize(traces, Options) == JsonSerializer.Serialize(exported, Options);
                var noTargets = id == "baseline" ? coverage?.Length == 0
                    : coverage is { Length: 1 } && coverage[0].Status == "resolved_no_targets"
                        && coverage[0].MatchedTargets == 0;
                var observed = analyzeFailure is null && compileFailure is null && exportFailure is null
                    && compiled is not null && analysis is { StaticCoverageComplete: true }
                    && analysis.Errors.Count == 0 && edges.Length == 0 && noTargets && fullTracesAgree;
                success &= observed;
                observations.Add(new
                {
                    id, inputSha256 = Hash(input), publicAnalyzeExecuted = true, publicCompileExecuted = true,
                    analyzeFailure = Failure(analyzeFailure), compileFailure = Failure(compileFailure),
                    exportFailure = Failure(exportFailure), compiledPresent = compiled is not null,
                    actual1730Edges = edges.Length, actual1730Coverage = coverage,
                    rootCount = snapshot?.EvaluationKeys.Count, fullTracesAgree, observedBoundary = observed
                });
                // A genuine natural failure is evidence; stop without larger or altered fallback.
                if (compileFailure is not null || !observed) break;
            }
            Write(root, "observations.json", observations);
            Write(root, "store-manifest.json", store.Manifest);
            Write(root, "runtime-after.json", Runtime());
            Write(root, "assembly-loads.json", loads);
            Console.WriteLine(JsonSerializer.Serialize(new { actualNaturalBoundariesObserved = success }, Options));
            return success ? 0 : 1;
        }
        catch (Exception error)
        {
            Write(root, "harness-failure.json", Failure(error));
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static SdeStore Store(string root)
    {
        var manifest = JsonNode.Parse(File.ReadAllBytes(Path.Combine(root, "derived-source-manifest.json")))!;
        var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
        foreach (var file in manifest["files"]!.AsArray())
        {
            var name = file!["path"]!.GetValue<string>();
            if (!name.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var raw = File.ReadAllBytes(Path.Combine(root, name));
            if (Hash(raw) != file["sha256"]!.GetValue<string>()) throw new Exception("Original source mismatch.");
            var table = Path.GetFileNameWithoutExtension(name);
            if (table == "attributes") table = "dogmaAttributes";
            if (!tables.TryGetValue(table, out var rows)) tables.Add(table, rows = []);
            foreach (var line in Encoding.UTF8.GetString(raw).Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var row = JsonNode.Parse(line)!;
                var id = row["_key"]!.GetValue<int>();
                if (rows.TryGetValue(id, out var previous))
                {
                    if (!JsonNode.DeepEquals(JsonNode.Parse(previous), row))
                        throw new Exception("Conflicting original occurrences: " + table + "/" + id);
                }
                else rows.Add(id, line);
            }
        }
        var archive = Path.Combine(root, "original-record-union.zip");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            foreach (var (table, rows) in tables)
            {
                var entry = zip.CreateEntry(table + ".jsonl");
                entry.LastWriteTime = new DateTimeOffset(2026, 9, 10, 11, 9, 4, TimeSpan.Zero);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                foreach (var line in rows.Values) writer.WriteLine(line);
            }
        using var read = ZipFile.OpenRead(archive);
        var source = new SdeSourceLock
        {
            Dataset = "eve-online-sde", BuildNumber = 3503375, ReleaseDate = "2026-09-10T11:09:04Z",
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/rolling-original-record-fixture",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length),
            Sha256Provenance = "Exact unmodified original31 record union, not complete official archive."
        };
        var output = Path.Combine(root, "store");
        SdeCompiler.Import(archive, source, output);
        return new SdeStore(output);
    }

    private static object? Failure(Exception? error)
    {
        if (error is null) return null;
        var engine = error as EngineException;
        return new { Type = error.GetType().FullName, error.Message, Code = engine?.Code,
            Details = engine?.Details, Issues = engine?.Issues, FullException = error.ToString() };
    }

    private static object Runtime() => new
    {
        process = Environment.ProcessPath, argv = Environment.GetCommandLineArgs(),
        runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
        core = Identity(typeof(EveFitting).Assembly),
        assemblies = AppDomain.CurrentDomain.GetAssemblies().Select(Identity).ToArray(),
        nativeModules = System.Diagnostics.Process.GetCurrentProcess().Modules
            .Cast<System.Diagnostics.ProcessModule>().Select(m => FileIdentity(m.FileName)).ToArray()
    };

    private static object Identity(Assembly assembly)
    {
        var path = assembly.Location;
        var pdb = Path.ChangeExtension(path, ".pdb");
        return new { assembly.FullName, path, moduleVersionId = assembly.ManifestModule.ModuleVersionId,
            sha256 = File.Exists(path) ? FileHash(path) : null,
            pdb, pdbSha256 = File.Exists(pdb) ? FileHash(pdb) : null };
    }

    private static object FileIdentity(string path) => new
    {
        path, bytes = new FileInfo(path).Length, sha256 = FileHash(path)
    };

    private static void Write(string root, string name, object? value)
        => File.WriteAllBytes(Path.Combine(root, name), JsonSerializer.SerializeToUtf8Bytes(value, Options));
    private static string FileHash(string path) => Hash(File.ReadAllBytes(path));
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static string Bits(double value) => BitConverter.DoubleToUInt64Bits(value).ToString("x16");

    private sealed class BitsConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            => writer.WriteStringValue(Bits(value));
    }
}
