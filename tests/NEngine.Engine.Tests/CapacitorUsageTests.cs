using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CapacitorUsageTests
{
    private static JsonNode Fixture => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
        "tests/fixtures/capacitor-usage-v1/pyfa.json")))!;
    private static CapacitorUsageRequest Request(JsonNode sample)
        => new(CapacitorUsage.Version, sample["request"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!);

    [Fact]
    public async Task RealHostMatchesEveryNativeInitialCycleSampleAndExactFinalAttributeSources()
    {
        await using var client = new ScenarioStdioClient();
        Assert.Equal(Shared.Data.SourceSha256, (string?)Fixture["dataSourceSha256"]);
        foreach (var sample in Fixture["samples"]!.AsArray())
        {
            var request = Request(sample!);
            var response = await client.Query("fit.capacitorUsage", request);
            Assert.Null(response["error"]);
            var actual = response["result"]!.Deserialize<CapacitorUsageResponse>(FitEvalContract.Json)!;
            Assert.True(actual.Complete, string.Join("; ", actual.UnavailableReasons));
            Assert.Equal(Shared.Data.Build, actual.DataBuild);
            Assert.Equal(Shared.Data.SourceSha256, actual.DataSourceSha256);
            Assert.Equal(new("GJ/activation", "s/activation", "GJ/s"), actual.Units);
            Assert.Equal(actual.Modules.Sum(m => m.OwnUsageGjPerSecond), actual.TotalOwnUsageGjPerSecond);
            var evaluated = new FitEvaluator(new FittingSession(Shared.Data)).Evaluate(request.Fit);
            var input = new FitEvaluator(new(Shared.Data)).Admit(request.Fit);
            var compiled = FitCompiler.Compile(Shared.Data, input);
            var direct = FitCapacitorUsage.Compute(compiled, compiled.Evaluate());
            Assert.Equal(actual.Complete, direct.Complete);
            Assert.Equal(actual.TotalOwnUsageGjPerSecond, direct.TotalOwnUsageGjPerSecond);
            Assert.Equal(actual.KnownOwnUsageSubtotalGjPerSecond, direct.KnownOwnUsageSubtotalGjPerSecond);
            foreach (var module in direct.Modules)
            {
                var projected = actual.Modules.Single(m => m.Path == module.Path);
                Assert.Equal(projected.CostGjPerActivation, module.CostGjPerActivation);
                Assert.Equal(projected.CycleSeconds, module.CycleSeconds);
                Assert.Equal(projected.OwnUsageGjPerSecond, module.OwnUsageGjPerSecond);
                Assert.Equal(projected.Source?.EffectId, module.Source?.EffectId);
            }
            Assert.Contains("cap.stability", evaluated.Unsupported);
            foreach (var expected in sample!["modules"]!.AsArray())
            {
                var row = actual.Modules.Single(m => m.Path == (string?)expected!["path"]);
                var nativeRate = expected!["nativeCapUse"]!.GetValue<double>();
                // Pyfa's NOS/injector handlers replace capacitorNeed with negative receipts.
                // This is explicit source classification, not arbitrary negative-value clamping.
                if ((int?)expected["effectId"] is 48 or 6197)
                {
                    Assert.True(nativeRate < 0);
                    Assert.Equal(0, row.OwnUsageGjPerSecond);
                    if (row.Source!.EffectId == 6197)
                    {
                        Assert.True(Shared.Data.TryGetTypeAttribute(Shared.Data.Type(row.TypeId), 6, out var own));
                        Assert.Equal(0, own); Assert.Equal(own, row.CostGjPerActivation);
                    }
                    continue;
                }
                Near(nativeRate, row.OwnUsageGjPerSecond!.Value);
                if (row.Status != "available") continue;
                Assert.Equal((int?)expected["effectId"], row.Source!.EffectId);
                Assert.Equal((int?)expected["dischargeAttributeId"], row.Source.DischargeAttributeId);
                Assert.Equal((int?)expected["durationAttributeId"], row.Source.DurationAttributeId);
                Near(expected["finalCapacitorNeed"]!.GetValue<double>(), row.CostGjPerActivation!.Value);
                Near(expected["nativeRawCycleMilliseconds"]!.GetValue<double>() / 1000, row.CycleSeconds!.Value);
                Assert.Equal(evaluated.Items[row.Path][row.Source.DischargeAttributeId!.Value],
                    row.CostGjPerActivation.Value);
                Assert.Equal(evaluated.Items[row.Path][row.Source.DurationAttributeId!.Value] / 1000,
                    row.CycleSeconds.Value);
            }
            Assert.Null(evaluated.StatInfo);
            Assert.DoesNotContain("cap.usage", evaluated.Stats.Keys);
        }
    }

    [Fact]
    public async Task McpDiscoveryAndBothContentFormsMatchHostIncludingIncompleteTotals()
    {
        await using var client = new McpStdioClient();
        await client.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await client.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.capacitorUsage")!["inputSchema"]!;
        Assert.Equal(CapacitorUsage.Version, (string?)schema["properties"]!["schemaVersion"]!["const"]);
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        var request = Request(Fixture["samples"]!.AsArray().Single(s => (string?)s!["id"] == "mixed")!);
        foreach (var fit in new[] { request.Fit, request.Fit with
            { Modules = [new(Rack.Med, 0, 3244, ModuleState.Active)] } })
        {
            var input = request with { Fit = fit };
            var tool = await client.Tool("fit.capacitorUsage", input);
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            var expected = new CapacitorUsage(new FittingSession(Shared.Data)).Project(input);
            Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(expected, FitEvalContract.Json),
                tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(tool["structuredContent"],
                JsonNode.Parse(tool["content"]![0]!["text"]!.GetValue<string>())));
            Assert.Equal(fit == request.Fit, expected.Complete);
            if (!expected.Complete) Assert.Null(expected.TotalOwnUsageGjPerSecond);
            var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(fit));
            var direct = FitCapacitorUsage.Compute(compiled, compiled.Evaluate());
            Assert.Equal(expected.Complete, direct.Complete);
            Assert.Equal(expected.TotalOwnUsageGjPerSecond, direct.TotalOwnUsageGjPerSecond);
            Assert.Equal(expected.KnownOwnUsageSubtotalGjPerSecond, direct.KnownOwnUsageSubtotalGjPerSecond);
        }
        Assert.True((await client.Tool("fit.capacitorUsage", request with { SchemaVersion = "bad" }))
            ["isError"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("negativeCost", "invalidFinalActivationValue")]
    [InlineData("zeroCycle", "invalidFinalActivationValue")]
    [InlineData("ambiguousDefault", "ambiguousOrMissingDefaultEffect")]
    [InlineData("extraDischarge", "multipleDischargeEffects")]
    [InlineData("missingBinding", "missingActivationAttributeMetadata")]
    [InlineData("wrongUnits", "unsupportedActivationUnits")]
    public void SyntheticCorruptionNeverProducesACompleteTotal(string mutation, string reason)
    {
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin");
        var tables = StaticFormat.Read(File.ReadAllBytes(path));
        var type = Shared.Data.Type(1183);
        for (var i = type.AttributeStart; i < type.AttributeStart + type.AttributeCount; i++)
        {
            var attribute = tables.TypeAttributes[i];
            if (mutation == "negativeCost" && attribute.AttributeId == 6)
                tables.TypeAttributes[i] = attribute with { Value = -1 };
            if (mutation == "zeroCycle" && attribute.AttributeId == 73)
                tables.TypeAttributes[i] = attribute with { Value = 0 };
        }
        if (mutation == "ambiguousDefault") tables.TypeEffects[type.EffectStart] = new(11, true);
        for (var i = 0; i < tables.Effects.Length; i++)
        {
            var effect = tables.Effects[i];
            if (mutation == "extraDischarge" && effect.EffectId == 3200)
                tables.Effects[i] = effect with { Category = EffectCategory.Active, DischargeAttributeId = 6 };
            if (mutation == "missingBinding" && effect.EffectId == 27)
                tables.Effects[i] = effect with { DischargeAttributeId = -1 };
        }
        if (mutation == "wrongUnits")
            for (var i = 0; i < tables.Attributes.Length; i++)
                if (tables.Attributes[i].AttributeId == 6)
                    tables.Attributes[i] = tables.Attributes[i] with { UnitId = 101 };
        var request = Request(Fixture["samples"]!.AsArray().Single(s => (string?)s!["id"] == "repair-5")!);
        var data = StaticData.FromTables(tables);
        var actual = new CapacitorUsage(new(data)).Project(request);
        Assert.False(actual.Complete); Assert.Null(actual.TotalOwnUsageGjPerSecond);
        Assert.Equal(reason, actual.Modules.Single().UnavailableReason);
        Assert.Null(actual.Modules.Single().OwnUsageGjPerSecond);
        var compiled = FitCompiler.Compile(data, new FitEvaluator(new(data)).Admit(request.Fit));
        var direct = FitCapacitorUsage.Compute(compiled, compiled.Evaluate());
        Assert.False(direct.Complete); Assert.Null(direct.TotalOwnUsageGjPerSecond);
        Assert.Equal(CapacitorUsageStatus.Unavailable, direct.Modules.Single().Status);
        Assert.NotNull(direct.Modules.Single().UnavailableReason);
    }

    [Fact]
    public void StrictAdmissionRejectsUnknownFieldsDuplicatesNullUnknownTypesAndExcludedModules()
    {
        var good = JsonSerializer.SerializeToNode(Request(Fixture["samples"]![0]!), FitEvalContract.Json)!;
        var requests = new List<string> { "{}", "null",
            good.ToJsonString().Replace("\"fit\":", "\"fit\":null,\"fit\":"),
            good.ToJsonString().Replace("\"schemaVersion\":\"capacitor-usage-v1\"", "\"schemaVersion\":\"bad\"") };
        foreach (var property in new[] { "hullTypeId", "extra" })
        {
            var bad = good.DeepClone(); bad["fit"]![property] = int.MaxValue; requests.Add(bad.ToJsonString());
        }
        var invalid = good.DeepClone(); invalid["fit"]!["modules"]![0]!["index"] = 100;
        requests.Add(invalid.ToJsonString());
        var server = new FittingRpcServer(new FittingSession(Shared.Data));
        foreach (var request in requests)
        {
            var reply = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
                + "\"method\":\"fit.capacitorUsage\",\"params\":" + request + "}")!)!;
            Assert.Equal(-32602, (int)reply["error"]!["code"]!); Assert.Null(reply["result"]);
        }
    }

    private static void Near(double expected, double actual)
        => Assert.True(Math.Abs(expected - actual) <= 1e-9 * Math.Max(1, Math.Abs(expected)),
            $"Expected {expected:R}, actual {actual:R}");
}
