using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NEngine.Admission.EveStaticData;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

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
    internal static void Save(string output, string name, object? value, AdmittedEveStaticData? data = null)
    {
        var options = Options(); var identity = Path.Combine(output, "admitted-data-identity.json");
        if (data is not null && File.Exists(identity))
        {
            options.Converters.Add(new DataLink(JsonNode.Parse(File.ReadAllBytes(identity))!, data));
            options.Converters.Add(new RecordLink(JsonNode.Parse(File.ReadAllBytes(
                Path.Combine(output, "admitted-record-index.json")))!,
                JsonNode.Parse(File.ReadAllBytes(identity))!, data));
        }
        File.WriteAllText(Path.Combine(output, name),
            JsonSerializer.Serialize(value, options), new UTF8Encoding(false));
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
