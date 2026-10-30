using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed partial class RocketApplicationTests
{
    [Theory] [InlineData(MissileApplication.RocketVersion)] [InlineData(MissileApplication.HeavyVersion)]
    [InlineData(MissileApplication.HeavyAssaultVersion)]
    [InlineData(MissileApplication.CruiseVersion)] [InlineData(MissileApplication.TorpedoVersion)]
    [InlineData(MissileApplication.RapidVersion)] [InlineData(MissileApplication.AdvancedLightVersion)]
    [InlineData(MissileApplication.AutoTargetingLightVersion)]
    [InlineData(MissileApplication.AutoTargetingHeavyVersion)]
    [InlineData(MissileApplication.AutoTargetingCruiseVersion)]
    [InlineData(MissileApplication.RapidAutoTargetingLightVersion)]
    [InlineData(MissileApplication.RapidAutoTargetingHeavyVersion)]
    public void GenuineFittedNativeControlsMatchAndOlderVersionsPreserveEligibility(string version)
    {
        var fixture = Fixture(version);
        Assert.Equal("075d5c4585b48de6401cb52f74c679c6f994cf19", (string?)fixture["generator"]!["revision"]);
        Assert.Equal("72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944",
            (string?)fixture["generator"]!["sourceArchiveSha256"]);
        Assert.Equal(Shared.Data.SourceSha256, (string?)fixture["generator"]!["dataSourceSha256"]);
        var session = new FittingSession(Shared.Data);
        var projector = new MissileApplication(session);
        var controls = 0;
        foreach (var sample in fixture["samples"]!.AsArray())
        {
            var request = Request(sample!, version: version);
            var ordinary = new FitEvaluator(session).Evaluate(request.Fit);
            foreach (var expected in sample!["targets"]!.AsArray())
            {
                var actual = projector.Project(Request(sample, expected!["target"], version));
                Assert.Equal("available", actual.Status); Assert.Null(actual.Reason);
                Assert.Equal("selectedConventionalMissileSource", actual.Scope);
                Assert.Equal(sample["source"]!.Deserialize<MissileApplicationSource>(FitEvalContract.Json),
                    actual.Source);
                var values = actual.Values!; var final = sample["finalCharge"]!;
                Near((double)final["654"]!, values.ExplosionRadiusMeters);
                Near((double)final["653"]!, values.ExplosionVelocityMetersPerSecond);
                Near((double)final["1353"]!, values.DamageReductionFactor);
                Near((double)sample["cycleSeconds"]!, values.CycleSeconds);
                Channels(sample["baseVolley"]!, values.BaseVolley);
                Channels(expected["appliedVolley"]!, values.AppliedVolley);
                Near((double)expected["applicationFactor"]!, values.ApplicationFactor);
                Near((double)expected["appliedDamagePerSecond"]!, values.AppliedDamagePerSecond);
                Assert.Equal(ordinary.Items["char"][212], values.CharacterDamageMultiplier);
                Assert.Equal(ordinary.Items["high:0"][51] / 1000, values.CycleSeconds);
                Assert.Equal(ordinary.Items["high:0/charge"][654], values.ExplosionRadiusMeters);
                Near(ordinary.Stats["volley.missile"], values.BaseVolley.Total);
                controls++;
            }
            var ordinaryLight = version == MissileApplication.AdvancedLightVersion
                && Shared.Data.Type((int)sample["source"]!["chargeTypeId"]!).GroupId == 384;
            foreach (var older in versions.Prepend(MissileApplication.Version).TakeWhile(v => v != version))
            {
                var old = projector.Project(request with { SchemaVersion = older });
                Assert.Equal(ordinaryLight ? "available" : "unsupported", old.Status);
                Assert.Equal(ordinaryLight ? projector.Project(request).Values : null, old.Values);
                Assert.Equal(older == MissileApplication.Version
                    ? "selectedLightMissileSource" : "selectedConventionalMissileSource", old.Scope);
            }
            Assert.Contains("damage.applied", ordinary.Unsupported);
            Assert.Equal(ordinary.Stats, new FitEvaluator(session).Evaluate(request.Fit).Stats);
            Assert.Equal(ordinary.Issues, projector.Project(request).Issues);
        }
        Assert.Equal(version == MissileApplication.RapidVersion ? 60 : 30, controls);
    }
    [Fact]
    public async Task RealHostAndMcpAgreeForNativeControlsAndUnchangedOlderResults()
    {
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await mcp.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.missileApplication")!["inputSchema"]!;
        Assert.Equal(versions.Prepend(MissileApplication.Version),
            schema["properties"]!["schemaVersion"]!["enum"]!.AsArray().Select(n => (string?)n));
        var requests = versions.SelectMany(v => Fixture(v)["samples"]!.AsArray()
            .SelectMany(s => s!["targets"]!.AsArray().Select(t => Request(s, t!["target"], v)))).ToList();
        requests.Add(Request(Fixture(MissileApplication.RapidAutoTargetingLightVersion)["samples"]![0]!,
            version: MissileApplication.AutoTargetingCruiseVersion));
        requests.Add(Request(Fixture(MissileApplication.RapidAutoTargetingHeavyVersion)["samples"]![0]!,
            version: MissileApplication.RapidAutoTargetingLightVersion));
        var light = requests[0] with { Fit = requests[0].Fit with
            { Modules = [new(Rack.High, 0, 499, ModuleState.Active, 210)] } };
        requests.AddRange(versions.Prepend(MissileApplication.Version).Select(v => light with { SchemaVersion = v }));
        requests.Add(requests[0] with { Fit = requests[0].Fit with
            { Modules = [new(Rack.High, 0, 10629, ModuleState.Online, 266)] } });
        var ham = Request(Fixture(MissileApplication.HeavyAssaultVersion)["samples"]![0]!,
            version: MissileApplication.HeavyAssaultVersion);
        requests.Add(ham with { Fit = ham.Fit with
            { Modules = [new(Rack.High, 0, 20138, ModuleState.Online, 20307)] } });
        requests.Add(ham with { Fit = ham.Fit with { Modules = [new(Rack.High, 0, 20138, ModuleState.Active)] } });
        var cruise = Request(Fixture(MissileApplication.CruiseVersion)["samples"]![0]!,
            version: MissileApplication.CruiseVersion);
        foreach (var module in new FitModuleRequest[] { new(Rack.High, 0, 13320, ModuleState.Online, 203),
            new(Rack.High, 0, 13320, ModuleState.Active), new(Rack.High, 0, 13320, ModuleState.Active, 1826),
            new(Rack.High, 0, 13320, ModuleState.Active, 210) })
            requests.Add(cruise with { Fit = cruise.Fit with { Modules = [module] } });
        var torpedo = Request(Fixture(MissileApplication.TorpedoVersion)["samples"]![0]!,
            version: MissileApplication.TorpedoVersion);
        foreach (var module in new FitModuleRequest[] { new(Rack.High, 0, 503, ModuleState.Online, 267),
            new(Rack.High, 0, 503, ModuleState.Active), new(Rack.High, 0, 503, ModuleState.Active, 210) })
            requests.Add(torpedo with { Fit = torpedo.Fit with { Modules = [module] } });
        requests.AddRange(new[] { 210, 24471 }.Select(charge => requests[0] with { Fit = requests[0].Fit with
            { Modules = [new(Rack.High, 0, 10629, ModuleState.Active, charge)] } }));
        foreach (var request in requests)
        {
            var response = await host.Query("fit.missileApplication", request);
            Assert.Null(response["error"]);
            var tool = await mcp.Tool("fit.missileApplication", request);
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            Assert.True(JsonNode.DeepEquals(response["result"], tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(response["result"], JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
            if (request.Fit.Modules[0] is { TypeId: 10629 or 503, ChargeTypeId: 210 or 24471 })
            {
                var actual = response["result"]!;
                Assert.Equal(("unavailable", "unloadedSource"),
                    ((string?)actual["status"], (string?)actual["reason"])); Assert.Null(actual["values"]);
                Assert.Contains(actual["issues"]!.AsArray(), i => (string?)i!["code"] == "CHARGE_GROUP_MISMATCH");
            }
        }
        foreach (var request in new[] { light with { Target = new(0, 0) }, light with { ModulePath = "high:7" },
            light with { SchemaVersion = "unknown" }, cruise with { Target = new(0, 0) },
            torpedo with { Target = new(0, 0) },
            ham with { Target = new(0, 0) }, light with { Fit = light.Fit with
                { Modules = [new(Rack.High, 0, 10629, ModuleState.Active, int.MaxValue)] } } })
        {
            var response = await host.Query("fit.missileApplication", request);
            Assert.Equal(-32602, (int)response["error"]!["code"]!);
            var tool = await mcp.Tool("fit.missileApplication", request);
            Assert.True((bool)tool["isError"]!);
            Assert.True(JsonNode.DeepEquals(response["error"], tool["structuredContent"]));
        }
        var excluded = requests[0] with { ModulePath = "high:99", Fit = requests[0].Fit with
            { Modules = [new(Rack.High, 99, 10629, ModuleState.Active, 266)] } };
        foreach (var version in versions.Prepend(MissileApplication.Version))
        {
            var request = excluded with { SchemaVersion = version };
            var actual = (await host.Query("fit.missileApplication", request))["result"]!;
            Assert.Equal(version, (string?)actual["schemaVersion"]);
            Assert.Equal("unavailable", (string?)actual["status"]);
            Assert.Equal("notAdmitted", (string?)actual["reason"]);
            Assert.Null(actual["source"]); Assert.Null(actual["values"]);
            Assert.Contains(actual["issues"]!.AsArray(), i => (string?)i!["path"] == "high:99");
            var tool = await mcp.Tool("fit.missileApplication", request);
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            Assert.True(JsonNode.DeepEquals(actual, tool["structuredContent"]));
        }
        var projector = new MissileApplication(new(Shared.Data));
        foreach (var request in requests.Where(r =>
            r.SchemaVersion != MissileApplication.RapidAutoTargetingHeavyVersion))
        {
            var old = projector.Project(request);
            var latest = projector.Project(request with
                { SchemaVersion = MissileApplication.RapidAutoTargetingHeavyVersion });
            AssertCompatibleDamage(old, latest);
        }
    }

    [Theory] [InlineData(MissileApplication.RocketVersion)] [InlineData(MissileApplication.HeavyVersion)]
    [InlineData(MissileApplication.HeavyAssaultVersion)]
    [InlineData(MissileApplication.CruiseVersion)] [InlineData(MissileApplication.TorpedoVersion)]
    [InlineData(MissileApplication.RapidVersion)]
    [InlineData(MissileApplication.AdvancedLightVersion)]
    [InlineData(MissileApplication.AutoTargetingLightVersion)]
    [InlineData(MissileApplication.AutoTargetingHeavyVersion)]
    [InlineData(MissileApplication.AutoTargetingCruiseVersion)]
    [InlineData(MissileApplication.RapidAutoTargetingLightVersion)]
    [InlineData(MissileApplication.RapidAutoTargetingHeavyVersion)]
    public void NewSchemaRetainsEveryStrictV1ConstraintExceptExplicitVersionScopeAndTitle(string version)
    {
        var folder = Path.Join(ScenarioStdioClient.Root, "src/NEngine.Host/Fitting");
        var v1 = JsonNode.Parse(File.ReadAllText(Path.Join(folder, "missile-application-v1.schema.json")))!;
        var v2 = JsonNode.Parse(File.ReadAllText(Path.Join(folder, version + ".schema.json")))!;
        v2["title"] = v1["title"]!.GetValue<string>();
        var normalized = v2.ToJsonString().Replace(version, MissileApplication.Version)
            .Replace("selectedConventionalMissileSource", "selectedLightMissileSource");
        Assert.True(JsonNode.DeepEquals(v1, JsonNode.Parse(normalized)));
    }
    [Theory]
    [InlineData("Rocket Launcher I,Scourge Rocket", ModuleState.Online, "unavailable", "inactiveSource")]
    [InlineData("Rocket Launcher I,Scourge Rocket", ModuleState.Offline, "unavailable", "inactiveSource")]
    [InlineData("Rocket Launcher I", ModuleState.Active, "unavailable", "unloadedSource")]
    [InlineData("Heavy Missile Launcher I,Scourge Heavy Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily")]
    [InlineData("Light Missile Launcher II,Scourge Fury Light Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily")]
    [InlineData("Heavy Missile Launcher I,Scourge Heavy Missile", ModuleState.Online,
        "unavailable", "inactiveSource", MissileApplication.HeavyVersion)]
    [InlineData("Heavy Missile Launcher I,Scourge Heavy Missile", ModuleState.Offline,
        "unavailable", "inactiveSource", MissileApplication.HeavyVersion)]
    [InlineData("Heavy Missile Launcher I", ModuleState.Active,
        "unavailable", "unloadedSource", MissileApplication.HeavyVersion)]
    [InlineData("Heavy Assault Missile Launcher I,Scourge Heavy Assault Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyVersion)]
    [InlineData("Rapid Light Missile Launcher I,Scourge Light Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyVersion)]
    [InlineData("Rapid Heavy Missile Launcher I,Scourge Heavy Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyVersion)]
    [InlineData("Cruise Missile Launcher I,Scourge Cruise Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyVersion)]
    [InlineData("Torpedo Launcher I,Scourge Torpedo", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyVersion)]
    [InlineData("Bomb Launcher I,Concussion Bomb", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyVersion, 12032)]
    [InlineData("Heavy Missile Launcher I,Scourge Auto-Targeting Heavy Missile I", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyVersion)]
    [InlineData("Heavy Assault Missile Launcher I,Scourge Heavy Assault Missile", ModuleState.Online,
        "unavailable", "inactiveSource", MissileApplication.HeavyAssaultVersion)]
    [InlineData("Heavy Assault Missile Launcher I,Scourge Heavy Assault Missile", ModuleState.Offline,
        "unavailable", "inactiveSource", MissileApplication.HeavyAssaultVersion)]
    [InlineData("Heavy Assault Missile Launcher I", ModuleState.Active,
        "unavailable", "unloadedSource", MissileApplication.HeavyAssaultVersion)]
    [InlineData("Rapid Light Missile Launcher I,Scourge Light Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyAssaultVersion, 621)]
    [InlineData("Rapid Heavy Missile Launcher I,Scourge Heavy Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyAssaultVersion, 638)]
    [InlineData("Cruise Missile Launcher I,Scourge Cruise Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyAssaultVersion, 638)]
    [InlineData("Torpedo Launcher I,Scourge Torpedo", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyAssaultVersion, 638)]
    [InlineData("Bomb Launcher I,Concussion Bomb", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyAssaultVersion, 12032)]
    [InlineData("Heavy Missile Launcher I,Scourge Auto-Targeting Heavy Missile I", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyAssaultVersion)]
    [InlineData("Light Missile Launcher II,Scourge Fury Light Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.HeavyAssaultVersion)]
    [InlineData("Cruise Missile Launcher I,Scourge Cruise Missile", ModuleState.Online,
        "unavailable", "inactiveSource", MissileApplication.CruiseVersion)]
    [InlineData("Cruise Missile Launcher I,Scourge Cruise Missile", ModuleState.Offline,
        "unavailable", "inactiveSource", MissileApplication.CruiseVersion)]
    [InlineData("Cruise Missile Launcher I", ModuleState.Active,
        "unavailable", "unloadedSource", MissileApplication.CruiseVersion)]
    [InlineData("Rapid Light Missile Launcher I,Scourge Light Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.CruiseVersion, 621)]
    [InlineData("Rapid Heavy Missile Launcher I,Scourge Heavy Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.CruiseVersion)]
    [InlineData("Torpedo Launcher I,Scourge Torpedo", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.CruiseVersion)]
    [InlineData("Bomb Launcher I,Concussion Bomb", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.CruiseVersion, 12032)]
    [InlineData("Cruise Missile Launcher I,Scourge Auto-Targeting Cruise Missile I", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.CruiseVersion)]
    [InlineData("Light Missile Launcher II,Scourge Fury Light Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.CruiseVersion)]
    [InlineData("XL Cruise Missile Launcher I,Scourge XL Cruise Missile", ModuleState.Active,
        "unsupported", "unsupportedSourceFamily", MissileApplication.CruiseVersion, 19726)]
    public void InactiveUnloadedAndExcludedFamiliesKeepNullValues(string weapon, ModuleState state,
        string status, string reason, string version = MissileApplication.RocketVersion, int? hullTypeId = null)
    {
        var input = Request(Fixture(version)["samples"]![0]!, version: version);
        var fit = Eft.Parse(Shared.Data, "[Kestrel, boundary]\n" + weapon, input.Fit.Skills).Fit!;
        // Manticore12032/group834 admits bombs physically so their unsupported application family is reached.
        var request = input with { Fit = input.Fit with
            { HullTypeId = hullTypeId ?? input.Fit.HullTypeId,
                Modules = fit.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId,
                state, m.ChargeTypeId)).ToArray() } };
        var session = new FittingSession(Shared.Data);
        var admitted = session.EvaluateFit(new FitEvaluator(session).Admit(request.Fit), out var compiled);
        Assert.DoesNotContain(admitted.Issues, i => i.Severity == IssueSeverity.Error);
        var source = Assert.Single(compiled.Items, i => i.Path == "high:0" && i.Kind == ItemKind.Module);
        if (status == "unsupported") Assert.True(source.Other >= 0);
        var actual = new MissileApplication(session).Project(request);
        Assert.Equal(status, actual.Status); Assert.Equal(reason, actual.Reason); Assert.Null(actual.Values);
    }
    public static IEnumerable<object[]> FaultCases()
    {
        foreach (var (version, index) in Sources())
            foreach (var (corruption, reason) in new[] {
                ("missing", MissileApplicationReason.MissingFinalSourceAttribute),
                ("invalid", MissileApplicationReason.InvalidFinalSourceValue),
                ("unsupported", MissileApplicationReason.UnsupportedFitAttributes),
                ("fault", MissileApplicationReason.UnsupportedFitAttributes) })
                yield return [corruption, reason, version, index];
    }

    [Theory] [MemberData(nameof(FaultCases))]
    public void MissingOrFaultedFinalDataCannotBecomeInventedZero(string corruption, MissileApplicationReason reason,
        string version, int sampleIndex)
    {
        var request = Request(Fixture(version)["samples"]![sampleIndex]!, version: version);
        var session = new FittingSession(Shared.Data);
        var result = session.EvaluateFit(new FitEvaluator(session).Admit(request.Fit), out var compiled);
        var values = result.Items["high:0/charge"];
        if (corruption == "missing") values.Remove(654);
        if (corruption == "invalid") values[654] = double.NaN;
        if (corruption is "unsupported" or "fault")
            Assert.IsType<List<FitIssue>>(result.Issues).Add(new(IssueSeverity.Warning,
                corruption == "fault" ? "ATTRIBUTE_FAULT" : "UNSUPPORTED", "high:0", "isolated synthetic fault"));
        var source = compiled.Items.Single(i => i.Path == "high:0");
        var actual = version switch
        {
            MissileApplication.RapidAutoTargetingHeavyVersion =>
                FitMissileApplication.ComputeWithRapidAutoTargetingHeavyMissiles(
                    compiled, result, source, new(40, 100)),
            MissileApplication.RapidAutoTargetingLightVersion =>
                FitMissileApplication.ComputeWithRapidAutoTargetingLightMissiles(
                    compiled, result, source, new(40, 100)),
            MissileApplication.AutoTargetingCruiseVersion =>
                FitMissileApplication.ComputeWithAutoTargetingCruiseMissiles(compiled, result, source, new(40, 100)),
            MissileApplication.AutoTargetingHeavyVersion => FitMissileApplication.ComputeWithAutoTargetingHeavyMissiles(
                compiled, result, source, new(40, 100)),
            MissileApplication.AutoTargetingLightVersion => FitMissileApplication.ComputeWithAutoTargetingLightMissiles(
                compiled, result, source, new(40, 100)),
            MissileApplication.AdvancedLightVersion => FitMissileApplication.ComputeWithAdvancedLightMissiles(
                compiled, result, source, new(40, 100)),
            MissileApplication.RapidVersion => FitMissileApplication.ComputeWithRapidMissiles(
                compiled, result, source, new(40, 100)),
            MissileApplication.TorpedoVersion => FitMissileApplication.ComputeWithTorpedoes(
                compiled, result, source, new(40, 100)),
            MissileApplication.CruiseVersion => FitMissileApplication.ComputeWithCruiseMissiles(
                compiled, result, source, new(40, 100)),
            MissileApplication.HeavyAssaultVersion => FitMissileApplication.ComputeWithHeavyAssaultMissiles(
                compiled, result, source, new(40, 100)),
            MissileApplication.HeavyVersion => FitMissileApplication.ComputeWithHeavyMissiles(
                compiled, result, source, new(40, 100)),
            _ => FitMissileApplication.ComputeWithRockets(compiled, result, source, new(40, 100)),
        };
        Assert.Equal(MissileApplicationStatus.Unavailable, actual.Status);
        Assert.Equal(reason, actual.Reason); Assert.Null(actual.Values);
    }
    [Theory] [MemberData(nameof(MetadataCases))]
    public void FamilySupportRequiresActualDeclaredMetadata(string corruption, string version, int sampleIndex)
    {
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin");
        var tables = StaticFormat.Read(File.ReadAllBytes(path));
        var request = Request(Fixture(version)["samples"]![sampleIndex]!, version: version);
        var launcher = Shared.Data.Type(request.Fit.Modules[0].TypeId);
        var charge = Shared.Data.Type(request.Fit.Modules[0].ChargeTypeId!.Value);
        if (corruption == "default")
            for (var i = launcher.EffectStart; i < launcher.EffectStart + launcher.EffectCount; i++)
                if (tables.TypeEffects[i].EffectId == 101) tables.TypeEffects[i] = new(101, false);
        for (var i = 0; i < tables.Effects.Length; i++)
            if (tables.Effects[i].EffectId == 101 && (corruption is "category" or "duration"))
                tables.Effects[i] = corruption == "category"
                    ? tables.Effects[i] with { Category = EffectCategory.Target }
                    : tables.Effects[i] with { DurationAttributeId = 73 };
        foreach (var type in new[] { launcher, charge })
            for (var i = type.AttributeStart; i < type.AttributeStart + type.AttributeCount; i++)
                if ((corruption == "compatibility" && type.TypeId == launcher.TypeId
                        && tables.TypeAttributes[i].AttributeId is 604 or 605 or 606 or 609 or 610)
                    || ((corruption is "launcherMapping" or "selfMapping") && type.TypeId == charge.TypeId
                        && tables.TypeAttributes[i].AttributeId == 137))
                    tables.TypeAttributes[i] = tables.TypeAttributes[i] with
                        { Value = corruption == "selfMapping" ? launcher.GroupId : 0 };
        var data = StaticData.FromTables(tables);
        var response = new MissileApplication(new(data)).Project(request);
        Assert.Equal("unsupported", response.Status); Assert.Null(response.Values);
    }

    [Theory] [MemberData(nameof(StrictCases))]
    public void StrictBoundaryPreservesChargeIssuesAndRejectsBadTargetsAndUnknownFields(string version, int sampleIndex)
    {
        var good = JsonSerializer.SerializeToNode(Request(Fixture(version)["samples"]![sampleIndex]!, version: version),
            FitEvalContract.Json)!;
        var invalid = new List<string> { "{}", "null",
            good.ToJsonString().Replace("\"target\":", "\"target\":null,\"target\":") };
        foreach (var property in new[] { "schemaVersion", "fit", "target", "modulePath" })
        {
            var bad = good.DeepClone(); bad.AsObject().Remove(property); invalid.Add(bad.ToJsonString());
        }
        foreach (var (key, value) in new[] { ("signatureRadiusMeters", 0d), ("speedMetersPerSecond", -1d) })
        {
            var bad = good.DeepClone(); bad["target"]![key] = value; invalid.Add(bad.ToJsonString());
        }
        var extra = good.DeepClone(); extra["target"]!["distanceMeters"] = 1; invalid.Add(extra.ToJsonString());
        var unknown = good.DeepClone(); unknown["fit"]!["modules"]![0]!["chargeTypeId"] = int.MaxValue;
        invalid.Add(unknown.ToJsonString());
        var server = new FittingRpcServer(new(Shared.Data));
        foreach (var input in invalid)
        {
            var reply = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
                + "\"method\":\"fit.missileApplication\",\"params\":" + input + "}")!)!;
            Assert.Equal(-32602, (int)reply["error"]!["code"]!); Assert.Null(reply["result"]);
        }
        var badCharges = new[] { 210, 24471, 24511, 2679, 2811, 2801 };
        if (version is MissileApplication.AdvancedLightVersion or MissileApplication.AutoTargetingLightVersion
            or MissileApplication.RapidAutoTargetingLightVersion
            || (version == MissileApplication.RapidVersion && sampleIndex == 0)) badCharges[0] = 209;
        foreach (var charge in badCharges)
        {
            var bad = good.DeepClone(); bad["fit"]!["modules"]![0]!["chargeTypeId"] = charge;
            var reply = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
                + "\"method\":\"fit.missileApplication\",\"params\":" + bad.ToJsonString() + "}")!)!;
            Assert.Null(reply["error"]);
            var actual = reply["result"]!;
            Assert.Equal("unavailable", (string?)actual["status"]);
            Assert.Equal("unloadedSource", (string?)actual["reason"]); Assert.Null(actual["values"]);
            Assert.Contains(actual["issues"]!.AsArray(), issue => (string?)issue!["code"] == "CHARGE_GROUP_MISMATCH");
        }
    }
}
