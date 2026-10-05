using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ReloadReference;

internal sealed record ReloadCase(string Id, bool Caracal = true, double? Capacity = null,
    double? Volume = null, double? Reload = null, double? Rate = null, bool RemoveCapacity = false,
    int? ReloadUnit = null);

internal static class ReloadCases
{
    internal static readonly ReloadCase[] All =
    [
        new("rifter-original", Caracal: false), new("caracal-original"),
        new("caracal-decimal-03-01", Capacity: 0.3, Volume: 0.1),
        new("caracal-capacity-zero", Capacity: 0),
        new("caracal-capacity-below-charge", Capacity: 0.02),
        new("caracal-reload-negative", Reload: -1),
        new("caracal-charge-rate-two", Rate: 2),
        new("caracal-no-explicit-capacity", RemoveCapacity: true),
        new("caracal-capacity-zero-reload-unit", Capacity: 0, ReloadUnit: 107),
    ];

    internal static byte[] Input(ReloadCase c) => WeaponCases.Input(new(c.Id, c.Caracal));

    internal static StaticDataFixture Files(ReloadCase c, JsonArray changes)
    {
        var files = new StaticDataFixture();
        if (c.Capacity.HasValue || c.RemoveCapacity)
            Edit("types", 501, "capacity", null, c.Capacity, 0.9, c.RemoveCapacity);
        if (c.Volume.HasValue) Edit("types", 209, "volume", null, c.Volume, 0.03, false);
        if (c.Reload.HasValue) Edit("typeDogma", 501, "value", 1795, c.Reload, 10000, false);
        if (c.Rate.HasValue) Edit("typeDogma", 501, "value", 56, c.Rate, 1, false);
        if (c.ReloadUnit.HasValue)
            Edit("dogmaAttributes", 1795, "unitID", null, c.ReloadUnit, 101, false);
        if (changes.Count == 0) return files;
        Provenance(files, changes);
        files.Seal(provenance: false);
        return files;

        void Edit(string table, int id, string field, int? attribute, double? value,
            double expected, bool remove)
        {
            var expectedOccurrences = files.Content.Where(p => Path.GetFileNameWithoutExtension(p.Key) == table)
                .Sum(p => StaticDataFixture.Lines(p.Value).Count(l =>
                    JsonNode.Parse(l)!["_key"]!.GetValue<int>() == id));
            Assert.True(expectedOccurrences > 0);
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
                    var target = Target(row, attribute);
                    StaticDataFixture.Bits(expected, target[field]!.GetValue<double>());
                    if (remove) Assert.True(target.Remove(field));
                    else target[field] = value!.Value;
                    var normalized = row.DeepClone().AsObject();
                    Target(normalized, attribute)[field] = Target(original, attribute)[field]!.DeepClone();
                    HullJson.Equal(original, normalized, "unique-control/" + table + "/" + id);
                    var altered = row.ToJsonString();
                    changes.Add(new JsonObject { ["File"] = path, ["Line"] = index + 1,
                        ["Table"] = table, ["Id"] = id, ["AttributeId"] = attribute,
                        ["Field"] = field, ["Removed"] = remove,
                        ["OriginalRawLine"] = lines[index], ["AlteredRawLine"] = altered,
                        ["OriginalRecord"] = original, ["AlteredRecord"] = row.DeepClone() });
                    lines[index] = altered; count++; changed = true;
                }
                if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', lines));
            }
            Assert.Equal(expectedOccurrences, count);
        }
    }

    private static JsonObject Target(JsonObject row, int? attribute) => attribute.HasValue
        ? row["dogmaAttributes"]!.AsArray().Single(a =>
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
