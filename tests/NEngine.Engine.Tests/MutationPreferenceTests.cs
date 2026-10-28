using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json;
using NEngine.Data;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MutationPreferenceTests
{
    [Fact]
    public void EveryOfficialRangePreservesSourceOverrideOrAbsenceWithoutReplacingAttributeDef()
    {
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "data/source-lock.json")));
        var path = Environment.GetEnvironmentVariable("NENGINE_SDE_ZIP") ?? Path.Join(ScenarioStdioClient.Root,
            ".cache/sde", Path.GetFileName(source.RootElement.GetProperty("sourceUrl").GetString()!));
        using var zip = ZipFile.OpenRead(path);
        using var reader = new StreamReader(zip.Entries.Single(e => e.Name == "dynamicItemAttributes.jsonl").Open());
        Assert.Equal(source.RootElement.GetProperty("sha256").GetString(), Shared.Data.SourceSha256);
        int total = 0, present = 0, absent = 0, lower = 0, higher = 0;
        while (reader.ReadLine() is { } line)
        {
            using var document = JsonDocument.Parse(line);
            var row = document.RootElement;
            var id = row.GetProperty("_key").GetInt32();
            Assert.True(Shared.Data.TryGetMutaplasmid(id, out var rule));
            var ranges = Shared.Data.MutaRanges(rule).ToArray();
            foreach (var entry in row.GetProperty("attributeIDs").EnumerateArray())
            {
                total++;
                var attribute = entry.GetProperty("_key").GetInt32();
                var range = Assert.Single(ranges, r => r.AttributeId == attribute);
                Assert.Equal(entry.GetProperty("min").GetDouble(), range.Min);
                Assert.Equal(entry.GetProperty("max").GetDouble(), range.Max);
                bool? expected = entry.TryGetProperty("highIsGood", out var flag) ? flag.GetBoolean() : null;
                Assert.Equal(expected, Shared.Data.MutaHighIsGoodOverride(id, attribute));
                if (expected is { } value)
                {
                    present++;
                    Assert.NotEqual(value, Shared.Data.Attribute(attribute).HighIsGood);
                    if (value) { Assert.Equal(73, attribute); higher++; }
                    else { Assert.Equal(20, attribute); lower++; }
                }
                else absent++;
            }
        }
        Assert.Equal((2124, 12, 2112, 6, 6), (total, present, absent, lower, higher));
    }

    [Fact]
    public void BinaryRoundTripRetainsFalseTrueAndAbsenceWithoutChangingRangeLayout()
    {
        var tables = new StaticTables
        {
            Mutaplasmids = [new(47699, 0, 2, 0, 0), new(52228, 2, 1, 0, 0)],
            MutaRanges = [new(6, 0.8, 1.2), new(20, 0.5, 1.5), new(73, 0.7, 1.3)],
            MutaPreferences = [new(47699, 20, false), new(52228, 73, true)],
        };
        using var stream = new MemoryStream();
        StaticFormat.Write(tables, stream);
        var decoded = StaticFormat.Read(stream.ToArray());
        var data = StaticData.FromTables(decoded);
        Assert.Equal(20, Marshal.SizeOf<MutaRange>());
        Assert.Equal(tables.MutaRanges, decoded.MutaRanges);
        Assert.Equal(tables.MutaPreferences, decoded.MutaPreferences);
        Assert.False(data.MutaHighIsGoodOverride(47699, 20));
        Assert.True(data.MutaHighIsGoodOverride(52228, 73));
        Assert.Null(data.MutaHighIsGoodOverride(47699, 6));
    }
}
