using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CombatDroneSkillNoTargets;

internal sealed class CombatDroneNoTargetFixture
{
    internal const string Package = "3ed5d78f1f42256eac7274022134992b1329c04e";
    private const string Prefix = "docs/requests/T900/rolling-source-preflight/D-combat-drone-no-target/";
    private const string Run = "run-6beda276907143e2a3b27e7910d0a182/";
    private const string External =
        "D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/worktrees/newfitlab/newfitlab-5/";
    internal StaticDataFixture Files { get; } = new();
    internal JsonObject Request { get; }
    internal List<object> Edits { get; } = [];
    internal byte[] Input => InstanceFixture.Bytes(Request);
    internal AdmittedEveStaticData Data { get; private set; } = null!;
    internal EveFitInstancePlan Plan { get; private set; } = null!;
    internal CombatDroneObservation? Observed { get; private set; }
    internal EveOrdinaryEffectResult? Actual { get; set; }
    internal string Output { get; } = Path.Combine(StaticDataFixture.Root,
        "docs/requests/T182/testing/runtime", Guid.NewGuid().ToString("N"));

    internal CombatDroneNoTargetFixture(int level = 3, int type = 24241)
    {
        Assert.Equal(31, Files.Content.Count);
        foreach (var (path, bytes) in Files.Content)
            Assert.Equal(bytes, ReadQualified("original/files/" + path));
        var name = level == 0 ? "baseline" : "natural-level" + level;
        Request = JsonNode.Parse(ReadQualified("requests/" + name + ".json"))!.AsObject();
        if (type != 24241)
        {
            Request["skills"]!.AsObject().Remove("24241"); Train(type, level, []);
        }
        Assert.Empty(Request["drones"]!.AsArray()); Assert.Empty(Request["fighters"]!.AsArray());
    }

    private void Train(int type, int level, HashSet<int> visited)
    {
        var skills = Request["skills"]!.AsObject(); var key = type.ToString();
        skills[key] = Math.Max(skills[key]?.GetValue<int>() ?? 0, level);
        if (!visited.Add(type)) return;
        var rows = Files.Content.Where(p => Path.GetFileName(p.Key) == "typeDogma.jsonl")
            .SelectMany(p => StaticDataFixture.Lines(p.Value)).Select(l => JsonNode.Parse(l)!.AsObject())
            .Where(r => r["_key"]!.GetValue<int>() == type).ToArray();
        Assert.NotEmpty(rows); Assert.All(rows, row => Assert.True(JsonNode.DeepEquals(rows[0], row)));
        var values = rows[0]["dogmaAttributes"]!.AsArray().ToDictionary(
            a => a!["attributeID"]!.GetValue<int>(), a => a!["value"]!.GetValue<double>());
        foreach (var (required, minimum) in new[] { (182, 277), (183, 278), (184, 279),
            (1285, 1286), (1289, 1287), (1290, 1288) })
            if (values.TryGetValue(required, out var id) && id != 0)
                Train((int)id, (int)values[minimum], visited);
    }

