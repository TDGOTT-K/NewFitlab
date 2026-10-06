using System.Collections.Concurrent;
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

namespace NEngine.Integration.Tests.NativeFitting.BurstJammers;

internal sealed class BurstJammerFixture
{
    internal const string FullStorePath =
        "D:/AI/GPT6/N号引擎-维护-0.201-r45/artifacts/sde-mutation-index-002";
    private static readonly Lazy<SdeStore> FrozenStore = new(() => new(FullStorePath));
    private static readonly ConcurrentDictionary<string, Lazy<(SdeStore Store, string Path)>> Controlled = new();
    private readonly Dictionary<(string Table, int Id), List<JsonNode>> known = [];
    internal StaticDataFixture Files { get; } = new();
    internal JsonObject Request { get; }
    internal List<object> Edits { get; } = [];
    internal byte[] Input => InstanceFixture.Bytes(Request);
    internal AdmittedEveStaticData Data { get; private set; } = null!;
    internal EveFitInstancePlan Plan { get; private set; } = null!;
    internal BurstJammerObservation? Observed { get; private set; }
    internal EveOrdinaryEffectResult? Actual { get; set; }
    internal object? HostActual { get; set; }
    internal EveFitInstancePlan? HostInstancePlan { get; set; }
    internal string Output { get; } = Path.Combine(StaticDataFixture.Root,
        "docs/requests/T196/testing/runtime", Guid.NewGuid().ToString("N"));

    internal int Type { get; }
    internal int Effect => 6714;
    internal int Skill => 3427;

