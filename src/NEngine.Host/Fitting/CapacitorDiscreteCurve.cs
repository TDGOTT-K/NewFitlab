using System.Text.Json;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record CapacitorCurveUnits(string Time, string Amount);
public sealed record CapacitorCurveSample(double TimeSeconds, double AmountGj, string Phase);
public sealed record CapacitorCurve(string Status, string SamplePolicy, int MaximumSamples, bool Truncated,
    double? CoveredThroughSeconds, CapacitorCurveUnits Units, IReadOnlyList<CapacitorCurveSample>? Samples,
    IReadOnlyList<string> UnavailableReasons);
public sealed record CapacitorDiscreteCurveResponse(string SchemaVersion, CapacitorDiscreteResponse Summary,
    CapacitorCurve Curve);

/// <summary>Opt-in observations from the same own-load evaluation, not a derived or extrapolated curve.</summary>
public sealed class CapacitorDiscreteCurve(FittingSession session)
{
    public const string Version = "capacitor-discrete-v2";
    public const string SamplePolicy = "initialAndObservedRechargeAndPayments";

    public CapacitorDiscreteCurveResponse Project(CapacitorDiscreteRequest request)
    {
        if (request.SchemaVersion != Version) throw RpcFault.InvalidParams($"Expected schemaVersion {Version}.");
        var input = new FitEvaluator(session).Admit(request.Fit);
        var result = session.EvaluateFit(input, out var compiled);
        var model = FitCapacitorDiscrete.ComputeCurve(compiled, result);
        var summary = new CapacitorDiscrete(session).Project(model.Summary, result);
        var reasons = new List<string>(summary.UnavailableReasons);
        if (!summary.Complete) reasons.Add(summary.Outcome.Termination);
        if (model.Truncated) reasons.Add("sampleLimit");
        var status = model.Samples is null ? "unavailable" : reasons.Count == 0 ? "available" : "partial";
        List<CapacitorCurveSample>? samples = null;
        if (model.Samples is { } observed)
        {
            samples = new(observed.Count);
            foreach (var point in observed)
                samples.Add(new(point.TimeSeconds, point.AmountGj,
                    JsonNamingPolicy.CamelCase.ConvertName(point.Phase.ToString())));
        }
        return new(Version, summary, new(status, SamplePolicy, FitCapacitorDiscrete.MaximumCurveSamples,
            model.Truncated, samples is { Count: > 0 } ? samples[^1].TimeSeconds : null, new("s", "GJ"),
            samples, reasons));
    }
}
