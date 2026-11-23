using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class AttributeDefinitionTests
{
    private static JsonNode FileAt(string path)
        => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root, path)))!;
    private static JsonNode Controls() => FileAt("tests/fixtures/attribute-info-v1/source.json");
    private static JsonNode Expected(JsonNode controls, JsonNode sample)
    {
        var result = sample.DeepClone();
        result["schemaVersion"] = AttributeDefinitions.Version;
        result["engineVersion"] = FitEvalContract.EngineVersion;
        result["source"] = controls["source"]!.DeepClone();
        result["dataBuild"] = controls["dataBuild"]!.DeepClone();
        result["dataSourceSha256"] = controls["dataSourceSha256"]!.DeepClone();
        result["semantics"] = "static-attribute-definition";
        return result;
    }

    [Fact]
    public async Task GenuinePinnedDefinitionsAgreeOnServiceAndActualChildHostMcpWithoutChangingOldGoldens()
    {
        var controls = Controls();
        var source = FileAt("data/source-lock.json");
        Assert.True(JsonNode.DeepEquals(source["buildNumber"], controls["dataBuild"]));
        Assert.True(JsonNode.DeepEquals(source["sha256"], controls["dataSourceSha256"]));
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => t!["name"]!.GetValue<string>() == "catalog.attribute")!["inputSchema"]!;
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(new[] { "schemaVersion", "attributeId" },
            schema["required"]!.AsArray().Select(n => n!.GetValue<string>()));
        Assert.Equal(AttributeDefinitions.Version,
            schema["properties"]!["schemaVersion"]!["const"]!.GetValue<string>());
        Assert.Equal(0, schema["properties"]!["attributeId"]!["minimum"]!.GetValue<int>());
        Assert.Equal(int.MaxValue, schema["properties"]!["attributeId"]!["maximum"]!.GetValue<int>());
        var service = new AttributeDefinitions(Shared.Data);
        foreach (var sample in controls["samples"]!.AsArray())
        {
            var request = new AttributeInfoRequest(AttributeDefinitions.Version,
                sample!["attributeId"]!.GetValue<int>());
            var expected = Expected(controls, sample);
            var projected = JsonSerializer.SerializeToNode(service.Describe(request), FitEvalContract.Json);
            Assert.True(JsonNode.DeepEquals(expected, projected));
            Assert.True(JsonNode.DeepEquals(expected, (await host.Query("catalog.attribute", request))["result"]));
            var reply = await mcp.Tool("catalog.attribute", request);
            Assert.True(JsonNode.DeepEquals(expected, reply["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(expected,
                JsonNode.Parse(reply["content"]![0]!["text"]!.GetValue<string>())));
        }
        foreach (var golden in FileAt("tests/fixtures/fit-eval-v1/catalog.response.json").AsArray())
        {
            Assert.True(JsonNode.DeepEquals(golden!["response"],
                (await host.Query("catalog.type", golden["request"]!))["result"]));
            Assert.True(JsonNode.DeepEquals(golden["response"],
                (await mcp.Tool("catalog.type", golden["request"]!))["structuredContent"]));
        }
        var fit = FileAt("tests/fixtures/fit-eval-v1/rifter.request.json");
        var before = FileAt("tests/fixtures/fit-eval-v1/rifter.response.json");
        var after = (await host.Query("fit.evaluate", fit))["result"]!;
        Assert.True(JsonNode.DeepEquals(after, (await mcp.Tool("fit.evaluate", fit))["structuredContent"]));
        after["engineVersion"] = "__ENGINE_VERSION__";
        Assert.True(JsonNode.DeepEquals(before, after));
    }

    [Fact]
    public async Task OfficialWebifierRangeAgreesAcrossTheFourHostRoutes()
    {
        const int webifier = 527, range = 54;
        await using var host = new ScenarioStdioClient();
        var official = (await host.Query("catalog.attribute", new AttributeInfoRequest(
            AttributeDefinitions.Version, range)))["result"]!;
        var type = (await host.Query("catalog.type", new CatalogTypeRequest(webifier)))["result"]!;
        Assert.True(JsonNode.DeepEquals(official["info"], type["attributeInfo"]!["54"]));
        var effects = (await host.Query("catalog.effects", new TypeEffectsRequest(
            TypeEffects.Version, webifier)))["result"]!["effects"]!.AsArray();
        var reference = Assert.Single(effects, e => (int?)e?["rangeAttribute"]?["attributeId"] == range)!
            ["rangeAttribute"]!;
        Assert.True(JsonNode.DeepEquals(official["info"], reference["info"]));
        var options = (await host.Query("catalog.mutations", new MutationCatalogRequest(
            MutationCatalog.Version, webifier)))["result"]!["options"]!.AsArray();
        var rolls = options.SelectMany(o => o!["attributes"]!.AsArray())
            .Where(a => (int?)a!["attributeId"] == range).ToArray();
        Assert.NotEmpty(rolls);
        Assert.All(rolls, a =>
        {
            Assert.True(JsonNode.DeepEquals(official["info"], a!["info"]));
            Assert.True(JsonNode.DeepEquals(official["definition"], a["definition"]));
        });
    }

    [Fact]
    public async Task MalformedUnknownAndDuplicateRequestsRejectOnBothActualTransports()
    {
        await using var host = new ScenarioStdioClient(); await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var server = new FittingRpcServer(new FittingSession(Shared.Data));
        foreach (var invalid in FileAt("tests/fixtures/attribute-info-v1/invalid.json").AsArray())
        {
            var raw = invalid!.GetValue<string>();
            using var document = JsonDocument.Parse(raw);
            var reply = await host.Query("catalog.attribute", document.RootElement);
            Assert.Null(reply["result"]); Assert.Equal(-32602, reply["error"]!["code"]!.GetValue<int>());
            reply = await mcp.Query("tools/call", new { name = "catalog.attribute", arguments = document.RootElement });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                Assert.Equal(-32602, reply["error"]!["code"]!.GetValue<int>());
            else
            {
                Assert.True(reply["result"]!["isError"]!.GetValue<bool>());
                Assert.Equal(-32602, reply["result"]!["structuredContent"]!["code"]!.GetValue<int>());
            }
            var response = server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
                + "\"method\":\"catalog.attribute\",\"params\":" + raw + "}");
            Assert.Equal(-32602, JsonNode.Parse(response!)!["error"]!["code"]!.GetValue<int>());
        }
    }

    [Fact]
    public void SyntheticZeroAndUnresolvedReferencesRemainIdsAndEmptyLabelsRemainDistinctFromMissing()
    {
        // These sentinel/empty controls are synthetic, not official samples or fitted-value evidence.
        var tables = new StaticTables {
            Attributes = [new(0, 1, false, true, 0, 0, 999, 0, 0), new(1, 0, true, false, -1, -1, -1, 0, 0)],
            LocalizedNames = [new(SdeNameKind.Attribute, 0, SdeLanguage.En, 0, 0)] };
        using var binary = new MemoryStream(); StaticFormat.Write(tables, binary);
        var service = new AttributeDefinitions(StaticData.FromTables(StaticFormat.Read(binary.ToArray())));
        var zero = service.Describe(new(AttributeDefinitions.Version, 0));
        Assert.Equal(new(1, false, true, 0, 999), zero.Definition);
        Assert.Equal(0, zero.Info.UnitId); Assert.NotNull(zero.Info.Unit); Assert.Empty(zero.Info.Unit.DisplayName);
        Assert.Equal("", Assert.Single(zero.Info.DisplayName).Value);
        var absent = service.Describe(new(AttributeDefinitions.Version, 1));
        Assert.Equal(new(0, true, false, null, null), absent.Definition);
        Assert.Null(absent.Info.UnitId); Assert.Null(absent.Info.Unit); Assert.Empty(absent.Info.DisplayName);
    }
}
