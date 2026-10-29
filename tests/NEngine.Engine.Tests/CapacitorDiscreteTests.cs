using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

// Synthetic solver boundaries and existing native usage INPUTS only, not captured native discrete outputs.
public sealed class CapacitorDiscreteTests
{
    [Fact]
    public void SyntheticFirstPulseCannotBorrowFutureRecharge()
    {
        var actual = DiscreteCapacitorModel.Run(100, 1000, [new(21_600_000, 101)]);
        Assert.False(actual.ModelStable);
        Assert.Equal(DiscreteCapacitorTermination.UnaffordablePulse, actual.Termination);
        Assert.Equal(0, actual.FirstUnaffordablePulseSeconds);
        Assert.Equal(0, actual.DepletionTimeSeconds);
        Assert.Equal(1, actual.ProcessedGroupPulses);
        Assert.Null(actual.ModelStablePercent);
    }

    [Fact]
    public void SyntheticExactZeroIsNotInventedAsAnUnaffordablePulse()
    {
        var actual = DiscreteCapacitorModel.Run(100, 1000, [new(21_600_000, 100)]);
        Assert.Equal(DiscreteCapacitorTermination.ReferenceZeroBoundaryUnavailable, actual.Termination);
        Assert.Null(actual.ModelStable);
        Assert.Null(actual.DepletionTimeSeconds);
        Assert.Null(actual.FirstUnaffordablePulseSeconds);
    }

    [Fact]
    public void SyntheticHorizonIsExclusiveAndGroupedCostStillNeedsIndividualPayments()
    {
        var actual = DiscreteCapacitorModel.Run(100, 1000, [new(21_600_000, 1)]);
        Assert.Equal(DiscreteCapacitorTermination.HorizonReached, actual.Termination);
        Assert.True(actual.ModelStable);
        Assert.Equal(1, actual.ProcessedGroupPulses);
        Assert.Equal(0, actual.SimulatedSeconds);
        Assert.Equal(99, actual.LowWatermarkGj);
        Assert.Equal(100, actual.HighWatermarkGj);
        var simultaneous = DiscreteCapacitorModel.Run(100, 1000, [new(1000, 60), new(1000, 50)]);
        Assert.False(simultaneous.ModelStable);
        Assert.Equal(2, simultaneous.ProcessedGroupPulses);
        Assert.Equal(0, simultaneous.FirstUnaffordablePulseSeconds);
    }

    [Fact]
    public void SyntheticPeriodHeuristicAndOperationLimitHaveDistinctVerdicts()
    {
        var repeats = DiscreteCapacitorModel.Run(100, 0.001, [new(1000, 1)]);
        Assert.Equal(DiscreteCapacitorTermination.PeriodicReferenceConvergence, repeats.Termination);
        Assert.True(repeats.ModelStable);
        Assert.Null(repeats.DepletionTimeSeconds);
        var limited = DiscreteCapacitorModel.Run(100, 1_000_000, [new(1000, 1)], maxPulses: 1);
        Assert.Equal(DiscreteCapacitorTermination.OperationLimit, limited.Termination);
        Assert.Null(limited.ModelStable);
        Assert.Null(limited.ModelStablePercent);
        Assert.Null(limited.DepletionTimeSeconds);
        Assert.Equal(1, limited.ProcessedGroupPulses);
    }

    // CPython round(x,1) primitive controls, not an oracle for capacitor results.
    [Theory]
    [InlineData(0.15, 0.1)]
    [InlineData(1.25, 1.2)]
    [InlineData(1.35, 1.4)]
    [InlineData(2.45, 2.5)]
    [InlineData(16.15, 16.1)]
    public void WrapRoundingPreservesTheOriginalBinaryValue(double value, double expected)
        => Assert.Equal(expected, DiscreteCapacitorModel.RoundReferenceWrap(value));

