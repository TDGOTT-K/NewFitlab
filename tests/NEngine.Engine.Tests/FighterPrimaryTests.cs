using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FighterPrimaryTests
{
    private static FighterPrimaryRequest Request(string name = "Einherji II", int members = 1, int level = 5)
    {
        var fit = Eft.Parse(Shared.Data, $"[Nidhoggur, capability]\nDrone Damage Amplifier II\n"
            + $"Fighter Support Unit II\n{name} x{members}", new SkillProfile(new Dictionary<int, int>(), level)).Fit!;
        return new(FighterPrimary.Version, new(FitEvalContract.Version, fit.HullTypeId,
            fit.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId, m.State)).ToArray(),
            fit.Drones.Select(d => new FitDroneRequest(d.Index, d.TypeId, d.Count, d.Active)).ToArray(),
            [], [], fit.Skills), 0);
    }

    [Theory, InlineData(0), InlineData(5)]
    public void CapabilityReadsFinalSlotsWithoutChangingOrdinaryResults(int level)
    {
        var request = Request(level: level);
        var session = new FittingSession(Shared.Data);
        var evaluator = new FitEvaluator(session);
        var before = JsonSerializer.Serialize(evaluator.Evaluate(request.Fit), FitEvalContract.Json);
        var response = new FighterPrimary(session).Project(request);
        Assert.Equal("available", response.Status);
        var row = Assert.IsType<FitFighterPrimaryProjection>(response.Source);
        var final = evaluator.Evaluate(request.Fit).Items[row.Path];
        Assert.Equal(new FitFighterDamage(final[2227] * final[2226], final[2228] * final[2226],
            final[2229] * final[2226], final[2230] * final[2226]), row.PerMemberDamage);
        Assert.Equal(row.PerMemberDamage.Em + row.PerMemberDamage.Thermal
            + row.PerMemberDamage.Kinetic + row.PerMemberDamage.Explosive, row.PerMemberVolleyHp);
        Assert.Equal(final[2233] / 1000, row.CycleSeconds);
        Assert.Equal(row.PerMemberVolleyHp * row.MemberCount, row.NominalVolleyHp);
        Assert.Equal(row.NominalVolleyHp / row.CycleSeconds, row.NominalDpsHpPerSecond);
        var full = request with { Fit = request.Fit with
            { Drones = [request.Fit.Drones[0] with { Count = row.MaximumMembers }] } };
        Assert.Equal(row.MaximumMembers, new FighterPrimary(session).Project(full).Source!.MemberCount);
        var ordinary = evaluator.Evaluate(request.Fit);
        Assert.Contains("fighters", ordinary.Unsupported);
        Assert.Equal(0, ordinary.Stats["dps.drone"]);
        Assert.Equal(0, ordinary.Stats["volley.drone"]);
        Assert.Equal(0, ordinary.Stats["dps.total"]);
        Assert.Equal(0, ordinary.Stats["volley.total"]);
        Assert.Equal(before, JsonSerializer.Serialize(ordinary, FitEvalContract.Json));
        Assert.Equal(final[2215], (double)row.MaximumMembers);

        var mixed = request with { FighterIndex = 7, Fit = request.Fit with
            { Drones = [request.Fit.Drones[0], request.Fit.Drones[0] with { Index = 7, Count = 2 }] } };
        var pair = Assert.IsType<FitFighterPrimaryProjection>(new FighterPrimary(session).Project(mixed).Source);
        Assert.Equal("drone:7", pair.Path);
        Assert.Equal(2, pair.MemberCount);
        Assert.Equal(row.PerMemberVolleyHp * 2, pair.NominalVolleyHp);
        Assert.Equal(pair.NominalVolleyHp / row.CycleSeconds, pair.NominalDpsHpPerSecond);
    }

    [Theory, InlineData("Hobgoblin II"), InlineData("Ametat II"), InlineData("Dromi I")]
    public void OtherFamiliesAreExplicitlyUnsupportedNotZeroDamage(string name)
    {
        var response = new FighterPrimary(new(Shared.Data)).Project(Request(name));
        Assert.Equal("unsupported", response.Status);
        Assert.Equal("unsupportedFighterFamily", response.Reason);
        Assert.Null(response.Source);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void FitIssuesStayResultsWithoutMaskingTransportFaults(bool rackError)
    {
        var session = new FittingSession(Shared.Data);
        var producer = new FighterPrimary(session);
        var request = Request();
        var maximum = producer.Project(request).Source!.MaximumMembers;
        var sparse = request with { FighterIndex = 7, Fit = request.Fit with
            { Drones = [request.Fit.Drones[0] with { Index = 7 }] } };
        Assert.Equal("drone:7", producer.Project(sparse).Source!.Path);
        if (rackError)
        {
            request = request with { Fit = request.Fit with
                { Modules = [request.Fit.Modules[0] with { Rack = Rack.Med }, request.Fit.Modules[1]] } };
            var ordinary = new FitEvaluator(session).Evaluate(request.Fit);
            var response = producer.Project(request);
            Assert.Contains(ordinary.Issues,
                i => i.Code == "MODULE_RACK_MISMATCH" && i.Severity == IssueSeverity.Error);
            Assert.False(ordinary.Items.ContainsKey("med:0"));
            Assert.Equal(ordinary.Issues, response.Issues);
            Assert.Equal(("unavailable", "unresolvedFit"), (response.Status, response.Reason));
            Assert.Null(response.Source);
        }
        foreach (var count in new[] { -1, 0, maximum + 1 })
            Invalid(request with { Fit = request.Fit with
                { Drones = [request.Fit.Drones[0] with { Count = count }] } });
        Invalid(request with { Fit = request.Fit with
            { Drones = [request.Fit.Drones[0] with { Active = 1 }] } });
        Invalid(request with { FighterIndex = -1 });
        Invalid(request with { FighterIndex = 7 });
        Invalid(request with { SchemaVersion = "bad" });
        Invalid(request with { Fit = request.Fit with { SchemaVersion = "bad" } });
        Invalid(request with { Fit = request.Fit with
            { Drones = [request.Fit.Drones[0] with { TypeId = int.MaxValue }] } });
        Invalid(request with { Fit = request.Fit with
            { Drones = [request.Fit.Drones[0] with { TypeId = request.Fit.HullTypeId }] } });
        void Invalid(FighterPrimaryRequest value)
            => Assert.Equal(-32602, Assert.Throws<RpcFault>(() => producer.Project(value)).Code);
    }

    [Theory, InlineData(2233, 0), InlineData(2215, 0.5), InlineData(2226, double.PositiveInfinity)]
    public void UnavailableFinalParametersNeverProduceNumbers(int attribute, double value)
    {
        var request = Request();
        var session = new FittingSession(Shared.Data);
        var result = session.EvaluateFit(new FitEvaluator(session).Admit(request.Fit), out var compiled);
        result.Items["drone:0"][attribute] = value; // Isolated corruption control, not an oracle or source edit.
        var invalid = FitFighterPrimary.Compute(compiled, result, 0);
        Assert.Equal(FighterPrimaryError.InvalidFinalAttribute, invalid.Error);
        Assert.Null(invalid.Source);
        result.Items["drone:0"].Remove(attribute);
        Assert.Equal(FighterPrimaryError.MissingFinalAttribute,
            FitFighterPrimary.Compute(compiled, result, 0).Error);
    }

    [Fact]
    public async Task HostAndMcpKeepTheOptInContractAndBothContentForms()
    {
        var request = Request();
        await using var host = new ScenarioStdioClient();
        var result = (await host.Query("fit.fighterPrimary", request))["result"]!;
        Assert.Equal(FighterPrimary.Version, (string?)result["schemaVersion"]);
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.fighterPrimary")!["inputSchema"]!;
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        var tool = await mcp.Tool("fit.fighterPrimary", request);
        Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
        Assert.True(JsonNode.DeepEquals(result, tool["structuredContent"]));
        Assert.True(JsonNode.DeepEquals(result, JsonNode.Parse(tool["content"]![0]!["text"]!.GetValue<string>())));
        var bad = JsonSerializer.SerializeToNode(request, FitEvalContract.Json)!.AsObject();
        bad["targetSpeed"] = 10;
        Assert.Equal(-32602, (int)(await host.Query("fit.fighterPrimary", bad))["error"]!["code"]!);
        Assert.True((await mcp.Tool("fit.fighterPrimary", bad))["isError"]!.GetValue<bool>());
    }
}
