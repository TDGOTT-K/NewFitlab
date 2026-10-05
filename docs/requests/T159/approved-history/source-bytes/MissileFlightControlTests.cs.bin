using System.Text;
using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightReference;

public sealed class MissileFlightControlTests
{
    [Theory]
    [MemberData(nameof(MissileFlightReferenceTests.Cases), MemberType = typeof(MissileFlightReferenceTests))]
    public void Every_occurrence_only_changes_declared_fields_and_related_provenance(string id)
    {
        var c = MissileFlightCases.All.Single(c => c.Id == id);
        var original = new StaticDataFixture();
        var changes = new JsonArray();
        var files = MissileFlightCases.Files(c, changes);
        var occurrences = new List<(string File, int Line, int Attribute)>();
        foreach (var (path, bytes) in original.Content)
        {
            var table = Path.GetFileNameWithoutExtension(path);
            var lines = Encoding.UTF8.GetString(bytes).Split('\n');
            for (var index = 0; index < lines.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(lines[index]) || !path.EndsWith(".jsonl", StringComparison.Ordinal))
                    continue;
                var row = JsonNode.Parse(lines[index])!;
                if (c.Attribute != 0 && table == "typeDogma" && row["_key"]!.GetValue<int>() == 209)
                    occurrences.Add((path, index + 1, c.Attribute));
                if (c.SignatureUnit && table == "dogmaAttributes" && row["_key"]!.GetValue<int>() == 552)
                    occurrences.Add((path, index + 1, 552));
            }
        }
        Assert.Equal(occurrences.Count, changes.Count);
        foreach (var occurrence in occurrences)
        {
            var entry = Assert.Single(changes, change =>
                change!["File"]!.GetValue<string>() == occurrence.File
                && change["Line"]!.GetValue<int>() == occurrence.Line
                && change["AttributeId"]!.GetValue<int>() == occurrence.Attribute)!;
            var before = entry["OriginalRecord"]!.DeepClone();
            var after = entry["AlteredRecord"]!.DeepClone();
            var originalLine = Encoding.UTF8.GetString(original.Content[occurrence.File]).Split('\n')
                [occurrence.Line - 1];
            var actualLine = Encoding.UTF8.GetString(files.Content[occurrence.File]).Split('\n')
                [occurrence.Line - 1];
            Assert.Equal(originalLine, entry["OriginalRawLine"]!.GetValue<string>());
            Assert.Equal(actualLine, entry["AlteredRawLine"]!.GetValue<string>());
            HullJson.Equal(before, JsonNode.Parse(originalLine), "original-raw");
            HullJson.Equal(after, JsonNode.Parse(actualLine), "altered-raw");
            if (occurrence.Attribute == 552)
            {
                Assert.Equal(1, before["unitID"]!.GetValue<int>());
                Assert.Equal(9, after["unitID"]!.GetValue<int>());
                StaticDataFixture.Bits(100, Number(after["defaultValue"]!));
                after["unitID"] = before["unitID"]!.DeepClone();
            }
            else
            {
                JsonNode Value(JsonNode row) => row["dogmaAttributes"]!.AsArray().Single(a =>
                    a!["attributeID"]!.GetValue<int>() == c.Attribute)!;
                StaticDataFixture.Bits(c.Attribute switch { 37 => 4300, 281 => 6500, 9 => 120, _ => -1 },
                    Number(Value(before)["value"]!));
                StaticDataFixture.Bits(0, Number(Value(after)["value"]!));
                Value(after)["value"] = Value(before)["value"]!.DeepClone();
            }
            HullJson.Equal(before, after, "only-declared-field");
        }
        foreach (var (path, bytes) in original.Content)
        {
            if (changes.Any(entry => entry!["File"]!.GetValue<string>() == path)) continue;
            var prefix = path[..(path.LastIndexOf('/') + 1)];
            var affected = changes.Where(entry => entry!["File"]!.GetValue<string>()
                .StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            if (path.EndsWith("provenance.json", StringComparison.Ordinal) && affected.Length != 0)
            {
                var before = JsonNode.Parse(bytes)!;
                var after = JsonNode.Parse(files.Content[path])!;
                foreach (var changedPath in affected.Select(entry => entry!["File"]!.GetValue<string>()).Distinct())
                {
                    var table = Path.GetFileNameWithoutExtension(changedPath);
                    var target = after["tables"] is null ? after : after["tables"]![table]!;
                    var source = before["tables"] is null ? before : before["tables"]![table]!;
                    Assert.Equal(StaticDataFixture.Hash(files.Content[changedPath]),
                        target["sha256"]!.GetValue<string>());
                    target["sha256"] = source["sha256"]!.DeepClone();
                }
                HullJson.Equal(before, after, "provenance-only-sibling-hash");
            }
            else Assert.Equal(bytes, files.Content[path]);
        }
        Assert.Equal(MissileFlightReferenceTests.Expected(id)["InputSha256"]!.GetValue<string>(),
            StaticDataFixture.Hash(MissileFlightCases.Input()));
        if (c.Attribute == 0) Assert.Equal(original.ManifestBytes, files.ManifestBytes);
        Assert.Equal(31, files.Content.Count);
    }

    private static double Number(JsonNode node) => JsonNode.Parse(node.ToJsonString())!.GetValue<double>();
}
