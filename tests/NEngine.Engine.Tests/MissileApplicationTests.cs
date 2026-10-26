using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using NEngine.Kernel.Determinism;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Missiles;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class MissileApplicationTests
{
    private static MissileApplicationRequest Request(int level = 5,
        string weapon = "Light Missile Launcher I,Scourge Light Missile", ModuleState state = ModuleState.Active)
    {
        var fit = Eft.Parse(Shared.Data, "[Kestrel, application]\nBallistic Control System II\n" + weapon,
            new SkillProfile(new Dictionary<int, int>(), level)).Fit!;
        var modules = fit.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId,
            m.Rack == Rack.High ? state : m.State, m.ChargeTypeId)).ToArray();
        return new(MissileApplication.Version, new(FitEvalContract.Version, fit.HullTypeId, modules,
            [], fit.Implants, fit.Boosters, fit.Skills), "high:0", new(40, 100));
    }

    // Analytic scalar controls, not native fit captures or extra ne check credit.
    [Theory]
    [InlineData(40, 0, 1)]
    [InlineData(20, 0, 0.5)]
    [InlineData(40, 400, 0.3535533905932738)]
    [InlineData(80, 0, 1)]
    public void ExplosionCapsUseAbsoluteTargetSpeed(double signature, double speed, double expected)
        => Near(expected, MissileApplicationMath.Factor(40, 100, 0.75, signature, speed));

    [Fact]
    public void RuntimeDelegationPreservesBothHistoricalScalarEntrypointsBitForBit()
    {
        var payload = new MissilePayload(1, new(0, 0, 1, 0), 1, 1, 1, 1, 40, 100, 0.75);
        var parameters = new MissileParameters(1, 1, 1, 1, 40, 100, 0.75);
        foreach (var signature in new[] { 1d, 20, 40, 80, 400 })
            foreach (var speed in new[] { 0d, 10, 100, 400, 2000 })
            {
                var size = signature / payload.ExplosionRadius;
                var limit = Math.Min(1, size);
                var old = speed == 0 ? limit : Math.Min(limit,
                    DetMath.Pow(payload.ExplosionVelocity * size / speed, payload.ReductionFactor));
                Assert.Equal(BitConverter.DoubleToInt64Bits(old),
                    BitConverter.DoubleToInt64Bits(MissileMath.Application(payload, signature, speed)));
                Assert.Equal(BitConverter.DoubleToInt64Bits(old),
                    BitConverter.DoubleToInt64Bits(MissileMath.Application(parameters, signature, speed)));
            }
    }

    [Theory]
    [InlineData(0, ModuleState.Active)]
    [InlineData(5, ModuleState.Active)]
    [InlineData(5, ModuleState.Overload)]
    public void ProducerReadsRealFinalFitSourcesAndLeavesOrdinaryStatsUnchanged(int level, ModuleState state)
    {
        var request = Request(level, state: state);
        var session = new FittingSession(Shared.Data);
        var plain = new FitEvaluator(session).Evaluate(request.Fit);
        var actual = new MissileApplication(session).Project(request);
        Assert.Equal("available", actual.Status); Assert.Null(actual.Reason);
        Assert.Equal(Shared.Data.SourceSha256, actual.DataSourceSha256);
        Assert.Equal(new("high:0", 499, state, "high:0/charge", 210), actual.Source);
        Assert.Equal(new("m", "m/s", "HP/launch", "HP/impact", "s/launch", "HP/s"), actual.Units);
        var values = actual.Values!;
        Assert.Equal(plain.Items["high:0/charge"][654], values.ExplosionRadiusMeters);
        Assert.Equal(plain.Items["high:0/charge"][653], values.ExplosionVelocityMetersPerSecond);
        Assert.Equal(plain.Items["high:0/charge"][1353], values.DamageReductionFactor);
        Assert.Equal(plain.Items["char"][212], values.CharacterDamageMultiplier);
        Assert.Equal(plain.Items["high:0"][51] / 1000, values.CycleSeconds);
        Near(plain.Stats["volley.missile"], values.BaseVolley.Total);
        Near(values.BaseVolley.Total * values.ApplicationFactor, values.AppliedVolley.Total);
        Near(values.AppliedVolley.Total / values.CycleSeconds, values.AppliedDamagePerSecond);
        var direct = session.EvaluateFit(new FitEvaluator(session).Admit(request.Fit), out var compiled);
        var source = compiled.Items.Single(i => i.Path == "high:0");
        Assert.Equal(values, FitMissileApplication.Compute(compiled, direct, source, new(40, 100)).Values);
        var stationary = new MissileApplication(session).Project(request with { Target = new(1, 0) }).Values!;
        Near(Math.Min(1, 1 / values.ExplosionRadiusMeters), stationary.ApplicationFactor);
        Assert.Contains("damage.applied", plain.Unsupported);
        Assert.DoesNotContain("damage.applied", plain.Stats.Keys);
        Assert.Equal(plain.Stats, new FitEvaluator(session).Evaluate(request.Fit).Stats);
    }

    [Theory]
    [InlineData("Light Missile Launcher I,Scourge Light Missile", ModuleState.Online, "unavailable", "inactiveSource")]
    [InlineData("Light Missile Launcher I,Scourge Light Missile", ModuleState.Offline, "unavailable", "inactiveSource")]
    [InlineData("Light Missile Launcher I", ModuleState.Active, "unavailable", "unloadedSource")]
    [InlineData("Rocket Launcher I,Scourge Rocket", ModuleState.Active, "unsupported", "unsupportedSourceFamily")]
    [InlineData("Heavy Missile Launcher I,Scourge Heavy Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily")]
    [InlineData("Light Missile Launcher II,Scourge Fury Light Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily")]
    public void ExcludedSourcesNeverReturnPaperDamageAsApplication(string weapon, ModuleState state,
        string status, string reason)
    {
        var response = new MissileApplication(new(Shared.Data)).Project(Request(weapon: weapon, state: state));
        Assert.Equal(status, response.Status); Assert.Equal(reason, response.Reason); Assert.Null(response.Values);
    }

    [Fact]
    public void InvalidTargetsPathsFitsAndDuplicateOrUnknownFieldsAreInvalidParams()
    {
        var good = JsonSerializer.SerializeToNode(Request(), FitEvalContract.Json)!;
        var invalid = new List<string> { "{}", "null",
            good.ToJsonString().Replace("\"target\":", "\"target\":null,\"target\":") };
        foreach (var name in new[] { "target", "modulePath", "fit" })
        {
            var bad = good.DeepClone().AsObject(); bad.Remove(name); invalid.Add(bad.ToJsonString());
        }
        foreach (var (name, value) in new[] { ("signatureRadiusMeters", 0d), ("signatureRadiusMeters", -1d),
            ("speedMetersPerSecond", -1d) })
        {
            var bad = good.DeepClone(); bad["target"]![name] = value; invalid.Add(bad.ToJsonString());
        }
        foreach (var name in new[] { "signatureRadiusMeters", "speedMetersPerSecond" })
        {
            var bad = good.DeepClone(); bad["target"]!.AsObject().Remove(name); invalid.Add(bad.ToJsonString());
        }
        foreach (var name in new[] { "relativeSpeed", "distanceMeters" })
        {
            var bad = good.DeepClone(); bad["target"]![name] = 1; invalid.Add(bad.ToJsonString());
        }
        foreach (var path in new[] { "ship", "high:99", "high:00", "high:0/charge" })
        {
            var bad = good.DeepClone(); bad["modulePath"] = path; invalid.Add(bad.ToJsonString());
        }
        var wrongFit = good.DeepClone(); wrongFit["fit"]!["modules"]![0]!["index"] = 100;
        invalid.Add(wrongFit.ToJsonString());
        invalid.Add(good.ToJsonString().Replace("missile-application-v1", "wrong"));
        var server = new FittingRpcServer(new(Shared.Data));
        foreach (var bad in invalid)
        {
            var reply = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
                + "\"method\":\"fit.missileApplication\",\"params\":" + bad + "}")!)!;
            Assert.Equal(-32602, (int)reply["error"]!["code"]!); Assert.Null(reply["result"]);
        }
    }

    [Fact]
    public async Task RealStdioAndMcpExposeTheSameProducerAndExplicitBoundary()
    {
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.missileApplication")!["inputSchema"]!;
        Assert.Contains(MissileApplication.Version,
            schema["properties"]!["schemaVersion"]!["enum"]!.AsArray().Select(n => (string?)n));
        Assert.Contains("target", schema["required"]!.AsArray().Select(n => (string?)n));
        foreach (var request in new[] { Request(), Request(state: ModuleState.Online),
            Request(weapon: "Rocket Launcher I,Scourge Rocket") })
        {
            var response = (await host.Query("fit.missileApplication", request))["result"]!;
            var tool = await mcp.Tool("fit.missileApplication", request);
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            Assert.True(JsonNode.DeepEquals(response, tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(response, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
            Assert.Equal("selectedLightMissileSource", (string?)response["scope"]);
            Assert.Equal("successfulImpactBeforeResistances", (string?)response["assumption"]);
            Assert.Equal("initialCycleIgnoreReload", (string?)response["cyclePolicy"]);
        }
        var bad = Request() with { Target = new(40, -1) };
        Assert.Equal(-32602, (int)(await host.Query("fit.missileApplication", bad))["error"]!["code"]!);
        Assert.True((await mcp.Tool("fit.missileApplication", bad))["isError"]!.GetValue<bool>());
    }

    private static void Near(double expected, double actual)
        => Assert.True(Math.Abs(expected - actual) <= 1e-9 * Math.Max(1, Math.Abs(expected)),
            $"Expected {expected:R}, actual {actual:R}");
}
