using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Data;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Propulsion;

internal sealed class PropulsionFixture : IDisposable
{
    private sealed record Import(string Directory, string Archive, string Hash);
    private static readonly ConcurrentDictionary<string, Lazy<Import>> Imports = new();
    internal StaticDataFixture Files { get; }
    internal EveStaticDataResult Admission { get; }
    internal EveFitInstanceResult? Instances { get; }
    internal AdmittedEveStaticData Data => Assert.IsType<AdmittedEveStaticData>(Admission.Data);
    internal EveFitInstancePlan Plan => Assert.IsType<EveFitInstancePlan>(Instances?.Plan);
    internal byte[] Input { get; }
    internal string DirectoryPath { get; }
    private NativeEvidence? nativeEvidence;
    private readonly List<Action> pending = [];
    private bool completed;
    private readonly bool captureSuccess = Environment.GetEnvironmentVariable("NENGINE_CAPTURE_SUCCESS") == "1";

    internal PropulsionFixture(string label, StaticDataFixture files, JsonObject request, bool missile = false)
    {
        DirectoryPath = Path.Combine(StaticDataFixture.Root, "docs/requests/T178/testing/runtime",
            label + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DirectoryPath);
        var original = new StaticDataFixture();
        Assert.Equal(31, original.Content.Count);
        Assert.Equal("7dadca45d331a82fec6390dd93c9bdaed9fe55c72892129bf988de8a35ec9646",
            StaticDataFixture.Hash(original.ManifestBytes));
        foreach (var entry in original.Manifest["files"]!.AsArray())
            Assert.Equal(entry!["sha256"]!.GetValue<string>(),
                StaticDataFixture.Hash(original.Content[entry["path"]!.GetValue<string>()]));
        var altered = original.Content.Keys.Where(path =>
            !original.Content[path].AsSpan().SequenceEqual(files.Content[path])).ToArray();
        if (altered.Length != 0) files.Seal();
        Files = files; Input = InstanceFixture.Bytes(request);
        Bytes("original-manifest.json", original.ManifestBytes); Bytes("derived-manifest.json", files.ManifestBytes);
        Bytes("original-request.json", OriginalRequest(missile)); Bytes("derived-request.json", Input);
        var inventory = new List<object>();
        foreach (var (path, bytes) in original.Content)
        {
            Bytes("original/files/" + path, bytes); Bytes("derived/files/" + path, files.Content[path]);
            inventory.Add(new { path, originalSha256 = StaticDataFixture.Hash(bytes),
                derivedSha256 = StaticDataFixture.Hash(files.Content[path]),
                originalOccurrences = Occurrences(bytes, path),
                derivedOccurrences = Occurrences(files.Content[path], path) });
        }
        Write("input-provenance.json", new { label, authorBase = "3ccbedbff2837b02625d25f5937d3890f9154d36",
            frozenHelper = "080de430ab3d987d2c6cbe444e902235e8300cfb", source = StaticDataFixture.Commit,
            classification = altered.Length == 0 ? "NATURAL ORIGINAL SDE; REQUEST VARIANT"
                : "CONTROLLED DERIVED SDE; ALL ORIGINAL AND DERIVED OCCURRENCES RETAINED",
            altered, originalRequestSha256 = StaticDataFixture.Hash(OriginalRequest(missile)),
            derivedRequestSha256 = StaticDataFixture.Hash(Input), files = inventory });
        try
        {
            Admission = files.Compile(); Write("native-data-admission.json", Admission);
            if (Admission.Data is { } data)
            {
                Instances = EveFitInstanceAdmission.Compile(Input, data);
                Write("native-instance-admission.json", Instances);
            }
        }
        catch { Dispose(); throw; }
    }

    internal static byte[] OriginalRequest(bool missile = false) => File.ReadAllBytes(Path.Combine(
        StaticDataFixture.Root, "tests/NEngine.Integration.Tests/Dogma/Fixtures",
        missile ? "caracal-heavy-example-skills.request.json" : "rifter-example-skills.request.json"));

    internal static JsonObject Natural(StaticDataFixture files, int type = 439, bool active = true,
        bool overheated = false, bool missile = false)
    {
        var request = JsonNode.Parse(OriginalRequest(missile))!.AsObject();
        request["items"]!.AsArray().Add(new JsonObject { ["id"] = "propulsion", ["typeId"] = type,
            ["chargeTypeId"] = null, ["slotIndex"] = 0, ["online"] = true,
            ["active"] = active, ["overheated"] = overheated });
        Train(request, files, 3449, 3); Train(request, files, 3450, 3);
        if (type == 434) Train(request, files, 3454, 1);
        if (missile)
        {
            request["items"]![0]!["typeId"] = 2410;
            Train(request, files, 20211, 1);
        }
        return request;
    }

