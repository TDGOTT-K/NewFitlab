using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponReference;

internal static class FinalWeaponControls
{
    internal static void Verify(WeaponCase c, StaticDataFixture files, JsonArray changes)
    {
        var original = new StaticDataFixture();
        Assert.Equal(31, original.Content.Count);
        var occurrences = new List<(string File, int Line, string Raw)>();
        if (c.Attribute != 0)
            foreach (var (path, bytes) in original.Content)
            {
                if (Path.GetFileNameWithoutExtension(path) != "typeDogma") continue;
                var lines = Encoding.UTF8.GetString(bytes).Split('\n');
                for (var index = 0; index < lines.Length; index++)
                    if (!string.IsNullOrWhiteSpace(lines[index])
                        && JsonNode.Parse(lines[index])!["_key"]!.GetValue<int>() == c.Type)
                        occurrences.Add((path, index + 1, lines[index]));
            }
        Assert.Equal(c.Attribute == 0 ? 0 : 1, occurrences.Count);
        Assert.Equal(occurrences.Count, changes.Count);
        foreach (var (path, line, raw) in occurrences)
        {
            var change = Assert.Single(changes, e => e!["File"]!.GetValue<string>() == path
                && e["Line"]!.GetValue<int>() == line)!;
            Assert.Equal(raw, change["OriginalRawLine"]!.GetValue<string>());
            var altered = Encoding.UTF8.GetString(files.Content[path]).Split('\n')[line - 1];
            Assert.Equal(altered, change["AlteredRawLine"]!.GetValue<string>());
            HullJson.Equal(JsonNode.Parse(raw), change["OriginalRecord"], "original/raw-record");
            HullJson.Equal(JsonNode.Parse(altered), change["AlteredRecord"], "altered/raw-record");
            var before = JsonNode.Parse(raw)!;
            var after = JsonNode.Parse(altered)!;
            JsonNode Value(JsonNode row) => row["dogmaAttributes"]!.AsArray().Single(a =>
                a!["attributeID"]!.GetValue<int>() == c.Attribute)!;
            var expectedBefore = c.Attribute switch { 292 => 5, 160 => 417, 654 => 140, _ => -1 };
            StaticDataFixture.Bits(expectedBefore, Value(before)["value"]!.GetValue<double>());
            StaticDataFixture.Bits(c.Value, Value(after)["value"]!.GetValue<double>());
            Value(after)["value"] = Value(before)["value"]!.DeepClone();
            HullJson.Equal(before, after, c.Id + "/only-value-changed");
            var oldLines = Encoding.UTF8.GetString(original.Content[path]).Split('\n');
            var newLines = Encoding.UTF8.GetString(files.Content[path]).Split('\n');
            Assert.Equal(oldLines.Length, newLines.Length);
            newLines[line - 1] = oldLines[line - 1];
            Assert.Equal(original.Content[path], Encoding.UTF8.GetBytes(string.Join('\n', newLines)));
        }
        foreach (var (path, bytes) in original.Content)
        {
            if (occurrences.Any(e => e.File == path)) continue;
            var prefix = path[..(path.LastIndexOf('/') + 1)];
            var affected = occurrences.Where(e => e.File.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (path.EndsWith("provenance.json", StringComparison.Ordinal) && affected.Length != 0)
            {
                var before = JsonNode.Parse(bytes)!;
                var after = JsonNode.Parse(files.Content[path])!;
                foreach (var changedPath in affected.Select(e => e.File).Distinct())
                {
                    var table = Path.GetFileNameWithoutExtension(changedPath);
                    var target = after["tables"] is null ? after : after["tables"]![table]!;
                    var source = before["tables"] is null ? before : before["tables"]![table]!;
                    Assert.Equal(StaticDataFixture.Hash(files.Content[changedPath]),
                        target["sha256"]!.GetValue<string>());
                    target["sha256"] = source["sha256"]!.DeepClone();
                }
                HullJson.Equal(before, after, c.Id + "/provenance-only-sibling-hash");
            }
            else Assert.Equal(bytes, files.Content[path]);
        }
        if (c.Attribute == 0) Assert.Equal(original.ManifestBytes, files.ManifestBytes);
    }
}
