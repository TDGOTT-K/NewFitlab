using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Host.Fitting;

namespace NEngine.Check;

internal static partial class DerivedCases
{
    private static IEnumerable<DerivedVerdict> Capacitor(string root, string? only, StaticData data,
        FittingRpcServer server)
    {
        foreach (var file in new[] { "pyfa.json", "pyfa-shield.json" })
        {
            var capture = Capture(root, "capacitor-discrete-v1/" + file,
                "unchanged-pyfa-native-discrete-capacitor", data);
            if ((int?)capture["horizonMilliseconds"] != 21600000 || (bool?)capture["factorReload"] != false)
                throw new InvalidDataException("Unexpected discrete reference model: " + file);
            foreach (var sample in capture["samples"]!.AsArray())
            {
                var name = sample!["id"]!.GetValue<string>();
                var fit = sample["request"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!;
                var averageId = "derived/capacitor-average/" + name;
                if (only is null || only == averageId)
                {
                    var average = Call(server, "fit.capacitorAverage",
                        new CapacitorAverageRequest(CapacitorAverage.Version, fit))
                        .Deserialize<CapacitorAverageResponse>(FitEvalContract.Json)!;
                    var comparison = new DerivedComparison { ReferenceGaps = 1 };
                    // Capacity/recharge have genuine retained fitted references. Average roots do not.
                    if (name is "nos" or "injector")
                        comparison.Require(!average.Complete, "Receipt requires a different average model");
                    else
                    {
                        comparison.Require(average.Complete, "Expected available average hull parameters");
                        comparison.Number("capacity", (double)sample["capacityGj"]!, average.CapacityGj);
                        comparison.Number("recharge", (double)sample["rechargeMilliseconds"]! / 1000,
                            average.RechargeSeconds);
                    }
                    yield return comparison.Finish(averageId, "capacitor-average");
                }
                var id = "derived/capacitor-discrete/" + name;
                if (only is not null && only != id) continue;
                var actual = Call(server, "fit.capacitorDiscrete",
                    new CapacitorDiscreteRequest(CapacitorDiscrete.Version, fit))
                    .Deserialize<CapacitorDiscreteResponse>(FitEvalContract.Json)!;
                yield return CompareDiscrete(sample, actual).Finish(id, "capacitor-discrete");
            }
        }
    }

    internal static DerivedComparison CompareDiscrete(JsonNode sample, CapacitorDiscreteResponse actual)
    {
        var comparison = new DerivedComparison();
        var supported = (bool)sample["supported"]!;
        comparison.Require(supported == actual.Complete, "Discrete availability mismatch");
        comparison.Number("capacity", (double)sample["capacityGj"]!, actual.CapacityGj);
        comparison.Number("recharge", (double)sample["rechargeMilliseconds"]! / 1000, actual.RechargeSeconds);
        if (!supported)
        {
            comparison.Require(sample["native"] is null && actual.Outcome.ModelStable is null
                && actual.Outcome.ModelStablePercent is null && actual.Outcome.DepletionTimeSeconds is null
                && actual.Outcome.FirstUnaffordablePulseSeconds is null && actual.UnavailableReasons.Count > 0,
                "Excluded discrete profile must not invent model conclusions");
            comparison.ReferenceGaps++;
            return comparison;
        }
        var native = sample["native"]!;
        comparison.Require((bool?)native["modelStable"] == actual.Outcome.ModelStable, "Model stability mismatch");
        comparison.Require((string?)native["termination"] == actual.Outcome.Termination, "Termination mismatch");
        comparison.Number("pulses", (int)native["processedGroupPulses"]!,
            actual.Outcome.ProcessedGroupPulses, exact: true);
        comparison.Number("stablePercent", native["modelStablePercent"]?.GetValue<double>(),
            actual.Outcome.ModelStablePercent);
        var boundary = (string?)sample["id"] == "repair-overload";
        if (boundary)
        {
            // #895 option B: native3824/76.48 is a retained reference gap, NOT a new rounding rule.
            // The existing regression still requires the engine3825/76.5 schedule exactly.
            comparison.ReferenceGaps += 3;
        }
        else
        {
            comparison.Number("depletion", native["depletionTimeSeconds"]?.GetValue<double>(),
                actual.Outcome.DepletionTimeSeconds, exact: true);
            comparison.Number("firstUnaffordablePulse", native["depletionTimeSeconds"]?.GetValue<double>(),
                actual.Outcome.FirstUnaffordablePulseSeconds, exact: true);
            comparison.Number("simulatedSeconds", (double)native["simulatedSeconds"]!,
                actual.Outcome.SimulatedSeconds, exact: true);
        }
        comparison.Number("lowWatermark", (double)native["lowWatermarkGj"]!, actual.Outcome.LowWatermarkGj);
        comparison.Number("highWatermark", (double)native["highWatermarkGj"]!, actual.Outcome.HighWatermarkGj);
        // Captures include inactive fitted modules; only active, positive own loads enter the schedule.
        var activePaths = sample["request"]!["modules"]!.AsArray()
            .Where(m => (string?)m!["state"] is "active" or "overload")
            .Select(m => (string)m!["rack"]! + ":" + (int)m["index"]!).ToHashSet(StringComparer.Ordinal);
        var expectedSources = sample["modules"]!.AsArray().Count(m => activePaths.Contains((string)m!["path"]!)
            && (double)m["finalCapacitorNeed"]! > 0);
        comparison.Require(actual.Sources.Count == expectedSources, "Scheduled source count mismatch");
        foreach (var source in actual.Sources)
        {
            comparison.Require(activePaths.Contains(source.Path), "Inactive module must not be scheduled");
            var module = sample["modules"]!.AsArray().Single(m => (string?)m!["path"] == source.Path)!;
            comparison.Number(source.Path + "/cost", (double)module["finalCapacitorNeed"]!,
                source.CostGjPerActivation);
            comparison.Number(source.Path + "/rawCycle", (double)module["rawCycleMilliseconds"]!,
                source.RawCycleMilliseconds);
            if (!boundary)
                comparison.Require(native["scheduledGroups"]!.AsArray().Any(group =>
                    (double)group![0]! == source.GroupPeriodMilliseconds
                    && (double)group[1]! == source.CostGjPerActivation), "Native schedule group mismatch");
        }
        return comparison;
    }
}