    [Theory]
    [InlineData("repair-5")]
    [InlineData("propulsion-5")]
    [InlineData("repair-overload")]
    [InlineData("empty")]
    public void TypedSourcesUseFinalMillisecondsAndHostDoesNotChangeExistingPayloads(string id)
    {
        var fit = Sample(id);
        var session = new FittingSession(Shared.Data);
        var evaluator = new FitEvaluator(session);
        var compiled = FitCompiler.Compile(Shared.Data, evaluator.Admit(fit));
        var evaluated = compiled.Evaluate();
        var direct = FitCapacitorDiscrete.Compute(compiled, evaluated);
        Assert.True(direct.Complete, string.Join(";", direct.UnavailableReasons));
        foreach (var source in direct.Sources)
        {
            Assert.Equal(evaluated.Items[source.Path][6], source.CostGjPerActivation);
            Assert.Equal(evaluated.Items[source.Path][source.Source.DurationAttributeId!.Value],
                source.RawCycleMilliseconds);
            Assert.Equal(Math.Truncate(source.RawCycleMilliseconds), source.GroupPeriodMilliseconds);
        }
        var server = new FittingRpcServer(session);
        var before = Call(server, "fit.evaluate", fit);
        var usage = Call(server, "fit.capacitorUsage", new CapacitorUsageRequest(CapacitorUsage.Version, fit));
        var actual = Call(server, "fit.capacitorDiscrete",
            new CapacitorDiscreteRequest(CapacitorDiscrete.Version, fit));
        Assert.Null(actual["error"]);
        var projected = actual["result"]!.Deserialize<CapacitorDiscreteResponse>(FitEvalContract.Json)!;
        Assert.True(projected.Complete);
        Assert.Equal(direct.Outcome.ModelStable, projected.Outcome.ModelStable);
        Assert.Equal(21600, projected.HorizonSeconds);
        Assert.True(JsonNode.DeepEquals(before["result"], Call(server, "fit.evaluate", fit)["result"]));
        Assert.True(JsonNode.DeepEquals(usage["result"], Call(server, "fit.capacitorUsage",
            new CapacitorUsageRequest(CapacitorUsage.Version, fit))["result"]));
        Assert.Contains("cap.stability", before["result"]!["unsupported"]!.AsArray().Select(v => (string?)v));
    }

    [Theory]
    [InlineData("nos")]
    [InlineData("injector")]
    [InlineData("transmitter")]
    [InlineData("laser-active")]
    public void ExcludedActiveLoadsNeverBecomeACompleteZeroLoad(string id)
    {
        var fit = Sample(id);
        var actual = new CapacitorDiscrete(new(Shared.Data)).Project(new(CapacitorDiscrete.Version, fit));
        Assert.False(actual.Complete);
        Assert.Null(actual.Outcome.ModelStable);
        Assert.Null(actual.Outcome.DepletionTimeSeconds);
        Assert.NotEmpty(actual.UnavailableReasons);
        var inactive = fit with { Modules = fit.Modules.Select(m => m with { State = ModuleState.Online }).ToArray() };
        var control = new CapacitorDiscrete(new(Shared.Data)).Project(new(CapacitorDiscrete.Version, inactive));
        Assert.True(control.Complete);
        Assert.True(control.Outcome.ModelStable);
        Assert.Empty(control.Sources);
    }

