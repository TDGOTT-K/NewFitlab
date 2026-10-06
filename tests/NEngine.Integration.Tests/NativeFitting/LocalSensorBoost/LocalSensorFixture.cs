using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.LocalSensorBoost;

internal sealed class LocalSensorFixture
{
    internal StaticDataFixture Files { get; } = new();
    internal JsonObject Request { get; }
    internal AdmittedEveStaticData Data { get; private set; } = null!;
    internal EveFitInstancePlan Plan { get; private set; } = null!;
    internal string Output { get; } = Path.Combine(StaticDataFixture.Root,
        "docs/requests/T181/testing/runtime", Guid.NewGuid().ToString("N"));
    internal LocalSensorFixture(int type = 1973, bool active = true, bool hot = false, int? script = null)
    {
        Request = new JsonObject
        {
            ["id"] = "local-sensor", ["buildNumber"] = 3503375, ["shipTypeId"] = 587,
            ["omittedSkills"] = "untrained", ["skills"] = new JsonObject { ["3428"] = 5 },
            ["items"] = new JsonArray(new JsonObject
            {
                ["id"] = "sensor", ["typeId"] = type, ["chargeTypeId"] = script,
                ["slotIndex"] = 0, ["online"] = true, ["active"] = active, ["overheated"] = hot
            }),
            ["subsystems"] = new JsonArray(), ["drones"] = new JsonArray(),
            ["fighters"] = new JsonArray(), ["implants"] = new JsonArray(), ["boosters"] = new JsonArray()
        };
    }
    internal byte[] Input => InstanceFixture.Bytes(Request);

    internal void Admit()
    {
        Files.Seal(); Data = Files.Admit();
        var result = EveFitInstanceAdmission.Compile(Input, Data);
        Assert.Null(result.Error); Plan = Assert.IsType<EveFitInstancePlan>(result.Plan);
    }

    internal EveFitObservation Observe()
    {
        var store = Store(); var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(Input));
        var engine = new EveFitting(store, useAnalysisCache: false); var analysis = engine.Analyze(request);
        EveCompiledFit compiled;
        try { compiled = engine.Compile(request); }
        catch (EngineException error) { return new(analysis, null, null, error); }
        var snapshot = compiled.ExportGraph(); var direct = compiled.EvaluateBase();
        Assert.Equal(Json(direct), Json(snapshot.EvaluateBase(snapshot.Source)));
        return new(analysis, snapshot, direct, null);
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
        var source = new SdeSourceLock { Dataset = "eve-online-sde", BuildNumber = 3503375,
            ReleaseDate = "2026-09-10T11:09:04Z", Format = "jsonl-zip",
            SourceUrl = "https://example.invalid/t181-independent-fixture",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length), Sha256Provenance = "Test-only sealed fixture." };
        var output = Path.Combine(Output, "store"); SdeCompiler.Import(archive, source, output);
        return new(output);
    }
    internal static string Json(object value) => JsonSerializer.Serialize(value);
}

internal sealed record EveFitObservation(EveFitAnalysis Analysis, EveFittingGraphSnapshot? Snapshot,
    IReadOnlyDictionary<string, DogmaTrace>? Traces, EngineException? Failure);
