using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Check;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MutationCatalogTests
{
    [Theory]
    [InlineData("mut-webifier-min")]
    [InlineData("mut-webifier-max")]
    [InlineData("mut-webifier-mixed")]
    [InlineData("mut-light-drone-min")]
    [InlineData("mut-light-drone-max")]
    [InlineData("mut-armor-repairer-mixed")]
    public void ExistingSyntheticSourceRollsMatchCompleteCatalogAndUnchangedAdmission(string id)
    {
        // These existing mut-* fixtures are synthetic, not native player captures.
        var source = CaseFiles.ReadCase(Path.Join(ScenarioStdioClient.Root, "cases/fits", id + ".json"));
        var fit = Eft.Parse(Shared.Data, source.Eft, SkillProfile.AllFive).Fit!;
        var mutation = id.Contains("drone", StringComparison.Ordinal) ? fit.Drones[0].Mutation!
            : fit.Modules.Single(m => m.Mutation is not null).Mutation!;
        var response = new MutationCatalog(Shared.Data).Describe(new(MutationCatalog.Version, mutation.BaseTypeId));
        var option = response.Options.Single(p => p.Mutaplasmid.TypeId == mutation.MutaplasmidTypeId);
        Assert.Equal(mutation.ResultTypeId, option.Result.TypeId); Assert.Equal("available", option.Status);
        Assert.Equal(mutation.Values.Keys, option.Attributes.Select(a => a.AttributeId));
        foreach (var attribute in option.Attributes)
        {
            Assert.NotNull(attribute.Info); Assert.NotNull(attribute.Definition);
            Assert.InRange(mutation.Values[attribute.AttributeId], attribute.Minimum!.Value, attribute.Maximum!.Value);
        }
        foreach (var maximum in new[] { false, true })
        {
            var endpoint = option.Attributes.Select(a => new TypeAttribute(a.AttributeId,
                (maximum ? a.Maximum : a.Minimum)!.Value)).ToArray();
            Assert.True(FitMutation.TryCreate(Shared.Data, mutation.BaseTypeId, mutation.MutaplasmidTypeId,
                endpoint, out var admitted, out var error), error);
            Assert.Equal(option.Result.TypeId, admitted!.ResultTypeId);
            var negative = Array.FindIndex(endpoint, a => a.AttributeId == 20);
            if (negative < 0) continue;
            var value = endpoint[negative].Value;
            endpoint[negative] = new(20, maximum ? Math.BitIncrement(value) : Math.BitDecrement(value));
            Assert.False(FitMutation.TryCreate(Shared.Data, mutation.BaseTypeId, mutation.MutaplasmidTypeId,
                endpoint, out _, out error));
            Assert.StartsWith("MUTATION_RANGE", error);
        }
    }

    [Fact]
    public async Task RealChildTransportsAndDiscoveryAgreeIncludingOrdinaryAndUnpublishedTypes()
    {
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "catalog.mutations")!["inputSchema"]!;
        Assert.False((bool)schema["additionalProperties"]!);
        Assert.Equal(new[] { "schemaVersion", "baseTypeId" },
            schema["required"]!.AsArray().Select(n => (string)n!));
        Assert.Equal(new[] { MutationCatalog.Version, MutationCatalogV2.Version },
            schema["properties"]!["schemaVersion"]!["enum"]!.AsArray().Select(n => (string)n!));
        Assert.Equal(int.MaxValue, (int)schema["properties"]!["baseTypeId"]!["maximum"]!);
        foreach (var id in new[] { 527, 2456, 438, 587, 0, 47700, 47702, 60478 })
        {
            var request = new MutationCatalogRequest(MutationCatalog.Version, id);
            var expected = new MutationCatalog(Shared.Data).Describe(request);
            var actual = (await host.Query("catalog.mutations", request))["result"]!;
            Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(expected, FitEvalContract.Json), actual));
            var tool = await mcp.Tool("catalog.mutations", request);
            Assert.True(JsonNode.DeepEquals(actual, tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(actual, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
            Assert.Equal(Shared.Data.Build, expected.DataBuild);
            Assert.Equal(Shared.Data.SourceSha256, expected.DataSourceSha256);
            Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(
                new FittingCatalog(Shared.Data).Type(id).Type, FitEvalContract.Json), actual["base"]));
            Assert.Equal(expected.Options.OrderBy(p => p.Mutaplasmid.TypeId).ThenBy(p => p.Result.TypeId),
                expected.Options);
            if (id is 0 or 587 or 47700 or 47702 or 60478) Assert.Empty(expected.Options);
        }
    }

    [Fact]
    public async Task MalformedAndUnknownRequestsRejectWithoutChangingExistingTransport()
    {
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var server = new FittingRpcServer(new(Shared.Data));
        var invalid = JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "tests/fixtures/mutation-catalog-v1/invalid.json")))!.AsArray();
        foreach (var row in invalid)
        {
            using var document = JsonDocument.Parse((string)row!);
            Assert.Equal(-32602, (int)(await host.Query("catalog.mutations", document.RootElement))
                ["error"]!["code"]!);
            var result = await mcp.Query("tools/call", new { name = "catalog.mutations",
                arguments = document.RootElement });
            Assert.Equal(-32602, (int)(document.RootElement.ValueKind == JsonValueKind.Object
                ? result["result"]!["structuredContent"]!["code"]! : result["error"]!["code"]!));
            if (document.RootElement.ValueKind == JsonValueKind.Object)
                Assert.True((bool)result["result"]!["isError"]!);
            var raw = server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"catalog.mutations\",\"params\":"
                + document.RootElement.GetRawText() + "}");
            Assert.Equal(-32602, (int)JsonNode.Parse(raw!)!["error"]!["code"]!);
        }
        Assert.NotNull((await host.Query("catalog.type", new { typeId = 527 }))["result"]);
    }

    [Fact]
    public void SyntheticMissingBaseAndDefinitionNeverInventDefaultRollsOrPublicationFilters()
    {
        // Synthetic missing metadata controls; no such source mapping is claimed as player/native evidence.
        var tables = new StaticTables {
            Types = [new(1, 0, 7, false, 0, 1, 0, 0, 0, 0, 0, 0),
                new(2, 0, 7, false, 0, 0, 0, 0, 0, 0, 0, 0), new(3, 0, 7, false, 0, 0, 0, 0, 0, 0, 0, 0)],
            TypeAttributes = [new(20, -60)], Attributes = [new(20, 42, false, true, -1, -1, 999, 0, 0)],
            Mutaplasmids = [new(2, 0, 2, 0, 1)], MutaRanges = [new(20, 0.8, 1.1), new(999, 0.5, 2)],
            MutaMappings = [new(1, 3)] };
        var data = StaticData.FromTables(tables);
        var response = new MutationCatalog(data).Describe(new(MutationCatalog.Version, 1));
        var option = Assert.Single(response.Options);
        Assert.False(response.Base.Published); Assert.False(option.Mutaplasmid.Published);
        Assert.False(option.Result.Published); Assert.Equal("missingBaseAttribute", option.Status);
        var negative = option.Attributes[0];
        Assert.Equal(-66.0, negative.Minimum); Assert.Equal(-48.0, negative.Maximum);
        Assert.Empty(negative.Info!.DisplayName); Assert.Null(negative.Info.UnitId); Assert.Null(negative.Info.Unit);
        Assert.Null(negative.Definition!.MinAttributeId); Assert.Equal(999, negative.Definition.MaxAttributeId);
        var missing = option.Attributes[1]; Assert.Null(missing.Info); Assert.Null(missing.Definition);
        Assert.Null(missing.BaseValue); Assert.Null(missing.Minimum); Assert.Null(missing.Maximum);
        Assert.False(FitMutation.TryCreate(data, 1, 2, [new(20, -60), new(999, 1)], out _, out var error));
        Assert.StartsWith("MUTATION_ATTRIBUTE", error);
    }
}
