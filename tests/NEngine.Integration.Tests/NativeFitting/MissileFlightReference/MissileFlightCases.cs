using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightReference;

internal sealed record MissileFlightCase(string Id, int Attribute = 0, bool SignatureUnit = false);

internal static class MissileFlightCases
{
    internal static readonly MissileFlightCase[] All =
    [
        new("caracal-original"), new("caracal-speed-zero", 37), new("caracal-lifetime-zero", 281),
        new("caracal-hp-zero", 9), new("caracal-speed-zero-signature-unit", 37, true),
    ];

    internal static byte[] Input() => WeaponCases.Input(new WeaponCase("caracal-original", Caracal: true));

    internal static StaticDataFixture Files(MissileFlightCase c, JsonArray changes)
    {
        var files = WeaponCases.Files(new WeaponCase(c.Id, Caracal: true, Type: 209,
            Attribute: c.Attribute), changes);
        if (!c.SignatureUnit) return files;
        var unitChanges = new JsonArray();
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (Path.GetFileNameWithoutExtension(path) != "dogmaAttributes") continue;
            var lines = Encoding.UTF8.GetString(files.Content[path]).Split('\n');
            var changed = false;
            for (var index = 0; index < lines.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(lines[index])) continue;
                var row = JsonNode.Parse(lines[index])!.AsObject();
                if (row["_key"]!.GetValue<int>() != 552) continue;
                var original = row.DeepClone();
                Assert.Equal(1, row["unitID"]!.GetValue<int>());
                row["unitID"] = 9;
                var altered = row.ToJsonString();
                unitChanges.Add(new JsonObject { ["File"] = path, ["Line"] = index + 1,
                    ["OriginalRawLine"] = lines[index], ["AlteredRawLine"] = altered,
                    ["OriginalRecord"] = original, ["AlteredRecord"] = row.DeepClone(),
                    ["AttributeId"] = 552, ["Field"] = "unitID" });
                lines[index] = altered; changed = true;
            }
            if (changed) files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', lines));
        }
        Assert.NotEmpty(unitChanges);
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (!path.EndsWith("provenance.json", StringComparison.Ordinal)) continue;
            var prefix = path[..(path.LastIndexOf('/') + 1)];
            var affected = unitChanges.Where(change => change!["File"]!.GetValue<string>()
                .StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (affected.Length == 0) continue;
            var provenance = JsonNode.Parse(files.Content[path])!;
            foreach (var changedPath in affected.Select(change => change!["File"]!.GetValue<string>()).Distinct())
            {
                var target = provenance["tables"] is null ? provenance
                    : provenance["tables"]![Path.GetFileNameWithoutExtension(changedPath)]!;
                target["sha256"] = StaticDataFixture.Hash(files.Content[changedPath]);
            }
            files.Content[path] = Encoding.UTF8.GetBytes(provenance.ToJsonString());
        }
        foreach (var change in unitChanges) changes.Add(change!.DeepClone());
        files.Seal(provenance: false);
        return files;
    }
}
