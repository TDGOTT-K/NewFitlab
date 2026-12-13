using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.Fitting;
using Xunit;
using static NEngine.Engine.Tests.SentryApplicationTests;

namespace NEngine.Engine.Tests;

public sealed class SentryApplicationProtocolTests
{
    [Fact]
    public async Task RealMcpDiscoveryAndContentFormsMatchHostAndPublishedContractIncludingNullResults()
    {
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.sentryApplication")!["inputSchema"]!;
        var published = Schema;
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.True(JsonNode.DeepEquals(published["request"]!["required"], schema["required"]));
        Assert.True(JsonNode.DeepEquals(published["request"]!["properties"]!["schemaVersion"],
            schema["properties"]!["schemaVersion"]));
        Assert.True(JsonNode.DeepEquals(published["dronePath"], schema["properties"]!["dronePath"]));
        foreach (var key in new[] { "required", "additionalProperties" })
            Assert.True(JsonNode.DeepEquals(published["target"]![key], schema["properties"]!["target"]![key]));
        foreach (var target in published["target"]!["properties"]!.AsObject())
        {
            var discovered = schema["properties"]!["target"]!["properties"]![target.Key]!;
            Assert.Equal(double.MaxValue, (double)target.Value!["maximum"]!);
            Assert.Null(discovered["maximum"]);
            foreach (var constraint in target.Value!.AsObject().Where(p => p.Key is not ("description" or "maximum")))
                Assert.True(JsonNode.DeepEquals(constraint.Value, discovered[constraint.Key]));
        }
        var baseline = Request();
        foreach (var request in new[] { baseline, Request(Fixture["samples"]![45]),
            baseline with { Fit = baseline.Fit with { Drones = [new(0, 23561, 0, 0)] } },
            baseline with { Fit = baseline.Fit with { Drones = [new(0, 2456, 1, 1)] } },
            baseline with { Fit = baseline.Fit with { Skills = new(new Dictionary<int, int>(), 0) } } })
        {
            var reply = (await host.Query("fit.sentryApplication", request))["result"]!;
            var tool = await mcp.Tool("fit.sentryApplication", request);
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            Assert.True(JsonNode.DeepEquals(reply, tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(reply, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
            Fields("response", reply);
            if ((string?)reply["status"] != "available")
            {
                Missing(reply.Deserialize<SentryApplicationResponse>(FitEvalContract.Json)!); continue;
            }
            foreach (var key in new[] { "source", "attributes", "geometry" }) Fields(key, reply[key]!);
            Fields("output", reply["perUnit"]!); Fields("output", reply["selectedStack"]!);
            foreach (var pair in reply["perUnit"]!.AsObject()) Fields("damage", pair.Value!);
        }
    }

    [Fact]
    public async Task StrictMalformedInputsFailBothTransportsIncludingDuplicateNestedKeys()
    {
        var good = JsonSerializer.SerializeToNode(Request(), FitEvalContract.Json)!;
        var invalid = new List<JsonNode>();
        foreach (var key in new[] { "schemaVersion", "fit", "dronePath", "target" })
        {
            var missing = good.DeepClone(); missing.AsObject().Remove(key); invalid.Add(missing);
            var nil = good.DeepClone(); nil[key] = null; invalid.Add(nil);
        }
        foreach (var key in new[] { "signatureRadiusMeters", "rangeMeters", "transverseSpeedMetersPerSecond",
            "radiusMeters" })
        {
            var missing = good.DeepClone(); missing["target"]!.AsObject().Remove(key); invalid.Add(missing);
            foreach (var value in new[] { "null", "-1", "1e400", "true", "\"10\"" })
            { var bad = good.DeepClone(); bad["target"]![key] = JsonNode.Parse(value); invalid.Add(bad); }
        }
        var zero = good.DeepClone(); zero["target"]!["signatureRadiusMeters"] = 0; invalid.Add(zero);
        var extra = good.DeepClone(); extra["target"]!["extra"] = 1; invalid.Add(extra);
        foreach (var (key, value) in new[] { ("schemaVersion", "bad"), ("dronePath", "drone:00"),
            ("dronePath", "drone:1"), ("dronePath", "high:0"), ("extra", "bad") })
        { var bad = good.DeepClone(); bad[key] = value; invalid.Add(bad); }
        foreach (var (key, value) in new[] { ("typeId", "2147483647"), ("typeId", "185"),
            ("active", "true"), ("extra", "true") })
        { var bad = good.DeepClone(); bad["fit"]!["drones"]![0]![key] = JsonNode.Parse(value); invalid.Add(bad); }
        var negative = good.DeepClone(); negative["fit"]!["drones"]![0]!["index"] = -1;
        negative["dronePath"] = "drone:-1"; invalid.Add(negative);
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        foreach (var bad in invalid)
        {
            var reply = await host.Query("fit.sentryApplication", bad);
            Assert.Equal(-32602, (int)reply["error"]!["code"]!); Assert.Null(reply["result"]);
            Assert.True((await mcp.Tool("fit.sentryApplication", bad))["isError"]!.GetValue<bool>());
        }
        var duplicate = good.ToJsonString().Replace("\"radiusMeters\":", "\"radiusMeters\":0,\"radiusMeters\":");
        var raw = JsonSerializer.Deserialize<JsonElement>(duplicate);
        Assert.Equal(-32602, (int)(await host.Query("fit.sentryApplication", raw))["error"]!["code"]!);
        Assert.True((await mcp.Tool("fit.sentryApplication", raw))["isError"]!.GetValue<bool>());
    }

    [Fact]
    public async Task OrdinaryFitUnsupportedListAndOldProjectileEndpointRemainUnchangedAfterOptIn()
    {
        await using var host = new ScenarioStdioClient();
        var request = Request();
        var before = (await host.Query("fit.evaluate", request.Fit))["result"]!;
        await host.Query("fit.sentryApplication", request);
        var after = (await host.Query("fit.evaluate", request.Fit))["result"]!;
        Assert.True(JsonNode.DeepEquals(before, after));
        Assert.True(JsonNode.DeepEquals(Read("tests/fixtures/fit-eval-v1/rifter.response.json")["unsupported"],
            after["unsupported"]));
        Assert.Null(after["stats"]!["damage.applied"]); Assert.Null(after["statInfo"]);
        var projectile = Read("tests/fixtures/turret-application-v1/pyfa.json")["samples"]![0]!;
        var output = (await host.Query("fit.turretApplication", projectile["request"]!))["result"]!;
        Assert.Equal("turret-application-v1", (string?)output["schemaVersion"]);
        Assert.Equal("available", (string?)output["status"]);
        Compare(projectile["expectedShot"]!, output["expectedShot"]!);
    }

    private static void Fields(string definition, JsonNode value)
        => Assert.Equal(Schema[definition]!["required"]!.AsArray().Select(n => (string)n!).Order(),
            value.AsObject().Select(p => p.Key).Order());
}
