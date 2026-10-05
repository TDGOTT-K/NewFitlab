using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Data;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Input;

public sealed class InstanceFixture
{
    internal StaticDataFixture Original { get; } = new();
    internal AdmittedEveStaticData Data { get; }
    internal string Fixtures => Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/Dogma/Fixtures");
    public InstanceFixture() => Data = Original.Admit();
    internal byte[] Request(string name) => File.ReadAllBytes(Path.Combine(Fixtures, name + ".request.json"));
    internal EveFitInstancePlan Plan(byte[] json, AdmittedEveStaticData? data = null)
    {
        var result = EveFitInstanceAdmission.Compile(json, data ?? Data);
        Assert.Null(result.Error); return Assert.IsType<EveFitInstancePlan>(result.Plan);
    }

    // Test-only independent store: merge sealed T113 original files, never read the active legacy tree or Git.
    internal SdeStore Store(string directory)
    {
        var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
        foreach (var entry in Original.Manifest["files"]!.AsArray())
        {
            var path = entry!["path"]!.GetValue<string>();
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            if (!tables.TryGetValue(table, out var rows)) tables.Add(table, rows = []);
            var bytes = Original.Content[path];
            Assert.Equal(entry["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
            foreach (var line in StaticDataFixture.Lines(bytes))
            {
                var node = JsonNode.Parse(line)!;
                var id = node["_key"]!.GetValue<int>();
                if (rows.TryGetValue(id, out var existing))
                    Assert.True(JsonNode.DeepEquals(JsonNode.Parse(existing), node));
                else rows.Add(id, line);
            }
        }
        System.IO.Directory.CreateDirectory(directory);
        var archive = Path.Combine(directory, "fixture.zip");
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
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/t114-exact-record-fixture",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length),
            Sha256Provenance = "Test-only derived T113 original files.",
        };
        var output = Path.Combine(directory, "data");
        SdeCompiler.Import(archive, source, output); return new(output);
    }

    internal static JsonObject BasicRequest() => new()
    {
        ["id"] = "control", ["buildNumber"] = 3503375, ["shipTypeId"] = 10, ["omittedSkills"] = "untrained",
        ["items"] = new JsonArray(new JsonObject { ["id"] = "a", ["typeId"] = 20, ["chargeTypeId"] = 30 }),
    };
    internal static byte[] Bytes(JsonNode request) => Encoding.UTF8.GetBytes(request.ToJsonString());
    internal static JsonObject Type(int id, int group) => new()
    { ["_key"] = id, ["groupID"] = group, ["name"] = new JsonObject { ["en"] = "Control" }, ["published"] = true };
    internal static JsonObject Attribute(int id, int? unit = null)
    {
        var row = new JsonObject { ["_key"] = id, ["name"] = "attribute" + id, ["stackable"] = true };
        if (unit.HasValue) row["unitID"] = unit.Value;
        return row;
    }
    internal static JsonObject Dogma(int id, params (int Id, double Value)[] values) => new()
    {
        ["_key"] = id, ["dogmaAttributes"] = new JsonArray(values.Select(v => (JsonNode?)new JsonObject
            { ["attributeID"] = v.Id, ["value"] = v.Value }).ToArray()),
    };
    internal static void Rows(StaticDataFixture data, string table, params JsonObject[] rows)
        => data.Set(table, string.Join("\n", rows.Select(r => r.ToJsonString())) + "\n");
    internal static StaticDataFixture Control(int skillCount = 2)
    {
        var data = new StaticDataFixture(true);
        foreach (var path in data.Content.Keys.ToArray()) data.Content[path] = [];
        Rows(data, "categories", new[] { 0, 6, 7, 8, 16 }.Select(id => new JsonObject
            { ["_key"] = id, ["name"] = new JsonObject { ["en"] = "Category" }, ["published"] = true }).ToArray());
        Rows(data, "groups", new[] { (1, 0), (10, 6), (20, 7), (30, 8), (100, 16), (963, 6), (1305, 6) }
            .Select(pair => new JsonObject { ["_key"] = pair.Item1, ["categoryID"] = pair.Item2,
                ["name"] = new JsonObject { ["en"] = "Group" }, ["published"] = true }).ToArray());
        Rows(data, "types", new[] { Type(1373, 1), Type(10, 10), Type(20, 20), Type(30, 30) }
            .Concat(Enumerable.Range(2000, skillCount).Select(id => Type(id, 100))).ToArray());
        Rows(data, "dogmaUnits", new JsonObject { ["_key"] = 1, ["name"] = "Meter" });
        Rows(data, "dogmaAttributes", new[] { 192, 1267, 1277, 458, 38, 161, 4, 280,
            182, 277, 183, 278, 184, 279, 1285, 1286, 1289, 1287, 1290, 1288 }
            .Select(id => Attribute(id, id == 458 ? 1 : null)).ToArray());
        Rows(data, "typeDogma", Dogma(1373, (192, 2), (1267, 10), (1277, 0.5), (458, 20000)),
            Dogma(10), Dogma(20), Dogma(30));
        data.Seal(); return data;
    }
}