    internal BurstJammerFixture(int type = 580, bool active = true, bool hot = false, int? ship = null,
        bool online = true)
    {
        Type = type;
        var manifest = JsonNode.Parse(File.ReadAllBytes(Path.Combine(FullStorePath, "manifest.json")))!;
        Assert.Equal(StaticDataFixture.Archive, manifest["source"]!["sha256"]!.GetValue<string>());
        Assert.Equal(3503375, manifest["source"]!["buildNumber"]!.GetValue<int>());
        foreach (var (path, bytes) in Files.Content)
        {
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            foreach (var line in StaticDataFixture.Lines(bytes))
            {
                var node = JsonNode.Parse(line)!; var key = (table, node["_key"]!.GetValue<int>());
                if (!known.TryGetValue(key, out var occurrences)) known.Add(key, occurrences = []);
                occurrences.Add(node);
            }
        }
        CompleteDefinitions("dogmaAttributes"); CompleteDefinitions("dogmaUnits");
        Request = JsonNode.Parse(File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json")))!.AsObject();
        Request["shipTypeId"] = ship ?? 638;
        Request["items"] = new JsonArray(new JsonObject
        {
            ["id"] = "burst", ["typeId"] = type, ["slotIndex"] = 0,
            ["online"] = online, ["active"] = active, ["overheated"] = hot
        });
        Request["id"] = "burst-jammer"; Request["omittedSkills"] = "untrained";
        Request["skills"] = new JsonObject { ["3427"] = 5, ["28164"] = 5 };
        Supplement(Request["shipTypeId"]!.GetValue<int>(), true, []);
        Supplement(type, true, []);
        foreach (var skill in Request["skills"]!.AsObject().Select(p => int.Parse(p.Key)).ToArray())
            Supplement(skill, true, []);
        Assert.Empty(Request["drones"]!.AsArray()); Assert.Empty(Request["fighters"]!.AsArray());
    }

    private void CompleteDefinitions(string table)
    {
        var extra = new StringBuilder();
        foreach (var row in FrozenStore.Value.Records(table))
        {
            var node = JsonNode.Parse(row.GetRawText())!; var key = (table, row.GetProperty("_key").GetInt32());
            if (known.TryGetValue(key, out var existing))
                Assert.All(existing, old => Assert.True(JsonNode.DeepEquals(old, node)));
            else { extra.Append(row.GetRawText()).Append('\n'); known.Add(key, [node]); }
        }
        var path = StaticDataFixture.MainPath(table);
        Files.Content[path] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Files.Content[path]) + extra);
    }

    private void Supplement(int type, bool train, HashSet<int> visited)
    {
        if (!visited.Add(type)) return;
        var store = FrozenStore.Value;
        var dogma = store.Read("typeDogma", type); var record = store.Read("types", type);
        Add("types", record); Add("typeDogma", dogma);
        var group = store.Read("groups", record.GetProperty("groupID").GetInt32()); Add("groups", group);
        Add("categories", store.Read("categories", group.GetProperty("categoryID").GetInt32()));
        foreach (var effect in dogma.GetProperty("dogmaEffects").EnumerateArray())
            Add("dogmaEffects", store.Read("dogmaEffects", effect.GetProperty("effectID").GetInt32()));
        var values = dogma.GetProperty("dogmaAttributes").EnumerateArray().ToDictionary(
            a => a.GetProperty("attributeID").GetInt32(), a => a.GetProperty("value").GetDouble());
        // Frozen DroneCarrierTests.Train starts at supplied skills as well as hull/module, training to5.
        foreach (var attribute in new[] { 182, 183, 184, 1285, 1289, 1290 })
            if (values.TryGetValue(attribute, out var id) && id != 0)
            {
                var key = ((int)id).ToString(); var skills = Request["skills"]!.AsObject();
                if (train) skills[key] = 5;
                Supplement((int)id, train, visited);
            }
    }

    internal void SkillLevel(int type, int level)
    {
        Request["skills"]![type.ToString()] = level; Supplement(type, true, []);
    }

    private void Add(string table, JsonElement row)
    {
        var id = row.GetProperty("_key").GetInt32();
        var node = JsonNode.Parse(row.GetRawText())!;
        if (known.TryGetValue((table, id), out var matching))
        {
            Assert.All(matching, old => Assert.True(JsonNode.DeepEquals(old, node)));
            return;
        }
        known.Add((table, id), [node]);
        var path = StaticDataFixture.MainPath(table);
        Files.Content[path] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Files.Content[path])
            + row.GetRawText() + "\n");
    }

    internal void Check(Action<BurstJammerFixture> assertions)
    {
        try { assertions(this); }
        catch (Exception error)
        {
            try { SaveFailure(error); }
            catch (Exception captureError)
            {
                Console.Error.WriteLine("Capture failed; original test exception is rethrown: " + captureError);
                try { BurstJammerRecording.Text(Output, "capture-error.txt", captureError.ToString()); }
                catch (Exception writeError) { Console.Error.WriteLine("Capture text incomplete: " + writeError); }
            }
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
        Assert.Equal(Plan.Instances.Where(i => i.TypeId != 0).Select(i => i.Id),
            Plan.DeclaredStates.Select(s => s.InstanceId));
        foreach (var skill in Plan.Instances.Where(i => i.CategoryId == 16))
        {
            var requested = Request["skills"]![skill.TypeId.ToString()];
            var expected = requested?.GetValue<int>() ?? 0;
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected),
                BitConverter.DoubleToInt64Bits(skill.Attributes[280].Value));
            Assert.Equal(requested is null ? "omitted_skill_policy_untrained" : "pilot_skill_level",
                skill.Attributes[280].Origin);
            Assert.Same(skill.TypeSource, skill.Attributes[280].Source);
            var state = Assert.Single(Plan.DeclaredStates, s => s.InstanceId == skill.Id);
            Assert.False(state.Active); Assert.Null(state.SlotIndex);
        }
        var burst = Assert.Single(Plan.DeclaredStates, s => s.InstanceId == "module.burst");
        Assert.Equal(Request["items"]![0]!["active"]!.GetValue<bool>(), burst.Active);
        Assert.Equal(Request["items"]![0]!["slotIndex"]!.GetValue<int>(), burst.SlotIndex);
    }

    internal BurstJammerObservation Observe()
    {
        var store = Edits.Count == 0 ? FrozenStore.Value : Store();
        var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(Input));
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

    internal SdeStore Store()
    {
        var content = Files.Content.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new { Path = p.Key, Sha256 = StaticDataFixture.Hash(p.Value) }).ToArray();
        var key = StaticDataFixture.Hash(Encoding.UTF8.GetBytes(Json(content)));
        var candidate = new Lazy<(SdeStore Store, string Path)>(() => (CreateStore(), Path.Combine(Output, "store")));
        var shared = Controlled.GetOrAdd(key, candidate); var actual = shared.Value;
        BurstJammerRecording.Bytes(Output, "reference-store-use.json", Encoding.UTF8.GetBytes(Json(new
            { Key = key, CacheHit = !ReferenceEquals(candidate, shared), actual.Path, Files = content })));
        return actual.Store;
    }

    private SdeStore CreateStore()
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
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/t196-independent-fixture",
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
        BurstJammerRecording.Text(Output, "failure.txt", error.ToString());
        foreach (var (path, bytes) in Files.Content)
            BurstJammerRecording.Bytes(Output, "input/" + path, bytes);
        BurstJammerRecording.Bytes(Output, "request.json", Input);
        BurstJammerRecording.Bytes(Output, "manifest.json", Files.ManifestBytes);
        BurstJammerRecording.Bytes(Output, "public.json", Encoding.UTF8.GetBytes(QualifiedJson(new
        {
            Observed?.Analysis, Observed?.Snapshot, Observed?.BaseTraces,
            Failure = Observed?.Failure is { } failure
                ? new { failure.Code, failure.Message, failure.Details, failure.Issues } : null
        })));
        BurstJammerRecording.Bytes(Output, "controls.json", Encoding.UTF8.GetBytes(Json(Edits)));
        BurstJammerRecording.Save(this);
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

internal sealed record BurstJammerObservation(EveFitAnalysis Analysis, EveFittingGraphSnapshot? Snapshot,
    IReadOnlyDictionary<string, DogmaTrace>? BaseTraces, EngineException? Failure,
    IReadOnlyDictionary<int, DogmaAttribute> Definitions);
