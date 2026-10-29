using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class SkillAdjustmentTests
{
    [Fact]
    public void CapturedEdgesRaiseOnlyAnIndependentProfileAndReachAnIdempotentFixedPoint()
    {
        var profile = new SkillProfile(new Dictionary<int, int> { [3302] = 1, [3300] = 0, [3449] = 0 }, 0);
        var before = JsonSerializer.Serialize(profile);
        var service = new SkillPrerequisites(Shared.Data);
        var result = service.Adjust([3302], profile);
        Assert.True(result.Complete); Assert.Empty(result.Unavailable);
        Assert.Equal(new SkillPrerequisiteRaise(3300, 0, 1, true), Assert.Single(result.RaisedSkills));
        Assert.Equal(new[] { 3300, 3302 }, result.EvaluatedTypeIds);
        Assert.Equal(1, result.Profile.Level(3300)); Assert.Equal(0, result.Profile.Level(3449));
        Assert.NotSame(profile.Levels, result.Profile.Levels); Assert.Equal(before, JsonSerializer.Serialize(profile));
        Assert.Equal(JsonSerializer.Serialize(result), JsonSerializer.Serialize(service.Adjust([3302], profile)));
        Assert.Empty(service.Adjust([3302], result.Profile).RaisedSkills);
        var advanced = service.Adjust([11084], new(new Dictionary<int, int> { [11084] = 1 }, 0));
        Assert.True(advanced.Complete); Assert.Equal(5, advanced.Profile.Level(3302));
        Assert.Contains(advanced.RaisedSkills, r => r.TypeId == 3302 && r.ToLevel == 5 && !r.WasExplicit);
        foreach (var id in advanced.EvaluatedTypeIds)
            foreach (var requirement in Shared.Data.RequiredSkills(Shared.Data.Type(id)))
                Assert.True(advanced.Profile.Level(requirement.SkillTypeId) >= requirement.Level);
    }

    [Fact]
    public void DefaultsZerosHigherLevelsEmptySelectionsAndUnselectedDependentsRemainExplicit()
    {
        var service = new SkillPrerequisites(Shared.Data);
        for (var level = 0; level <= 5; level++)
        {
            var profile = new SkillProfile(new Dictionary<int, int> { [3300] = 0, [3449] = 0 }, level);
            var result = service.Adjust([3302], profile);
            Assert.Equal(level, result.Profile.DefaultLevel); Assert.Equal(0, result.Profile.Level(3449));
            Assert.Equal(level > 0 ? 1 : 0, result.Profile.Level(3300));
            Assert.Equal(level > 0 ? 1 : 0, result.RaisedSkills.Count);
            var higher = service.Adjust([3302], new(new Dictionary<int, int> { [3300] = 5 }, level));
            Assert.Empty(higher.RaisedSkills); Assert.Single(higher.Profile.Levels);
        }
        var zero = new SkillProfile(new Dictionary<int, int> { [3302] = 0 }, 5);
        Assert.Empty(service.Adjust([3302], zero).EvaluatedTypeIds);
        Assert.Empty(service.Adjust([3302], zero).RaisedSkills);
        var empty = service.Adjust([], zero);
        Assert.True(empty.Complete); Assert.Equal(zero.Levels, empty.Profile.Levels);
        var unselected = service.Adjust([3300], new(new Dictionary<int, int> { [11084] = 1 }, 0));
        Assert.Empty(unselected.EvaluatedTypeIds); Assert.Equal(0, unselected.Profile.Level(3302));
    }

    [Theory]
    [InlineData(182, null, "incompletePair")]
    [InlineData(277, null, "incompletePair")]
    [InlineData(182, 3300.5, "invalidPair")]
    [InlineData(182, 0d, "invalidPair")]
    [InlineData(182, double.NaN, "invalidPair")]
    [InlineData(277, 0d, "invalidPair")]
    [InlineData(277, 6d, "invalidPair")]
    [InlineData(277, 1.5, "invalidPair")]
    [InlineData(182, (double)int.MaxValue, "unknownPrerequisiteSkill")]
    [InlineData(182, 587d, "prerequisiteNotASkill")]
    public void SyntheticMalformedRawPairsAreUnavailableNotDefaulted(int attribute, double? value, string reason)
    {
        var data = Alter(3302, new() { [attribute] = value });
        var profile = new SkillProfile(new Dictionary<int, int> { [3302] = 1 }, 0);
        var result = new SkillPrerequisites(data).Adjust([3302], profile);
        Assert.False(result.Complete);
        Assert.Equal(Enum.Parse<SkillPrerequisiteUnavailableReason>(reason, true),
            Assert.Single(result.Unavailable).Reason);
        Assert.Equal(1, result.Unavailable[0].Slot); Assert.Empty(result.RaisedSkills);
        Assert.Equal(0, result.Profile.Level(3300));
        Assert.Equal(reason, Assert.Single(new SkillAdjustment(data)
            .Adjust(Request(profile, [3302])).Unavailable).Reason);
    }

    [Fact]
    public void MissingDeclarationDefinitionsAndPartialValidEdgesNeverClaimCompletion()
    {
        var profile = new SkillProfile(new Dictionary<int, int> { [3302] = 1 }, 0);
        var partialData = Alter(3302, new() { [275] = null, [183] = 3449 });
        var partial = new SkillPrerequisites(partialData).Adjust([3302], profile);
        Assert.False(partial.Complete); Assert.Equal(1, partial.Profile.Level(3300));
        Assert.Contains(partial.Unavailable, d => d.TypeId == 3302
            && d.Reason == SkillPrerequisiteUnavailableReason.MissingSkillDeclaration);
        Assert.Contains(partial.Unavailable, d => d.Slot == 2
            && d.Reason == SkillPrerequisiteUnavailableReason.IncompletePair);
        var partialWire = new SkillAdjustment(partialData).Adjust(Request(profile, [3302]));
        Assert.Equal(new[] { "missingSkillDeclaration", "incompletePair" },
            partialWire.Unavailable.Select(d => d.Reason));
        var tables = Tables(); tables.Attributes = tables.Attributes.Where(a => a.AttributeId != 277).ToArray();
        var absentData = StaticData.FromTables(tables);
        var absent = new SkillPrerequisites(absentData).Adjust([3302], profile);
        Assert.False(absent.Complete); Assert.Equal(0, absent.Profile.Level(3300));
        Assert.Equal(SkillPrerequisiteUnavailableReason.UnavailableSlotDefinitions,
            Assert.Single(absent.Unavailable).Reason);
        Assert.Equal("unavailableSlotDefinitions", Assert.Single(new SkillAdjustment(absentData)
            .Adjust(Request(profile, [3302])).Unavailable).Reason);
        var unavailable = new SkillPrerequisites(Shared.Data).Adjust([20127],
            new(new Dictionary<int, int> { [20127] = 1 }, 0));
        Assert.False(unavailable.Complete); Assert.Empty(unavailable.RaisedSkills);
        Assert.Equal(SkillPrerequisiteUnavailableReason.MissingSkillDeclaration,
            Assert.Single(unavailable.Unavailable).Reason);
    }

    [Fact]
    public void SyntheticRepeatedEdgesAndCyclesConvergeWithoutDowngradesOrOrderDependence()
    {
        var data = Alter(3302, new() { [183] = 3300, [278] = 4 },
            (3300, new() { [182] = 3302, [277] = 5 }));
        var profile = new SkillProfile(new Dictionary<int, int> { [3302] = 1 }, 0);
        var service = new SkillPrerequisites(data); var result = service.Adjust([3302, 3300], profile);
        Assert.True(result.Complete); Assert.Equal(4, result.Profile.Level(3300));
        Assert.Equal(5, result.Profile.Level(3302)); Assert.Equal(2, result.EvaluatedTypeIds.Count);
        Assert.Equal(new[] { new SkillPrerequisiteRaise(3300, 0, 4, false),
            new SkillPrerequisiteRaise(3302, 1, 5, true) },
            result.RaisedSkills);
        Assert.Equal(JsonSerializer.Serialize(result),
            JsonSerializer.Serialize(service.Adjust([3300, 3302], profile)));
        Assert.Empty(service.Adjust([3302, 3300], result.Profile).RaisedSkills);
    }

    [Theory]
    [InlineData("schemaVersion", "\"bad\"")]
    [InlineData("dataBuild", "0")]
    [InlineData("dataSourceSha256", "\"stale\"")]
    [InlineData("typeIds", "[3302,3302]")]
    [InlineData("typeIds", "[587]")]
    [InlineData("typeIds", "[2147483647]")]
    [InlineData("typeIds", "[null]")]
    [InlineData("typeIds", "[3302.5]")]
    [InlineData("typeIds", "null")]
    [InlineData("profile", "null")]
    [InlineData("profile", "{\"defaultLevel\":6,\"levels\":{}}")]
    [InlineData("profile", "{\"defaultLevel\":0,\"levels\":{\"03302\":1}}")]
    [InlineData("profile", "{\"defaultLevel\":0,\"levels\":{\"587\":1}}")]
    [InlineData("profile", "{\"defaultLevel\":0,\"levels\":{\"3302\":-1}}")]
    [InlineData("profile", "{\"defaultLevel\":0,\"levels\":{\"3302\":1.5}}")]
    [InlineData("profile", "{\"defaultLevel\":0,\"levels\":null}")]
    [InlineData("unexpected", "true")]
    public void InvalidOrStaleInputsNeverReturnAnAdjustedProfile(string field, string value)
    {
        var request = JsonSerializer.SerializeToNode(Request(SkillProfile.AllFive, [3302]), FitEvalContract.Json)!;
        request[field] = JsonNode.Parse(value); AssertRejected(request.ToJsonString());
    }

    [Fact]
    public async Task ActualHostAndMcpExposeTheSameExplicitContractWithoutChangingRawDescribe()
    {
        var request = Request(new(new Dictionary<int, int> { [3302] = 1, [3300] = 0 }, 0), [3302]);
        var json = JsonSerializer.SerializeToNode(request, FitEvalContract.Json)!.AsObject();
        foreach (var key in json.Select(p => p.Key).ToArray())
        {
            var missing = json.DeepClone().AsObject(); missing.Remove(key); AssertRejected(missing.ToJsonString());
        }
        AssertRejected(json.ToJsonString().Replace("\"3302\":1", "\"3302\":1,\"3302\":2",
            StringComparison.Ordinal));
        var oversized = json.DeepClone(); oversized["typeIds"] = new JsonArray(
            Enumerable.Range(1, 2001).Select(id => (JsonNode?)JsonValue.Create(id)).ToArray());
        AssertRejected(oversized.ToJsonString());
        await using var host = new ScenarioStdioClient();
        var actual = (await host.Query("skills.adjustPrerequisites", request))["result"]!;
        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(new SkillAdjustment(Shared.Data).Adjust(request),
            FitEvalContract.Json), actual));
        Assert.Equal(Shared.Data.Build, actual["dataBuild"]!.GetValue<int>());
        var raw = (await host.Query("skills.describe", new SkillDescribeRequest(CharacterSkillContract.Version,
            [3302], request.Profile)))["result"]!;
        Assert.Equal(0, raw["skills"]![0]!["prerequisites"]![0]!["actualLevel"]!.GetValue<int>());
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "skills.adjustPrerequisites")!["inputSchema"]!;
        Assert.Equal(SkillAdjustment.Version, (string?)schema["properties"]!["schemaVersion"]!["const"]);
        Assert.Equal(2000, (int?)schema["properties"]!["typeIds"]!["maxItems"]);
        Assert.True(JsonNode.DeepEquals(actual, (await mcp.Tool("skills.adjustPrerequisites", request))
            ["structuredContent"]));
        Assert.True((await mcp.Tool("skills.adjustPrerequisites", request with { DataBuild = 0 }))
            ["isError"]!.GetValue<bool>());
    }

    private static SkillAdjustmentRequest Request(SkillProfile profile, int[] roots)
        => new(SkillAdjustment.Version, Shared.Data.Build, Shared.Data.SourceSha256, roots, profile);
    private static void AssertRejected(string parameters)
    {
        var server = new FittingRpcServer(new FittingSession(Shared.Data));
        var reply = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
            + "\"method\":\"skills.adjustPrerequisites\",\"params\":" + parameters + "}")!)!;
        Assert.Null(reply["result"]); Assert.Equal(-32602, reply["error"]!["code"]!.GetValue<int>());
    }

    private static StaticTables Tables() => StaticFormat.Read(File.ReadAllBytes(
        Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin")));

    private static StaticData Alter(int id, Dictionary<int, double?> changes,
        params (int Id, Dictionary<int, double?> Changes)[] additional)
    {
        var tables = Tables(); var edits = additional.Prepend((id, changes)).ToDictionary(e => e.Item1, e => e.Item2);
        var attributes = new List<TypeAttribute>();
        for (var i = 0; i < tables.Types.Length; i++)
        {
            var type = tables.Types[i];
            var values = tables.TypeAttributes.AsSpan(type.AttributeStart, type.AttributeCount).ToArray()
                .ToDictionary(a => a.AttributeId, a => a.Value);
            if (edits.TryGetValue(type.TypeId, out var edit))
                foreach (var (key, value) in edit)
                    if (value is { } number) values[key] = number; else values.Remove(key);
            tables.Types[i] = type with { AttributeStart = attributes.Count, AttributeCount = values.Count };
            attributes.AddRange(values.OrderBy(v => v.Key).Select(v => new TypeAttribute(v.Key, v.Value)));
        }
        tables.TypeAttributes = attributes.ToArray();
        return StaticData.FromTables(tables);
    }
}
