using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using Xunit;

namespace NEngine.Engine.Tests;

// New native observations, not handwritten points or old summary/watermark reconstructions.
public sealed class CapacitorCurveReferenceTests
{
    public static IEnumerable<object[]> Cases()
        => Captures().SelectMany(c => c["samples"]!.AsArray())
            .Select(s => new object[] { s!["id"]!.GetValue<string>() });

    [Theory]
    [MemberData(nameof(Cases))]
    public void CapturedNativePostPaymentStatesMatchTheObservedCurve(string id)
    {
        var capture = Captures().Single(c => c["samples"]!.AsArray().Any(s => (string?)s!["id"] == id));
        Assert.Equal("075d5c4585b48de6401cb52f74c679c6f994cf19", (string?)capture["revision"]);
        Assert.Equal("unchanged-pyfa-native-discrete-capacitor-curve", (string?)capture["generator"]);
        Assert.Equal("first512NativeSavedChangesNoInterpolation", (string?)capture["observationPolicy"]);
        Assert.Equal(Shared.Data.Build, (int)capture["dataBuild"]!);
        Assert.Equal(Shared.Data.SourceSha256, (string?)capture["dataSourceSha256"]);
        var sample = capture["samples"]!.AsArray().Single(s => (string?)s!["id"] == id)!;
        var fit = sample["request"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!;
        var compiled = FitCompiler.Compile(Shared.Data, new FitEvaluator(new(Shared.Data)).Admit(fit));
        var evaluated = compiled.Evaluate();
        var direct = FitCapacitorDiscrete.Compute(compiled, evaluated);
        var traced = FitCapacitorDiscrete.ComputeCurve(compiled, evaluated);
        Assert.Equal(direct.Outcome, traced.Summary.Outcome);
        Assert.Equal(OutcomeBits(direct.Outcome), OutcomeBits(traced.Summary.Outcome));
        Assert.Equal(direct.Sources, traced.Summary.Sources);
        Assert.Equal(direct.UnavailableReasons, traced.Summary.UnavailableReasons);
        var response = new CapacitorDiscreteCurve(new(Shared.Data)).Project(
            new(CapacitorDiscreteCurve.Version, fit));
        var expected = new CapacitorDiscrete(new(Shared.Data)).Project(new(CapacitorDiscrete.Version, fit));
        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(expected, FitEvalContract.Json),
            JsonSerializer.SerializeToNode(response.Summary, FitEvalContract.Json)));
        var verdict = DerivedCases.CompareCurve(sample, response).Finish(id, "capacitor-curve");
        Assert.Empty(verdict.Failures);
        Assert.Equal(!(bool)sample["supported"]! || id == "repair-overload" ? "no-ref" : "pass", verdict.Verdict);
        if (verdict.Verdict == "no-ref") Assert.Equal(0, verdict.Comparisons);
    }

    private static long?[] OutcomeBits(DiscreteCapacitorOutcome outcome)
        => new double?[] { outcome.ModelStablePercent, outcome.DepletionTimeSeconds,
            outcome.FirstUnaffordablePulseSeconds, outcome.SimulatedSeconds,
            outcome.LowWatermarkGj, outcome.HighWatermarkGj }
            .Select(value => value is { } number ? (long?)BitConverter.DoubleToInt64Bits(number) : null).ToArray();

    private static IEnumerable<JsonNode> Captures()
        => new[] { "pyfa.json", "pyfa-shield.json" }.Select(name => JsonNode.Parse(File.ReadAllText(
            Path.Join(ScenarioStdioClient.Root, "tests/fixtures/capacitor-discrete-v2", name)))!);
}
