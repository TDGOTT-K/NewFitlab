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

namespace NEngine.Integration.Tests.NativeFitting.Exploration;

internal sealed class ExplorationFixture
{
    internal const string FullStorePath =
        "D:/AI/GPT6/N号引擎-维护-0.201-r45/artifacts/sde-mutation-index-002";
    private static readonly Lazy<SdeStore> FrozenStore = new(() => new(FullStorePath));
    private readonly Dictionary<(string Table, int Id), List<JsonNode>> known = [];
    internal StaticDataFixture Files { get; } = new();
    internal JsonObject Request { get; }
    internal List<object> Edits { get; } = [];
    internal byte[] Input => InstanceFixture.Bytes(Request);
    internal AdmittedEveStaticData Data { get; private set; } = null!;
    internal EveFitInstancePlan Plan { get; private set; } = null!;
    internal ExplorationObservation? Observed { get; private set; }
    internal EveOrdinaryEffectResult? Actual { get; set; }
    internal string Output { get; } = Path.Combine(StaticDataFixture.Root,
        "docs/requests/T195/testing/runtime", Guid.NewGuid().ToString("N"));

    internal int Type { get; }
    internal int Effect => Type == 25861 ? 2757 : 1738;
    internal int Skill => Type == 25861 ? 25863 : Type == 22175 ? 21718 : 13278;

    internal ExplorationFixture(int type = 22175, bool active = true, bool hot = false, int? ship = null,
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
        Request["shipTypeId"] = ship ?? 587;
        Request["items"] = new JsonArray(new JsonObject
        {
            ["id"] = "exploration", ["typeId"] = type, ["slotIndex"] = 0,
            ["online"] = online, ["active"] = active, ["overheated"] = hot
        });
        Supplement(Request["shipTypeId"]!.GetValue<int>(), true, []);
        Supplement(type, true, []);
        foreach (var skill in Request["skills"]!.AsObject().Select(p => int.Parse(p.Key)).ToArray())
            Supplement(skill, false, []);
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

    internal void LoadCharge(int type)
    {
        Request["items"]![0]!["chargeTypeId"] = type;
        Supplement(type, false, []);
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
        foreach (var (attribute, minimum) in new[] { (182, 277), (183, 278), (184, 279),
            (1285, 1286), (1289, 1287), (1290, 1288) })
            if (values.TryGetValue(attribute, out var id) && id != 0)
            {
                var key = ((int)id).ToString(); var skills = Request["skills"]!.AsObject();
                if (train) skills[key] = Math.Max(skills[key]?.GetValue<int>() ?? 0, (int)values[minimum]);
                Supplement((int)id, train, visited);
            }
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

    internal void Check(Action<ExplorationFixture> assertions)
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

    internal ExplorationObservation Observe()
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
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/t195-independent-fixture",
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
        {
            var options = FailureOptions();
            using var file = File.Create(Path.Combine(Output, "application.json"));
            JsonSerializer.Serialize(file, actual, options);
        }
    }

    private JsonSerializerOptions FailureOptions()
    {
        // Complete ordered records once; every typed/source occurrence uses an exact identity link.
        var options = new JsonSerializerOptions
        {
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            Converters = { new JsonStringEnumConverter() }
        };
        if (Data is null) return options;
        Assert.Same(Data, Plan.Data);
        var records = Encoding.UTF8.GetBytes(Json(Data.Records));
        File.WriteAllBytes(Path.Combine(Output, "records.json"), records);
        var archiveSha = StaticDataFixture.Hash(records);
        options.Converters.Add(new FailureRecordLinks(Data.Records, archiveSha));
        using (var file = File.Create(Path.Combine(Output, "admitted-data.json")))
            JsonSerializer.Serialize(file, Data, options);
        var dataHash = StaticDataFixture.Hash(File.ReadAllBytes(Path.Combine(Output, "admitted-data.json")));
        File.WriteAllText(Path.Combine(Output, "admitted-data-identity.json"), Json(new
        {
            Data.Binding, Data.SubsetSha256, Data.SourceManifestSha256,
            Path = "admitted-data.json", Sha256 = dataHash,
            RecordsPath = "records.json", RecordsSha256 = archiveSha, Count = Data.Records.Count
        }));
        options = new(options);
        options.Converters.Add(new FailureObjectLink<AdmittedEveStaticData>(Data, "admitted-data.json", dataHash));
        using (var file = File.Create(Path.Combine(Output, "instance-plan.json")))
            JsonSerializer.Serialize(file, Plan, options);
        var planHash = StaticDataFixture.Hash(File.ReadAllBytes(Path.Combine(Output, "instance-plan.json")));
        options = new(options);
        options.Converters.Add(new FailureObjectLink<EveFitInstancePlan>(Plan, "instance-plan.json", planHash));
        return options;
    }

    private sealed class FailureObjectLink<T>(T expected, string path, string hash) : JsonConverter<T> where T : class
    {
        public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            Assert.Same(expected, value);
            writer.WriteStartObject(); writer.WriteString("Path", path); writer.WriteString("Sha256", hash);
            writer.WriteEndObject();
        }
    }

    private sealed class FailureRecordLinks : JsonConverter<EveStaticRecord>
    {
        private readonly Dictionary<(EveStaticTable, int), (EveStaticRecord Record, int Index, string Sha)> entries;
        private readonly string archiveSha;
        internal FailureRecordLinks(IReadOnlyList<EveStaticRecord> records, string archiveSha)
        {
            this.archiveSha = archiveSha;
            entries = records.Select((record, index) => (record, index)).ToDictionary(
                p => (p.record.Table, p.record.Id), p => (p.record, p.index,
                    StaticDataFixture.Hash(Encoding.UTF8.GetBytes(Json(p.record)))));
            Assert.Equal(records.Count, entries.Count);
        }
        public override EveStaticRecord Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, EveStaticRecord value, JsonSerializerOptions options)
        {
            var entry = entries[(value.Table, value.Id)];
            Assert.Same(entry.Record, value);
            Assert.Equal(entry.Sha, StaticDataFixture.Hash(Encoding.UTF8.GetBytes(Json(value))));
            writer.WriteStartObject(); writer.WriteNumber("Table", (int)value.Table);
            writer.WriteNumber("Id", value.Id); writer.WriteNumber("Index", entry.Index);
            writer.WriteString("Path", "records.json"); writer.WriteString("Pointer", "/" + entry.Index);
            writer.WriteString("ArchiveSha256", archiveSha); writer.WriteString("Sha256", entry.Sha);
            writer.WriteEndObject();
        }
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

internal sealed record ExplorationObservation(EveFitAnalysis Analysis, EveFittingGraphSnapshot? Snapshot,
    IReadOnlyDictionary<string, DogmaTrace>? BaseTraces, EngineException? Failure,
    IReadOnlyDictionary<int, DogmaAttribute> Definitions);
