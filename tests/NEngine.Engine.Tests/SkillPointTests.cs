using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class SkillPointTests
{
    [Theory]
    [InlineData(3300, new long[] { 0, 250, 1414, 8000, 45255, 256000 })]
    [InlineData(3408, new long[] { 0, 1000, 5657, 32000, 181019, 1024000 })]
    [InlineData(11015, new long[] { 0, 3, 14, 80, 453, 2560 })]
    public async Task ActualHostProjectsEveryThresholdAndReportedPartialBoundary(int typeId, long[] thresholds)
    {
        await using var client = new ScenarioStdioClient();
        for (var level = 0; level <= 5; level++)
            foreach (var sp in new[] { Math.Max(0, thresholds[level] - 1), thresholds[level], thresholds[level] + 1 })
            {
                var request = new SkillPointRequest(SkillPointProjection.Version, [new(typeId, level, sp)]);
                var result = (await client.Query("skills.projectPoints", request))["result"]!;
                Assert.Equal(SkillPointProjection.Version, result["schemaVersion"]!.GetValue<string>());
                Assert.Equal(Shared.Data.Build, result["dataBuild"]!.GetValue<int>());
                Assert.Equal(Shared.Data.SourceSha256, result["dataSourceSha256"]!.GetValue<string>());
                Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(SkillPointProjection.Rule,
                    FitEvalContract.Json), result["rule"]));
                Assert.Equal("minimumAtRequestedLevels", result["skillPointSemantics"]!.GetValue<string>());
                Assert.Equal(thresholds[level], result["minimumTotal"]!.GetValue<long>());
                var row = result["skills"]![0]!;
                Assert.Equal(thresholds, row["thresholds"]!.Deserialize<long[]>());
                Assert.Equal(thresholds[level], row["minimumSkillPoints"]!.GetValue<long>());
                Assert.Equal(sp, row["reportedSkillPoints"]!.GetValue<long>());
                Assert.Equal(Array.FindLastIndex(thresholds, t => t <= sp), row["projectedLevel"]!.GetValue<int>());
            }
    }

    [Fact]
    public void MissingReportedSpUnknownTypesAndMissingRankNeverFabricateZeroTotals()
    {
        var service = new SkillPointProjection(Shared.Data);
        var result = service.Project(new(SkillPointProjection.Version,
            [new(3300, 3), new(int.MaxValue, 0, 10), new(587, 0), new(20127, 1, 100)]));
        Assert.False(result.Complete); Assert.Null(result.MinimumTotal);
        Assert.Equal(8000, result.KnownMinimumSubtotal);
        Assert.Null(result.Skills[0].ReportedSkillPoints); Assert.Null(result.Skills[0].ProjectedLevel);
        Assert.Equal("unknownSkillType", result.Skills[1].UnavailableReason);
        Assert.Equal("notASkill", result.Skills[2].UnavailableReason); Assert.Null(result.Skills[2].Thresholds);
        Assert.Equal("missingSkillTimeConstant", result.Skills[3].UnavailableReason);
        Assert.Equal(new long?[] { 0, null, null, null, null, null }, result.Skills[3].Thresholds);
        Assert.Null(result.Skills[3].ProjectedLevel);
        var zero = service.Project(new(SkillPointProjection.Version, [new(20127, 0)]));
        Assert.True(zero.Complete); Assert.Equal(0, zero.MinimumTotal);
        Assert.Equal(0, service.Project(new(SkillPointProjection.Version, [])).MinimumTotal);
        var excess = service.Project(new(SkillPointProjection.Version,
            [new(3300, 0, CharacterSkillContract.MaxSafeInteger)]));
        Assert.Equal(5, excess.Skills[0].ProjectedLevel); Assert.Equal(0, excess.MinimumTotal);
        Assert.Equal(CharacterSkillContract.MaxSafeInteger, excess.Skills[0].ReportedSkillPoints);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"schemaVersion\":\"bad\",\"skills\":[]}")]
    [InlineData("{\"schemaVersion\":\"skill-points-v1\",\"skills\":null}")]
    [InlineData("{\"schemaVersion\":\"skill-points-v1\",\"skills\":[],\"skills\":[]}")]
    [InlineData("{\"schemaVersion\":\"skill-points-v1\",\"skills\":[],\"profile\":{}}")]
    public void MalformedEnvelopesReject(string parameters) => Reject(parameters);

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"typeId\":3300}")]
    [InlineData("{\"typeId\":3300,\"level\":null}")]
    [InlineData("{\"typeId\":3300,\"level\":6}")]
    [InlineData("{\"typeId\":3300,\"level\":-1}")]
    [InlineData("{\"typeId\":0,\"level\":1}")]
    [InlineData("{\"typeId\":3300,\"level\":1.5}")]
    [InlineData("{\"typeId\":3300,\"level\":1,\"reportedSkillPoints\":-1}")]
    [InlineData("{\"typeId\":3300,\"level\":1,\"reportedSkillPoints\":9007199254740992}")]
    [InlineData("{\"typeId\":3300,\"level\":1,\"reportedSkillPoints\":2.5}")]
    [InlineData("{\"typeId\":3300,\"level\":1,\"reportedSkillPoints\":\"3\"}")]
    [InlineData("{\"typeId\":3300,\"level\":1,\"level\":2}")]
    [InlineData("{\"typeId\":3300,\"level\":1},{\"typeId\":3300,\"level\":2}")]
    public void MalformedRowsReject(string rows)
        => Reject("{\"schemaVersion\":\"skill-points-v1\",\"skills\":[" + rows + "]}");

    [Fact]
    public async Task McpDiscoversSameContractAndDelegatesSuccessAndRejection()
    {
        await using var client = new McpStdioClient();
        await client.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await client.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => t!["name"]!.GetValue<string>() == "skills.projectPoints")!["inputSchema"]!;
        Assert.Equal(SkillPointProjection.Version,
            schema["properties"]!["schemaVersion"]!["const"]!.GetValue<string>());
        var request = new SkillPointRequest(SkillPointProjection.Version, [new(3300, 3, 8001), new(3408, 2)]);
        var actual = await client.Tool("skills.projectPoints", request);
        Assert.False(actual["isError"]?.GetValue<bool>() ?? false);
        var expected = new SkillPointProjection(Shared.Data).Project(request);
        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(expected, FitEvalContract.Json),
            actual["structuredContent"]));
        var bad = new SkillPointRequest(SkillPointProjection.Version, [new(3300, 6)]);
        Assert.True((await client.Tool("skills.projectPoints", bad))["isError"]!.GetValue<bool>());
        var oversized = new SkillPointRequest(SkillPointProjection.Version,
            Enumerable.Range(1, 2001).Select(i => new SkillPointInput(i, 0)).ToArray());
        Assert.True((await client.Tool("skills.projectPoints", oversized))["isError"]!.GetValue<bool>());
    }

    private static void Reject(string parameters)
    {
        var server = new FittingRpcServer(new FittingSession(Shared.Data));
        var reply = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
            + "\"method\":\"skills.projectPoints\",\"params\":" + parameters + "}")!)!;
        Assert.Null(reply["result"]); Assert.Equal(-32602, reply["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public void EveryMinimumMatchesTheUnchangedFrozenCliCapture()
    {
        var fixture = JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "tests/fixtures/skill-points-v1/legacy.json")))!;
        Assert.Equal(SkillPointProjection.ReferenceRevision, fixture["revision"]!.GetValue<string>());
        Assert.Equal(SkillPointProjection.Rule.SourceSha256, fixture["sourceSha256"]!.GetValue<string>());
        Assert.Equal(Shared.Data.SourceSha256, fixture["dataSourceSha256"]!.GetValue<string>());
        var service = new SkillPointProjection(Shared.Data);
        foreach (var level in fixture["levels"]!.AsArray())
        {
            var inputs = level!["items"]!.AsArray().Select(r => new SkillPointInput(
                r!["typeId"]!.GetValue<int>(), r["level"]!.GetValue<int>())).ToArray();
            var actual = service.Project(new(SkillPointProjection.Version, inputs));
            Assert.Equal(level["total"]?.GetValue<long>(), actual.MinimumTotal);
            Assert.Equal(level["knownSubtotal"]!.GetValue<long>(), actual.KnownMinimumSubtotal);
            Assert.Equal(level["items"]!.AsArray().Select(r => r!["value"]?.GetValue<long>()),
                actual.Skills.Select(r => r.MinimumSkillPoints));
        }
    }
}
