using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponReloadPreconditions;

internal static class ReloadPreconditionFixture
{
    internal static StaticDataFixture Files(int group = 55, bool missile = false,
        bool capacity = true, bool volume = true, bool dogma = false, double value = 1)
    {
        var files = FinalWeaponFixture.Files(missile);
        ApplicationFixture.Group(files, 20, group, 7);
        if (capacity) Explicit(20, 38, "capacity");
        if (volume) Explicit(30, 161, "volume");
        return files;

        void Explicit(int type, int attribute, string field)
        {
            if (dogma) Value(files, type, attribute, value);
            else WeaponSourceFixture.Edit(files, "types", type, r => r[field] = value);
        }
    }

    internal static void Value(StaticDataFixture files, int type, int attribute, double value)
        => WeaponSourceFixture.Edit(files, "typeDogma", type, row =>
        {
            var values = row["dogmaAttributes"]!.AsArray();
            var entry = values.SingleOrDefault(a => a!["attributeID"]!.GetValue<int>() == attribute);
            if (entry is null) values.Add(new JsonObject { ["attributeID"] = attribute, ["value"] = value });
            else entry["value"] = value;
        });

    // Derived public control only: change every occurrence, never any checked-in source/frozen byte.
    internal static void RemovePublicCapacity(StaticDataFixture files, int type)
    {
        var occurrences = 0;
        var changed = new List<string>();
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (Path.GetFileNameWithoutExtension(path) != "types") continue;
            var lines = Encoding.UTF8.GetString(files.Content[path]).Split('\n');
            var affected = false;
            for (var i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var row = JsonNode.Parse(lines[i])!.AsObject();
                if (row["_key"]!.GetValue<int>() != type) continue;
                var original = row.DeepClone();
                Assert.True(row.Remove("capacity")); occurrences++;
                var restored = row.DeepClone(); restored["capacity"] = original["capacity"]!.DeepClone();
                Assert.True(JsonNode.DeepEquals(original, restored));
                lines[i] = row.ToJsonString();
                affected = true;
            }
            if (!affected) continue;
            changed.Add(path); files.Content[path] = Encoding.UTF8.GetBytes(string.Join('\n', lines));
        }
        Assert.True(occurrences > 0);
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (!path.EndsWith("provenance.json", StringComparison.Ordinal)) continue;
            var prefix = path[..(path.LastIndexOf('/') + 1)];
            var affected = changed.Where(p => p.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (affected.Length == 0) continue;
            var row = JsonNode.Parse(files.Content[path])!.AsObject();
            foreach (var file in affected)
            {
                var target = row["tables"] is JsonObject tables
                    ? tables[Path.GetFileNameWithoutExtension(file)]! : row;
                target["sha256"] = StaticDataFixture.Hash(files.Content[file]);
            }
            files.Content[path] = Encoding.UTF8.GetBytes(row.ToJsonString());
        }
        files.Seal(provenance: false);
    }
}