    [Fact]
    public void SyntheticDuplicateModulesStaggerAndZeroIntegerPeriodRetainsUnavailable()
    {
        var fit = Sample("repair-5");
        fit = fit with { Modules = [fit.Modules[0], fit.Modules[0] with { Index = 1 }] };
        var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(fit));
        var result = compiled.Evaluate();
        var actual = FitCapacitorDiscrete.Compute(compiled, result);
        Assert.True(actual.Complete);
        Assert.Equal(2, actual.Sources.Count);
        Assert.All(actual.Sources, s =>
        {
            Assert.Equal(2, s.IdenticalModules);
            Assert.Equal(Math.Truncate(Math.Truncate(s.RawCycleMilliseconds) / 2), s.GroupPeriodMilliseconds);
        });
        foreach (var row in actual.Sources)
            foreach (var attribute in Shared.Data.Attributes)
                if (Shared.Data.Name(attribute) is "speed" or "duration" or "durationHighisGood"
                    or "durationSensorDampeningBurstProjector" or "durationTargetIlluminationBurstProjector"
                    or "durationECMJammerBurstProjector" or "durationWeaponDisruptionBurstProjector")
                    result.Items[row.Path][attribute.AttributeId] = 1;
        var zero = FitCapacitorDiscrete.Compute(compiled, result);
        Assert.False(zero.Complete);
        Assert.Null(zero.Outcome.ModelStable);
        Assert.Contains(zero.UnavailableReasons, r => r.Reason == DiscreteCapacitorUnavailable.ZeroScheduledPeriod);
    }

    [Theory]
    [InlineData("moduleReactivationDelay")]
    [InlineData("reloadTime")]
    [InlineData("disallowRepeatingActivation")]
    [InlineData("consumptionType")]
    [InlineData("consumptionQuantity")]
    public void SyntheticRepeatReloadAndFuelFlagsDoNotEnterTheUnchargedProfile(string name)
    {
        var fit = Sample("repair-5");
        var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(fit));
        var result = compiled.Evaluate();
        var attributeId = -1;
        foreach (var attribute in Shared.Data.Attributes)
            if (Shared.Data.Name(attribute) == name) attributeId = attribute.AttributeId;
        Assert.True(attributeId >= 0);
        result.Items["low:0"][attributeId] = 1;
        var actual = FitCapacitorDiscrete.Compute(compiled, result);
        Assert.False(actual.Complete);
        Assert.Null(actual.Outcome.ModelStable);
        Assert.Null(actual.Outcome.DepletionTimeSeconds);
        Assert.NotEmpty(actual.UnavailableReasons);
        Assert.Equal(DiscreteCapacitorTermination.Unavailable, actual.Outcome.Termination);
    }

    [Fact]
    public async Task McpDiscoveryAndContentFormsUseTheStrictNewMethodOnly()
    {
        await using var client = new McpStdioClient();
        await client.Query("initialize", new { protocolVersion = "2025-06-18" });
        var tools = (await client.Query("tools/list", new { }))["result"]!["tools"]!.AsArray();
        var schema = tools.Single(t => (string?)t!["name"] == "fit.capacitorDiscrete")!["inputSchema"]!;
        Assert.Equal(new[] { CapacitorDiscrete.Version, CapacitorDiscreteCurve.Version },
            schema["properties"]!["schemaVersion"]!["enum"]!.AsArray().Select(v => (string)v!).ToArray());
        var request = new CapacitorDiscreteRequest(CapacitorDiscrete.Version, Sample("repair-5"));
        var tool = await client.Tool("fit.capacitorDiscrete", request);
        Assert.False(tool["isError"]?.GetValue<bool>() ?? false);
        var expected = new CapacitorDiscrete(new(Shared.Data)).Project(request);
        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(expected, FitEvalContract.Json),
            tool["structuredContent"]));
        Assert.True(JsonNode.DeepEquals(tool["structuredContent"],
            JsonNode.Parse(tool["content"]![0]!["text"]!.GetValue<string>())));
        var server = new FittingRpcServer(new(Shared.Data));
        var serialized = JsonSerializer.SerializeToNode(request, FitEvalContract.Json)!;
        foreach (var bad in new[] { "{}", "null", serialized.ToJsonString().Replace("discrete-v1", "discrete-v3"),
            serialized.ToJsonString().Replace("\"fit\":", "\"extra\":0,\"fit\":") })
        {
            var reply = JsonNode.Parse(server.ProcessLine("{\"jsonrpc\":\"2.0\",\"id\":1,"
                + "\"method\":\"fit.capacitorDiscrete\",\"params\":" + bad + "}")!)!;
            Assert.Equal(-32602, (int)reply["error"]!["code"]!);
        }
    }

    private static FitEvalRequest Sample(string id)
    {
        var input = JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "tests/fixtures/capacitor-usage-v1/pyfa.json")))!["samples"]!.AsArray()
            .Single(s => (string?)s!["id"] == id)!;
        return input["request"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!;
    }

    private static JsonNode Call(FittingRpcServer server, string method, object request)
        => JsonNode.Parse(server.ProcessLine(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1,
            method, @params = request }, FitEvalContract.Json))!)!;
}
