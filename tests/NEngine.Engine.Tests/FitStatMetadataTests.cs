using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FitStatMetadataTests
{
    private static JsonNode Fixture(string name) => JsonNode.Parse(File.ReadAllText(
        Path.Join(ScenarioStdioClient.Root, "tests/fixtures/fit-eval-v1", name)))!;
    private static JsonNode Evaluate(JsonNode request, StaticData? data = null)
        => JsonNode.Parse(new FittingRpcServer(new FittingSession(data ?? Shared.Data)).ProcessLine(
            new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = "fit.evaluate",
                ["params"] = request.DeepClone() }.ToJsonString())!)!["result"]!;

    [Theory]
    [InlineData("Rifter")]
    [InlineData("Rorqual")]
    [InlineData("Astrahus")]
    public void OptInDescribesOnlyExistingStatsWithoutChangingLegacyResults(string hull)
    {
        Assert.True(Shared.Data.TryFindType(hull, out var id));
        var request = Fixture("rifter.request.json"); request["hullTypeId"] = id;
        var legacy = Evaluate(request);
        Assert.Null(legacy["statInfo"]);
        request["includeStatInfo"] = false;
        Assert.True(JsonNode.DeepEquals(legacy, Evaluate(request)));
        request["includeStatInfo"] = true;
        var result = Evaluate(request);
        var typed = result.Deserialize<FitEvalResponse>(FitEvalContract.Json)!;
        var metadata = typed.StatInfo!;
        Assert.Equal(typed.Stats.Keys.Order(), metadata.Keys.Order());
        var expected = Fixture("stat-info.json");
        expected["slots.high"] = JsonNode.Parse("""["count",null,[14,1374],["derived","dimensionless"]]""");
        expected["slots.med"] = JsonNode.Parse("""["count",null,[13,1375],["derived","dimensionless"]]""");
        expected["slots.low"] = JsonNode.Parse("""["count",null,[12,1376],["derived","dimensionless"]]""");
        expected["slots.rig"] = JsonNode.Parse("""["count",null,[1137],["direct","dimensionless"]]""");
        expected["slots.sub"] = JsonNode.Parse("""["count",null,[1367],["direct","dimensionless"]]""");
        expected["hardpoints.turret"] = JsonNode.Parse("""["count",null,[102,1368],["derived","dimensionless"]]""");
        expected["hardpoints.launcher"] = JsonNode.Parse("""["count",null,[101,1369],["derived","dimensionless"]]""");
        foreach (var (key, info) in metadata)
        {
            var row = expected[key]!;
            Assert.Equal(row[0]!.GetValue<string>(), info.Scale);
            Assert.Equal(row[1]?.GetValue<int>(), info.UnitId);
            Assert.Equal(row[2]!.Deserialize<int[]>(), info.Provenance.SourceAttributes.Select(a => a.AttributeId));
            Assert.Equal(row[3]!.Deserialize<string[]>(), info.Provenance.Traits);
            if (info.UnitId is { } unit)
                Assert.Equal(Shared.Data.LocalizedNames(SdeNameKind.Unit, unit).ToArray().ToDictionary(
                    n => n.Language.ToString().ToLowerInvariant(), n => Shared.Data.Name(n.NameStart, n.NameLength)),
                    info.Unit!.DisplayName);
            else Assert.Null(info.Unit);
            foreach (var source in info.Provenance.SourceAttributes)
            {
                var definition = Shared.Data.Attribute(source.AttributeId);
                Assert.Equal(Shared.Data.Name(definition), source.Name);
                Assert.Equal(definition.UnitId < 0 ? (int?)null : definition.UnitId, source.UnitId);
            }
        }
        Assert.All(typed.Unsupported, key => Assert.False(metadata.ContainsKey(key)));
        result.AsObject().Remove("statInfo");
        Assert.True(JsonNode.DeepEquals(legacy, result));
        Assert.Equal(0, typed.Stats["dps.total"]); // A real zero still has HP/s metadata, not Unsupported.
    }

    [Fact]
    public void MetadataDoesNotChangeEquippedFitNumbersOrFittingIssues()
    {
        var fit = Eft.Parse(Shared.Data, "[Rifter, units]\n200mm AutoCannon II,Hail S\nSmall Armor Repairer II",
            SkillProfile.AllFive).Fit!;
        var request = new FitEvalRequest(FitEvalContract.Version, fit.HullTypeId,
            fit.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId, ModuleState.Active,
                m.ChargeTypeId)).Append(new(Rack.Med, 0, 2889, ModuleState.Active)).ToArray(),
            [], [], [], fit.Skills);
        var evaluator = new FitEvaluator(new FittingSession(Shared.Data));
        var before = evaluator.Evaluate(request);
        var after = evaluator.Evaluate(request with { IncludeStatInfo = true });
        Assert.True(after.Stats["dps.total"] > 0 && after.Stats["repair.armor_hp_s"] > 0);
        Assert.NotEmpty(after.Issues);
        Assert.Equal(before.Stats, after.Stats);
        Assert.Equal(before.Issues, after.Issues);
        foreach (var (path, attributes) in before.Items) Assert.Equal(attributes, after.Items[path]);
        Assert.Null(JsonSerializer.SerializeToNode(request, FitEvalContract.Json)!["includeStatInfo"]);
    }

    [Fact]
    public void MissingOfficialLabelsEmptyLabelsAndUnavailableWholeUnitsAreDistinct()
    {
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin");
        var tables = StaticFormat.Read(File.ReadAllBytes(path));
        tables.LocalizedNames = tables.LocalizedNames.Where(n => n.Kind != SdeNameKind.Unit || n.Id != 123)
            .Select(n => n.Kind == SdeNameKind.Unit && n.Id == 113 ? n with { NameLength = 0 } : n).ToArray();
        var request = Fixture("rifter.request.json"); request["includeStatInfo"] = true;
        var result = Evaluate(request, StaticData.FromTables(tables));
        var info = result["statInfo"]!;
        Assert.Empty(info["cap.recharge_s"]!["unit"]!["displayName"]!.AsObject());
        Assert.All(info["hp.shield"]!["unit"]!["displayName"]!.AsObject(), p => Assert.Equal("", (string?)p.Value));
        Assert.Null(info["dps.total"]!["unit"]);
        Assert.Equal(0, result["stats"]!["dps.total"]!.GetValue<double>());
        result.AsObject().Remove("statInfo"); request.AsObject().Remove("includeStatInfo");
        Assert.True(JsonNode.DeepEquals(Evaluate(request), result));
    }

    [Fact]
    public async Task McpDiscoveryAndBothContentFormsCarryTheSameOptInContract()
    {
        await using var client = new McpStdioClient();
        await client.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await client.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.evaluate")!["inputSchema"]!;
        Assert.Equal("boolean", (string?)schema["properties"]!["includeStatInfo"]!["type"]);
        Assert.DoesNotContain(schema["required"]!.AsArray(), n => (string?)n == "includeStatInfo");
        var request = Fixture("rifter.request.json");
        var legacy = await client.Tool("fit.evaluate", request);
        Assert.Null(legacy["structuredContent"]!["statInfo"]);
        request["includeStatInfo"] = true;
        var tool = await client.Tool("fit.evaluate", request);
        Assert.True(JsonNode.DeepEquals(Evaluate(request), tool["structuredContent"]));
        Assert.True(JsonNode.DeepEquals(tool["structuredContent"],
            JsonNode.Parse(tool["content"]![0]!["text"]!.GetValue<string>())));
    }
}
