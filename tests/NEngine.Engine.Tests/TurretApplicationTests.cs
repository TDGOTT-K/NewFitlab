using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class TurretApplicationTests
{
    private static JsonNode Fixture => Read("tests/fixtures/turret-application-v1/pyfa.json");
    private static JsonNode Artillery => Read("tests/fixtures/turret-application-v1/artillery-pyfa.json");
    private static JsonNode Controls(string version) => version switch
    {
        "v1" => Fixture,
        "v2" => Read("tests/fixtures/turret-application-v2/hybrid-pyfa.json"),
        _ => Read("tests/fixtures/turret-application-v3/energy-pyfa.json"),
    };
    private static TurretApplicationFamilies Families(string version) => version switch
    {
        "v1" => TurretApplicationFamilies.Projectile,
        "v2" => TurretApplicationFamilies.ProjectileAndHybrid,
        _ => TurretApplicationFamilies.Conventional,
    };
    private static JsonNode Read(string path)
        => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root, path)))!;
    private static TurretApplicationRequest Request(JsonNode? sample = null)
        => (sample ?? Fixture["samples"]![0]!)["request"]!.Deserialize<TurretApplicationRequest>(FitEvalContract.Json)!;
    private static TurretApplicationResponse Project(TurretApplicationRequest request, StaticData? data = null)
        => new TurretApplication(new(data ?? Shared.Data)).Project(request);

    [Theory, InlineData("v1"), InlineData("v2"), InlineData("v3")]
    public async Task RealHostMatchesPinnedNativeControlsAndExactFinalAttributeProvenance(string version)
    {
        await using var client = new ScenarioStdioClient();
        var fixture = Controls(version);
        Assert.Equal(TurretApplication.ReferenceRevision, (string?)fixture["revision"]);
        Assert.Equal(Shared.Data.SourceSha256, (string?)fixture["dataSourceSha256"]);
        Assert.Equal(TurretApplication.ReferenceRevision, (string?)Artillery["revision"]);
        Assert.Equal(Shared.Data.SourceSha256, (string?)Artillery["dataSourceSha256"]);
        var samples = fixture["samples"]!.AsArray().AsEnumerable();
        if (version == "v1") samples = samples.Concat(Artillery["samples"]!.AsArray());
        foreach (var sample in samples)
        {
            var request = Request(sample!);
            var response = await client.Query("fit.turretApplication", request);
            Assert.Null(response["error"]);
            var actual = response["result"]!.Deserialize<TurretApplicationResponse>(FitEvalContract.Json)!;
            Assert.Equal("available", actual.Status); Assert.Null(actual.UnavailableReason);
            Assert.Equal(Shared.Data.Build, actual.DataBuild);
            Assert.Equal(Shared.Data.SourceSha256, actual.DataSourceSha256);
            Assert.Equal(new("m", "rad/s", "s", "HP", "HP/s"), actual.Units);
            Assert.Equal(request.Target, actual.Target);
            Assert.Equal(request.Fit.Modules[0].TypeId, actual.Source!.ModuleTypeId);
            Assert.Equal(version == "v3" ? 10 : 34, actual.Source.EffectId);
            Assert.Equal(request.Fit.Modules[0].ChargeTypeId, actual.Source.ChargeTypeId);
            Assert.Equal(request.SchemaVersion, actual.SchemaVersion);
            Assert.Equal(version == "v1" ? "selectedProjectileTurretBeforeResistances"
                : "selectedConventionalTurretBeforeResistances", actual.Scope);
            var final = new FitEvaluator(new(Shared.Data)).Evaluate(request.Fit);
            foreach (var source in actual.Attributes!.Provenance)
            {
                if (source.Origin == "finalAttribute") Assert.Equal(final.Items[source.Path][source.AttributeId],
                    source.Value);
                else
                {
                    Assert.Equal("sdeDefault", source.Origin); Assert.Equal(0, source.Value);
                    Assert.False(final.Items[source.Path].ContainsKey(source.AttributeId));
                    Assert.Equal(0, Shared.Data.Attribute(source.AttributeId).DefaultValue);
                }
            }
            Near(final.Items[request.ModulePath][51] / 1000, actual.Attributes.CycleSeconds);
            var attrs = JsonSerializer.SerializeToNode(actual.Attributes, FitEvalContract.Json)!;
            SchemaFields("attributes", attrs); SchemaFields("source", response["result"]!["source"]!);
            SchemaFields("damage", response["result"]!["expectedShot"]!);
            foreach (var pair in sample!["attributes"]!.AsObject()) Compare(pair.Value!, attrs[pair.Key]!);
            foreach (var key in new[] { "hitProbability", "meanDamageMultiplier", "expectedShot",
                "expectedHpPerSecond" })
                Compare(sample[key]!, response["result"]![key]!);
            if (request.Target.AngularSpeedRadPerSecond == 0)
                Compare(sample["rangeOnlyAppliedVolley"]!, response["result"]!["expectedShot"]!);
            var input = new FitEvaluator(new(Shared.Data)).Admit(request.Fit);
            var compiled = FitCompiler.Compile(Shared.Data, input);
            var direct = FitTurretApplication.Compute(compiled, compiled.Evaluate(),
                request.ModulePath, request.Target, Families(version));
            Assert.Equal(direct.HitProbability, actual.HitProbability);
            Assert.Equal(direct.MeanDamageMultiplier, actual.MeanDamageMultiplier);
            Assert.Equal(direct.ExpectedShot, actual.ExpectedShot);
            Assert.Equal(direct.ExpectedHpPerSecond, actual.ExpectedHpPerSecond);
            Assert.Contains("damage.applied", final.Unsupported);
            Assert.Equal(FitEvalContract.Unsupported, final.Unsupported); Assert.Null(final.StatInfo);
            Assert.False(final.Stats.ContainsKey("damage.applied"));
            if (version == "v3")
                foreach (var old in new[] { TurretApplication.Version, TurretApplication.HybridVersion })
                {
                    var excluded = await client.Query("fit.turretApplication", request with { SchemaVersion = old });
                    Assert.Equal("unsupportedFamily", (string?)excluded["result"]!["status"]);
                    Assert.Null(excluded["result"]!["expectedShot"]);
                    Assert.Null(excluded["result"]!["expectedHpPerSecond"]);
                }
        }
    }

    [Fact]
    public void LabeledSyntheticReferenceLimitsRetainZeroFalloffLowHitWreckingAndMeanAboveOne()
    {
        foreach (var sample in Fixture["synthetic"]!.AsArray())
        {
            Assert.StartsWith("synthetic-", (string?)sample!["label"]);
            var a = sample["attributes"]!.AsObject();
            var attributes = new TurretFinalAttributes((double)a["trackingRadPerSecond"]!,
                (double)a["signatureResolutionMeters"]!, (double)a["optimalMeters"]!, (double)a["falloffMeters"]!,
                (double)a["cycleSeconds"]!, (double)a["damageMultiplier"]!, new(1, 2, 3, 4, 10), []);
            var target = sample["target"]!.Deserialize<TurretTarget>(FitEvalContract.Json)!;
            var chance = FitTurretApplication.Probability(attributes, target);
            Near((double)sample["hitProbability"]!, chance);
            Near((double)sample["meanDamageMultiplier"]!, FitTurretApplication.MeanMultiplier(chance));
        }
        foreach (var sample in Fixture["syntheticMeanControls"]!.AsArray())
            Near((double)sample!["meanDamageMultiplier"]!,
                FitTurretApplication.MeanMultiplier((double)sample["probability"]!));
        Assert.True(FitTurretApplication.MeanMultiplier(1) > 1);
        var extreme = Project(Request() with { Target = new(double.Epsilon, double.MaxValue, double.MaxValue) });
        Assert.Equal("available", extreme.Status); Assert.Equal(0, extreme.HitProbability);
        Assert.Equal(0, extreme.ExpectedShot!.Total);
        foreach (var scale in new[] { double.Epsilon, 1.0, double.MaxValue })
        {
            var scaled = Project(Request() with { Target = new(scale, 500, scale) });
            Assert.Equal("available", scaled.Status); Assert.Equal(0, scaled.HitProbability);
        }
    }

    [Theory, InlineData("v1"), InlineData("v2"), InlineData("v3")]
    public void ExcludedSourcesPreserveFitIssuesAndNeverReturnZeroAsAnUnavailableAggregate(string version)
    {
        var baseline = Request() with { SchemaVersion = "turret-application-" + version };
        var hybrid = version != "v1";
        var energy = version == "v3";
        foreach (var (module, status) in new (FitModuleRequest, string)[] {
            (new(Rack.High, 0, 2889, ModuleState.Offline, 185), "inactive"),
            (new(Rack.High, 0, 2889, ModuleState.Online, 185), "inactive"),
            (new(Rack.High, 0, 2889, ModuleState.Active), "unloaded"),
            (new(Rack.High, 0, 2889, ModuleState.Active, 230), "unloaded"),
            (new(Rack.High, 0, 2889, ModuleState.Active, 193), "unloaded"),
            (new(Rack.High, 10, 2889, ModuleState.Active, 185), "notAdmitted"),
            (new(Rack.High, 0, 561, ModuleState.Active, 230), hybrid ? "unloaded" : "unsupportedFamily"),
            (new(Rack.High, 0, 10678, ModuleState.Active), hybrid ? "unloaded" : "unsupportedFamily"),
            (new(Rack.High, 0, 3178, ModuleState.Offline, 222), hybrid ? "inactive" : "unsupportedFamily"),
            (new(Rack.High, 0, 10680, ModuleState.Online, 222), hybrid ? "inactive" : "unsupportedFamily"),
            (new(Rack.High, 0, 3178, ModuleState.Active), hybrid ? "unloaded" : "unsupportedFamily"),
            (new(Rack.High, 0, 10680, ModuleState.Active, 185), hybrid ? "unloaded" : "unsupportedFamily"),
            (new(Rack.High, 0, 3178, ModuleState.Active, 12618), hybrid ? "unloaded" : "unsupportedFamily"),
            (new(Rack.High, 0, 10680, ModuleState.Active, 12612), hybrid ? "unloaded" : "unsupportedFamily"),
            (new(Rack.High, 0, 3017, ModuleState.Active, energy ? 185 : 246),
                energy ? "unloaded" : "unsupportedFamily"),
            (new(Rack.High, 0, 3033, ModuleState.Offline, 246), energy ? "inactive" : "unsupportedFamily"),
            (new(Rack.High, 0, 3041, ModuleState.Online, 246), energy ? "inactive" : "unsupportedFamily"),
            (new(Rack.High, 0, 3033, ModuleState.Active), energy ? "unloaded" : "unsupportedFamily"),
            (new(Rack.High, 0, 3033, ModuleState.Active, 12563), energy ? "unloaded" : "unsupportedFamily"),
            (new(Rack.High, 0, 3041, ModuleState.Active, 12559), energy ? "unloaded" : "unsupportedFamily"),
            (new(Rack.High, 0, 499, ModuleState.Active, 210), "unsupportedFamily"),
            (new(Rack.High, 0, 47272, ModuleState.Active), "notAdmitted"),
            (new(Rack.Low, 0, 2048, ModuleState.Online), "unsupportedFamily") })
        {
            var request = baseline with { Fit = baseline.Fit with { Modules = [module] },
                ModulePath = $"{module.Rack.ToString().ToLowerInvariant()}:{module.Index}" };
            var actual = Project(request);
            Assert.Equal(status, actual.Status); Assert.NotEmpty(actual.UnavailableReason!);
            Assert.Null(actual.HitProbability); Assert.Null(actual.MeanDamageMultiplier);
            Assert.Null(actual.ExpectedShot); Assert.Null(actual.ExpectedHpPerSecond);
            var evaluated = new FitEvaluator(new(Shared.Data)).Evaluate(request.Fit);
            Assert.Equal(evaluated.Issues, actual.Issues);
            if (status == "notAdmitted" || module.ChargeTypeId is 230 or 193 or 12618 or 12612 or 12563 or 12559
                || (module.TypeId is 10680 or 3017 && module.ChargeTypeId == 185))
                Assert.Contains(actual.Issues, issue => issue.Severity == IssueSeverity.Error);
        }
        var rejected = Project(baseline with { Fit = baseline.Fit with { HullTypeId = 603,
            Modules = [new(Rack.High, 0, 499, ModuleState.Active, 210)] } });
        Assert.Equal("notAdmitted", rejected.Status); Assert.Null(rejected.ExpectedShot);
        Assert.Contains(rejected.Issues, issue => issue.Code == "LAUNCHER_OVERFLOW");
        // The disintegrator is admitted only on its SDE-declared hulls, but remains outside this family.
        var disintegrator = Project(baseline with { Fit = baseline.Fit with { HullTypeId = 47269,
            Modules = [new(Rack.High, 0, 47272, ModuleState.Active)] } });
        Assert.Equal("unsupportedFamily", disintegrator.Status);
        Assert.Equal(47272, disintegrator.Source!.ModuleTypeId);
        Assert.Null(disintegrator.ExpectedShot); Assert.Null(disintegrator.ExpectedHpPerSecond);
    }

    [Theory, InlineData("v1"), InlineData("v2"), InlineData("v3")]
    public void ProbabilityPowerOfTwoRoundTripsExactlyThroughTheResponseBoundary(string version)
    {
        var response = Project(Request(Artillery["samples"]![2]) with
            { SchemaVersion = "turret-application-" + version });
        Assert.Equal(BitConverter.Int64BitsToDouble(0x3e60000000000000), response.HitProbability);
        var roundTrip = TurretApplicationJson.Serialize(response)
            .Deserialize<TurretApplicationResponse>(FitEvalContract.Json)!;
        Assert.Equal(response.HitProbability, roundTrip.HitProbability);
        Assert.Equal(response.MeanDamageMultiplier, roundTrip.MeanDamageMultiplier);
        Assert.Equal(response.ExpectedShot, roundTrip.ExpectedShot);
        Assert.Equal(response.ExpectedHpPerSecond, roundTrip.ExpectedHpPerSecond);
    }

    [Theory]
    [InlineData("v1", "zeroCycle", "invalidFinalAttribute")]
    [InlineData("v1", "unpublishedModule", "unsupportedModuleFamily")]
    [InlineData("v1", "unpublishedCharge", "unsupportedChargeFamily")]
    [InlineData("v1", "railgunGroup", "unsupportedChargeFamily")]
    [InlineData("v2", "zeroCycle", "invalidFinalAttribute")]
    [InlineData("v2", "unpublishedModule", "unsupportedModuleFamily")]
    [InlineData("v2", "unpublishedCharge", "unsupportedChargeFamily")]
    [InlineData("v3", "zeroCycle", "invalidFinalAttribute")]
    [InlineData("v3", "unpublishedModule", "unsupportedModuleFamily")]
    [InlineData("v3", "unpublishedCharge", "unsupportedChargeFamily")]
    [InlineData("v3", "wrongDefaultEffect", "unsupportedModuleFamily")]
    public void SyntheticCorruptionOfRequiredFinalAttributesAndPublicationIsUnavailable(
        string version, string mutation, string reason)
    {
        var request = Request(Controls(version)["samples"]![0]);
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin");
        var tables = StaticFormat.Read(File.ReadAllBytes(path));
        var type = Shared.Data.Type(request.Fit.Modules[0].TypeId);
        if (mutation == "wrongDefaultEffect")
            for (var i = type.EffectStart; i < type.EffectStart + type.EffectCount; i++)
                tables.TypeEffects[i] = tables.TypeEffects[i] with { IsDefault = tables.TypeEffects[i].EffectId == 42 };
        for (var i = type.AttributeStart; i < type.AttributeStart + type.AttributeCount; i++)
        {
            var attribute = tables.TypeAttributes[i];
            if (mutation == "zeroCycle" && attribute.AttributeId == 51)
                tables.TypeAttributes[i] = attribute with { Value = 0 };
            if (mutation == "railgunGroup" && attribute.AttributeId == 604)
                // Synthetic declaration admits real Spike S; the projectile family must still reject it.
                tables.TypeAttributes[i] = attribute with { Value = 373 };
        }
        for (var i = 0; i < tables.Types.Length; i++)
            if ((mutation == "unpublishedModule" && tables.Types[i].TypeId == request.Fit.Modules[0].TypeId)
                || (mutation == "unpublishedCharge" && tables.Types[i].TypeId == request.Fit.Modules[0].ChargeTypeId))
                tables.Types[i] = tables.Types[i] with { Published = false };
        if (mutation == "railgunGroup") request = request with { Fit = request.Fit with
            { Modules = [request.Fit.Modules[0] with { ChargeTypeId = 12618 }] } };
        var actual = Project(request, StaticData.FromTables(tables));
        if (mutation == "railgunGroup") Assert.Equal(12618, actual.Source!.ChargeTypeId);
        Assert.NotEqual("available", actual.Status); Assert.Equal(reason, actual.UnavailableReason);
        Assert.Null(actual.HitProbability); Assert.Null(actual.ExpectedShot); Assert.Null(actual.ExpectedHpPerSecond);
    }

    [Theory]
    [InlineData("v1", "high:0", 620, "missingFinalModuleAttribute")]
    [InlineData("v1", "high:0/charge", 114, "missingFinalChargeAttribute")]
    [InlineData("v2", "high:0", 620, "missingFinalModuleAttribute")]
    [InlineData("v2", "high:0/charge", 118, "missingFinalChargeAttribute")]
    [InlineData("v3", "high:0", 620, "missingFinalModuleAttribute")]
    [InlineData("v3", "high:0/charge", 114, "missingFinalChargeAttribute")]
    public void SyntheticMissingFinalSlotsNeverFallBackToBaseValues(string version, string path, int id, string reason)
    {
        var request = Request(Controls(version)["samples"]![0]);
        var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(request.Fit));
        var result = compiled.Evaluate();
        result.Items[path].Remove(id); // In-memory corruption only; no file fixtures or teardown.
        var actual = FitTurretApplication.Compute(compiled, result, request.ModulePath, request.Target,
            Families(version));
        Assert.Equal(TurretApplicationStatus.Unavailable, actual.Status);
        Assert.Equal(reason, actual.UnavailableReason); Assert.Null(actual.ExpectedShot);
    }

    [Theory]
    [InlineData("v1", "turret-application-v2")]
    [InlineData("v1", "turret-application-v3")]
    [InlineData("v2", "turret-application-v3")]
    public void AddedVersionsRetainOlderResultsBitwiseExceptExplicitVersionAndScope(string version, string next)
    {
        var samples = Controls(version)["samples"]!.AsArray().AsEnumerable();
        if (version == "v1") samples = samples.Concat(Artillery["samples"]!.AsArray());
        foreach (var sample in samples)
        {
            var request = Request(sample);
            var original = Project(request);
            var additive = Project(request with { SchemaVersion = next });
            Assert.Equal(TurretApplicationJson.Serialize(original).GetRawText(), TurretApplicationJson.Serialize(
                additive with { SchemaVersion = original.SchemaVersion, Scope = original.Scope }).GetRawText());
        }
    }

    [Theory, InlineData("v1"), InlineData("v2"), InlineData("v3")]
    public async Task RealMcpDiscoverySchemaAndBothContentFormsMatchHostIncludingUnavailableResults(string version)
    {
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.turretApplication")!["inputSchema"]!;
        var published = Read($"src/NEngine.Host/Fitting/turret-application-{version}.schema.json")["$defs"]!;
        var common = Read("src/NEngine.Host/Fitting/turret-application-v1.schema.json")["$defs"]!;
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        Assert.True(JsonNode.DeepEquals(published["request"]!["required"], schema["required"]));
        Assert.Equal(new[] { TurretApplication.Version, TurretApplication.HybridVersion,
            TurretApplication.EnergyVersion },
            schema["properties"]!["schemaVersion"]!["enum"]!.AsArray().Select(n => (string)n!));
        Assert.Equal("turret-application-" + version,
            (string?)published["request"]!["properties"]!["schemaVersion"]!["const"]);
        if (version == "v3")
            Assert.Equal(new[] { 10, 34 }, published["response"]!["allOf"]![0]!["then"]!["properties"]!["source"]!
                ["properties"]!["effectId"]!["enum"]!.AsArray().Select(n => (int)n!));
        Assert.True(JsonNode.DeepEquals(common["modulePath"], schema["properties"]!["modulePath"]));
        foreach (var key in new[] { "required", "additionalProperties" })
            Assert.True(JsonNode.DeepEquals(common["target"]![key], schema["properties"]!["target"]![key]));
        foreach (var target in common["target"]!["properties"]!.AsObject())
            foreach (var constraint in target.Value!.AsObject().Where(p => p.Key != "description"))
                Assert.True(JsonNode.DeepEquals(constraint.Value,
                    schema["properties"]!["target"]!["properties"]![target.Key]![constraint.Key]));
        var baseline = Request(Controls(version)["samples"]![0]);
        foreach (var request in new[] { baseline, Request(Controls(version)["samples"]![20]),
            Request(Artillery["samples"]![0]) with { SchemaVersion = baseline.SchemaVersion },
            Request(Artillery["samples"]![2]) with { SchemaVersion = baseline.SchemaVersion },
            Request(Artillery["samples"]![12]) with { SchemaVersion = baseline.SchemaVersion },
            baseline with { Fit = baseline.Fit with
            { Modules = [baseline.Fit.Modules[0] with { ChargeTypeId = null }] } } })
        {
            var reply = (await host.Query("fit.turretApplication", request))["result"]!;
            var tool = await mcp.Tool("fit.turretApplication", request);
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            Assert.True(JsonNode.DeepEquals(reply, tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(reply, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
            Assert.Equal(published["response"]!["required"]!.AsArray().Select(n => (string)n!).Order(),
                reply.AsObject().Select(p => p.Key).Order());
        }
    }

    [Theory, InlineData("v1"), InlineData("v2"), InlineData("v3")]
    public async Task StrictInvalidRequestsFailOnHostAndMcpWithoutChangingOrdinaryFitBehavior(string version)
    {
        var baseline = Request(Controls(version)["samples"]![0]);
        var good = JsonSerializer.SerializeToNode(baseline, FitEvalContract.Json)!;
        var invalid = new List<JsonNode>();
        foreach (var key in new[] { "schemaVersion", "fit", "modulePath", "target" })
        {
            var missing = good.DeepClone(); missing.AsObject().Remove(key); invalid.Add(missing);
            var nil = good.DeepClone(); nil[key] = null; invalid.Add(nil);
        }
        foreach (var (key, value) in new[] { ("signatureRadiusMeters", "0"), ("signatureRadiusMeters", "-1"),
            ("rangeMeters", "-1"), ("angularSpeedRadPerSecond", "-1"), ("rangeMeters", "\"1\""),
            ("rangeMeters", "1e400"), ("rangeMeters", "true"), ("extra", "0") })
        {
            var bad = good.DeepClone(); bad["target"]![key] = JsonNode.Parse(value); invalid.Add(bad);
        }
        foreach (var key in new[] { "signatureRadiusMeters", "rangeMeters", "angularSpeedRadPerSecond" })
        {
            var missing = good.DeepClone(); missing["target"]!.AsObject().Remove(key); invalid.Add(missing);
            var nil = good.DeepClone(); nil["target"]![key] = null; invalid.Add(nil);
        }
        foreach (var (key, value) in new[] { ("schemaVersion", "bad"), ("modulePath", "high:00"),
            ("modulePath", "high:1"), ("extra", "bad") })
        { var bad = good.DeepClone(); bad[key] = value; invalid.Add(bad); }
        foreach (var (key, value) in new[] { ("typeId", "2147483647"), ("state", "4"), ("extra", "true") })
        { var bad = good.DeepClone(); bad["fit"]!["modules"]![0]![key] = JsonNode.Parse(value); invalid.Add(bad); }
        var negativePath = good.DeepClone(); negativePath["fit"]!["modules"]![0]!["index"] = -1;
        negativePath["modulePath"] = "high:-1"; invalid.Add(negativePath);
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        foreach (var request in invalid)
        {
            var reply = await host.Query("fit.turretApplication", request);
            Assert.Equal(-32602, (int)reply["error"]!["code"]!); Assert.Null(reply["result"]);
            var tool = await mcp.Tool("fit.turretApplication", request);
            Assert.True(tool["isError"]!.GetValue<bool>());
        }
        var server = new FittingRpcServer(new(Shared.Data));
        var duplicate = good.ToJsonString().Replace("\"target\":", "\"target\":null,\"target\":");
        var response = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
            + "\"method\":\"fit.turretApplication\",\"params\":" + duplicate + "}")!)!;
        Assert.Equal(-32602, (int)response["error"]!["code"]!);
        var duplicateTool = await mcp.Tool("fit.turretApplication", JsonSerializer.Deserialize<JsonElement>(duplicate));
        Assert.True(duplicateTool["isError"]!.GetValue<bool>());
        var before = await host.Query("fit.evaluate", baseline.Fit);
        await host.Query("fit.turretApplication", baseline);
        var after = await host.Query("fit.evaluate", baseline.Fit);
        Assert.True(JsonNode.DeepEquals(before["result"], after["result"]));
        Assert.True(JsonNode.DeepEquals(Read("tests/fixtures/fit-eval-v1/rifter.response.json")["unsupported"],
            before["result"]!["unsupported"]));
    }

    private static void Compare(JsonNode expected, JsonNode actual)
    {
        if (expected is JsonObject values)
            foreach (var pair in values) Compare(pair.Value!, actual[pair.Key]!);
        else Near((double)expected, (double)actual);
    }
    private static void SchemaFields(string definition, JsonNode value)
    {
        var schema = Read("src/NEngine.Host/Fitting/turret-application-v1.schema.json")["$defs"]![definition]!;
        Assert.Equal(schema["required"]!.AsArray().Select(n => (string)n!).Order(),
            value.AsObject().Select(p => p.Key).Order());
    }
    private static void Near(double expected, double actual)
        => Assert.True(double.IsFinite(actual) && Math.Abs(expected - actual) <= 1e-9 * Math.Max(1, Math.Abs(expected)),
            $"Expected {expected:R}, actual {actual:R}");
}
