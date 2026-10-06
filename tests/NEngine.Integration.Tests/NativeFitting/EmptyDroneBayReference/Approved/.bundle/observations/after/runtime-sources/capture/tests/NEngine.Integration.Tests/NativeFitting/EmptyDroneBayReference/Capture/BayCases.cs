using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;

internal sealed record BayCase(string Id, string? ExplicitRange, string? Count, bool Bound, string? Final);

internal static class BayCases
{
    internal const string InputPath = "docs/requests/T168/inputs/gun-missile.json";
    internal const string InputHash = "40f332eacb199af6147dc16332aadb93b8626d4a3ee762ba9f96158b01c64bad";
    internal static readonly BayCase[] All =
    [
        new("natural", null, null, false, null),
        new("range-upper", "1000000000.0", null, false, null),
        new("range-over", "1000000000.0000001", null, false, null),
        new("count-intmax", null, "2147483647", false, null),
        new("count-intmax-plus-one", null, "2147483648", false, null),
        new("final-zero", null, null, true, null),
        new("final-minus-zero", null, null, true, "-0.0"),
        new("final-negative", null, null, true, "-1.0"),
        new("count-over-final-negative", null, "2147483648", true, "-1.0"),
    ];

    internal static byte[] Input()
    {
        var bytes = File.ReadAllBytes(Path.Combine(StaticDataFixture.Root, InputPath));
        Assert.Equal(InputHash, StaticDataFixture.Hash(bytes));
        return bytes;
    }

