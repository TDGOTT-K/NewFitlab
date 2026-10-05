using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;

internal sealed record WeaponCase(string Id, bool Caracal = false, int Type = 0,
    int Attribute = 0, int Value = 0, bool Unit = false);

internal static class WeaponCases
{
    internal static readonly WeaponCase[] All =
    [
        new("rifter-original"), new("caracal-original", Caracal: true),
        new("rifter-cycle-zero", Type: 484, Attribute: 51),
        new("rifter-cycle-negative", Type: 484, Attribute: 51, Value: -1),
        new("rifter-cycle-unit", Attribute: 51, Value: 107, Unit: true),
        new("rifter-multiplier-negative", Type: 484, Attribute: 64, Value: -1),
        new("rifter-charge-em-negative", Type: 178, Attribute: 114, Value: -1),
        new("caracal-cycle-zero", Caracal: true, Type: 501, Attribute: 51),
    ];

    internal static byte[] Input(WeaponCase c) => File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
        "tests/NEngine.Integration.Tests/Dogma/Fixtures",
        (c.Caracal ? "caracal-heavy-example-skills" : "rifter-example-skills") + ".request.json"));

    internal static StaticDataFixture Files(WeaponCase c, JsonArray changes)
    {
        var files = new StaticDataFixture();
        if (c.Attribute == 0) return files;
        var table = c.Unit ? "dogmaAttributes" : "typeDogma";
        var id = c.Unit ? c.Attribute : c.Type;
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
                var original = row.DeepClone();
                if (c.Unit) row["unitID"] = c.Value;
                else row["dogmaAttributes"]!.AsArray().Single(a =>
                    a!["attributeID"]!.GetValue<int>() == c.Attribute)!["value"] = c.Value;
                var altered = row.ToJsonString();
                changes.Add(new JsonObject { ["File"] = path, ["Line"] = index + 1,
                    ["OriginalRawLine"] = lines[index], ["AlteredRawLine"] = altered,
                    ["OriginalRecord"] = original, ["AlteredRecord"] = row.DeepClone(),
                    ["AttributeId"] = c.Attribute, ["Field"] = c.Unit ? "unitID" : "value" });
                lines[index] = altered; changed = true;
            }
            if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', lines));
        }
        Assert.NotEmpty(changes);
        // Retain original provenance fields; only sibling hashes affected by the unique control change.
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (!path.EndsWith("provenance.json", StringComparison.Ordinal)) continue;
            var prefix = path[..(path.LastIndexOf('/') + 1)];
            var affected = changes.OfType<JsonObject>().Where(change =>
                change["File"]!.GetValue<string>().StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (affected.Length == 0) continue;
            var provenance = JsonNode.Parse(files.Content[path])!.AsObject();
            foreach (var changedPath in affected.Select(change => change["File"]!.GetValue<string>()).Distinct())
            {
                var hash = StaticDataFixture.Hash(files.Content[changedPath]);
                if (provenance["tables"] is JsonObject tables)
                    tables[Path.GetFileNameWithoutExtension(changedPath)]!["sha256"] = hash;
                else provenance["sha256"] = hash;
            }
            files.Content[path] = Encoding.UTF8.GetBytes(provenance.ToJsonString());
        }
        files.Seal(provenance: false);
        return files;
    }
}
