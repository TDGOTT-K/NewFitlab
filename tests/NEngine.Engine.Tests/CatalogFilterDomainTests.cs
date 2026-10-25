using System.Text.Json.Nodes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CatalogFilterDomainTests
{
    [Fact]
    public async Task PublishedDiscoveryAndActualTransportsKeepTheExistingNullableInt32FilterDomain()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "NEngine.slnx"))) root = root.Parent!;
        var published = JsonNode.Parse(File.ReadAllText(Path.Combine(root.FullName,
            "src/NEngine.Host/Fitting/fit-eval-v1.schema.json")))!["$defs"]!["catalogSearchRequest"]!["properties"]!;
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var discovered = tools.Single(t => t!["name"]!.GetValue<string>() == "catalog.search")!
            ["inputSchema"]!["properties"]!;
        var baseline = (await host.Query("catalog.search", new { query = "Rifter", groupId = 25, categoryId = 6 }))
            ["result"]!;
        Assert.Equal(587, baseline["types"]![0]!["typeId"]!.GetValue<int>());
        foreach (var field in new[] { "groupId", "categoryId" })
        {
            var integer = discovered[field]!["oneOf"]![0]!;
            Assert.Equal(int.MinValue, integer["minimum"]!.GetValue<int>());
            Assert.Equal(int.MaxValue, integer["maximum"]!.GetValue<int>());
            Assert.Equal("integer", integer["type"]!.GetValue<string>());
            Assert.Equal("null", discovered[field]!["oneOf"]![1]!["type"]!.GetValue<string>());
            Assert.Equal(new[] { "integer", "null" }, published[field]!["type"]!.AsArray()
                .Select(n => n!.GetValue<string>()));
            foreach (var bound in new[] { "minimum", "maximum" })
                Assert.True(JsonNode.DeepEquals(published[field]![bound], integer[bound]));
            foreach (var json in new[] { "null", "-2147483648", "-1", "0", "25", "6", "2147483646", "2147483647",
                "-2147483649", "2147483648", "1.5", "\"25\"", "true", "[]", "{}" })
            {
                var request = new JsonObject { ["query"] = "Rifter", ["groupId"] = 25, ["categoryId"] = 6 };
                request[field] = JsonNode.Parse(json);
                var reply = await host.Query("catalog.search", request);
                var tool = await mcp.Tool("catalog.search", request);
                if (reply["error"] is { } error)
                {
                    Assert.Equal(-32602, error["code"]!.GetValue<int>()); Assert.Null(reply["result"]);
                    Assert.True(tool["isError"]!.GetValue<bool>());
                    Assert.Equal(-32602, tool["structuredContent"]!["code"]!.GetValue<int>());
                    Assert.Contains(json, new[] { "-2147483649", "2147483648", "1.5", "\"25\"", "true", "[]", "{}" });
                }
                else
                {
                    Assert.DoesNotContain(json,
                        new[] { "-2147483649", "2147483648", "1.5", "\"25\"", "true", "[]", "{}" });
                    Assert.True(JsonNode.DeepEquals(reply["result"], tool["structuredContent"]));
                    if (json == "null" || json == baseline["types"]![0]![field]!.ToJsonString())
                        Assert.True(JsonNode.DeepEquals(baseline, reply["result"]));
                    else
                    {
                        Assert.Equal(0, reply["result"]!["total"]!.GetValue<int>());
                        Assert.Empty(reply["result"]!["types"]!.AsArray());
                    }
                }
            }
        }
    }
}
