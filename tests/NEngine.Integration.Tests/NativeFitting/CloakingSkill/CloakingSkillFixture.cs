using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.CloakingSkill;

internal sealed class CloakingSkillFixture
{
    internal StaticDataFixture Files { get; } = new();
    internal Dictionary<string, byte[]> Original { get; }
    internal List<object> Edits { get; } = [];
    internal JsonObject Request { get; }
    internal byte[] OriginalRequest { get; }
    internal byte[] Input => InstanceFixture.Bytes(Request);
    internal AdmittedEveStaticData Data { get; private set; } = null!;
    internal EveFitInstancePlan Plan { get; private set; } = null!;
    internal string Output { get; } = Path.Combine(StaticDataFixture.Root,
        "docs/requests/T179/testing/observations", Guid.NewGuid().ToString("N"));

    internal CloakingSkillFixture(string name = "natural-single")
    {
        Original = Files.Content.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        var manifest = CloakingSkillIdentity.Json("derived-source-manifest.json");
        Assert.Equal(CloakingSkillIdentity.ManifestHash,
            StaticDataFixture.Hash(CloakingSkillIdentity.Read("derived-source-manifest.json")));
        Assert.Equal(37, manifest["files"]!.AsArray().Count);
        foreach (var entry in manifest["files"]!.AsArray())
        {
            var path = entry!["path"]!.GetValue<string>(); var raw = CloakingSkillIdentity.Read(path);
            Assert.Equal(entry["sha256"]!.GetValue<string>(), StaticDataFixture.Hash(raw));
            if (path.StartsWith("original/files/", StringComparison.Ordinal))
                Assert.Equal(Original[path["original/files/".Length..]], raw);
            else
            {
                var table = Path.GetFileNameWithoutExtension(path); var target = StaticDataFixture.MainPath(table);
                Assert.Equal((byte)'\n', Files.Content[target][^1]);
                Files.Content[target] = Files.Content[target].Concat(raw).ToArray();
                Edits.Add(new { Kind = "append exact qualified raw rows", Target = target, Source = path,
                    Before = StaticDataFixture.Hash(Original[target]), Supplement = StaticDataFixture.Hash(raw) });
            }
        }
        OriginalRequest = CloakingSkillIdentity.Read("requests/" + name + ".json");
        Request = JsonNode.Parse(OriginalRequest)!.AsObject();
    }

    internal void Edit(string table, int id, Action<JsonObject> change)
    {
        var paths = Files.Content.Keys.Where(p => Path.GetFileName(p) == table + ".jsonl"
            || table == "dogmaAttributes" && Path.GetFileName(p) == "attributes.jsonl").ToArray();
        var changed = 0;
        foreach (var path in paths)
        {
            var lines = StaticDataFixture.Lines(Files.Content[path]); var touched = false;
            for (var i = 0; i < lines.Count; i++)
            {
                var row = JsonNode.Parse(lines[i])!.AsObject();
                if (row["_key"]!.GetValue<int>() != id) continue;
                var before = lines[i]; change(row); lines[i] = row.ToJsonString(); touched = true; changed++;
                Edits.Add(new { Kind = "controlled record edit", Path = path, Line = i + 1,
                    Before = before, After = lines[i] });
            }
            if (touched) Files.Content[path] = Encoding.UTF8.GetBytes(string.Join("\n", lines) + "\n");
        }
        Assert.True(changed > 0, "control row absent: " + table + "/" + id);
    }

    internal void Admit()
    {
        Files.Seal(); Data = Files.Admit();
        var result = EveFitInstanceAdmission.Compile(Input, Data);
        Assert.Null(result.Error); Plan = Assert.IsType<EveFitInstancePlan>(result.Plan);
        Directory.CreateDirectory(Output);
        File.WriteAllBytes(Path.Combine(Output, "request.json"), Input);
        File.WriteAllBytes(Path.Combine(Output, "request-original.json"), OriginalRequest);
        File.WriteAllBytes(Path.Combine(Output, "manifest.json"), Files.ManifestBytes);
        CloakingSkillReference.Save(Output, "admitted-data.json", Data);
        CloakingSkillReference.Save(Output, "admitted-record-index.json", new
        {
            Path = "admitted-data.json",
            Sha256 = StaticDataFixture.Hash(File.ReadAllBytes(Path.Combine(Output, "admitted-data.json"))),
            Records = Data.Records.Select((record, index) => new
            {
                record.Table, record.Id, Index = index, Pointer = "/Records/" + index,
                Sha256 = StaticDataFixture.Hash(Encoding.UTF8.GetBytes(CloakingSkillReference.Json(record)))
            })
        });
        CloakingSkillReference.Save(Output, "admitted-data-identity.json", new
        {
            Data.Binding, Data.SubsetSha256, Data.SourceManifestSha256,
            Path = "admitted-data.json",
            Sha256 = StaticDataFixture.Hash(File.ReadAllBytes(Path.Combine(Output, "admitted-data.json")))
        });
        CloakingSkillReference.Save(Output, "controls.json", new
        {
            ExternalPackage = CloakingSkillIdentity.Package, ExternalManifest = CloakingSkillIdentity.ManifestHash,
            Original = Original.Select(p => new { Path = p.Key, Bytes = p.Value.Length,
                Sha256 = StaticDataFixture.Hash(p.Value) }), Edits,
            Actual = Files.Content.Select(p => new { Path = p.Key, Bytes = p.Value.Length,
                Sha256 = StaticDataFixture.Hash(p.Value) }),
            Provenance = "Test-derived 31-path packaging; exact original bytes remain in qualified external package"
        });
        CloakingSkillReference.Save(Output, "instances.json", Plan, Data);
    }

    internal static void Value(JsonObject row, int attribute, double value)
    {
        var values = row["dogmaAttributes"]!.AsArray();
        var existing = values.SingleOrDefault(a => a!["attributeID"]!.GetValue<int>() == attribute);
        if (existing is not null) existing["value"] = value;
        else values.Add(new JsonObject { ["attributeID"] = attribute, ["value"] = value });
    }
}
