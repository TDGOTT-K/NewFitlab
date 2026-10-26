using System.IO.Compression;
using System.Text.Json;
using NEngine.Data;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MarketSdeTests
{
    [Fact]
    public void EveryOfficialNodeNameParentAndTypeMembershipMatchesThePinnedImportSource()
    {
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "data/source-lock.json")));
        var path = Environment.GetEnvironmentVariable("NENGINE_SDE_ZIP") ?? Path.Join(ScenarioStdioClient.Root,
            ".cache/sde", Path.GetFileName(source.RootElement.GetProperty("sourceUrl").GetString()!));
        using var zip = ZipFile.OpenRead(path);
        var service = new MarketTaxonomy(Shared.Data);
        var graph = service.Groups(new(MarketTaxonomy.Version));
        Assert.Equal(source.RootElement.GetProperty("sha256").GetString(), graph.DataSourceSha256);
        var nodes = graph.Nodes.ToDictionary(n => n.MarketGroupId);
        var nodeCount = 0; var typeCount = 0; var memberCount = 0;
        foreach (var row in Rows(zip, "marketGroups"))
        {
            var node = nodes[row.GetProperty("_key").GetInt32()]; nodeCount++;
            int? parent = row.TryGetProperty("parentGroupID", out var id) ? id.GetInt32() : null;
            Assert.Equal(parent, node.ParentGroupId);
            var names = row.GetProperty("name");
            foreach (var language in Enum.GetValues<SdeLanguage>())
            {
                var key = language.ToString().ToLowerInvariant();
                Assert.Equal(names.TryGetProperty(key, out var text), node.Names.ContainsKey(key));
                if (text.ValueKind != JsonValueKind.Undefined) Assert.Equal(text.GetString(), node.Names[key]);
            }
        }
        foreach (var row in Rows(zip, "types"))
        {
            var id = row.GetProperty("_key").GetInt32(); typeCount++;
            Assert.True(Shared.Data.TryGetType(id, out _));
            var hasMarket = row.TryGetProperty("marketGroupID", out var market);
            Assert.Equal(hasMarket, Shared.Data.TryGetTypeMarketGroup(id, out var actual));
            if (hasMarket)
            {
                Assert.Equal(market.GetInt32(), actual); Assert.True(nodes.ContainsKey(actual)); memberCount++;
            }
        }
        Assert.Equal(nodes.Count, nodeCount); Assert.Equal(Shared.Data.Types.Length, typeCount);
        Assert.Equal(19786, memberCount);
    }

    private static IEnumerable<JsonElement> Rows(ZipArchive zip, string table)
    {
        using var reader = new StreamReader(zip.Entries.Single(e => e.Name == table + ".jsonl").Open());
        while (reader.ReadLine() is { } line)
        {
            using var document = JsonDocument.Parse(line);
            yield return document.RootElement;
        }
    }
}
