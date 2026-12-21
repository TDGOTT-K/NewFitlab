using System.Text.Json;
using System.Text.Json.Nodes;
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
        Near(native["depletionTimeSeconds"], actual.Outcome.DepletionTimeSeconds);
        Near(native["depletionTimeSeconds"], actual.Outcome.FirstUnaffordablePulseSeconds);
        Near(native["simulatedSeconds"], actual.Outcome.SimulatedSeconds);
        Near(native["lowWatermarkGj"], actual.Outcome.LowWatermarkGj);
        Near(native["highWatermarkGj"], actual.Outcome.HighWatermarkGj);
        foreach (var source in actual.Sources)
        {
            var module = sample["modules"]!.AsArray().Single(row => (string?)row!["path"] == source.Path)!;
            Near(module["finalCapacitorNeed"], source.CostGjPerActivation);
            Near(module["rawCycleMilliseconds"], source.RawCycleMilliseconds);
            Assert.Contains(native["scheduledGroups"]!.AsArray(), group =>
                group![0]!.GetValue<double>() == source.GroupPeriodMilliseconds
                && group[1]!.GetValue<double>() == source.CostGjPerActivation);
        }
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
