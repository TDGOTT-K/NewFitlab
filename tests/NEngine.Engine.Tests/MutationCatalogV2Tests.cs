using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MutationCatalogV2Tests
{
    [Theory]
    [InlineData(527)]
    [InlineData(438)]
    [InlineData(2456)]
    [InlineData(587)]
    public async Task SourceOnlyProjectionPreservesV1AndBothRealTransports(int id)
    {
        var original = new MutationCatalog(Shared.Data).Describe(new(MutationCatalog.Version, id));
        var request = new MutationCatalogRequest(MutationCatalogV2.Version, id);
        var response = new MutationCatalogV2(Shared.Data).Describe(request);
        var expected = JsonSerializer.SerializeToNode(response, FitEvalContract.Json)!;
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        Assert.True(JsonNode.DeepEquals(expected, (await host.Query("catalog.mutations", request))["result"]));
        var tool = await mcp.Tool("catalog.mutations", request);
        Assert.True(JsonNode.DeepEquals(expected, tool["structuredContent"]));
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
        foreach (var option in expected["options"]!.AsArray())
        foreach (var attribute in option!["attributes"]!.AsArray())
        {
            var value = Shared.Data.MutaHighIsGoodOverride((int)option["mutaplasmid"]!["typeId"]!,
                (int)attribute!["attributeId"]!);
            Assert.True(attribute.AsObject().ContainsKey("sourceHighIsGoodOverride"));
            Assert.Equal(value, (bool?)attribute["sourceHighIsGoodOverride"]);
            var raw = attribute.ToJsonString();
            Assert.NotNull(JsonSerializer.Deserialize<CatalogMutationV2Attribute>(raw, FitEvalContract.Json));
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CatalogMutationAttribute>(
                raw, FitEvalContract.Json));
            attribute.AsObject().Remove("sourceHighIsGoodOverride");
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CatalogMutationV2Attribute>(
                attribute.ToJsonString(), FitEvalContract.Json));
        }
        expected["schemaVersion"] = MutationCatalog.Version;
        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(original, FitEvalContract.Json), expected));
        Assert.Throws<RpcFault>(() => new MutationCatalogV2(Shared.Data)
            .Describe(new(MutationCatalog.Version, id)));
    }
}
