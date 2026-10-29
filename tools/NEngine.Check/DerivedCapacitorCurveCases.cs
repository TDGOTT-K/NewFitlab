using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Host.Fitting;

namespace NEngine.Check;

internal static partial class DerivedCases
{
    private static IEnumerable<DerivedVerdict> Curve(string root, string? only, StaticData data,
        FittingRpcServer server)
    {
        foreach (var file in new[] { "pyfa.json", "pyfa-shield.json" })
        {
            var capture = Capture(root, "capacitor-discrete-v2/" + file,
                "unchanged-pyfa-native-discrete-capacitor-curve", data);
            if ((string?)capture["observationPolicy"] != "first512NativeSavedChangesNoInterpolation"
                || (int?)capture["horizonMilliseconds"] != 21600000 || (bool?)capture["factorReload"] != false)
                throw new InvalidDataException("Unexpected curve reference policy: " + file);
            foreach (var sample in capture["samples"]!.AsArray())
            {
                var id = "derived/capacitor-curve/" + sample!["id"]!.GetValue<string>();
                if (only is not null && only != id) continue;
                var fit = sample["request"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!;
                var response = Call(server, "fit.capacitorDiscrete",
                    new CapacitorDiscreteRequest(CapacitorDiscreteCurve.Version, fit))
                    .Deserialize<CapacitorDiscreteCurveResponse>(FitEvalContract.Json)!;
                // One verdict per captured fit, never one pass per sample or per synthetic assertion.
                yield return CompareCurve(sample, response).Finish(id, "capacitor-curve");
            }
        }
    }

    internal static DerivedComparison CompareCurve(JsonNode sample, CapacitorDiscreteCurveResponse actual)
    {
        var comparison = new DerivedComparison();
        var curve = actual.Curve;
        var supported = (bool)sample["supported"]!;
        comparison.Require(supported == actual.Summary.Complete, "Curve model availability mismatch");
        if (!supported)
        {
            comparison.Require(curve.Status == "unavailable" && curve.Samples is null
                && curve.CoveredThroughSeconds is null && curve.UnavailableReasons.Count > 0,
                "Unsupported model must not fabricate a curve");
            comparison.ReferenceGaps++;
            return comparison;
        }
        if ((string?)sample["id"] == "repair-overload")
        {
            // #895 option B: retained native3824 timeline is not the engine3825 timeline.
            comparison.ReferenceGaps++;
            comparison.Require(actual.Summary.Sources.Single().RawCycleMilliseconds == 3825
                && actual.Summary.Outcome.DepletionTimeSeconds == 76.5, "Preserve exact engine boundary");
            return comparison;
        }
        var points = curve.Samples;
        comparison.Require(points is { Count: > 0 } && curve.Status == (curve.Truncated ? "partial" : "available"),
            "Expected an observed curve or explicit bounded prefix");
        if (points is not { Count: > 0 }) return comparison;
        comparison.Require(points[0].Phase == "initial" && points[0].TimeSeconds == 0,
            "Expected actual initial state");
        comparison.Number("initial/amount", (double)sample["capacityGj"]!, points[0].AmountGj);
        comparison.Require(points.Count <= 4096 && (!curve.Truncated || points.Count == 4096)
            && points[^1].TimeSeconds == curve.CoveredThroughSeconds,
            "Prefix coverage mismatch");
        var failedTime = sample["native"]?["depletionTimeSeconds"]?.GetValue<double>();
        foreach (var native in sample["nativePostPaymentSamples"]!.AsArray())
        {
            var time = (double)native!["timeSeconds"]!;
            // A bounded prefix can end between two phases at the same timestamp. A later native
            // failed debit is outside that prefix too; it is not a missing engine observation.
            if (curve.Truncated && curve.CoveredThroughSeconds is { } covered && time >= covered)
            {
                comparison.ReferenceGaps++;
                continue;
            }
            if (failedTime == time)
            {
                // Pyfa saved_changes clamps a negative debit to zero; that is not a paid state.
                comparison.ReferenceGaps++;
                comparison.Require(points.Any(p => p.TimeSeconds == time && p.Phase == "unaffordablePayment"),
                    "Failed payment must retain pre-debit state");
                continue;
            }
            // Native saved_changes collapses same-time writes; compare the final observed paid state.
            var observed = points.LastOrDefault(p => p.TimeSeconds == time && p.Phase == "afterPayment");
            comparison.Number($"sample/{time:R}/time", time, observed?.TimeSeconds, exact: true);
            comparison.Number($"sample/{time:R}/amount", (double)native["amountGj"]!, observed?.AmountGj);
        }
        return comparison;
    }
}
