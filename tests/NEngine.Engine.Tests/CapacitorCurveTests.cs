using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CapacitorCurveTests
{
    [Fact]
    public void ObservationsPreserveIndividualPaymentOrderAndNeverClampAFailedDebit()
    {
        var trace = new DiscreteCapacitorTrace();
        DiscreteCapacitorGroup[] groups = [new(1000, 60), new(1000, 50)];
        var outcome = DiscreteCapacitorModel.Run(100, 1000, groups, trace: trace);
        Assert.Equal(DiscreteCapacitorModel.Run(100, 1000, groups), outcome);
        Assert.Equal(new[] { (100d, DiscreteCapacitorSamplePhase.Initial),
            (100d, DiscreteCapacitorSamplePhase.BeforePayment), (50d, DiscreteCapacitorSamplePhase.AfterPayment),
            (50d, DiscreteCapacitorSamplePhase.UnaffordablePayment) },
            trace.Samples!.Select(s => (s.AmountGj, s.Phase)).ToArray());
        Assert.All(trace.Samples!, s => Assert.Equal(0, s.TimeSeconds));
        Assert.False(trace.Truncated);
        Assert.Equal(DiscreteCapacitorTermination.UnaffordablePulse, outcome.Termination);
    }

    [Fact]
    public void ExactZeroAndExclusiveHorizonDoNotInventVerdictsOrAnEndpoint()
    {
        var trace = new DiscreteCapacitorTrace();
        var outcome = DiscreteCapacitorModel.Run(100, 1000, [new(21_600_000, 100)], trace: trace);
        Assert.Equal(DiscreteCapacitorTermination.ReferenceZeroBoundaryUnavailable, outcome.Termination);
        Assert.Null(outcome.ModelStable);
        Assert.Equal(0, trace.Samples![^1].AmountGj);
        Assert.Equal(DiscreteCapacitorSamplePhase.AfterPayment, trace.Samples![^1].Phase);
        Assert.All(trace.Samples!, s => Assert.Equal(0, s.TimeSeconds));
        var empty = new DiscreteCapacitorTrace();
        Assert.True(DiscreteCapacitorModel.Run(100, 1000, [], trace: empty).ModelStable);
        Assert.Equal(new DiscreteCapacitorSample(0, 100, DiscreteCapacitorSamplePhase.Initial),
            Assert.Single(empty.Samples!));
    }

    [Fact]
    public void EarlyConvergenceObservesRechargeWithoutInventingAnotherPaidPulse()
    {
        var trace = new DiscreteCapacitorTrace();
        var outcome = DiscreteCapacitorModel.Run(100, 0.001, [new(1000, 1)], trace: trace);
        Assert.Equal(DiscreteCapacitorTermination.PeriodicReferenceConvergence, outcome.Termination);
        Assert.Equal(0, outcome.SimulatedSeconds);
        Assert.Equal(new DiscreteCapacitorSample(1, 100, DiscreteCapacitorSamplePhase.Recharge),
            trace.Samples![^1]);
        Assert.Single(trace.Samples!.Where(s => s.Phase == DiscreteCapacitorSamplePhase.AfterPayment));
    }

    [Fact]
    public void ObservationLimitDoesNotChangeTheModelWorkBoundOrOutcome()
    {
        DiscreteCapacitorGroup[] groups = [new(1, 0.000001)];
        var trace = new DiscreteCapacitorTrace();
        var outcome = DiscreteCapacitorModel.Run(100, 1_000_000_000, groups, maxPulses: 2000, trace: trace);
        Assert.Equal(DiscreteCapacitorModel.Run(100, 1_000_000_000, groups, maxPulses: 2000), outcome);
        Assert.Equal(DiscreteCapacitorTermination.OperationLimit, outcome.Termination);
        Assert.Equal(2000, outcome.ProcessedGroupPulses);
        Assert.True(trace.Truncated);
        Assert.Equal(4096, trace.Samples!.Count);
        Assert.True(trace.Samples![^1].TimeSeconds < outcome.SimulatedSeconds);
        Assert.All(trace.Samples!, s => Assert.True(double.IsFinite(s.AmountGj) && s.AmountGj >= 0));
    }

    [Fact]
    public async Task RealHostMcpSchemasAndOldSummaryAgreeWithoutChangingDefaultResults()
    {
        var fit = Sample("repair-5");
        var request = new CapacitorDiscreteRequest(CapacitorDiscreteCurve.Version, fit);
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var before = (await host.Query("fit.evaluate", fit))["result"]!;
        var old = (await host.Query("fit.capacitorDiscrete",
            new CapacitorDiscreteRequest(CapacitorDiscrete.Version, fit)))["result"]!;
        var reply = (await host.Query("fit.capacitorDiscrete", request))["result"]!;
        Assert.True(JsonNode.DeepEquals(old, reply["summary"]));
        var curve = reply.Deserialize<CapacitorDiscreteCurveResponse>(FitEvalContract.Json)!.Curve;
        Assert.Equal("available", curve.Status);
        Assert.Equal(new CapacitorCurveUnits("s", "GJ"), curve.Units);
        Assert.Equal(4096, curve.MaximumSamples);
        Assert.False(curve.Truncated);
        Assert.Empty(curve.UnavailableReasons);
        Assert.Equal(curve.Samples![^1].TimeSeconds, curve.CoveredThroughSeconds);
        Assert.All(curve.Samples!, p => Assert.True(double.IsFinite(p.AmountGj) && p.TimeSeconds < 21600));
        var tool = await mcp.Tool("fit.capacitorDiscrete", request);
        Assert.True(JsonNode.DeepEquals(reply, tool["structuredContent"]));
        Assert.True(JsonNode.DeepEquals(reply, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
        Assert.True(JsonNode.DeepEquals(before, (await host.Query("fit.evaluate", fit))["result"]));
        var invalid = fit with { Modules = [.. fit.Modules, fit.Modules[0] with { Index = 999 }] };
        var invalidRequest = request with { Fit = invalid };
        var remainder = (await host.Query("fit.capacitorDiscrete", invalidRequest))["result"]!;
        Assert.Contains(remainder["summary"]!["issues"]!.AsArray(),
            i => (string?)i!["severity"] == "error");
        Assert.True(JsonNode.DeepEquals(remainder,
            (await mcp.Tool("fit.capacitorDiscrete", invalidRequest))["structuredContent"]));
        var schema = JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "src/NEngine.Host/Fitting/capacitor-discrete-v2.schema.json")))!;
        Assert.Equal(CapacitorDiscreteCurve.Version, (string?)schema["$defs"]!["request"]!["properties"]!
            ["schemaVersion"]!["const"]);
        Assert.Equal(1, (int)schema["$defs"]!["curve"]!["properties"]!["unavailableReasons"]!["items"]!
            ["minLength"]!);
        var availability = schema["$defs"]!["response"]!["allOf"]![0]!;
        Assert.False((bool)availability["if"]!["properties"]!["summary"]!["properties"]!["complete"]!["const"]!);
        Assert.Equal(new[] { "partial", "unavailable" }, availability["then"]!["properties"]!["curve"]!
            ["properties"]!["status"]!["enum"]!.AsArray().Select(v => (string)v!).ToArray());
        foreach (var bad in new object[] { new { schemaVersion = "capacitor-discrete-v3", fit },
            new { schemaVersion = CapacitorDiscreteCurve.Version, fit, extra = true } })
            Assert.Equal(-32602, (int)(await host.Query("fit.capacitorDiscrete", bad))["error"]!["code"]!);
    }

    [Fact]
    public void UnavailableLoadHasNullSamplesNotAnEmptySuccessfulCurve()
    {
        var reply = new CapacitorDiscreteCurve(new(Shared.Data)).Project(
            new(CapacitorDiscreteCurve.Version, Sample("nos")));
        Assert.Equal("unavailable", reply.Curve.Status);
        Assert.Null(reply.Curve.Samples);
        Assert.Null(reply.Curve.CoveredThroughSeconds);
        Assert.False(reply.Summary.Complete);
        Assert.NotEmpty(reply.Curve.UnavailableReasons);
        var excluded = Sample("repair-5");
        excluded = excluded with { Modules = [excluded.Modules[0] with { Index = 999 }] };
        var remainder = new CapacitorDiscreteCurve(new(Shared.Data)).Project(
            new(CapacitorDiscreteCurve.Version, excluded));
        Assert.Contains(remainder.Summary.Issues, issue => issue.Severity == IssueSeverity.Error);
        Assert.Empty(remainder.Summary.Sources);
        Assert.Equal("available", remainder.Curve.Status);
        Assert.Equal("initial", Assert.Single(remainder.Curve.Samples!).Phase);
    }

    private static FitEvalRequest Sample(string id)
        => JsonNode.Parse(File.ReadAllText(Path.Join(ScenarioStdioClient.Root,
            "tests/fixtures/capacitor-usage-v1/pyfa.json")))!["samples"]!.AsArray()
            .Single(s => (string?)s!["id"] == id)!["request"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!;
}
