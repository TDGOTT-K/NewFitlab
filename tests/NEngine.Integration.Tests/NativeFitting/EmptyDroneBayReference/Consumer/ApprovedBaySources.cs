using System.Text.Json.Nodes;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference.Consumer;

internal static class ApprovedBaySources
{
    internal static object Control(BayCase c, StaticDataFixture files, JsonArray changes)
    {
        var original = new StaticDataFixture();
        return new
        {
            Case = c, Changes = changes, InputSha256 = BayCases.InputHash,
            OriginalManifestSha256 = StaticDataFixture.Hash(original.ManifestBytes),
            DerivedManifestSha256 = StaticDataFixture.Hash(files.ManifestBytes),
            OriginalFiles = original.Manifest["files"], DerivedFiles = files.Manifest["files"],
        };
    }

    internal static void Verify(StaticDataFixture original, StaticDataFixture derived, JsonArray changes, string id)
    {
        Assert.Equal(31, original.Content.Count); Assert.Equal(31, derived.Content.Count);
        Assert.Equal(original.Content.Keys, derived.Content.Keys);
        (int Id, string Field, string? Old, string New)[] expected = id switch
        {
            "natural" => Array.Empty<(int Id, string Field, string? Old, string New)>(),
            "range-upper" => [(1373, "dogmaAttributes/458/value", "20000.0", "1000000000.0")],
            "range-over" => [(1373, "dogmaAttributes/458/value", "20000.0", "1000000000.0000001")],
            "count-intmax" => [(352, "defaultValue", "0.0", "2147483647")],
            "count-intmax-plus-one" => [(352, "defaultValue", "0.0", "2147483648")],
            "final-zero" => [(458, "maxAttributeID", null, "459")],
            "final-minus-zero" => [(458, "maxAttributeID", null, "459"), (459, "defaultValue", "0.0", "-0.0")],
            "final-negative" => [(458, "maxAttributeID", null, "459"), (459, "defaultValue", "0.0", "-1.0")],
            "count-over-final-negative" => [(352, "defaultValue", "0.0", "2147483648"),
                (458, "maxAttributeID", null, "459"), (459, "defaultValue", "0.0", "-1.0")],
            _ => throw new InvalidOperationException(id),
        };
        Assert.Equal(expected.Length, changes.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            var change = changes[i]!; var item = expected[i];
            Assert.Equal(item.Id, change["Id"]!.GetValue<int>());
            Assert.Equal(item.Field, change["Field"]!.GetValue<string>());
            Assert.Equal(item.Old, change["OldToken"]?.GetValue<string>());
            Assert.Equal(item.New, change["NewToken"]!.GetValue<string>());
            Assert.Equal(1, change["OldOccurrenceCount"]!.GetValue<int>());
            Assert.Equal(1, change["NewOccurrenceCount"]!.GetValue<int>());
            var path = change["Path"]!.GetValue<string>(); var line = change["Line"]!.GetValue<int>();
            Assert.Equal(StaticDataFixture.Lines(original.Content[path])[line - 1],
                change["OldRawLine"]!.GetValue<string>());
            Assert.Equal(StaticDataFixture.Lines(derived.Content[path])[line - 1],
                change["NewRawLine"]!.GetValue<string>());
            Assert.Equal(StaticDataFixture.Hash(original.Content[path]),
                change["OriginalFileSha256"]!.GetValue<string>());
            ApprovedBayJson.Equal(JsonNode.Parse(change["OldRawLine"]!.GetValue<string>()),
                change["OldRecord"], "old-source-record");
            ApprovedBayJson.Equal(JsonNode.Parse(change["NewRawLine"]!.GetValue<string>()),
                change["NewRecord"], "new-source-record");
        }
    }

    internal static object Coverage(StaticDataFixture files)
    {
        var records = new List<object>(); var first = new Dictionary<(string Table, int Id), string>();
        foreach (var entry in files.Manifest["files"]!.AsArray())
        {
            var path = entry!["path"]!.GetValue<string>();
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)) continue;
            var table = Path.GetFileNameWithoutExtension(path);
            if (table == "attributes") table = "dogmaAttributes";
            var number = 0;
            foreach (var raw in StaticDataFixture.Lines(files.Content[path]))
            {
                number++; var row = JsonNode.Parse(raw)!; var id = row["_key"]!.GetValue<int>();
                var merged = first.TryAdd((table, id), path + ":" + number);
                records.Add(new { Table = table, Id = id, Path = path, Line = number, RawLine = raw,
                    Record = row, StoredFirst = merged, FirstOccurrence = first[(table, id)] });
            }
        }
        return new { Kind = "complete-store-source-inventory-not-read-trace", Records = records,
            UniqueRecords = first.Count };
    }
}
