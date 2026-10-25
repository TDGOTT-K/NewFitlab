using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CharacterSkillTests
{
    private static JsonNode Snapshot() => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
        "tests/fixtures/character-skills-v1/snapshot.json")))!;
    private static FittingRpcServer Server() => new(new FittingSession(Shared.Data));
    private static JsonNode Call(FittingRpcServer server, string method, object parameters)
        => JsonNode.Parse(server.ProcessLine(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1,
            method, @params = parameters }, FitEvalContract.Json))!)!;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task ActualStdioSnapshotToFitPreservesEffectiveLevelsAndFittingWarnings(int level)
    {
        await using var client = new ScenarioStdioClient();
        var request = Snapshot(); request["skills"]![0]!["effectiveLevel"] = level;
        var reply = await client.Query("skills.admitSnapshot", request);
        Assert.Null(reply["error"]);
        var result = reply["result"]!;
        Assert.Equal(CharacterSkillContract.Version, result["schemaVersion"]!.GetValue<string>());
        Assert.Equal(Shared.Data.Build, result["dataBuild"]!.GetValue<int>());
        Assert.Equal(Shared.Data.SourceSha256, result["dataSourceSha256"]!.GetValue<string>());
        Assert.Equal("callerReported", result["verification"]!.GetValue<string>());
        Assert.Equal("reportedOnly", result["skillPointSemantics"]!.GetValue<string>());
        foreach (var field in new[] { "character", "provenance", "skills" })
            Assert.True(JsonNode.DeepEquals(request[field], result[field]));
        var profile = result["profile"]!.Deserialize<SkillProfile>(FitEvalContract.Json)!;
        Assert.Equal(level, profile.Level(3449)); Assert.Equal(0, profile.Level(3300));
        Assert.Single(profile.Levels); Assert.Equal(0, profile.DefaultLevel);
        var fit = new FitEvalRequest(FitEvalContract.Version, 587, [], [], [], [], profile);
        var evaluated = (await client.Query("fit.evaluate", fit))["result"]!;
        var direct = new FittingSession(Shared.Data).EvaluateFit(new(587, [], [], [], [], profile));
        Assert.Equal(direct.Stats, evaluated["stats"]!.Deserialize<Dictionary<string, double>>());
        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(direct.Issues, FitEvalContract.Json),
            evaluated["issues"]));
        Assert.Contains(direct.Issues, i => i.Severity == IssueSeverity.Warning && i.Code == "SKILL_REQUIREMENT");
        var described = (await client.Query("skills.describe", new
        {
            schemaVersion = CharacterSkillContract.Version, typeIds = new[] { 3449 }, profile,
        }))["result"]!;
        Assert.Equal(level, described["skills"]![0]!["level"]!.GetValue<int>());
        Assert.Null(described["skills"]![0]!["skillPoints"]);
    }

    [Fact]
    public void DirectPrerequisitesUseTheExistingProfileWithoutChangingOrExpandingIt()
    {
        var skill = Shared.Data.Types.ToArray().First(t => t.CategoryId == 16
            && Shared.Data.RequiredSkills(t).Length > 0);
        var profile = new SkillProfile(new Dictionary<int, int> { [skill.TypeId] = 0 }, 5);
        var request = new SkillDescribeRequest(CharacterSkillContract.Version, [skill.TypeId, 3449], profile);
        var actual = Call(Server(), "skills.describe", request)["result"]!;
        Assert.Equal(0, actual["minLevel"]!.GetValue<int>()); Assert.Equal(5, actual["maxLevel"]!.GetValue<int>());
        Assert.Equal("notDerived", actual["skillPointSemantics"]!.GetValue<string>());
        var row = actual["skills"]![0]!;
        Assert.Equal(0, row["level"]!.GetValue<int>()); Assert.True(row["explicit"]!.GetValue<bool>());
        var expected = Shared.Data.RequiredSkills(skill).ToArray().Select(r =>
            new SkillPrerequisite(r.SkillTypeId, r.Level, profile.Level(r.SkillTypeId), true)).ToArray();
        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(expected, FitEvalContract.Json),
            row["prerequisites"]));
        Assert.Equal(5, actual["skills"]![1]!["level"]!.GetValue<int>());
        Assert.False(actual["skills"]![1]!["explicit"]!.GetValue<bool>());
        Assert.Single(profile.Levels);
        var zero = request with { Profile = new(new Dictionary<int, int> { [skill.TypeId] = 5 }, 0) };
        var unmet = Call(Server(), "skills.describe", zero)["result"]!["skills"]![0]!;
        Assert.Equal(5, unmet["level"]!.GetValue<int>());
        Assert.All(unmet["prerequisites"]!.AsArray(), p => Assert.False(p!["met"]!.GetValue<bool>()));
    }

    [Theory]
    [InlineData("schemaVersion", "\"bad\"")]
    [InlineData("character", "null")]
    [InlineData("character/characterId", "0")]
    [InlineData("character/characterId", "9007199254740992")]
    [InlineData("character/characterId", "1.5")]
    [InlineData("character/name", "\" \"")]
    [InlineData("provenance", "null")]
    [InlineData("provenance/source", "\"local\"")]
    [InlineData("provenance/observedAt", "\"2026-10-25T00:00:00\"")]
    [InlineData("provenance/observedAt", "\"2026-02-30T00:00:00Z\"")]
    [InlineData("complete", "false")]
    [InlineData("skills", "null")]
    [InlineData("skills", "[null]")]
    [InlineData("skills", "[{\"typeId\":3300}]")]
    [InlineData("skills", "[{\"typeId\":3300,\"trainedLevel\":0,\"effectiveLevel\":1}]")]
    [InlineData("skills/0/typeId", "587")]
    [InlineData("skills/0/typeId", "2147483647")]
    [InlineData("skills/0/trainedLevel", "6")]
    [InlineData("skills/0/effectiveLevel", "-1")]
    [InlineData("skills/0/effectiveLevel", "2.5")]
    [InlineData("skills/0/skillPoints", "-1")]
    [InlineData("skills/0/skillPoints", "1.5")]
    [InlineData("skills/0/skillPoints", "9007199254740992")]
    [InlineData("skills/0/skillPoints", "\"8000\"")]
    [InlineData("token", "\"not-a-token\"")]
    public void MalformedSnapshotsNeverProduceAProfile(string path, string json)
    {
        var request = Snapshot(); var parts = path.Split('/'); var target = request;
        foreach (var part in parts[..^1]) target = target is JsonArray a ? a[int.Parse(part)]! : target[part]!;
        target[parts[^1]] = JsonNode.Parse(json);
        AssertRejected(Call(Server(), "skills.admitSnapshot", request));
    }

    [Fact]
    public void MissingFieldsDuplicatesAndInvalidLocalProfilesRejectWithoutPersistentState()
    {
        var server = Server(); var snapshot = Snapshot();
        var before = Call(server, "skills.admitSnapshot", snapshot)["result"]!;
        AssertRejected(JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
            + "\"method\":\"skills.admitSnapshot\",\"params\":" + Snapshot().ToJsonString()
                .Replace("\"complete\":true", "\"complete\":false,\"complete\":true", StringComparison.Ordinal)
            + "}")!)!);
        foreach (var field in new[] { "schemaVersion", "character", "provenance", "complete", "skills" })
        {
            var missing = snapshot.DeepClone().AsObject(); missing.Remove(field);
            AssertRejected(Call(server, "skills.admitSnapshot", missing));
        }
        snapshot["skills"]!.AsArray().Add(snapshot["skills"]![0]!.DeepClone());
        AssertRejected(Call(server, "skills.admitSnapshot", snapshot));
        foreach (var parameters in new[]
        {
            "{\"schemaVersion\":\"character-skills-v1\",\"typeIds\":[3300,3300]}",
            "{\"schemaVersion\":\"character-skills-v1\",\"typeIds\":[587]}",
            "{\"schemaVersion\":\"character-skills-v1\",\"typeIds\":[3300],\"typeIds\":[3449]}",
        }) AssertRejected(JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
            + "\"method\":\"skills.describe\",\"params\":" + parameters[..^1]
            + ",\"profile\":{\"levels\":{},\"defaultLevel\":0}}}")!)!);
        foreach (var levels in new[] { "{\"03300\":1}", "{\"3300\":1,\"3300\":2}", "{\"3300\":6}",
            "{\"587\":1}", "{\"+3300\":1}", "null" })
            AssertRejected(JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
                + "\"method\":\"skills.describe\",\"params\":{\"schemaVersion\":\"character-skills-v1\","
                + "\"typeIds\":[3300],\"profile\":{\"defaultLevel\":0,\"levels\":" + levels + "}}}")!)!);
        Assert.True(JsonNode.DeepEquals(before, Call(server, "skills.admitSnapshot", Snapshot())["result"]));
        var empty = Snapshot(); empty["skills"] = new JsonArray();
        Assert.Empty(Call(server, "skills.admitSnapshot", empty)["result"]!["profile"]!["levels"]!.AsObject());
        var absentSp = Snapshot(); absentSp["skills"]![0]!.AsObject().Remove("skillPoints");
        Assert.Null(Call(server, "skills.admitSnapshot", absentSp)["result"]!["skills"]![0]!["skillPoints"]);
    }

    [Fact]
    public async Task McpDiscoversAndDelegatesTheSameSnapshotBoundary()
    {
        await using var client = new McpStdioClient();
        await client.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await client.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        Assert.Contains(tools, t => t!["name"]!.GetValue<string>() == "skills.describe");
        var schema = tools.Single(t => t!["name"]!.GetValue<string>() == "skills.admitSnapshot")!["inputSchema"]!;
        Assert.Equal(CharacterSkillContract.Version,
            schema["properties"]!["schemaVersion"]!["const"]!.GetValue<string>());
        var response = await client.Tool("skills.admitSnapshot", Snapshot());
        Assert.False(response["isError"]?.GetValue<bool>() ?? false);
        Assert.Equal(2, response["structuredContent"]!["profile"]!["levels"]!["3449"]!.GetValue<int>());
        var invalid = Snapshot(); invalid["complete"] = false;
        Assert.True((await client.Tool("skills.admitSnapshot", invalid))["isError"]!.GetValue<bool>());
    }

    private static void AssertRejected(JsonNode reply)
    {
        Assert.Null(reply["result"]);
        Assert.Equal(-32602, reply["error"]!["code"]!.GetValue<int>());
    }
}
