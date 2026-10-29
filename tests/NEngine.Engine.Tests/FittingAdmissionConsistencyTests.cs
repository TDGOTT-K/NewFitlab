using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FittingAdmissionConsistencyTests
{
    [Theory]
    [InlineData(587, 2889, 185)]
    [InlineData(602, 499, 210)]
    public async Task SameInvalidSlotReturnsAdmittedRemainderAndIdenticalIssuesOnEveryEndpoint(
        int hull, int weapon, int charge)
    {
        var clean = Fit(hull, weapon, charge);
        var invalid = clean with { Modules = [.. clean.Modules, new(Rack.Low, 99, 1183, ModuleState.Active)] };
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var evaluated = (await host.Query("fit.evaluate", invalid))["result"]!;
        var issues = evaluated["issues"]!;
        Assert.Contains(issues.AsArray(), i => (string?)i!["path"] == "low:99"
            && (string?)i["severity"] == "error");
        Assert.Null(evaluated["items"]!["low:99"]);
        foreach (var ((method, request), (_, baseline)) in Endpoints(invalid).Zip(Endpoints(clean)))
        {
            var expected = (await host.Query(method, baseline))["result"]!;
            var reply = await host.Query(method, request);
            Assert.Null(reply["error"]);
            var actual = reply["result"]!;
            Assert.True(JsonNode.DeepEquals(issues, Issues(actual, method)));
            var tool = await mcp.Tool(method, request);
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            Assert.True(JsonNode.DeepEquals(actual, tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(actual, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
            var expectedValues = expected.DeepClone(); var actualValues = actual.DeepClone();
            ClearIssues(expectedValues, method); ClearIssues(actualValues, method);
            Assert.True(JsonNode.DeepEquals(expectedValues, actualValues), method);
        }
        foreach (var (method, request) in Endpoints(invalid, "low:99")
            .Where(e => e.Method is "fit.missileApplication" or "fit.turretApplication"))
        {
            var actual = (await host.Query(method, request))["result"]!;
            Assert.True(JsonNode.DeepEquals(issues, Issues(actual, method)));
            Assert.Null(actual["source"]);
            if (method == "fit.missileApplication")
            {
                Assert.Equal("unavailable", (string?)actual["status"]);
                Assert.Equal("notAdmitted", (string?)actual["reason"]); Assert.Null(actual["values"]);
            }
            else
            {
                Assert.Equal("notAdmitted", (string?)actual["status"]);
                Assert.Null(actual["expectedShot"]); Assert.Null(actual["expectedHpPerSecond"]);
            }
            var tool = await mcp.Tool(method, request);
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            Assert.True(JsonNode.DeepEquals(actual, tool["structuredContent"]));
        }
    }

    [Fact]
    public async Task ContentErrorsDoNotRelaxVersionShapeOrInputRoleValidation()
    {
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        foreach (var (method, request) in Endpoints(Fit(587, 2889, 185)))
        {
            foreach (var mutation in new[] { "version", "type", "unknown", "shape" })
            {
                var bad = JsonSerializer.SerializeToNode(request, FitEvalContract.Json)!;
                var fit = method == "fit.evaluate" ? bad : bad["fit"]!;
                if (mutation == "version") bad["schemaVersion"] = "wrong";
                if (mutation == "type") fit["modules"]![0]!["typeId"] = int.MaxValue;
                if (mutation == "unknown") bad["extra"] = true;
                if (mutation == "shape") fit["modules"] = "not-an-array";
                var reply = await host.Query(method, bad);
                Assert.Equal(-32602, (int)reply["error"]!["code"]!); Assert.Null(reply["result"]);
                Assert.True((await mcp.Tool(method, bad))["isError"]!.GetValue<bool>());
            }
        }
    }

    private static FitEvalRequest Fit(int hull, int weapon, int charge)
        => new(FitEvalContract.Version, hull,
            [new(Rack.High, 0, weapon, ModuleState.Active, charge), new(Rack.Low, 0, 1183, ModuleState.Active)],
            [], [], [], new SkillProfile(new Dictionary<int, int>(), 5));

    private static IEnumerable<(string Method, object Request)> Endpoints(FitEvalRequest fit, string path = "high:0")
    {
        yield return ("fit.evaluate", fit);
        yield return ("fit.capacitorUsage", new CapacitorUsageRequest(CapacitorUsage.Version, fit));
        yield return ("fit.capacitorAverage", new CapacitorAverageRequest(CapacitorAverage.Version, fit));
        yield return ("fit.capacitorDiscrete", new CapacitorDiscreteRequest(CapacitorDiscrete.Version, fit));
        yield return ("fit.turretApplication", new TurretApplicationRequest(TurretApplication.Version,
            fit, path, new(40, 500, 0)));
        yield return ("fit.missileApplication", new MissileApplicationRequest(MissileApplication.Version,
            fit, path, new(40, 100)));
    }

    private static JsonNode Issues(JsonNode response, string method)
        => method == "fit.capacitorAverage" ? response["usage"]!["issues"]! : response["issues"]!;

    private static void ClearIssues(JsonNode response, string method)
    {
        if (method == "fit.capacitorAverage") response = response["usage"]!;
        response.AsObject().Remove("issues");
    }
}
