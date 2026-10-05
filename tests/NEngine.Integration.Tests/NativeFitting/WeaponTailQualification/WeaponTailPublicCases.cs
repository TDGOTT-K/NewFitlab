using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;

internal static class WeaponTailPublicCases
{
    internal static byte[] Input(string name)
    {
        var gun = JsonNode.Parse(WeaponCases.Input(new("rifter-original")))!.AsObject();
        var missile = JsonNode.Parse(WeaponCases.Input(new("caracal-original", true)))!.AsObject();
        foreach (var (id, level) in missile["skills"]!.AsObject())
            if (!gun["skills"]!.AsObject().ContainsKey(id)) gun["skills"]![id] = level!.DeepClone();
        gun["id"] = "mixed-tail-" + name;
        var items = new[]
        {
            new JsonObject { ["id"] = "z.gun.20", ["typeId"] = 484, ["chargeTypeId"] = 178,
                ["slotIndex"] = 0, ["online"] = true, ["active"] = false, ["overheated"] = false },
            new JsonObject { ["id"] = "a.missile.3", ["typeId"] = 499, ["chargeTypeId"] = 210,
                ["slotIndex"] = 1, ["online"] = true, ["active"] = false, ["overheated"] = false },
        };
        gun["items"] = new JsonArray((name is "reverse" or "flight-first" or "reload-first"
            ? items.Reverse() : items).Select(i => (JsonNode?)i).ToArray());
        return Encoding.UTF8.GetBytes(gun.ToJsonString());
    }

    internal static StaticDataFixture Files(string name, JsonArray changes)
    {
        var files = new StaticDataFixture();
        if (name == "flight-first") Edit("typeDogma", 210, 37, "value", 3750, 0);
        if (name == "reload-first") Edit("types", 499, null, "capacity", 0.6, 0);
        if (name is "flight-first" or "reload-first") Edit("typeDogma", 3300, 441, "value", -2, -20);
        if (name is "skip" or "select")
        {
            Edit("dogmaEffects", 414, null, "modifiedAttributeID", 51, 56);
            if (name == "skip") Edit("types", 484, null, "capacity", 0.5, 0);
            else
            {
                Edit("typeDogma", 484, 56, "value", 1, 2);
                Edit("typeDogma", 3300, 441, "value", -2, -10);
            }
        }
        if (changes.Count == 0) return files;
        Provenance(files, changes); files.Seal(provenance: false); return files;

        void Edit(string table, int id, int? attribute, string field, double expected, double value)
        {
            var count = 0;
            foreach (var path in files.Content.Keys.ToArray())
            {
                if (Path.GetFileNameWithoutExtension(path) != table) continue;
                var lines = Encoding.UTF8.GetString(files.Content[path]).Split('\n');
                var affected = false;
                for (var i = 0; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var row = JsonNode.Parse(lines[i])!.AsObject();
                    if (row["_key"]!.GetValue<int>() != id) continue;
                    var original = row.DeepClone().AsObject();
                    StaticDataFixture.Bits(expected, Target(row, attribute, field)[field]!.GetValue<double>());
                    Target(row, attribute, field)[field] = value;
                    var normalized = row.DeepClone().AsObject();
                    Target(normalized, attribute, field)[field]
                        = Target(original, attribute, field)[field]!.DeepClone();
                    HullJson.Equal(original, normalized, "unique-control/" + table + "/" + id);
                    changes.Add(new JsonObject { ["File"] = path, ["Line"] = i + 1, ["Table"] = table,
                        ["Id"] = id, ["AttributeId"] = attribute, ["Field"] = field,
                        ["OriginalRawLine"] = lines[i], ["AlteredRawLine"] = row.ToJsonString(),
                        ["OriginalRecord"] = original, ["AlteredRecord"] = row.DeepClone() });
                    lines[i] = row.ToJsonString(); count++; affected = true;
                }
                if (affected) files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', lines));
            }
            Assert.Equal(1, count);
        }
    }

    private static JsonObject Target(JsonObject row, int? attribute, string field)
    {
        if (field == "modifiedAttributeID")
        {
            var modifier = Assert.Single(row["modifierInfo"]!.AsArray())!.AsObject();
            Assert.Equal("shipID", modifier["domain"]!.GetValue<string>());
            Assert.Equal("LocationRequiredSkillModifier", modifier["func"]!.GetValue<string>());
            Assert.Equal(441, modifier["modifyingAttributeID"]!.GetValue<int>());
            Assert.Equal(6, modifier["operation"]!.GetValue<int>());
            Assert.Equal(3300, modifier["skillTypeID"]!.GetValue<int>());
            return modifier;
        }
        return attribute.HasValue ? Assert.Single(row["dogmaAttributes"]!.AsArray(),
            a => a!["attributeID"]!.GetValue<int>() == attribute.Value)!.AsObject() : row;
    }

    private static void Provenance(StaticDataFixture files, JsonArray changes)
    {
        var paths = changes.Select(c => c!["File"]!.GetValue<string>()).Distinct().ToArray();
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (!path.EndsWith("provenance.json", StringComparison.Ordinal)) continue;
            var prefix = path[..(path.LastIndexOf('/') + 1)];
            var affected = paths.Where(p => p.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (affected.Length == 0) continue;
            var original = JsonNode.Parse(files.Content[path])!.AsObject();
            var row = original.DeepClone().AsObject();
            foreach (var changed in affected)
            {
                var target = row["tables"] is JsonObject tables
                    ? tables[Path.GetFileNameWithoutExtension(changed)]! : row;
                target["sha256"] = StaticDataFixture.Hash(files.Content[changed]);
            }
            changes.Add(new JsonObject { ["File"] = path, ["Kind"] = "sibling-provenance-hashes",
                ["OriginalRecord"] = original, ["AlteredRecord"] = row.DeepClone() });
            files.Content[path] = Encoding.UTF8.GetBytes(row.ToJsonString());
        }
    }
}
