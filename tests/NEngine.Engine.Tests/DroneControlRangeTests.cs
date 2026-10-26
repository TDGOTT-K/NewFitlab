using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class DroneControlRangeTests
{
    private const string Key = "drone.control_range_m";
    private static JsonNode Fixture() => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
        "tests/fixtures/drone-control-range/pyfa.json")))!;
    private static FitEvalRequest Request(JsonNode sample) => sample["fit"]!.Deserialize<FitEvalRequest>(
        FitEvalContract.Json)!;

    [Fact]
    public void NewNativeControlsReadFinalCharacterRangeAndPreserveEveryExistingStat()
    {
        var fixture = Fixture();
        Assert.Equal("075d5c4585b48de6401cb52f74c679c6f994cf19", (string?)fixture["generator"]!["revision"]);
        Assert.Equal("72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944",
            (string?)fixture["generator"]!["sourceArchiveSha256"]);
        Assert.Equal(Shared.Data.SourceSha256, (string?)fixture["generator"]!["dataSourceSha256"]);
        Assert.Equal(10, fixture["samples"]!.AsArray().Count);
        var session = new FittingSession(Shared.Data);
        var evaluator = new FitEvaluator(session);
        foreach (var sample in fixture["samples"]!.AsArray())
        {
            var request = Request(sample!);
            var result = session.EvaluateFit(evaluator.Admit(request), out var compiled);
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            Assert.Equal((double)sample!["stats"]![Key]!, result.Stats[Key]);
            Assert.Equal(result.Items["char"][458], result.Stats[Key]);
            var plain = evaluator.Evaluate(request);
            var described = evaluator.Evaluate(request with { IncludeStatInfo = true });
            Assert.Null(plain.StatInfo); Assert.Equal(plain.Stats, described.Stats);
            Assert.Equal(plain.Issues, described.Issues);
            var info = described.StatInfo![Key];
            Assert.Equal("m", info.Scale); Assert.Equal(1, info.UnitId); Assert.NotNull(info.Unit);
            Assert.Equal(["direct"], info.Provenance.Traits);
            Assert.Equal([458], info.Provenance.SourceAttributes.Select(a => a.AttributeId));
            Assert.Equal(FitEvalContract.Unsupported, plain.Unsupported);
            // Isolated missing final data is not zero; every pre-existing statistic remains identical.
            result.Items["char"].Remove(458);
            var missing = FitStats.Compute(compiled, result.Items, result.Issues.ToList());
            Assert.False(missing.ContainsKey(Key));
            Assert.Equal(result.Stats.Where(p => p.Key != Key).ToDictionary(), missing);
            result.Items["char"][458] = 0; // Synthetic final-source zero, not an independent native answer.
            Assert.Equal(0, FitStats.Compute(compiled, result.Items, result.Issues.ToList())[Key]);
        }
    }

    [Fact]
    public void ActualFinalAttributeFaultOmitsValueAndMetadataWithoutInventingZero()
    {
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin");
        var tables = StaticFormat.Read(File.ReadAllBytes(path));
        var character = Shared.Data.Type(1373);
        for (var i = character.AttributeStart; i < character.AttributeStart + character.AttributeCount; i++)
            if (tables.TypeAttributes[i].AttributeId == 458)
                tables.TypeAttributes[i] = tables.TypeAttributes[i] with { Value = double.NaN };
        var evaluator = new FitEvaluator(new(StaticData.FromTables(tables)));
        var response = evaluator.Evaluate(Request(Fixture()["samples"]![0]!) with { IncludeStatInfo = true });
        Assert.Contains(response.Issues, i => i.Code == "ATTRIBUTE_FAULT" && i.Path == "char"
            && i.Message.StartsWith("attribute 458:", StringComparison.Ordinal));
        Assert.False(response.Items["char"].ContainsKey(458));
        Assert.False(response.Stats.ContainsKey(Key)); Assert.False(response.StatInfo!.ContainsKey(Key));
    }

    [Fact]
    public async Task RealHostAndMcpAgreeOnDefaultAndOptionalMetadataAndRejectUnsupportedHullRoles()
    {
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        foreach (var sample in Fixture()["samples"]!.AsArray())
        {
            JsonNode? plain = null;
            foreach (var include in new[] { false, true })
            {
                var request = Request(sample!) with { IncludeStatInfo = include };
                var reply = await host.Query("fit.evaluate", request);
                Assert.Null(reply["error"]);
                var result = reply["result"]!;
                Assert.Equal((double)sample!["stats"]![Key]!, (double)result["stats"]![Key]!);
                var tool = await mcp.Tool("fit.evaluate", request);
                Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
                Assert.True(JsonNode.DeepEquals(result, tool["structuredContent"]));
                Assert.True(JsonNode.DeepEquals(result, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
                if (!include) { plain = result; Assert.Null(result["statInfo"]); }
                else
                {
                    Assert.Equal("m", (string?)result["statInfo"]![Key]!["scale"]);
                    result.AsObject().Remove("statInfo");
                    Assert.True(JsonNode.DeepEquals(plain, result));
                }
            }
        }
        foreach (var id in new[] { 1373, 2456 })
        {
            var request = Request(Fixture()["samples"]![0]!) with { HullTypeId = id };
            var reply = await host.Query("fit.evaluate", request);
            var tool = await mcp.Tool("fit.evaluate", request);
            Assert.Equal(-32602, (int)reply["error"]!["code"]!); Assert.True((bool)tool["isError"]!);
            Assert.True(JsonNode.DeepEquals(reply["error"], tool["structuredContent"]));
        }
    }
}
