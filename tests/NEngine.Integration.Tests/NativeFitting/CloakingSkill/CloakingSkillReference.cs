using System.IO.Compression;
using System.Text;
using System.Security.Cryptography;
using System.Reflection;
using Xunit.v3;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NEngine.Admission.EveStaticData;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

[assembly: NEngine.Integration.Tests.NativeFitting.CloakingSkill.CloakingSkillRecording]

namespace NEngine.Integration.Tests.NativeFitting.CloakingSkill;

internal sealed class CloakingSkillReference
{
    internal SdeStore Store { get; }
    internal EveFitting Engine { get; }
    internal IReadOnlyDictionary<int, DogmaAttribute> Definitions { get; }
    internal EveFitRequest Request { get; }
    private readonly string output;
    internal CloakingSkillReference(CloakingSkillFixture fixture)
    {
        output = fixture.Output;
        Directory.CreateDirectory(output);
        var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
        foreach (var (path, bytes) in fixture.Files.Content)
        {
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            if (!tables.TryGetValue(table, out var rows)) tables.Add(table, rows = []);
            foreach (var line in StaticDataFixture.Lines(bytes))
            {
                var row = JsonNode.Parse(line)!; var id = row["_key"]!.GetValue<int>();
                if (rows.TryGetValue(id, out var previous))
                    Assert.True(JsonNode.DeepEquals(JsonNode.Parse(previous), row));
                else rows.Add(id, line);
            }
        }
        var archive = Path.Combine(output, "source.zip");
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
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/t179-qualified-fixture",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length),
            Sha256Provenance = "Qualified full original31 plus eight unchanged raw rows; explicit controls recorded"
        };
        var data = Path.Combine(output, "store"); SdeCompiler.Import(archive, source, data); Store = new(data);
        Engine = new(Store, useAnalysisCache: false); Definitions = EveDogmaAttributes.Load(Store);
        Request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(fixture.Input));
        Save(output, "loaded-reference.json", new
        {
            Runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            Process = Environment.ProcessPath, Argv = Environment.GetCommandLineArgs(),
            Assembly = typeof(EveFitting).Assembly.Location,
            CoreSha256 = StaticDataFixture.Hash(File.ReadAllBytes(typeof(EveFitting).Assembly.Location)),
            PdbSha256 = StaticDataFixture.Hash(File.ReadAllBytes(
                Path.ChangeExtension(typeof(EveFitting).Assembly.Location, ".pdb"))),
            Mvid = typeof(EveFitting).Assembly.ManifestModule.ModuleVersionId, Store = Store.Manifest
        });
    }

    internal PublicOutcome Observe()
    {
        EveFitAnalysis? analysis = null; Exception? analyzeFailure = null;
        try { analysis = Engine.Analyze(Request); }
        catch (Exception error) { analyzeFailure = error; }
        Save(output, "public-analysis.json", analysis);
        Save(output, "public-analyze-failure.json", Failure(analyzeFailure));
        EveCompiledFit compiled;
        try { compiled = new EveFitting(Store, useAnalysisCache: false).Compile(Request); }
        catch (EngineException e)
        {
            Save(output, "public-compile-failure.json", Failure(e));
            Assert.Null(analyzeFailure);
            Assert.Equal("EVE_COMPILE_COVERAGE", e.Code);
            Assert.Equal("Only admitted, resource-valid fixed fitting graphs can be compiled.", e.Message);
            Assert.Null(e.Details); Assert.Null(e.Issues);
            return new(Assert.IsType<EveFitAnalysis>(analysis), null, null, e.Code);
        }
        Assert.Null(analyzeFailure); Assert.NotNull(analysis);
        Save(output, "public-compile-analysis.json", compiled.Analysis);
        Assert.Equal(Json(analysis), Json(compiled.Analysis));
        var snapshot = compiled.ExportGraph(); var direct = compiled.EvaluateBase();
        var exported = snapshot.EvaluateBase(snapshot.Source);
        Save(output, "public-snapshot.json", snapshot); Save(output, "public-base.json", direct);
        Save(output, "public-exported-base.json", exported);
        Assert.Equal(Json(direct), Json(exported));
        return new(analysis, snapshot, direct, null);
    }

    private static object? Failure(Exception? error) => error switch
    {
        null => null,
        EngineException e => new { Type = e.GetType().FullName, e.Code, e.Message, e.Details, e.Issues },
        _ => new { Type = error.GetType().FullName, error.Message }
    };

    internal static string Json(object? value) => JsonSerializer.Serialize(value, Options());
    private static string RecordingKey => "T179.CloakingSkill.Recording." + TestContext.Current.Test!.UniqueID;

    internal static void Begin(string output, Action saveInputs)
        => Recordings().Add(output, new(output, saveInputs));

    private static Dictionary<string, Recording> Recordings()
    {
        var storage = TestContext.Current.KeyValueStorage;
        var key = RecordingKey;
        if (!storage.TryGetValue(key, out var value))
            storage[key] = value = new Dictionary<string, Recording>(StringComparer.Ordinal);
        return (Dictionary<string, Recording>)value!;
    }

    internal static void Finish(TestResultState? state)
    {
        var recordings = Recordings();
        try
        {
            foreach (var recording in recordings.Values)
                if (state?.Result != TestResult.Passed
                    || Environment.GetEnvironmentVariable("NENGINE_CAPTURE_SUCCESS") == "1")
                    recording.Persist(state);
        }
        finally { recordings.Clear(); }
    }

    internal static void Bind(string output, AdmittedEveStaticData data)
    {
        var recording = Recordings()[output]; var hash = Hash(data);
        recording.Data = data;
        recording.Identity = JsonNode.Parse(Json(new
        {
            data.Binding, data.SubsetSha256, data.SourceManifestSha256, Path = "admitted-data.json", Sha256 = hash
        }))!;
        recording.Index = JsonNode.Parse(Json(new
        {
            Path = "admitted-data.json", Sha256 = hash,
            Records = data.Records.Select((record, index) => new
            {
                record.Table, record.Id, Index = index, Pointer = "/Records/" + index,
                Sha256 = Hash(record)
            })
        }))!;
        Save(output, "admitted-data.json", data);
        Save(output, "admitted-record-index.json", recording.Index);
        Save(output, "admitted-data-identity.json", recording.Identity);
    }

    internal static string Hash(object? value)
    {
        using var hash = SHA256.Create();
        using var stream = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
        JsonSerializer.Serialize(stream, value, Options()); stream.FlushFinalBlock();
        return Convert.ToHexStringLower(hash.Hash!);
    }

    internal static void Save(string output, string name, object? value, AdmittedEveStaticData? data = null)
    {
        var recording = Recordings()[output]; var options = Options();
        if (data is not null)
        {
            try { Assert.Same(recording.Data, data); }
            catch (Exception error) { recording.Reject(data, error); throw; }
            Assert.NotNull(recording.Identity); Assert.NotNull(recording.Index);
            options.Converters.Add(new CheckedLink<AdmittedEveStaticData>(
                new DataLink(recording.Identity, data), recording.Reject));
            options.Converters.Add(new CheckedLink<EveStaticRecord>(
                new RecordLink(recording.Index, recording.Identity, data), recording.Reject));
        }
        // Run every converter and assertion regardless of the persistence switch.
        JsonSerializer.Serialize(Stream.Null, value, options);
        Action persist = () =>
        {
            Directory.CreateDirectory(output);
            using var file = File.Create(Path.Combine(output, name));
            JsonSerializer.Serialize(file, value, options);
        };
        recording.Pending.Add(persist);
        // This small failure envelope is a live assertion input in the original boundary test.
        if (name == "public-compile-failure.json") persist();
    }

    private sealed class Recording(string output, Action saveInputs)
    {
        internal AdmittedEveStaticData? Data;
        internal JsonNode? Identity;
        internal JsonNode? Index;
        internal List<Action> Pending { get; } = [];
        private readonly HashSet<object> rejected = new(ReferenceEqualityComparer.Instance);

        internal void Reject(object value, Exception error)
        {
            if (!rejected.Add(value)) return;
            var number = rejected.Count;
            Pending.Add(() =>
            {
                using var file = File.Create(Path.Combine(output, "rejected-" + number + ".json"));
                JsonSerializer.Serialize(file, value, Options());
                using var failure = File.Create(Path.Combine(output, "rejected-" + number + "-failure.json"));
                JsonSerializer.Serialize(failure, Failure(error), Options());
            });
        }

        internal void Persist(TestResultState? state)
        {
            saveInputs();
            using (var file = File.Create(Path.Combine(output, "test-result.json")))
                JsonSerializer.Serialize(file, state, Options());
            foreach (var save in Pending) save();
        }
    }

    private sealed class CheckedLink<T>(JsonConverter<T> inner, Action<object, Exception> reject) : JsonConverter<T>
        where T : class
    {
        public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            try { inner.Write(writer, value, options); }
            catch (Exception error) { reject(value, error); throw; }
        }
    }

    internal static void RetainFailure(string output, Exception error)
    {
        Recordings()[output].Persist(null);
        using var file = File.Create(Path.Combine(output, "recorder-failure.json"));
        JsonSerializer.Serialize(file, Failure(error), Options());
    }
    private static JsonSerializerOptions Options() => new() { Converters = { new Bits() } };
    // Retain complete admitted data once, rather than repeating it through every plan in a single observation.
    private sealed class DataLink(JsonNode identity, AdmittedEveStaticData data) : JsonConverter<AdmittedEveStaticData>
    {
        public override AdmittedEveStaticData Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, AdmittedEveStaticData value, JsonSerializerOptions options)
        {
            Assert.Same(data, value);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Json(value.Binding)), identity["Binding"]));
            Assert.Equal(value.SubsetSha256, identity["SubsetSha256"]!.GetValue<string>());
            Assert.Equal(value.SourceManifestSha256, identity["SourceManifestSha256"]!.GetValue<string>());
            identity.WriteTo(writer, options);
        }
    }
    // Full raw records and every occurrence remain at the hashed Records[index] in complete admitted data.
    private sealed class RecordLink : JsonConverter<EveStaticRecord>
    {
        private readonly JsonNode identity;
        private readonly Dictionary<(int, int), JsonNode> records;
        private readonly Dictionary<(int, int), EveStaticRecord> original;
        private readonly HashSet<EveStaticRecord> verified = new(ReferenceEqualityComparer.Instance);
        internal RecordLink(JsonNode index, JsonNode dataIdentity, AdmittedEveStaticData data)
        {
            Assert.Equal(dataIdentity["Sha256"]!.GetValue<string>(), index["Sha256"]!.GetValue<string>());
            Assert.Equal(dataIdentity["Path"]!.GetValue<string>(), index["Path"]!.GetValue<string>());
            identity = dataIdentity;
            records = index["Records"]!.AsArray().ToDictionary(
                r => (r!["Table"]!.GetValue<int>(), r["Id"]!.GetValue<int>()), r => r!);
            original = data.Records.ToDictionary(r => ((int)r.Table, r.Id));
            Assert.Equal(original.Count, records.Count);
            for (var i = 0; i < data.Records.Count; i++)
            {
                var source = data.Records[i]; var entry = records[((int)source.Table, source.Id)];
                Assert.Equal(i, entry["Index"]!.GetValue<int>());
                Assert.Equal("/Records/" + i, entry["Pointer"]!.GetValue<string>());
            }
        }
        public override EveStaticRecord Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, EveStaticRecord value, JsonSerializerOptions options)
        {
            var entry = records[((int)value.Table, value.Id)];
            Assert.Same(original[((int)value.Table, value.Id)], value);
            if (verified.Add(value))
                Assert.Equal(entry["Sha256"]!.GetValue<string>(),
                    StaticDataFixture.Hash(Encoding.UTF8.GetBytes(Json(value))));
            writer.WriteStartObject(); writer.WriteNumber("Table", (int)value.Table);
            writer.WriteNumber("Id", value.Id);
            writer.WriteNumber("Status", (int)value.Status); writer.WritePropertyName("CompleteRecord");
            writer.WriteStartObject(); writer.WriteString("Path", identity["Path"]!.GetValue<string>());
            writer.WriteString("DataSha256", identity["Sha256"]!.GetValue<string>());
            writer.WriteString("Pointer", entry["Pointer"]!.GetValue<string>());
            writer.WriteString("Sha256", entry["Sha256"]!.GetValue<string>());
            writer.WriteEndObject(); writer.WriteEndObject();
        }
    }
    private sealed class Bits : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            => writer.WriteStringValue(BitConverter.DoubleToUInt64Bits(value).ToString("x16"));
    }
}

