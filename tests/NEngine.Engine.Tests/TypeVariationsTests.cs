using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Data.Import;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class TypeVariationsTests
{
    private static TypeVariations Service(StaticData data) => new(data, new FittingCatalog(data));

    [Fact]
    public void EveryPinnedTypeRelationshipPublicationFilterAndMetaGroupNameMatchesOfficialSource()
    {
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "data/source-lock.json")));
        var path = Environment.GetEnvironmentVariable("NENGINE_SDE_ZIP") ?? Path.Join(ScenarioStdioClient.Root,
            ".cache/sde", Path.GetFileName(source.RootElement.GetProperty("sourceUrl").GetString()!));
        using var file = File.OpenRead(path);
        Assert.Equal(source.RootElement.GetProperty("sha256").GetString(),
            Convert.ToHexStringLower(SHA256.HashData(file)));
        Assert.Equal(source.RootElement.GetProperty("sha256").GetString(), Shared.Data.SourceSha256);
        Assert.Equal(source.RootElement.GetProperty("buildNumber").GetInt32(), Shared.Data.Build);
        using var zip = ZipFile.OpenRead(path);
        var types = Rows(zip, "types"); var groups = Rows(zip, "metaGroups");
        var children = types.Values.Where(r => r.TryGetProperty("variationParentTypeID", out _))
            .GroupBy(r => r.GetProperty("variationParentTypeID").GetInt32())
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.GetProperty("_key").GetInt32()).ToArray());
        var service = Service(Shared.Data); var present = 0;
        foreach (var (id, raw) in types)
        {
            var actual = service.Describe(new(TypeVariations.Version, id, false));
            var parent = raw.TryGetProperty("variationParentTypeID", out var p) ? (int?)p.GetInt32() : null;
            var meta = raw.TryGetProperty("metaGroupID", out var m) ? (int?)m.GetInt32() : null;
            Assert.Equal(parent, actual.Selected.VariationParentTypeId);
            Assert.Equal(parent, actual.Parent?.Type.TypeId);
            Assert.Equal(meta, actual.Selected.MetaGroup?.MetaGroupId);
            Assert.Equal(parent is not null || meta is not null, Shared.Data.TryGetTypeVariation(id, out _));
            if (parent is not null || meta is not null) present++;
            if (meta is { } groupId)
            {
                var actualGroup = Assert.IsType<CatalogMetaGroup>(actual.Selected.MetaGroup);
                var names = groups[groupId].GetProperty("name");
                var languages = new[] { "en", "zh", "ja", "de", "ru", "fr" }
                    .Where(language => names.TryGetProperty(language, out _)).ToArray();
                Assert.Equal(languages.Length, actualGroup.Names.Count);
                foreach (var language in languages)
                    Assert.Equal(names.GetProperty(language).GetString(), actualGroup.Names[language]);
            }
            var declared = children.GetValueOrDefault(id) ?? [];
            Assert.Equal(declared.Select(r => r.GetProperty("_key").GetInt32()),
                actual.Children.Select(c => c.Type.TypeId));
            Assert.Equal(declared.Where(r => r.TryGetProperty("published", out var published) && published.GetBoolean())
                .Select(r => r.GetProperty("_key").GetInt32()),
                service.Describe(new(TypeVariations.Version, id)).Children.Select(c => c.Type.TypeId));
        }
        Assert.Equal(Shared.Data.Types.Length, types.Count);
        Assert.Equal(present, Shared.Data.TypeVariations.Length);
        Assert.Equal(4796, children.Values.Sum(c => c.Length));
        Assert.Equal(18, service.Describe(new(TypeVariations.Version, 439, false)).Children.Count);
        Assert.Equal(439, service.Describe(new(TypeVariations.Version, 438)).Parent!.Type.TypeId);
        Assert.Empty(service.Describe(new(TypeVariations.Version, 438)).Children);
    }

    [Fact]
    public async Task RealChildHostMcpDiscoveryDefaultsAndExistingGoldensRemainConsistent()
    {
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => t!["name"]!.GetValue<string>() == "catalog.variations")!["inputSchema"]!;
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(TypeVariations.Version, schema["properties"]!["schemaVersion"]!["const"]!.GetValue<string>());
        Assert.Equal(int.MaxValue, schema["properties"]!["typeId"]!["maximum"]!.GetValue<int>());
        Assert.Equal("boolean", schema["properties"]!["publishedOnly"]!["type"]!.GetValue<string>());
        Assert.True(schema["properties"]!["publishedOnly"]!["default"]!.GetValue<bool>());
        Assert.Equal(new[] { "schemaVersion", "typeId" },
            schema["required"]!.AsArray().Select(n => n!.GetValue<string>()));
        var service = Service(Shared.Data);
        foreach (var id in new[] { 438, 439, 2048, 2046, 587, 9942, 0, 34 })
            foreach (var filter in new bool?[] { null, true, false })
            {
                var request = new JsonObject { ["schemaVersion"] = TypeVariations.Version, ["typeId"] = id };
                if (filter is { } value) request["publishedOnly"] = value;
                var expected = JsonSerializer.SerializeToNode(service.Describe(new(TypeVariations.Version, id,
                    filter ?? true)), FitEvalContract.Json);
                Assert.True(JsonNode.DeepEquals(expected, (await host.Query("catalog.variations", request))["result"]));
                var response = await mcp.Tool("catalog.variations", request);
                Assert.True(JsonNode.DeepEquals(expected, response["structuredContent"]));
                Assert.True(JsonNode.DeepEquals(expected,
                    JsonNode.Parse(response["content"]![0]!["text"]!.GetValue<string>())));
            }
        foreach (var golden in Fixture("fit-eval-v1/catalog.response.json").AsArray())
        {
            Assert.True(JsonNode.DeepEquals(golden!["response"],
                (await host.Query("catalog.type", golden["request"]!))["result"]));
            Assert.True(JsonNode.DeepEquals(golden["response"],
                (await mcp.Tool("catalog.type", golden["request"]!))["structuredContent"]));
        }
        var requestFit = Fixture("fit-eval-v1/rifter.request.json");
        foreach (var result in new[] { (await host.Query("fit.evaluate", requestFit))["result"]!,
            (await mcp.Tool("fit.evaluate", requestFit))["structuredContent"]! })
        {
            result["engineVersion"] = "__ENGINE_VERSION__";
            Assert.True(JsonNode.DeepEquals(Fixture("fit-eval-v1/rifter.response.json"), result));
        }
    }

    [Fact]
    public async Task MalformedUnknownAndDuplicateRequestsRejectOnBothRealTransports()
    {
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var server = new FittingRpcServer(new FittingSession(Shared.Data));
        foreach (var sample in Fixture("type-variations-v1/invalid.json").AsArray())
        {
            using var document = JsonDocument.Parse(sample!.GetValue<string>());
            var rejected = await host.Query("catalog.variations", document.RootElement);
            Assert.Null(rejected["result"]); Assert.Equal(-32602, rejected["error"]!["code"]!.GetValue<int>());
            var reply = await mcp.Query("tools/call", new { name = "catalog.variations",
                arguments = document.RootElement });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                Assert.Equal(-32602, reply["error"]!["code"]!.GetValue<int>());
            else
            {
                Assert.True(reply["result"]!["isError"]!.GetValue<bool>());
                Assert.Equal(-32602, reply["result"]!["structuredContent"]!["code"]!.GetValue<int>());
            }
            var raw = server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"catalog.variations\",\"params\":"
                + document.RootElement.GetRawText() + "}");
            Assert.Equal(-32602, JsonNode.Parse(raw!)!["error"]!["code"]!.GetValue<int>());
        }
    }

    [Fact]
    public void SyntheticZeroMissingNamesUnpublishedParentAndDirectOnlyChildrenSurviveImportAndBinary()
    {
        // Isolated synthetic metadata, never a native reference or a claim of item compatibility.
        using var raw = JsonDocument.Parse("""
            [{"_key":0},{"_key":1,"variationParentTypeID":0,"metaGroupID":0},
             {"_key":2,"variationParentTypeID":0},{"_key":3,"variationParentTypeID":2},{"_key":4}]
            """);
        var rows = raw.RootElement.EnumerateArray().Select(SdeImporter.Variation).ToArray();
        SdeImporter.ValidateVariations(rows, [0, 1, 2, 3, 4], [0]);
        var tables = new StaticTables { Types = [.. rows.Select(r =>
            new TypeRow(r.TypeId, 0, 0, r.TypeId >= 2, 0, 0, 0, 0, 0, 0, 0, 0))], TypeVariations = rows };
        using var binary = new MemoryStream(); StaticFormat.Write(tables, binary);
        var service = Service(StaticData.FromTables(StaticFormat.Read(binary.ToArray())));
        var zero = service.Describe(new(TypeVariations.Version, 1));
        var group = Assert.IsType<CatalogMetaGroup>(zero.Selected.MetaGroup);
        var parent = Assert.IsType<CatalogVariation>(zero.Parent);
        Assert.Equal(0, zero.Selected.VariationParentTypeId); Assert.Equal(0, group.MetaGroupId);
        Assert.Empty(group.Names); Assert.False(parent.Type.Published);
        Assert.Null(parent.MetaGroup); Assert.Null(parent.VariationParentTypeId);
        Assert.Equal(new[] { 1, 2 }, service.Describe(new(TypeVariations.Version, 0, false))
            .Children.Select(c => c.Type.TypeId));
        Assert.Equal(2, Assert.Single(service.Describe(new(TypeVariations.Version, 0)).Children).Type.TypeId);
        Assert.Equal(3, Assert.Single(service.Describe(new(TypeVariations.Version, 2)).Children).Type.TypeId);
        var missing = service.Describe(new(TypeVariations.Version, 4));
        Assert.Null(missing.Selected.MetaGroup); Assert.Null(missing.Parent); Assert.Empty(missing.Children);
    }

    [Fact]
    public void ImportRejectsOrphansDuplicateRowsAndInvalidExplicitIds()
    {
        var groups = new HashSet<int>(); SdeImporter.AdmitMetaGroup(groups, 0);
        Assert.Throws<InvalidDataException>(() => SdeImporter.AdmitMetaGroup(groups, 0));
        Assert.Throws<InvalidDataException>(() => SdeImporter.AdmitMetaGroup(groups, -1));
        TypeVariationRow[][] invalid = [[new(9, -1, -1)], [new(1, 9, -1)], [new(1, -1, 9)],
            [new(1, -1, -1), new(1, -1, -1)], [new(1, -2, -1)], [new(1, -1, -2)]];
        foreach (var rows in invalid)
            Assert.Throws<InvalidDataException>(() => SdeImporter.ValidateVariations(rows, [0, 1], [0]));
        foreach (var field in new[] { "variationParentTypeID", "metaGroupID" })
        {
            using var raw = JsonDocument.Parse("{\"_key\":1,\"" + field + "\":-1}");
            Assert.Throws<InvalidDataException>(() => SdeImporter.Variation(raw.RootElement));
        }
    }

    [Fact]
    public void RequiredVersionedTailRetainsEarlierPrefixAndRejectsMissingBadOrTruncatedCaches()
    {
        // The accepted mutation-preference tail stays before variations, including nonempty false/true rows.
        var tables = new StaticTables { MutaPreferences = [new(47699, 20, false), new(52228, 73, true)] };
        using var empty = new MemoryStream(); StaticFormat.Write(tables, empty);
        var at = (int)empty.Length - 24; // Empty variations and booster effects extensions.
        tables.TypeVariations = [new(1, 0, 0)];
        using var output = new MemoryStream(); StaticFormat.Write(tables, output);
        var bytes = output.ToArray();
        Assert.Equal(empty.ToArray()[..at], bytes[..at]);
        var decoded = StaticFormat.Read(bytes);
        Assert.Equal(tables.TypeVariations, decoded.TypeVariations);
        Assert.Equal(tables.MutaPreferences, decoded.MutaPreferences);
        foreach (var length in new[] { at, at + 4, at + 8, at + 11, bytes.Length - 1 })
            Assert.Contains("Re-run import", Assert.Throws<InvalidDataException>(
                () => StaticFormat.Read(bytes.AsSpan(0, length))).Message);
        foreach (var offset in new[] { at, at + 4, at + 8 })
        {
            var bad = (byte[])bytes.Clone(); bad[offset] = 99;
            Assert.Contains("type variations extension v1",
                Assert.Throws<InvalidDataException>(() => StaticFormat.Read(bad)).Message);
        }
        Array.Fill(bytes, (byte)255, at + 8, 4);
        Assert.Throws<InvalidDataException>(() => StaticFormat.Read(bytes));
    }

    private static JsonNode Fixture(string name) => JsonNode.Parse(File.ReadAllText(Path.Join(
        ScenarioStdioClient.Root, "tests/fixtures", name)))!;

    private static Dictionary<int, JsonElement> Rows(ZipArchive zip, string table)
    {
        using var reader = new StreamReader(zip.Entries.Single(e => e.Name == table + ".jsonl").Open());
        var rows = new Dictionary<int, JsonElement>();
        while (reader.ReadLine() is { } line)
        {
            using var document = JsonDocument.Parse(line);
            rows.Add(document.RootElement.GetProperty("_key").GetInt32(), document.RootElement.Clone());
        }
        return rows;
    }
}