    internal static byte[] ReadQualified(string relative)
    {
        var index = File.ReadAllBytes(Path.Combine(External, Prefix, "ownership-index.json"));
        Assert.Equal("ccc80f6d58ae0cd9f3ea5eaba66640da65a07ac2239aec5773041fa4b6c1e76e",
            StaticDataFixture.Hash(index));
        var path = Prefix + Run + relative;
        var row = Assert.Single(JsonNode.Parse(index)!["files"]!.AsArray(),
            r => r!["path"]!.GetValue<string>() == path)!;
        var bytes = File.ReadAllBytes(Path.Combine(External, path));
        Assert.Equal("100644", row["mode"]!.GetValue<string>());
        Assert.Equal(row["bytes"]!.GetValue<int>(), bytes.Length);
        Assert.Equal(row["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
        Assert.Equal(row["blob"]!.GetValue<string>(), StaticDataFixture.Blob(bytes));
        return bytes;
    }

    internal void Check(Action<CombatDroneNoTargetFixture> assertions)
    {
        try { assertions(this); }
        catch (Exception error)
        {
            SaveFailure(error);
            throw;
        }
    }

    internal void Edit(string table, int id, Action<JsonObject> change)
    {
        var count = 0;
        foreach (var path in Files.Content.Keys.ToArray())
        {
            if (Path.GetFileName(path) != table + ".jsonl") continue;
            var lines = StaticDataFixture.Lines(Files.Content[path]); var touched = false;
            for (var i = 0; i < lines.Count; i++)
            {
                var row = JsonNode.Parse(lines[i])!.AsObject();
                if (row["_key"]!.GetValue<int>() != id) continue;
                var original = lines[i]; change(row); lines[i] = row.ToJsonString(); touched = true; count++;
                Edits.Add(new { Path = path, Line = i + 1, Before = original, After = lines[i] });
            }
            if (touched) Files.Content[path] = Encoding.UTF8.GetBytes(string.Join("\n", lines) + "\n");
        }
        Assert.True(count > 0, "Control row absent: " + table + "/" + id);
    }

    internal void Admit()
    {
        Files.Seal(); Data = Files.Admit();
        var result = EveFitInstanceAdmission.Compile(Input, Data);
        Assert.Null(result.Error); Plan = Assert.IsType<EveFitInstancePlan>(result.Plan);
    }

    internal CombatDroneObservation Observe()
    {
        var store = Store(); var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(Input));
        Assert.Equal("6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f",
            StaticDataFixture.Hash(File.ReadAllBytes(typeof(EveFitting).Assembly.Location)));
        Assert.Equal("e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852",
            StaticDataFixture.Hash(File.ReadAllBytes(Path.ChangeExtension(typeof(EveFitting).Assembly.Location,
                ".pdb"))));
        Assert.Equal("236ba53c-e223-43af-a570-0e34656a7f03",
            typeof(EveFitting).Assembly.ManifestModule.ModuleVersionId.ToString());
        var analysis = new EveFitting(store, useAnalysisCache: false).Analyze(request);
        EveCompiledFit compiled;
        try { compiled = new EveFitting(store, useAnalysisCache: false).Compile(request); }
        catch (EngineException error)
        {
            Assert.Equal("EVE_COMPILE_COVERAGE", error.Code);
            Assert.Equal("Only admitted, resource-valid fixed fitting graphs can be compiled.", error.Message);
            Assert.Null(error.Details); Assert.Null(error.Issues);
            return Observed = new(analysis, null, null, error, EveDogmaAttributes.Load(store));
        }
        Assert.Equal(Json(analysis), Json(compiled.Analysis));
        var snapshot = compiled.ExportGraph(); var direct = compiled.EvaluateBase();
        var exported = snapshot.EvaluateBase(snapshot.Source);
        Assert.Equal(Json(direct), Json(exported));
        return Observed = new(analysis, snapshot, direct, null, EveDogmaAttributes.Load(store));
    }

    private SdeStore Store()
    {
        var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
        foreach (var (path, bytes) in Files.Content)
        {
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            if (!tables.TryGetValue(table, out var rows)) tables.Add(table, rows = []);
            foreach (var line in StaticDataFixture.Lines(bytes))
            {
                var row = JsonNode.Parse(line)!; var id = row["_key"]!.GetValue<int>();
                if (rows.TryGetValue(id, out var old)) Assert.True(JsonNode.DeepEquals(JsonNode.Parse(old), row));
                else rows.Add(id, line);
            }
        }
        Directory.CreateDirectory(Output); var archive = Path.Combine(Output, "source.zip");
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
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/t182-independent-fixture",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length),
            Sha256Provenance = "Test-only union of qualified original31 with explicit recorded controls."
        };
        var directory = Path.Combine(Output, "store"); SdeCompiler.Import(archive, source, directory);
        return new(directory);
    }

    private void SaveFailure(Exception error)
    {
        Directory.CreateDirectory(Output);
        foreach (var (path, bytes) in Files.Content)
        {
            var destination = Path.Combine(Output, "input", path);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!); File.WriteAllBytes(destination, bytes);
        }
        File.WriteAllBytes(Path.Combine(Output, "request.json"), Input);
        File.WriteAllBytes(Path.Combine(Output, "manifest.json"), Files.ManifestBytes);
        File.WriteAllText(Path.Combine(Output, "failure.txt"), error.ToString());
        File.WriteAllText(Path.Combine(Output, "public.json"), Json(new
        {
            Observed?.Analysis, Observed?.Snapshot, Observed?.BaseTraces,
            Failure = Observed?.Failure is { } failure
                ? new { failure.Code, failure.Message, failure.Details, failure.Issues } : null
        }));
        File.WriteAllText(Path.Combine(Output, "controls.json"), Json(Edits));
        if (Actual is { } actual)
            File.WriteAllText(Path.Combine(Output, "application.json"), Json(new
            {
                actual.Error, actual.Coverage, actual.SkillDiagnostics, actual.StateDiagnostics,
                actual.SemanticBindings, HasPlan = actual.Plan is not null
            }));
    }

    internal static string Json(object? value) => JsonSerializer.Serialize(value, new JsonSerializerOptions
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() }
    });

    internal static string QualifiedJson(object value) => JsonSerializer.Serialize(value,
        new JsonSerializerOptions { Converters = { new FrozenDoubleBits() } });

    private sealed class FrozenDoubleBits : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            => writer.WriteStringValue(BitConverter.DoubleToInt64Bits(value).ToString("x16",
                System.Globalization.CultureInfo.InvariantCulture));
    }
}

internal sealed record CombatDroneObservation(EveFitAnalysis Analysis, EveFittingGraphSnapshot? Snapshot,
    IReadOnlyDictionary<string, DogmaTrace>? BaseTraces, EngineException? Failure,
    IReadOnlyDictionary<int, DogmaAttribute> Definitions);
