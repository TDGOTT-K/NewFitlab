using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CatalogLocalizationTests
{
    private static string Root()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "NEngine.slnx"))) root = root.Parent;
        return root.FullName;
    }

    private static JsonNode Fixture(string name) => JsonNode.Parse(File.ReadAllText(
        Path.Combine(Root(), "tests", "fixtures", "fit-eval-v1", name)))!;

    private static JsonNode Call(FittingRpcServer server, string method, JsonNode parameters)
        => JsonNode.Parse(server.ProcessLine(JsonSerializer.Serialize(
            new { jsonrpc = "2.0", id = 1, method, @params = parameters }, FitEvalContract.Json))!)!["result"]!;

    [Fact]
    public void LocalizationExtensionRetainsTheLegacyTablePrefixAndRequiresItsOwnVersion()
    {
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Combine(Root(), ".cache", "static", "current.bin");
        var bytes = File.ReadAllBytes(path);
        using var reader = new BinaryReader(new MemoryStream(bytes));
        Assert.Equal(0x4453464Eu, reader.ReadUInt32());
        Assert.Equal(1, reader.ReadInt32());
        Assert.Equal(Shared.Data.Build, reader.ReadInt32());
        Assert.Equal(Shared.Data.SourceSha256, reader.ReadString());
        int[] rowSizes = [Unsafe.SizeOf<TypeRow>(), Unsafe.SizeOf<TypeAttribute>(), Unsafe.SizeOf<TypeEffect>(),
            Unsafe.SizeOf<SkillRequirement>(), Unsafe.SizeOf<GroupRow>(), Unsafe.SizeOf<AttributeDef>(),
            Unsafe.SizeOf<EffectDef>(), Unsafe.SizeOf<Modifier>(), Unsafe.SizeOf<MutaplasmidRow>(),
            Unsafe.SizeOf<MutaRange>(), Unsafe.SizeOf<MutaMapping>(), 1];
        foreach (var size in rowSizes)
        {
            var count = reader.ReadInt32();
            reader.BaseStream.Seek((long)count * size, SeekOrigin.Current);
        }
        var prefixLength = (int)reader.BaseStream.Position;
        Assert.Equal(0x4E4C464Eu, reader.ReadUInt32());
        Assert.Equal(1, reader.ReadInt32());
        Assert.Contains("Re-run import", Assert.Throws<InvalidDataException>(
            () => StaticFormat.Read(bytes.AsSpan(0, prefixLength))).Message);
        bytes[prefixLength + 4] = 99;
        Assert.Throws<InvalidDataException>(() => StaticFormat.Read(bytes));
    }

    [Fact]
    public void SdeGoldensLockTypesAttributesUnitsAndMissingLanguages()
    {
        var server = new FittingRpcServer(new FittingSession(Shared.Data));
        foreach (var sample in Fixture("catalog.response.json").AsArray())
        {
            var result = Call(server, "catalog.type", sample!["request"]!);
            Assert.True(JsonNode.DeepEquals(sample["response"], result), sample["kind"]!.GetValue<string>());
            Assert.Equal(result["attributes"]!.AsObject().Select(p => p.Key),
                result["attributeInfo"]!.AsObject().Select(p => p.Key));
            var type = result["type"]!;
            if (sample["kind"]!.GetValue<string>() == "missing-language")
                Assert.InRange(type["names"]!.AsObject().Count, 1, 5);
            else Assert.Equal(6, type["names"]!.AsObject().Count);
            foreach (var name in type["names"]!.AsObject())
            {
                var query = new JsonObject { ["query"] = name.Value!.GetValue<string>(),
                    ["categoryId"] = type["categoryId"]!.DeepClone(), ["publishedOnly"] = false, ["limit"] = 500 };
                var search = Call(server, "catalog.search", query);
                Assert.Contains(search["types"]!.AsArray(), t => JsonNode.DeepEquals(type, t));
            }
        }
        var chinese = Fixture("localized-search.json");
        Assert.True(JsonNode.DeepEquals(chinese["response"], Call(server, "catalog.search", chinese["request"]!)));
    }

    [Fact]
    public void MultilingualPagingUsesTheExistingFiltersTotalsAndDeterministicEnglishOrder()
    {
        var catalog = new FittingCatalog(Shared.Data);
        var request = new CatalogSearchRequest("炮", Prefix: false, CategoryId: 7, Limit: 500);
        var full = catalog.Search(request);
        Assert.True(full.Total > 3);
        Assert.Equal(full.Types.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.TypeId), full.Types);
        var page = catalog.Search(request with { Offset = 1, Limit = 2 });
        Assert.Equal(full.Total, page.Total);
        Assert.Equal(1, page.Offset);
        Assert.Equal(full.Types.Skip(1).Take(2), page.Types);
        Assert.Equal(full.Types.Select(t => t.TypeId).Distinct().Count(), full.Types.Count);
        var beyond = catalog.Search(request with { Offset = full.Total });
        Assert.Empty(beyond.Types);
        Assert.Equal(full.Total, beyond.Total);
        Assert.All(full.Types, t => Assert.True(t.Published && t.CategoryId == 7));
        Assert.All(catalog.Search(request with { GroupId = full.Types[0].GroupId }).Types,
            t => Assert.Equal(full.Types[0].GroupId, t.GroupId));
        var repeated = new FittingCatalog(Shared.Data).Search(request);
        Assert.Equal(full.Total, repeated.Total);
        Assert.Equal(JsonSerializer.Serialize(full, FitEvalContract.Json),
            JsonSerializer.Serialize(repeated, FitEvalContract.Json));
    }
}
