using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host.Fitting;
using Xunit;
using static NEngine.Engine.Tests.MobileDroneApplicationTests;
using static NEngine.Engine.Tests.SentryApplicationTests;

namespace NEngine.Engine.Tests;

public sealed class MobileDroneApplicationProtocolTests
{
    [Fact]
    public async Task RealMcpDiscoveryPublishedSchemaAndBothContentFormsMatchActualHostIncludingNulls()
    {
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.mobileDroneApplication")!["inputSchema"]!;
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.True(JsonNode.DeepEquals(Contract["request"]!["required"], schema["required"]));
        foreach (var key in new[] { "schemaVersion", "dronePath", "graphMode", "attacker", "target" })
        {
            var definition = key == "schemaVersion" ? Contract["request"]!["properties"]![key]! : Contract[key]!;
            var expected = WithoutDescriptions(definition);
            if (key is "attacker" or "target")
                foreach (var field in expected["properties"]!.AsObject())
                {
                    if (field.Key == "angleDegrees") continue; // MCP also enforces the [0, 360] interval.
                    Assert.Equal(double.MaxValue, (double)field.Value!["maximum"]!);
                    field.Value!.AsObject().Remove("maximum");
                }
            Assert.True(JsonNode.DeepEquals(expected, WithoutDescriptions(schema["properties"]![key]!)));
        }
        var baseline = Input();
        foreach (var request in new[] { baseline, Input(Controls["samples"]![2]), Input(Controls["samples"]![175]),
            baseline with { Fit = baseline.Fit with { Drones = [new(0, 1201, 0, 0)] } },
            baseline with { Fit = baseline.Fit with { Drones = [new(0, 23561, 1, 1)] } },
            baseline with { Fit = baseline.Fit with { Skills = new(new Dictionary<int, int>(), 0) } },
            baseline with { Fit = baseline.Fit with { Drones = [new(0, 1201, 1, 2)] } },
            baseline with { GraphMode = "followAttacker", Target = baseline.Target with
                { RangeMeters = double.MaxValue, RadiusMeters = double.MaxValue } } })
        {
            var reply = (await host.Query("fit.mobileDroneApplication", request))["result"]!;
            var tool = await mcp.Tool("fit.mobileDroneApplication", request);
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            Assert.True(JsonNode.DeepEquals(reply, tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(reply, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
            Fields("response", reply);
            if ((string?)reply["status"] != "available")
            { Absent(reply.Deserialize<MobileDroneApplicationResponse>(FitEvalContract.Json)!); continue; }
            foreach (var key in new[] { "source", "attributes", "attacker", "target" }) Fields(key, reply[key]!);
            if ((string?)reply["branch"] == "catchUpAssumption")
            { Assert.Null(reply["geometry"]); Assert.Null(reply["rangeFactor"]); Assert.Null(reply["trackingFactor"]); }
            else Fields("geometry", reply["geometry"]!);
            Fields("output", reply["perUnit"]!); Fields("output", reply["selectedStack"]!);
            foreach (var pair in reply["perUnit"]!.AsObject()) Fields("damage", pair.Value!);
        }
    }

    [Fact]
    public async Task StrictRequestsRejectMalformedMissingDuplicateAndUnselectedValuesInBothTransports()
    {
        var good = JsonSerializer.SerializeToNode(Input(), FitEvalContract.Json)!;
        var invalid = new List<JsonNode>();
        foreach (var key in new[] { "schemaVersion", "fit", "dronePath", "graphMode", "attacker", "target" })
        {
            var missing = good.DeepClone(); missing.AsObject().Remove(key); invalid.Add(missing);
            var nil = good.DeepClone(); nil[key] = null; invalid.Add(nil);
        }
        foreach (var part in new[] { "attacker", "target" })
        {
            foreach (var key in good[part]!.AsObject().Select(p => p.Key))
            {
                var missing = good.DeepClone(); missing[part]!.AsObject().Remove(key); invalid.Add(missing);
                foreach (var value in new[] { "null", "-1", "1e400", "true", "\"10\"" })
                { var bad = good.DeepClone(); bad[part]![key] = JsonNode.Parse(value); invalid.Add(bad); }
            }
            var angle = good.DeepClone(); angle[part]!["angleDegrees"] = 361; invalid.Add(angle);
            var extra = good.DeepClone(); extra[part]!["extra"] = 0; invalid.Add(extra);
        }
        var zero = good.DeepClone(); zero["target"]!["signatureRadiusMeters"] = 0; invalid.Add(zero);
        foreach (var (key, value) in new[] { ("schemaVersion", "bad"), ("dronePath", "drone:00"),
            ("dronePath", "drone:1"), ("dronePath", "high:0"), ("extra", "bad"),
            ("graphMode", "Auto"), ("graphMode", "bad") })
        { var bad = good.DeepClone(); bad[key] = value; invalid.Add(bad); }
        foreach (var (key, value) in new[] { ("typeId", "2147483647"), ("typeId", "185"),
            ("active", "true"), ("extra", "true") })
        { var bad = good.DeepClone(); bad["fit"]!["drones"]![0]![key] = JsonNode.Parse(value); invalid.Add(bad); }
        var numeric = good.DeepClone(); numeric["graphMode"] = 1; invalid.Add(numeric);
        var negative = good.DeepClone(); negative["fit"]!["drones"]![0]!["index"] = -1;
        negative["dronePath"] = "drone:-1"; invalid.Add(negative);
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        foreach (var bad in invalid)
        {
            var reply = await host.Query("fit.mobileDroneApplication", bad);
            Assert.Equal(-32602, (int)reply["error"]!["code"]!); Assert.Null(reply["result"]);
            Assert.True((await mcp.Tool("fit.mobileDroneApplication", bad))["isError"]!.GetValue<bool>());
        }
        var duplicate = good.ToJsonString().Replace("\"radiusMeters\":", "\"radiusMeters\":0,\"radiusMeters\":");
        var raw = JsonSerializer.Deserialize<JsonElement>(duplicate);
        Assert.Equal(-32602, (int)(await host.Query("fit.mobileDroneApplication", raw))["error"]!["code"]!);
        Assert.True((await mcp.Tool("fit.mobileDroneApplication", raw))["isError"]!.GetValue<bool>());
    }

    [Fact]
    public async Task DefaultFitOldSentryAndProjectileOutputsStayUnchangedAfterMobileOptIn()
    {
        await using var host = new ScenarioStdioClient(); var request = Input();
        var before = (await host.Query("fit.evaluate", request.Fit))["result"]!;
        await host.Query("fit.mobileDroneApplication", request);
        Assert.True(JsonNode.DeepEquals(before, (await host.Query("fit.evaluate", request.Fit))["result"]));
        Assert.True(JsonNode.DeepEquals(Read("tests/fixtures/fit-eval-v1/rifter.response.json")["unsupported"],
            before["unsupported"]));
        Assert.Null(before["stats"]!["damage.applied"]); Assert.Null(before["statInfo"]);
        foreach (var (method, path) in new[] {
            ("fit.sentryApplication", "tests/fixtures/sentry-application-v1/pyfa.json"),
            ("fit.turretApplication", "tests/fixtures/turret-application-v1/pyfa.json") })
        {
            var sample = Read(path)["samples"]![0]!;
            var reply = (await host.Query(method, sample["request"]!))["result"]!;
            Assert.Equal("available", (string?)reply["status"]);
            var expected = method == "fit.sentryApplication" ? sample["selectedStack"]! : sample;
            var actual = method == "fit.sentryApplication" ? reply["selectedStack"]! : reply;
            Compare(expected["expectedShot"]!, actual["expectedShot"]!);
        }
    }

    private static JsonNode WithoutDescriptions(JsonNode original)
    {
        var node = original.DeepClone();
        if (node is JsonObject obj)
        {
            obj.Remove("description");
            foreach (var key in obj.Select(p => p.Key).ToArray()) obj[key] = WithoutDescriptions(obj[key]!);
        }
        return node;
    }
    private static void Fields(string definition, JsonNode value)
        => Assert.Equal(Contract[definition]!["required"]!.AsArray().Select(n => (string)n!).Order(),
            value.AsObject().Select(p => p.Key).Order());
}
