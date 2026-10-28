using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

// Genuine captured native results; separate from the synthetic solver boundary controls.
public sealed class CapacitorDiscreteReferenceTests
{
    public static IEnumerable<object[]> Cases()
        => Captures().SelectMany(capture => capture["samples"]!.AsArray())
            .Select(row => new object[] { row!["id"]!.GetValue<string>() });

    [Theory]
    [MemberData(nameof(Cases))]
    public void ProjectionMatchesPinnedNativeDiscreteProfile(string id)
    {
        var capture = Captures().Single(c => c["samples"]!.AsArray().Any(row => (string?)row!["id"] == id));
        Assert.Equal("075d5c4585b48de6401cb52f74c679c6f994cf19", (string?)capture["revision"]);
        Assert.Equal("unchanged-pyfa-native-discrete-capacitor", (string?)capture["generator"]);
        Assert.Equal(Shared.Data.Build, (int)capture["dataBuild"]!);
        Assert.Equal(Shared.Data.SourceSha256, (string?)capture["dataSourceSha256"]);
        Assert.Equal(21600000, (int)capture["horizonMilliseconds"]!);
        Assert.False((bool)capture["factorReload"]!);
        var sample = capture["samples"]!.AsArray().Single(row => (string?)row!["id"] == id)!;
        var request = sample["request"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!;
        var actual = new CapacitorDiscrete(new FittingSession(Shared.Data)).Project(
            new(CapacitorDiscrete.Version, request));
        Assert.Equal((bool)sample["supported"]!, actual.Complete);
        Near(sample["capacityGj"], actual.CapacityGj);
        Near(sample["rechargeMilliseconds"]!.GetValue<double>() / 1000, actual.RechargeSeconds);
        if (!actual.Complete)
        {
            Assert.Null(actual.Outcome.ModelStable);
            Assert.Null(actual.Outcome.ModelStablePercent);
            Assert.Null(actual.Outcome.DepletionTimeSeconds);
            Assert.Null(actual.Outcome.FirstUnaffordablePulseSeconds);
            Assert.NotEmpty(actual.UnavailableReasons);
            Assert.Null(sample["native"]); // No excluded-family numbers are adopted as an oracle.
            return;
        }
        var native = sample["native"]!;
        Assert.Equal((bool)native["modelStable"]!, actual.Outcome.ModelStable);
        Assert.Equal((string?)native["termination"], actual.Outcome.Termination);
        Assert.Equal((int)native["processedGroupPulses"]!, actual.Outcome.ProcessedGroupPulses);
        Near(native["modelStablePercent"], actual.Outcome.ModelStablePercent);
        if (id == "repair-overload") AssertOwnerApprovedRoundoffBoundary(sample, actual);
        else
        {
            Assert.Equal(native["depletionTimeSeconds"]?.GetValue<double>(), actual.Outcome.DepletionTimeSeconds);
            Assert.Equal(native["depletionTimeSeconds"]?.GetValue<double>(),
                actual.Outcome.FirstUnaffordablePulseSeconds);
            Assert.Equal((double)native["simulatedSeconds"]!, actual.Outcome.SimulatedSeconds);
        }
        Near(native["lowWatermarkGj"], actual.Outcome.LowWatermarkGj);
        Near(native["highWatermarkGj"], actual.Outcome.HighWatermarkGj);
        foreach (var source in actual.Sources)
        {
            var module = sample["modules"]!.AsArray().Single(row => (string?)row!["path"] == source.Path)!;
            Near(module["finalCapacitorNeed"], source.CostGjPerActivation);
            Near(module["rawCycleMilliseconds"], source.RawCycleMilliseconds);
            if (id != "repair-overload")
                Assert.Contains(native["scheduledGroups"]!.AsArray(), group =>
                    group![0]!.GetValue<double>() == source.GroupPeriodMilliseconds
                    && group[1]!.GetValue<double>() == source.CostGjPerActivation);
        }
    }

    [Fact]
    public async Task EngineMillisecondBoundarySurvivesRealHostMcpWithoutChangingDefaultAttributes()
    {
        var sample = Captures().SelectMany(c => c["samples"]!.AsArray())
            .Single(row => (string?)row!["id"] == "repair-overload")!;
        var fit = sample["request"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!;
        var request = new CapacitorDiscreteRequest(CapacitorDiscrete.Version, fit);
        await using var host = new ScenarioStdioClient();
        await using var mcp = new McpStdioClient();
        await mcp.Query("initialize", new { protocolVersion = "2025-06-18" });
        var before = (await host.Query("fit.evaluate", fit))["result"]!;
        Assert.Equal(3825, (double)before["items"]!["low:0"]!["73"]!);
        var reply = (await host.Query("fit.capacitorDiscrete", request))["result"]!;
        var projected = reply.Deserialize<CapacitorDiscreteResponse>(FitEvalContract.Json)!;
        Assert.True(projected.Complete);
        AssertOwnerApprovedRoundoffBoundary(sample, projected);
        var tool = await mcp.Tool("fit.capacitorDiscrete", request);
        Assert.True(JsonNode.DeepEquals(reply, tool["structuredContent"]));
        Assert.True(JsonNode.DeepEquals(reply, JsonNode.Parse((string)tool["content"]![0]!["text"]!)));
        Assert.True(JsonNode.DeepEquals(before, (await host.Query("fit.evaluate", fit))["result"]));
    }

    // Owner option B, #895/6444858026: this one retained native integer boundary is not an engine rule.
    // Keep every ordinary comparison above; do not generalize this into a rounding rule or numeric tolerance.
    private static void AssertOwnerApprovedRoundoffBoundary(JsonNode sample, CapacitorDiscreteResponse actual)
    {
        var module = Assert.Single(sample["modules"]!.AsArray())!;
        Assert.Equal("low:0", (string?)module["path"]);
        Assert.Equal(3824.9999999999995, (double)module["rawCycleMilliseconds"]!);
        var group = Assert.Single(sample["native"]!["scheduledGroups"]!.AsArray())!;
        Assert.Equal(3824, (double)group[0]!);
        Assert.Equal(40, (double)group[1]!);
        Assert.Equal(76.48, (double)sample["native"]!["depletionTimeSeconds"]!);
        Assert.Equal(76.48, (double)sample["native"]!["simulatedSeconds"]!);
        var source = Assert.Single(actual.Sources);
        Assert.Equal("low:0", source.Path);
        Assert.Equal(40, source.CostGjPerActivation);
        Assert.Equal(3825, source.RawCycleMilliseconds);
        Assert.Equal(3825, source.GroupPeriodMilliseconds);
        Assert.Equal(1, source.IdenticalModules);
        Assert.Equal(76.5, actual.Outcome.DepletionTimeSeconds);
        Assert.Equal(76.5, actual.Outcome.FirstUnaffordablePulseSeconds);
        Assert.Equal(76.5, actual.Outcome.SimulatedSeconds);
        Assert.Equal(21, actual.Outcome.ProcessedGroupPulses);
        var request = sample["request"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!;
        var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(request));
        Assert.Equal(3825, compiled.Evaluate().Items[source.Path][source.Source.DurationAttributeId!.Value]);
    }

    private static IEnumerable<JsonNode> Captures()
        => new[] { "pyfa.json", "pyfa-shield.json" }.Select(name => JsonNode.Parse(File.ReadAllText(
            Path.Join(ScenarioStdioClient.Root, "tests/fixtures/capacitor-discrete-v1", name)))!);

    private static void Near(JsonNode? expected, double? actual) => Near(expected?.GetValue<double>(), actual);

    private static void Near(double? expected, double? actual)
    {
        if (expected is null) { Assert.Null(actual); return; }
        Assert.NotNull(actual);
        Assert.InRange(Math.Abs(expected.Value - actual.Value), 0, 1e-9 * Math.Max(1, Math.Abs(expected.Value)));
    }
}
