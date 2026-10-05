using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Data;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Effects.Declarative;

internal sealed class EffectFixture : IDisposable
{
    private readonly string directory = Path.Combine(StaticDataFixture.Root,
        "artifacts", "T115", Guid.NewGuid().ToString("N"));
    internal StaticDataFixture Files { get; }
    internal AdmittedEveStaticData Data { get; }
    internal EveFitInstancePlan Plan { get; }
    internal SdeStore Store { get; }

    internal EffectFixture(StaticDataFixture files, JsonObject request)
    {
        Files = files; files.Seal(); Data = files.Admit();
        var result = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), Data);
        Assert.Null(result.Error); Plan = Assert.IsType<EveFitInstancePlan>(result.Plan);
        Store = CreateStore(files);
    }

    internal static StaticDataFixture Control(int effect, JsonObject[] modifiers, int category = 0)
    {
        var files = InstanceFixture.Control();
        var skills = new[] { 3319, 3320, 3321, 3324, 3325, 3326, 25719, 21668, 32435 };
        var types = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("types")])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        types.AddRange(skills.Select(s => InstanceFixture.Type(s, 100)));
        InstanceFixture.Rows(files, "types", types.ToArray());
        var attributes = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("dogmaAttributes")])
            .Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        var ids = attributes.Select(a => a["_key"]!.GetValue<int>()).ToHashSet();
        foreach (var id in new[] { 281, 37, 547, 596, 6079, 6078, 114, 116, 117, 118, 653, 654,
            1511, 848, 847, 2286, 2304, 2306, 2410, 2300, 2423, 2589, 1449, 1534, 2414, 2415,
            2289, 673, 675, 3030, 3031, 2283 })
            if (ids.Add(id)) attributes.Add(InstanceFixture.Attribute(id));
        InstanceFixture.Rows(files, "dogmaAttributes", attributes.ToArray());
        var launcher = InstanceFixture.Dogma(20, (182, 3319), (277, 1), (183, 3320), (278, 1),
            (184, 3321), (279, 1));
        launcher["dogmaEffects"] = new JsonArray(new JsonObject { ["effectID"] = 101, ["isDefault"] = true });
        var charge = InstanceFixture.Dogma(30, (182, 3319), (277, 1), (183, 3320), (278, 1),
            (184, 3321), (279, 1), (281, -0.0), (37, 1.25));
        InstanceFixture.Rows(files, "typeDogma", InstanceFixture.Dogma(1373,
            (192, 2), (1267, 10), (1277, 0.5), (458, 20000)), InstanceFixture.Dogma(10), launcher, charge);
        InstanceFixture.Rows(files, "dogmaEffects", Effect(101, []), Effect(effect, modifiers, category));
        return files;
    }

    internal static JsonObject Effect(int id, JsonObject[] modifiers, int category = 0) => new()
    {
        ["_key"] = id, ["name"] = "effect" + id, ["effectCategoryID"] = category,
        ["modifierInfo"] = new JsonArray(modifiers.Select(m => (JsonNode?)m).ToArray()),
    };

    internal static JsonObject Modifier(string domain = "shipID", string function = "LocationModifier",
        int? operation = 6, int from = 547, int target = 37, int? skill = null, int? group = null)
    {
        var m = new JsonObject { ["domain"] = domain, ["func"] = function,
            ["modifyingAttributeID"] = from, ["modifiedAttributeID"] = target };
        if (operation.HasValue) m["operation"] = operation.Value;
        if (skill.HasValue) m["skillTypeID"] = skill.Value;
        if (group.HasValue) m["groupID"] = group.Value;
        return m;
    }

    internal static JsonObject Request(bool charges = true) => new()
    {
        ["id"] = "effects-control", ["buildNumber"] = 3503375, ["shipTypeId"] = 10,
        ["omittedSkills"] = "untrained",
        ["items"] = new JsonArray(new[] { "gun2", "gun10" }.Select((id, index) =>
        {
            var item = new JsonObject { ["id"] = id, ["typeId"] = 20, ["online"] = index != 0 };
            if (charges) item["chargeTypeId"] = 30;
            return (JsonNode?)item;
        }).ToArray()),
    };

    // Independent test store from sealed fixture bytes. No active legacy tree or Git reads.
    private SdeStore CreateStore(StaticDataFixture files)
    {
        var tables = new SortedDictionary<string, SortedDictionary<int, string>>(StringComparer.Ordinal);
        foreach (var file in files.Manifest["files"]!.AsArray())
        {
            var path = file!["path"]!.GetValue<string>();
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            if (!tables.TryGetValue(table, out var rows)) tables.Add(table, rows = []);
            var bytes = files.Content[path];
            Assert.Equal(file["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(bytes));
            foreach (var line in StaticDataFixture.Lines(bytes))
            {
                var node = JsonNode.Parse(line)!;
                var id = node["_key"]!.GetValue<int>();
                if (rows.TryGetValue(id, out var existing))
                    Assert.True(JsonNode.DeepEquals(JsonNode.Parse(existing), node));
                else rows.Add(id, line);
            }
        }
        Directory.CreateDirectory(directory);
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
            Format = "jsonl-zip", SourceUrl = "https://example.invalid/t115-sealed-record-fixture",
            ReleaseMetadataUrl = "https://example.invalid/fixture", Bytes = new FileInfo(archive).Length,
            Sha256 = SdeCompiler.FileHash(archive), ZipEntries = read.Entries.Count,
            ExpandedBytes = read.Entries.Sum(e => e.Length), Sha256Provenance = "Test-only sealed T113 fixture bytes.",
        };
        var output = Path.Combine(directory, "data");
        SdeCompiler.Import(archive, source, output); return new(output);
    }

    public void Dispose() => Directory.Delete(directory, true);
}