    internal static void Train(JsonObject request, StaticDataFixture files, int skill, int level)
    {
        var seen = new HashSet<int>();
        void Visit(int id, int required)
        {
            var skills = request["skills"]!.AsObject();
            skills[id.ToString()] = Math.Max(skills[id.ToString()]?.GetValue<int>() ?? 0, required);
            if (!seen.Add(id)) return;
            var row = Rows(files, "typeDogma").FirstOrDefault(r => r["_key"]!.GetValue<int>() == id);
            if (row is null) return;
            var values = row["dogmaAttributes"]!.AsArray().ToDictionary(
                a => a!["attributeID"]!.GetValue<int>(), a => a!["value"]!.GetValue<double>());
            foreach (var (attribute, minimum) in new[] { (182, 277), (183, 278), (184, 279),
                (1285, 1286), (1289, 1287), (1290, 1288) })
                if (values.TryGetValue(attribute, out var prerequisite) && prerequisite != 0)
                    Visit((int)prerequisite, (int)values[minimum]);
        }
        Visit(skill, level);
    }

    internal static IEnumerable<JsonObject> Rows(StaticDataFixture files, string table)
        => files.Content.Where(pair => Path.GetFileName(pair.Key) == table + ".jsonl")
            .SelectMany(pair => StaticDataFixture.Lines(pair.Value)).Select(line => JsonNode.Parse(line)!.AsObject());