    internal static JsonArray Apply(StaticDataFixture files, BayCase c)
    {
        var declared = JsonNode.Parse(File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
            "docs/requests/T174/controls", c.Id + ".json")));
        BayJson.Equal(declared, BayJson.Node(c), c.Id + "/declared-control");
        var changes = new JsonArray();
        if (c.ExplicitRange is not null)
            Change(files, changes, "typeDogma", 1373, "dogmaAttributes/458/value", "20000.0",
                c.ExplicitRange, raw =>
                {
                    using var row = JsonDocument.Parse(raw);
                    var value = Assert.Single(row.RootElement.GetProperty("dogmaAttributes").EnumerateArray(),
                        a => a.GetProperty("attributeID").GetInt32() == 458);
                    var old = value.GetRawText();
                    var updated = Token(old, "value", "20000.0", c.ExplicitRange);
                    return ReplaceOnce(raw, old, updated);
                });
        if (c.Count is not null)
            Change(files, changes, "dogmaAttributes", 352, "defaultValue", "0.0", c.Count,
                raw => Token(raw, "defaultValue", "0.0", c.Count));
        if (c.Bound)
            Change(files, changes, "dogmaAttributes", 458, "maxAttributeID", null, "459", raw =>
            {
                using var document = JsonDocument.Parse(raw);
                Assert.False(document.RootElement.TryGetProperty("maxAttributeID", out _));
                var end = raw.LastIndexOf('}');
                return raw[..end] + ", \"maxAttributeID\": 459" + raw[end..];
            });
        if (c.Final is not null)
            Change(files, changes, "dogmaAttributes", 459, "defaultValue", "0.0", c.Final,
                raw => Token(raw, "defaultValue", "0.0", c.Final));
        if (changes.Count != 0) files.Seal();
        VerifyControls(files, c);
        return changes;
    }

    private static string Token(string raw, string field, string old, string replacement)
    {
        var pattern = new Regex("(\"" + field + "\"\\s*:\\s*)(-?[0-9]+(?:\\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)");
        var match = Assert.Single(pattern.Matches(raw).Cast<Match>());
        Assert.Equal(old, match.Groups[2].Value);
        var token = match.Groups[2];
        return raw[..token.Index] + replacement + raw[(token.Index + token.Length)..];
    }

    private static string ReplaceOnce(string raw, string old, string replacement)
    {
        var index = raw.IndexOf(old, StringComparison.Ordinal);
        Assert.True(index >= 0);
        Assert.Equal(-1, raw.IndexOf(old, index + old.Length, StringComparison.Ordinal));
        return raw[..index] + replacement + raw[(index + old.Length)..];
    }

    private static void Change(StaticDataFixture files, JsonArray changes, string table, int id,
        string field, string? old, string replacement, Func<string, string> transform)
    {
        var hits = Occurrences(files, table, id);
        var hit = Assert.Single(hits);
        var updated = transform(hit.Line.Value);
        files.Content[hit.Path] = Encoding.UTF8.GetBytes(hit.Text[..hit.Line.Index] + updated
            + hit.Text[(hit.Line.Index + hit.Line.Length)..]);
        var newHits = Occurrences(files, table, id);
        var newHit = Assert.Single(newHits);
        Assert.Equal(hit.Path, newHit.Path); Assert.Equal(hit.Number, newHit.Number);
        Assert.Equal(updated, newHit.Line.Value);
        changes.Add(BayJson.Node(new
        {
            Path = hit.Path, Line = hit.Number, Table = table, Id = id, Field = field,
            OldToken = old, NewToken = replacement,
            OldOccurrenceCount = hits.Count, NewOccurrenceCount = newHits.Count,
            OldRawLine = hit.Line.Value, NewRawLine = updated,
            OldRecord = JsonNode.Parse(hit.Line.Value), NewRecord = JsonNode.Parse(updated),
            OriginalFileSha256 = StaticDataFixture.Hash(File.ReadAllBytes(Path.Combine(
                StaticDataFixture.DirectoryPath, "files", hit.Path))),
        }));
    }

    private static List<(string Path, string Text, Match Line, int Number)> Occurrences(
        StaticDataFixture files, string table, int id)
    {
        var hits = new List<(string Path, string Text, Match Line, int Number)>();
        foreach (var path in files.Content.Keys)
        {
            var basename = Path.GetFileNameWithoutExtension(path);
            if (!path.EndsWith(".jsonl", StringComparison.Ordinal)
                || !(basename == table || table == "dogmaAttributes" && basename == "attributes")) continue;
            var text = Encoding.UTF8.GetString(files.Content[path]);
            var number = 0;
            foreach (Match line in Regex.Matches(text, "[^\\r\\n]+"))
            {
                number++;
                using var row = JsonDocument.Parse(line.Value);
                if (row.RootElement.GetProperty("_key").GetInt32() == id) hits.Add((path, text, line, number));
            }
        }
        return hits;
    }

    private static void VerifyControls(StaticDataFixture files, BayCase c)
    {
        var data = files.Admit();
        var character = data.TypeDogma.Single(d => d.Record.Id == 1373);
        var range = Assert.Single(character.Attributes, a => a.AttributeId == 458);
        var expected = double.Parse(c.ExplicitRange ?? "20000.0", CultureInfo.InvariantCulture);
        StaticDataFixture.Bits(expected, range.Value);
        Assert.True(range.Value > 0);
        Assert.DoesNotContain(character.Attributes, a => a.AttributeId == 459);
        var definition = data.Attributes.Single(a => a.Record.Id == 458);
        Assert.Equal(1, definition.UnitId);
        Assert.Equal(c.Bound ? 459 : (int?)null, definition.MaxAttributeId);
        var bound = data.Attributes.Single(a => a.Record.Id == 459);
        Assert.Equal(1, bound.UnitId); Assert.Null(bound.MinAttributeId); Assert.Null(bound.MaxAttributeId);
        StaticDataFixture.Bits(double.Parse(c.Final ?? "0.0", CultureInfo.InvariantCulture), bound.DefaultValue);
        StaticDataFixture.Bits(double.Parse(c.Count ?? "0.0", CultureInfo.InvariantCulture),
            data.Attributes.Single(a => a.Record.Id == 352).DefaultValue);
        if (c.Id == "range-over")
            Assert.Equal(BitConverter.DoubleToInt64Bits(1e9) + 1, BitConverter.DoubleToInt64Bits(range.Value));
    }
}
