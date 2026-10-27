using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CapacitorAverageTests
{
    private static JsonArray Samples => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
        "tests/fixtures/capacitor-usage-v1/pyfa.json")))!["samples"]!.AsArray();
    private static FitEvalRequest Fit(JsonNode sample) => sample["request"]!.Deserialize<FitEvalRequest>(
        FitEvalContract.Json)!;

    [Theory]
    [InlineData(0, true, 1d, 0d)]
    [InlineData(4, true, .523606797749979, .076393202250021)]
    [InlineData(5, true, .25, .25)]
    [InlineData(6, false, null, null)]
    public void RetainedLegacyAverageAssertionsAndSyntheticZeroPeakControls(double demand, bool stable,
        double? high, double? low)
    {
        // Frozen53ac EveEditorMetricsTests:36-40 retains demand4 roots and demand6 unavailable roots.
        // Zero/peak are synthetic boundary controls, not newly captured reference answers.
        var actual = FitCapacitorAverage.Solve(250, 125, demand);
        Assert.True(actual.Complete); Assert.Equal(stable, actual.StableFromFullInAverageModel);
        Assert.Equal(5, actual.PeakRechargeGjPerSecond); Assert.Equal(5 - demand, actual.PeakSurplusGjPerSecond);
        if (high is null) { Assert.Null(actual.StableFraction); Assert.Null(actual.UnstableFraction); return; }
        Near(high.Value, actual.StableFraction!.Value); Near(low!.Value, actual.UnstableFraction!.Value);
        foreach (var fraction in new[] { actual.StableFraction.Value, actual.UnstableFraction.Value })
            Near(demand, 10 * 250d / 125 * (Math.Sqrt(fraction) - fraction));
    }

    [Fact]
    public async Task HostUsesExactFinalHullAndUsageWithoutChangingDefaultOrOwnUsageResponses()
    {
        await using var client = new ScenarioStdioClient();
        foreach (var sample in Samples)
        {
            var request = new CapacitorAverageRequest(CapacitorAverage.Version, Fit(sample!));
            var before = await client.Query("fit.evaluate", request.Fit);
            var own = await client.Query("fit.capacitorUsage", new CapacitorUsageRequest(
                CapacitorUsage.Version, request.Fit));
            var reply = await client.Query("fit.capacitorAverage", request);
            Assert.Null(reply["error"]);
            var average = reply["result"]!.Deserialize<CapacitorAverageResponse>(FitEvalContract.Json)!;
            Assert.True(JsonNode.DeepEquals(own["result"], reply["result"]!["usage"]));
            var after = await client.Query("fit.evaluate", request.Fit);
            Assert.True(JsonNode.DeepEquals(before["result"], after["result"]));
            Assert.Contains("cap.stability", before["result"]!["unsupported"]!.Deserialize<string[]>()!);
            Assert.Equal(new("GJ", "s", "GJ/s", "0..1"), average.Units);
            Assert.Equal(CapacitorAverage.Model, average.Model);
            var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(request.Fit));
            var evaluated = compiled.Evaluate();
            var usage = FitCapacitorUsage.Compute(compiled, evaluated);
            var direct = FitCapacitorAverage.Compute(compiled, evaluated, usage);
            Assert.Equal(direct.Complete, average.Complete);
            Assert.Equal(direct.StableFraction, average.StableFraction);
            if ((string?)sample!["id"] is "nos" or "injector")
            {
                Assert.True(average.Usage.Complete); Assert.False(average.Complete);
                Assert.Contains(average.UnavailableReasons, r => r.Reason == "receiptModelRequired");
                Assert.Null(average.PeakSurplusGjPerSecond); Assert.Null(average.StableFromFullInAverageModel);
                continue;
            }
            Assert.True(average.Complete, JsonSerializer.Serialize(average.UnavailableReasons));
            Assert.Equal(evaluated.Items["ship"][482], average.CapacityGj);
            Assert.Equal(evaluated.Items["ship"][55] / 1000, average.RechargeSeconds);
            Assert.Equal(evaluated.Stats["cap.recharge_peak_gj_s"], average.PeakRechargeGjPerSecond);
            Assert.Equal(average.PeakRechargeGjPerSecond - average.Usage.TotalOwnUsageGjPerSecond,
                average.PeakSurplusGjPerSecond);
            Assert.Equal(average.Usage.TotalOwnUsageGjPerSecond <= average.PeakRechargeGjPerSecond,
                average.StableFromFullInAverageModel);
        }
    }

    [Fact]
    public async Task McpDiscoveryContentAndUnsupportedLoadAreExplicit()
    {
        await using var client = new McpStdioClient();
        await client.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await client.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.capacitorAverage")!["inputSchema"]!;
        Assert.Equal(CapacitorAverage.Version, (string?)schema["properties"]!["schemaVersion"]!["const"]);
        Assert.False(schema["additionalProperties"]!.GetValue<bool>());
        var fit = Fit(Samples.Single(s => (string?)s!["id"] == "empty")!);
        foreach (var modules in new IReadOnlyList<FitModuleRequest>[]
            { [], [new(Rack.Med, 0, 3244, ModuleState.Active)], [new(Rack.High, 0, 3017, ModuleState.Active)] })
        {
            var request = new CapacitorAverageRequest(CapacitorAverage.Version, fit with { Modules = modules });
            var tool = await client.Tool("fit.capacitorAverage", request);
            Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
            var expected = new CapacitorAverage(new(Shared.Data)).Project(request);
            Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(expected, FitEvalContract.Json),
                tool["structuredContent"]));
            Assert.True(JsonNode.DeepEquals(tool["structuredContent"],
                JsonNode.Parse(tool["content"]![0]!["text"]!.GetValue<string>())));
            Assert.Equal(modules.Count == 0, expected.Complete);
            if (modules.Count == 0) continue;
            Assert.Null(expected.StableFromFullInAverageModel); Assert.Null(expected.StableFraction);
            Assert.Null(expected.UnstableFraction); Assert.Null(expected.PeakRechargeGjPerSecond);
            Assert.Contains(expected.UnavailableReasons, r => r.Reason == "ownUsageIncomplete");
        }
    }

    [Theory]
    [InlineData("missing", CapacitorAverageUnavailable.MissingHullAttribute)]
    [InlineData("zeroCapacity", CapacitorAverageUnavailable.InvalidHullValue)]
    [InlineData("zeroRecharge", CapacitorAverageUnavailable.InvalidHullValue)]
    [InlineData("nonfinite", CapacitorAverageUnavailable.InvalidHullValue)]
    [InlineData("overflow", CapacitorAverageUnavailable.InvalidModelValue)]
    public void SyntheticFinalHullFaultsNeverProduceModelConclusions(string mutation,
        CapacitorAverageUnavailable reason)
    {
        var fit = Fit(Samples.Single(s => (string?)s!["id"] == "empty")!);
        var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(fit));
        var evaluated = compiled.Evaluate();
        var usage = FitCapacitorUsage.Compute(compiled, evaluated);
        var ship = evaluated.Items["ship"];
        if (mutation == "missing") ship.Remove(482);
        if (mutation == "zeroCapacity") ship[482] = 0;
        if (mutation == "zeroRecharge") ship[55] = 0;
        if (mutation == "nonfinite") ship[482] = double.NaN;
        if (mutation == "overflow") ship[482] = double.MaxValue;
        var actual = FitCapacitorAverage.Compute(compiled, evaluated, usage);
        Assert.False(actual.Complete); Assert.Null(actual.StableFromFullInAverageModel);
        Assert.Null(actual.StableFraction); Assert.Null(actual.UnstableFraction);
        Assert.Null(actual.CapacityGj); Assert.Null(actual.PeakSurplusGjPerSecond);
        Assert.Contains(actual.Unavailable, r => r.Reason == reason);
    }

    [Theory]
    [InlineData("nos")]
    [InlineData("injector")]
    public void InactiveReceiptSourcesDoNotPreventNaturalRechargeAnalysis(string id)
    {
        var fit = Fit(Samples.Single(s => (string?)s!["id"] == id)!);
        foreach (var state in new[] { ModuleState.Offline, ModuleState.Online, ModuleState.Active })
        {
            var request = new CapacitorAverageRequest(CapacitorAverage.Version, fit with
                { Modules = [fit.Modules.Single() with { State = state }] });
            var actual = new CapacitorAverage(new(Shared.Data)).Project(request);
            Assert.True(actual.Usage.Complete);
            Assert.Equal(state != ModuleState.Active, actual.Complete);
            if (state == ModuleState.Active) continue;
            Assert.Equal(0, actual.Usage.TotalOwnUsageGjPerSecond);
            Assert.Equal(1, actual.StableFraction); Assert.Equal(0, actual.UnstableFraction);
        }
    }

    [Fact]
    public void SyntheticWrongHullUnitsAreUnavailableRatherThanConvertedByGuesswork()
    {
        var path = Environment.GetEnvironmentVariable(StaticData.PathVariable)
            ?? Path.Join(ScenarioStdioClient.Root, ".cache/static/current.bin");
        var tables = StaticFormat.Read(File.ReadAllBytes(path));
        for (var i = 0; i < tables.Attributes.Length; i++)
            if (tables.Attributes[i].AttributeId == 482)
                tables.Attributes[i] = tables.Attributes[i] with { UnitId = 101 };
        var data = StaticData.FromTables(tables);
        var fit = Fit(Samples.Single(s => (string?)s!["id"] == "empty")!);
        var actual = new CapacitorAverage(new(data)).Project(new(CapacitorAverage.Version, fit));
        Assert.False(actual.Complete); Assert.Null(actual.StableFromFullInAverageModel);
        Assert.Contains(actual.UnavailableReasons, r => r.Reason == "unsupportedHullUnits");
    }

    [Fact]
    public void StrictNewRequestRejectsBadVersionNullUnknownDuplicateAndMissingMembers()
    {
        var good = JsonSerializer.SerializeToNode(new CapacitorAverageRequest(CapacitorAverage.Version,
            Fit(Samples[0]!)), FitEvalContract.Json)!;
        var bads = new[] { "{}", "null", good.ToJsonString().Replace("capacitor-average-v1", "bad"),
            good.ToJsonString().Replace("\"fit\":", "\"extra\":true,\"fit\":"),
            good.ToJsonString().Replace("\"fit\":", "\"fit\":null,\"fit\":"),
            good.ToJsonString().Replace("\"fit\":{", "\"fit\":{\"extra\":true,") };
        var server = new FittingRpcServer(new(Shared.Data));
        foreach (var bad in bads)
        {
            var reply = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
                + "\"method\":\"fit.capacitorAverage\",\"params\":" + bad + "}")!)!;
            Assert.Equal(-32602, (int)reply["error"]!["code"]!); Assert.Null(reply["result"]);
        }
    }

    private static void Near(double expected, double actual)
        => Assert.True(Math.Abs(expected - actual) <= 1e-9 * Math.Max(1, Math.Abs(expected)),
            $"Expected {expected:R}, actual {actual:R}");
}