internal sealed record PublicOutcome(EveFitAnalysis Analysis, EveFittingGraphSnapshot? Snapshot,
    IReadOnlyDictionary<string, DogmaTrace>? Traces, string? Rejection);

internal sealed class CloakingSkillRecordingAttribute : BeforeAfterTestAttribute
{
    public override void After(MethodInfo methodUnderTest, IXunitTest test)
    {
        if (methodUnderTest.DeclaringType?.Namespace == "NEngine.Integration.Tests.NativeFitting.CloakingSkill")
            CloakingSkillReference.Finish(TestContext.Current.TestState);
    }
}

public sealed class CloakingSkillRecorderTests
{
    [Fact]
    public void Minimal_admitted_control_checks_same_objects_and_lossless_failure_retention_without_large_IO()
    {
        var files = new StaticDataFixture(control: true); var data = files.Admit();
        var output = Path.Combine(StaticDataFixture.Root, "docs/requests/T179/testing/recorder-controls",
            Guid.NewGuid().ToString("N"));
        CloakingSkillReference.Begin(output, () =>
        {
            Directory.CreateDirectory(output);
            File.WriteAllBytes(Path.Combine(output, "manifest.json"), files.ManifestBytes);
            foreach (var (name, bytes) in files.Content)
            {
                var path = Path.Combine(output, "input", name);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllBytes(path, bytes);
            }
        });
        CloakingSkillReference.Bind(output, data);
        CloakingSkillReference.Save(output, "record-links.json", data.Records, data);
        Assert.False(File.Exists(Path.Combine(output, "admitted-data.json")));
        var other = files.Admit(); Assert.NotSame(data, other);
        Assert.Equal(CloakingSkillReference.Hash(data), CloakingSkillReference.Hash(other));
        Assert.ThrowsAny<Exception>(() => CloakingSkillReference.Save(output, "wrong-data.json", other, other));
        var error = Assert.ThrowsAny<Exception>(() => CloakingSkillReference.Save(output,
            "wrong-record.json", other.Records[0], data));
        // This is a caught identity assertion from a small recorder control, not a historical native FAIL.
        CloakingSkillReference.RetainFailure(output, error);
        var complete = File.ReadAllBytes(Path.Combine(output, "admitted-data.json"));
        var index = JsonNode.Parse(File.ReadAllBytes(Path.Combine(output, "admitted-record-index.json")))!;
        Assert.Equal(StaticDataFixture.Hash(complete), index["Sha256"]!.GetValue<string>());
        var records = JsonNode.Parse(complete)!["Records"]!.AsArray();
        Assert.Equal(data.Records.Count, records.Count);
        for (var i = 0; i < records.Count; i++)
        {
            var entry = index["Records"]![i]!;
            Assert.Equal(i, entry["Index"]!.GetValue<int>());
            Assert.Equal("/Records/" + i, entry["Pointer"]!.GetValue<string>());
            Assert.Equal(CloakingSkillReference.Hash(data.Records[i]), entry["Sha256"]!.GetValue<string>());
        }
        Assert.True(File.Exists(Path.Combine(output, "recorder-failure.json")));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(CloakingSkillReference.Json(other.Records[0])),
            JsonNode.Parse(File.ReadAllBytes(Path.Combine(output, "rejected-2.json")))));
        Assert.True(Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories)
            .Sum(path => new FileInfo(path).Length) < 1024 * 1024);
    }
}