    internal static void Mutate(StaticDataFixture files, string table, int key, Action<JsonObject> change)
    {
        var count = 0;
        foreach (var path in files.Content.Keys.Where(p => Path.GetFileName(p) == table + ".jsonl").ToArray())
        {
            var rows = StaticDataFixture.Lines(files.Content[path]); var changed = false;
            for (var index = 0; index < rows.Count; index++)
            {
                var row = JsonNode.Parse(rows[index])!.AsObject();
                if (row["_key"]!.GetValue<int>() != key) continue;
                change(row); rows[index] = row.ToJsonString(); changed = true; count++;
            }
            if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join("\n", rows) + "\n");
        }
        Assert.True(count > 0, table + "/" + key + " absent");
    }

    internal static void RemoveDefinition(StaticDataFixture files, int id)
    {
        foreach (var path in files.Content.Keys.Where(p =>
            Path.GetFileName(p) is "dogmaAttributes.jsonl" or "attributes.jsonl").ToArray())
            files.Content[path] = Encoding.UTF8.GetBytes(string.Join("\n", StaticDataFixture.Lines(files.Content[path])
                .Where(line => JsonNode.Parse(line)!["_key"]!.GetValue<int>() != id)) + "\n");
    }

    internal static void Value(StaticDataFixture files, int type, int attribute, double? value)
    {
        if (attribute == 4)
        {
            Mutate(files, "types", type, row =>
            { if (value.HasValue) row["mass"] = value.Value; else row.Remove("mass"); });
            return;
        }
        Mutate(files, "typeDogma", type, row =>
        {
            var attributes = row["dogmaAttributes"]!.AsArray();
            var actual = attributes.SingleOrDefault(a => a!["attributeID"]!.GetValue<int>() == attribute);
            if (!value.HasValue) { if (actual is not null) attributes.Remove(actual); }
            else if (actual is not null) actual["value"] = value.Value;
            else attributes.Add(new JsonObject { ["attributeID"] = attribute, ["value"] = value.Value });
        });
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
                var id = JsonNode.Parse(line)!["_key"]!.GetValue<int>();
                if (rows.TryGetValue(id, out var previous))
                    Assert.True(JsonNode.DeepEquals(JsonNode.Parse(previous), JsonNode.Parse(line)));
                else rows.Add(id, line);
            }
        }
        var archive = Path.Combine(DirectoryPath, "store-input.zip");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            foreach (var (table, rows) in tables)
            {
                var entry = zip.CreateEntry(table + ".jsonl");
                entry.LastWriteTime = new DateTimeOffset(2026, 9, 10, 11, 9, 4, TimeSpan.Zero);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                foreach (var line in rows.Values) writer.WriteLine(line);
            }
        using var read = ZipFile.OpenRead(archive);
        var source = new SdeSourceLock { Dataset = "eve-online-sde", BuildNumber = 3503375,
            ReleaseDate = "2026-09-10T11:09:04Z", Format = "jsonl-zip",
            SourceUrl = "https://example.invalid/t178-original-record-union",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length),
            Sha256Provenance = "Original31 record union or explicitly retained controlled variant." };
        var imported = Imports.GetOrAdd(source.Sha256, _ => new Lazy<Import>(() =>
        {
            var directory = Path.Combine(DirectoryPath, "store");
            SdeCompiler.Import(archive, source, directory); return new(directory, archive, source.Sha256);
        })).Value;
        Assert.Equal(source.Sha256, imported.Hash);
        Assert.Equal(imported.Hash, SdeCompiler.FileHash(imported.Archive));
        Write("store-import.json", new { actualStore = imported.Directory, originalArchive = imported.Archive,
            originalArchiveSha256 = imported.Hash, caseArchive = archive, caseArchiveSha256 = source.Sha256 });
        return new(imported.Directory);
    }

    private static object[] Occurrences(byte[] bytes, string path)
        => !path.EndsWith(".jsonl", StringComparison.Ordinal) ? [] : StaticDataFixture.Lines(bytes)
            .Select((raw, index) => (object)new { line = index + 1, raw,
                key = JsonNode.Parse(raw)!["_key"]!.GetValue<int>(),
                utf8Sha256 = StaticDataFixture.Hash(Encoding.UTF8.GetBytes(raw)) }).ToArray();

    internal void Write(string name, object? value)
    {
        if ((name.StartsWith("native-", StringComparison.Ordinal) || name == "direct-formula-explanation.json")
            && Admission.Data is { } data)
        {
            nativeEvidence ??= new NativeEvidence(data, Path.GetFileName(DirectoryPath), Bytes);
            nativeEvidence.Validate(value);
            pending.Add(() => Persist(name, nativeEvidence.Serialize(value)));
        }
        else pending.Add(() => Persist(name, PropulsionReference.Serialize(value)));
    }
    internal void Bytes(string name, byte[] value)
        => pending.Add(() => Persist(name, value));

    internal void Complete() => completed = true;

    public void Dispose()
    {
        if (!completed || captureSuccess)
            foreach (var save in pending) save();
        pending.Clear();
    }

    private void Persist(string name, byte[] value)
    {
        var path = Path.Combine(DirectoryPath, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllBytes(path, value);
    }

    private sealed class NativeEvidence
    {
        private readonly AdmittedEveStaticData data;
        private readonly string caseId;
        private readonly string recordsSha256;
        private readonly string dataSha256;
        private readonly Dictionary<EveStaticRecord, (int Index, string Sha256)> records = new();
        private readonly RecordReference recordConverter;

        internal NativeEvidence(AdmittedEveStaticData data, string caseId, Action<string, byte[]> save)
        {
            this.data = data; this.caseId = caseId;
            var completeRecords = PropulsionReference.Serialize(data.Records);
            recordsSha256 = StaticDataFixture.Hash(completeRecords);
            save("native-records.json", completeRecords);
            for (var i = 0; i < data.Records.Count; i++)
                records.Add(data.Records[i],
                    (i, StaticDataFixture.Hash(PropulsionReference.Serialize(data.Records[i]))));
            Assert.Equal(data.Records.Count, records.Count);
            recordConverter = new(this);
            var completeData = PropulsionReference.Serialize(data, recordConverter);
            dataSha256 = StaticDataFixture.Hash(completeData);
            save("native-data.json", completeData);
            save("native-evidence-schema.json", PropulsionReference.Serialize(new
            {
                format = "t178-native-lossless-links-v1", caseId, recordsSha256, dataSha256,
                records = data.Records.Select((r, i) => new
                { index = i, pointer = "/" + i, table = r.Table, id = r.Id,
                    recordSha256 = records[r].Sha256 }).ToArray(),
                reconstruction = "Verify case/file hashes; expand Data link then each ordered Record link recursively."
            }));
        }

        internal byte[] Serialize(object? value)
            => PropulsionReference.Serialize(value, recordConverter, new DataReference(this));

        internal void Validate(object? value)
            => PropulsionReference.Validate(value, recordConverter, new DataReference(this));

        private sealed class RecordReference(NativeEvidence owner) : JsonConverter<EveStaticRecord>
        {
            public override EveStaticRecord Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
                => throw new NotSupportedException();
            public override void Write(Utf8JsonWriter writer, EveStaticRecord value, JsonSerializerOptions options)
            {
                Assert.True(owner.records.TryGetValue(value, out var entry));
                Assert.Same(owner.data.Records[entry.Index], value);
                Assert.Equal(owner.data.Records[entry.Index].Table, value.Table);
                Assert.Equal(owner.data.Records[entry.Index].Id, value.Id);
                writer.WriteStartObject(); writer.WritePropertyName("$t178Record"); writer.WriteStartObject();
                writer.WriteString("caseId", owner.caseId); writer.WriteString("file", "native-records.json");
                writer.WriteString("fileSha256", owner.recordsSha256); writer.WriteNumber("index", entry.Index);
                writer.WriteString("pointer", "/" + entry.Index);
                writer.WriteNumber("table", (int)value.Table); writer.WriteNumber("id", value.Id);
                writer.WriteString("recordSha256", entry.Sha256); writer.WriteEndObject(); writer.WriteEndObject();
            }
        }

        private sealed class DataReference(NativeEvidence owner) : JsonConverter<AdmittedEveStaticData>
        {
            public override AdmittedEveStaticData Read(ref Utf8JsonReader reader, Type type,
                JsonSerializerOptions options) => throw new NotSupportedException();
            public override void Write(Utf8JsonWriter writer, AdmittedEveStaticData value,
                JsonSerializerOptions options)
            {
                Assert.Same(owner.data, value);
                writer.WriteStartObject(); writer.WritePropertyName("$t178Data"); writer.WriteStartObject();
                writer.WriteString("caseId", owner.caseId); writer.WriteString("file", "native-data.json");
                writer.WriteString("fileSha256", owner.dataSha256); writer.WriteEndObject(); writer.WriteEndObject();
            }
        }
    }
}
