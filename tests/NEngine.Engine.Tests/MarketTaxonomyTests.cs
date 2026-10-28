using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Data.Import;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MarketTaxonomyTests
{
    [Fact]
    public async Task ActualHostReturnsCompleteOfficialGraphAndOrderedMembershipWithoutInventedGuiIdentity()
    {
        await using var client = new ScenarioStdioClient();
        var graph = (await client.Query("catalog.marketGroups", new MarketGroupsRequest(MarketTaxonomy.Version)))
            ["result"]!.Deserialize<MarketGroupsResponse>(FitEvalContract.Json)!;
        Assert.Equal(MarketTaxonomy.Version, graph.SchemaVersion);
        Assert.Equal(3503375, graph.DataBuild); Assert.Equal(Shared.Data.SourceSha256, graph.DataSourceSha256);
        Assert.False(string.IsNullOrWhiteSpace(graph.EngineVersion)); Assert.Equal(2108, graph.Nodes.Count);
        Assert.Equal(graph.Nodes.OrderBy(n => n.MarketGroupId), graph.Nodes);
        var byId = graph.Nodes.ToDictionary(n => n.MarketGroupId);
        Assert.Null(byId[4].ParentGroupId); Assert.Equal("Ships", byId[4].Names["en"]);
        Assert.Equal("舰船", byId[4].Names["zh"]);
        Assert.Equal(5, byId[64].ParentGroupId); Assert.Equal(1361, byId[5].ParentGroupId);
        Assert.Equal(4, byId[1361].ParentGroupId); Assert.DoesNotContain(graph.Nodes, n => n.ParentGroupId == 64);
        foreach (var node in graph.Nodes)
        {
            var seen = new HashSet<int> { node.MarketGroupId }; var parent = node.ParentGroupId;
            while (parent is { } id) { Assert.True(seen.Add(id)); parent = byId[id].ParentGroupId; }
            Assert.All(node.Names.Keys, key => Assert.Contains(key, new[] { "en", "zh", "ja", "de", "ru", "fr" }));
        }
        var ids = new[] { 587, 2889, 12608, 2456, 0, int.MaxValue };
        var reply = (await client.Query("catalog.marketMembership",
            new MarketMembershipRequest(MarketTaxonomy.Version, ids)))["result"]!;
        var result = reply.Deserialize<MarketMembershipResponse>(FitEvalContract.Json)!;
        Assert.Equal(graph.DataSourceSha256, result.DataSourceSha256);
        Assert.Equal(graph.EngineVersion, result.EngineVersion); Assert.Equal(graph.DataBuild, result.DataBuild);
        Assert.Equal(new MarketMembership[] { new(587, "member", 64), new(2889, "member", 574),
            new(12608, "member", 859), new(2456, "member", 837), new(0, "noMarketGroup", null),
            new(int.MaxValue, "unknownType", null) }, result.Types);
        Assert.DoesNotContain("faction", reply.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("path", reply.ToJsonString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task McpDiscoversAndDelegatesBothMethodsIncludingBatchBoundaries()
    {
        await using var client = new McpStdioClient();
        await client.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await client.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        foreach (var method in new[] { "catalog.marketGroups", "catalog.marketMembership" })
        {
            var schema = tools.Single(t => t!["name"]!.GetValue<string>() == method)!["inputSchema"]!;
            Assert.Equal(MarketTaxonomy.Version, schema["properties"]!["schemaVersion"]!["const"]!.GetValue<string>());
        }
        var request = new MarketGroupsRequest(MarketTaxonomy.Version);
        var graph = await client.Tool("catalog.marketGroups", request);
        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(new MarketTaxonomy(Shared.Data).Groups(request),
            FitEvalContract.Json), graph["structuredContent"]));
        foreach (var count in new[] { 0, 1, 500, 501 })
        {
            var batch = new MarketMembershipRequest(MarketTaxonomy.Version, Enumerable.Range(0, count).ToArray());
            var result = await client.Tool("catalog.marketMembership", batch);
            if (count == 501) Assert.True(result["isError"]!.GetValue<bool>());
            else Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(
                new MarketTaxonomy(Shared.Data).Membership(batch), FitEvalContract.Json), result["structuredContent"]));
        }
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"schemaVersion\":null}")]
    [InlineData("{\"schemaVersion\":1}")]
    [InlineData("{\"schemaVersion\":\"bad\"}")]
    [InlineData("{\"schemaVersion\":\"market-taxonomy-v1\",\"extra\":0}")]
    [InlineData("{\"schemaVersion\":\"market-taxonomy-v1\",\"schemaVersion\":\"market-taxonomy-v1\"}")]
    public async Task MalformedGraphRequestsRejectOverRealStdio(string json)
    {
        await using var client = new ScenarioStdioClient();
        using var document = JsonDocument.Parse(json);
        var reply = await client.Query("catalog.marketGroups", document.RootElement);
        Assert.Null(reply["result"]); Assert.Equal(-32602, reply["error"]!["code"]!.GetValue<int>());
        var server = new FittingRpcServer(new NEngine.Host.FittingSession(Shared.Data));
        var raw = server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"catalog.marketGroups\","
            + "\"params\":" + json + "}");
        Assert.Equal(-32602, JsonNode.Parse(raw!)!["error"]!["code"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("[-1]")]
    [InlineData("[1.5]")]
    [InlineData("[2147483648]")]
    [InlineData("[\"587\"]")]
    [InlineData("[587,587]")]
    public async Task MalformedMembershipRejectsOverBothTransports(string ids)
    {
        var request = JsonNode.Parse("{\"schemaVersion\":\"market-taxonomy-v1\",\"typeIds\":" + ids + "}")!;
        await using var host = new ScenarioStdioClient();
        var rejected = await host.Query("catalog.marketMembership", request);
        Assert.Equal(-32602, rejected["error"]!["code"]!.GetValue<int>());
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        Assert.True((await mcp.Tool("catalog.marketMembership", request))["isError"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData(0)] // duplicate node
    [InlineData(1)] // orphan parent
    [InlineData(2)] // self-cycle
    [InlineData(3)] // multi-node cycle
    [InlineData(4)] // orphan membership
    [InlineData(5)] // duplicate membership
    public void ImportAdmissionRejectsInvalidGraphAndMembership(int kind)
    {
        MarketGroupRow[] nodes = kind switch
        {
            0 => [new(1, -1), new(1, -1)], 1 => [new(1, 2)], 2 => [new(1, 1)],
            3 => [new(1, 2), new(2, 1)], _ => [new(1, -1)],
        };
        TypeMarketRow[] members = kind switch { 4 => [new(587, 2)], 5 => [new(587, 1), new(587, 1)], _ => [] };
        Assert.Throws<InvalidDataException>(() => SdeImporter.ValidateMarket(nodes, members));
        SdeImporter.ValidateMarket([new(1, -1), new(2, 1)], [new(587, 2)]);
    }

    [Fact]
    public void BinaryTailRequiresMarketVersionAndRoundtripsUnchangedExistingTables()
    {
        var tables = new StaticTables { Build = 3503375, SourceSha256 = "test", MarketGroups = [new(1, -1)],
            TypeMarkets = [new(587, 1)] };
        using var output = new MemoryStream(); StaticFormat.Write(tables, output);
        var bytes = output.ToArray();
        var tail = bytes.Length - 12 - 12 - 28 - 20 - 32; // empty variations/preferences/traits/descriptions follow
        Assert.Equal(0x4B4D464Eu, BitConverter.ToUInt32(bytes, tail));
        Assert.Equal(tables.MarketGroups, StaticFormat.Read(bytes).MarketGroups);
        Assert.Equal(tables.TypeMarkets, StaticFormat.Read(bytes).TypeMarkets);
        Assert.Contains("market extension v1", Assert.Throws<InvalidDataException>(
            () => StaticFormat.Read(bytes.AsSpan(0, tail))).Message);
        bytes[tail + 4] = 99; Assert.Throws<InvalidDataException>(() => StaticFormat.Read(bytes));
    }
}
