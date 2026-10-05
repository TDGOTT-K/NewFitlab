using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MixedTailReference;

internal sealed record MixedTailCase(string Id, bool MissileFirst = false,
    double? Flight = null, double? MissileCapacity = null, double? Skill = null,
    bool Target56 = false, double? GunCapacity = null, double? Raw56 = null);

internal static class MixedTailCases
{
    internal static readonly MixedTailCase[] All =
    [
        new("gun-missile"), new("missile-gun", MissileFirst: true),
        new("first-flight-later-final", MissileFirst: true, Flight: 0, Skill: -20),
        new("first-reload-later-final", MissileFirst: true, MissileCapacity: 0, Skill: -20),
        new("final56-skip-raw1", Target56: true, GunCapacity: 0),
        new("final56-select-raw2", Target56: true, Skill: -10, Raw56: 2),
    ];

    internal static byte[] Input(MixedTailCase c)
    {
        var gun = JsonNode.Parse(WeaponCases.Input(new("rifter")))!.AsObject();
        var missile = JsonNode.Parse(WeaponCases.Input(new("caracal", Caracal: true)))!.AsObject();
        gun["id"] = "mixed-tail-qualification";
        gun["shipTypeId"] = 587;
        var skills = new JsonObject();
        foreach (var source in new[] { gun, missile })
            foreach (var (key, _) in source["skills"]!.AsObject()) skills[key] = 5;
        gun["skills"] = skills;
        var items = new JsonArray();
        var pairs = c.MissileFirst ? new[] { ("a.missile.3", 499, 210), ("z.gun.20", 484, 178) }
            : new[] { ("z.gun.20", 484, 178), ("a.missile.3", 499, 210) };
        for (var i = 0; i < pairs.Length; i++)
            items.Add(new JsonObject { ["id"] = pairs[i].Item1, ["typeId"] = pairs[i].Item2,
                ["chargeTypeId"] = pairs[i].Item3, ["slotIndex"] = i, ["online"] = true,
                ["active"] = false, ["overheated"] = false, ["mutation"] = null });
        gun["items"] = items;
        return Encoding.UTF8.GetBytes(gun.ToJsonString());
    }

    internal static StaticDataFixture Files(MixedTailCase c, JsonArray changes)
    {
        var files = new StaticDataFixture();
        if (c.Flight.HasValue) Edit("typeDogma", 210, "value", 37, 3750, c.Flight.Value);
        if (c.MissileCapacity.HasValue) Edit("types", 499, "capacity", null, 0.6, c.MissileCapacity.Value);
        if (c.Skill.HasValue) Edit("typeDogma", 3300, "value", 441, -2, c.Skill.Value);
        if (c.Target56) Edit("dogmaEffects", 414, "modifiedAttributeID", null, 51, 56);
        if (c.GunCapacity.HasValue) Edit("types", 484, "capacity", null, 0.5, c.GunCapacity.Value);
        if (c.Raw56.HasValue) Edit("typeDogma", 484, "value", 56, 1, c.Raw56.Value);
        if (changes.Count == 0) return files;
        Provenance(files, changes);
        files.Seal(provenance: false);
        return files;

        void Edit(string table, int id, string field, int? attribute, double expected, double value)
        {
            var count = 0;
            foreach (var path in files.Content.Keys.ToArray())
            {
                if (Path.GetFileNameWithoutExtension(path) != table) continue;
                var lines = Encoding.UTF8.GetString(files.Content[path]).Split('\n');
                var changed = false;
                for (var index = 0; index < lines.Length; index++)
                {
                    if (string.IsNullOrWhiteSpace(lines[index])) continue;
                    var row = JsonNode.Parse(lines[index])!.AsObject();
                    if (row["_key"]!.GetValue<int>() != id) continue;
                    var original = row.DeepClone().AsObject();
                    var target = Target(row, table, attribute);
                    StaticDataFixture.Bits(expected, target[field]!.GetValue<double>());
                    if (table == "dogmaEffects")
                    {
                        Assert.Equal(6, target["operation"]!.GetValue<int>());
                        Assert.Equal("shipID", target["domain"]!.GetValue<string>());
                        Assert.Equal("LocationRequiredSkillModifier", target["func"]!.GetValue<string>());
                        Assert.Equal(3300, target["skillTypeID"]!.GetValue<int>());
                        Assert.Equal(441, target["modifyingAttributeID"]!.GetValue<int>());
                    }
                    target[field] = value;
                    var normalized = row.DeepClone().AsObject();
                    Target(normalized, table, attribute)[field] =
                        Target(original, table, attribute)[field]!.DeepClone();
                    HullReference.HullJson.Equal(original, normalized, "unique-control/" + table + "/" + id);
                    var altered = row.ToJsonString();
                    changes.Add(new JsonObject { ["Kind"] = "synthetic source control", ["File"] = path,
                        ["Line"] = index + 1, ["Table"] = table, ["Id"] = id, ["AttributeId"] = attribute,
                        ["Field"] = field, ["OriginalBits"] = BitConverter.DoubleToInt64Bits(expected).ToString("x16"),
                        ["AlteredBits"] = BitConverter.DoubleToInt64Bits(value).ToString("x16"),
                        ["OriginalRawLine"] = lines[index], ["AlteredRawLine"] = altered,
                        ["OriginalRecord"] = original, ["AlteredRecord"] = row.DeepClone() });
                    lines[index] = altered; count++; changed = true;
                }
                if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', lines));
            }
            Assert.Equal(1, count);
        }
    }

    private static JsonObject Target(JsonObject row, string table, int? attribute)
        => table == "dogmaEffects" ? Assert.Single(row["modifierInfo"]!.AsArray())!.AsObject()
            : attribute.HasValue ? row["dogmaAttributes"]!.AsArray().Single(a =>
                a!["attributeID"]!.GetValue<int>() == attribute.Value)!.AsObject() : row;

    private static void Provenance(StaticDataFixture files, JsonArray changes)
    {
        var changedFiles = changes.Select(c => c!["File"]!.GetValue<string>()).Distinct().ToArray();
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (!path.EndsWith("provenance.json", StringComparison.Ordinal)) continue;
            var prefix = path[..(path.LastIndexOf('/') + 1)];
            var affected = changedFiles.Where(p => p.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (affected.Length == 0) continue;
            var original = JsonNode.Parse(files.Content[path])!.AsObject();
            var row = original.DeepClone().AsObject();
            foreach (var file in affected)
            {
                var hash = StaticDataFixture.Hash(files.Content[file]);
                if (row["tables"] is JsonObject tables)
                    tables[Path.GetFileNameWithoutExtension(file)]!["sha256"] = hash;
                else row["sha256"] = hash;
            }
            changes.Add(new JsonObject { ["File"] = path, ["Kind"] = "sibling-provenance-hashes",
                ["OriginalRawLine"] = Encoding.UTF8.GetString(files.Content[path]),
                ["AlteredRawLine"] = row.ToJsonString(),
                ["OriginalRecord"] = original, ["AlteredRecord"] = row.DeepClone() });
            files.Content[path] = Encoding.UTF8.GetBytes(row.ToJsonString());
        }
    }
}
