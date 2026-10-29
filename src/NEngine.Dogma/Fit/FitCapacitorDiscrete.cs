using System;
using System.Collections.Generic;
using System.Linq;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public enum DiscreteCapacitorUnavailable : byte
{
    UnsupportedHull, InvalidHullParameters, IncompleteOwnUsage, UnsupportedActiveFamily,
    SelectedCharge, MissingReferenceTimingMetadata, UnsupportedRepeatReloadOrFuel,
    ReferenceCycleMismatch, ZeroScheduledPeriod, IncompleteSimulation
}

public sealed record FitDiscreteCapacitorIssue(string? Path, DiscreteCapacitorUnavailable Reason);
public sealed record FitDiscreteCapacitorSource(string Path, int TypeId, ModuleState State,
    FitCapacitorSource Source, double CostGjPerActivation, double RawCycleMilliseconds,
    double GroupPeriodMilliseconds, int IdenticalModules);
public sealed record FitDiscreteCapacitorResult(double? CapacityGj, double? RechargeSeconds,
    DiscreteCapacitorOutcome Outcome, IReadOnlyList<FitDiscreteCapacitorSource> Sources,
    IReadOnlyList<FitDiscreteCapacitorIssue> UnavailableReasons)
{
    public bool Complete => UnavailableReasons.Count == 0 && Outcome.ModelStable is not null;
}

/// <summary>Admit constant final uncharged own loads into the pinned six-hour discrete profile.</summary>
public static class FitCapacitorDiscrete
{
    public const int HorizonSeconds = DiscreteCapacitorModel.HorizonMilliseconds / 1000;
    public const int MaximumGroupPulses = DiscreteCapacitorModel.MaxGroupPulses;
    public const int MaximumCurveSamples = DiscreteCapacitorTrace.MaximumSamples;

    public static FitDiscreteCapacitorResult Compute(CompiledFit compiled, FitResult result)
        => Compute(compiled, result, null);

    public static FitDiscreteCapacitorCurveResult ComputeCurve(CompiledFit compiled, FitResult result)
    {
        var trace = new DiscreteCapacitorTrace();
        var summary = Compute(compiled, result, trace);
        return new(summary, trace.Samples, trace.Truncated);
    }

    private static FitDiscreteCapacitorResult Compute(CompiledFit compiled, FitResult result,
        DiscreteCapacitorTrace? trace)
    {
        var issues = new List<FitDiscreteCapacitorIssue>();
        var sources = new List<FitDiscreteCapacitorSource>();
        var data = compiled.Data;
        double? capacity = null, recharge = null;
        double rechargeMilliseconds = 0;
        if (compiled.Items[FitItems.Hull].CategoryId != 6)
            issues.Add(new("ship", DiscreteCapacitorUnavailable.UnsupportedHull));
        var ship = result.Items["ship"];
        if (data.TryGetAttribute(482, out var c) && c.UnitId == 114
            && data.TryGetAttribute(55, out var t) && t.UnitId == 101
            && ship.TryGetValue(482, out var cap) && double.IsFinite(cap) && cap > 0
            && ship.TryGetValue(55, out var milliseconds) && double.IsFinite(milliseconds)
            && milliseconds / 5 > 0 && milliseconds / 1000 > 0)
        {
            capacity = cap;
            recharge = milliseconds / 1000;
            rechargeMilliseconds = milliseconds;
        }
        else issues.Add(new("ship", DiscreteCapacitorUnavailable.InvalidHullParameters));
        var usage = FitCapacitorUsage.Compute(compiled, result);
        if (!usage.Complete) issues.Add(new(null, DiscreteCapacitorUnavailable.IncompleteOwnUsage));
        foreach (var row in usage.Modules)
        {
            if (row.Status == CapacitorUsageStatus.Inactive) continue;
            if (row.Status != CapacitorUsageStatus.Available
                || row.Source is not { EffectId: 4 or 27 or 6731 } source)
            {
                issues.Add(new(row.Path, DiscreteCapacitorUnavailable.UnsupportedActiveFamily));
                continue;
            }
            // These named groups exclude ancillary, remote, receipt and charge-dependent families.
            var item = compiled.Items.Single(item => item.Path == row.Path);
            if (item.GroupId != (source.EffectId switch { 4 => 40, 27 => 62, _ => 46 }))
            {
                issues.Add(new(row.Path, DiscreteCapacitorUnavailable.UnsupportedActiveFamily));
                continue;
            }
            if (item.Other >= 0) { issues.Add(new(row.Path, DiscreteCapacitorUnavailable.SelectedCharge)); continue; }
            var timing = ReferenceTiming(data, result.Items[row.Path], out var raw);
            if (timing is { } reason) { issues.Add(new(row.Path, reason)); continue; }
            var finalMilliseconds = result.Items[row.Path][source.DurationAttributeId!.Value];
            if (source.DischargeAttributeId != 6 || raw != finalMilliseconds)
            {
                issues.Add(new(row.Path, DiscreteCapacitorUnavailable.ReferenceCycleMismatch));
                continue;
            }
            if (row.CostGjPerActivation == 0) continue; // __generateDrain excludes zero-cost modules.
            sources.Add(new(row.Path, row.TypeId, row.State, source, row.CostGjPerActivation!.Value, raw, 0, 0));
        }
        var groups = Group(sources, issues);
        var outcome = issues.Count == 0
            ? DiscreteCapacitorModel.Run(capacity!.Value, rechargeMilliseconds, groups, trace: trace)
            : DiscreteCapacitorModel.Unknown(DiscreteCapacitorTermination.Unavailable);
        if (outcome.ModelStable is null && issues.Count == 0)
            issues.Add(new(null, DiscreteCapacitorUnavailable.IncompleteSimulation));
        return new(capacity, recharge, outcome, sources, issues);
    }

    private static DiscreteCapacitorUnavailable? ReferenceTiming(StaticData data,
        IReadOnlyDictionary<int, double> values, out double raw)
    {
        raw = 0;
        var flags = 0;
        foreach (var attribute in data.Attributes)
        {
            var name = data.Name(attribute);
            var duration = name is "speed" or "duration" or "durationHighisGood"
                or "durationSensorDampeningBurstProjector" or "durationTargetIlluminationBurstProjector"
                or "durationECMJammerBurstProjector" or "durationWeaponDisruptionBurstProjector";
            var flag = name is "moduleReactivationDelay" or "reloadTime" or "disallowRepeatingActivation"
                or "consumptionType" or "consumptionQuantity";
            if (!duration && !flag) continue;
            // Pyfa reloadTime is zero without a module declaration; SDE's global 10000ms is not a reload.
            var fallback = name == "reloadTime" ? 0 : attribute.DefaultValue;
            var value = values.TryGetValue(attribute.AttributeId, out var final) ? final : fallback;
            if (!double.IsFinite(value)) return DiscreteCapacitorUnavailable.MissingReferenceTimingMetadata;
            if (flag)
            {
                flags++;
                if (value != 0) return DiscreteCapacitorUnavailable.UnsupportedRepeatReloadOrFuel;
            }
            if (duration && value > raw) raw = value;
        }
        return flags == 5 ? null : DiscreteCapacitorUnavailable.MissingReferenceTimingMetadata;
    }

    private static List<DiscreteCapacitorGroup> Group(List<FitDiscreteCapacitorSource> sources,
        List<FitDiscreteCapacitorIssue> issues)
    {
        var groups = new List<DiscreteCapacitorGroup>();
        for (var i = 0; i < sources.Count; i++)
        {
            if (sources[i].IdenticalModules != 0) continue;
            var duration = Math.Truncate(sources[i].RawCycleMilliseconds);
            var members = new List<int>();
            for (var j = i; j < sources.Count; j++)
                if (Math.Truncate(sources[j].RawCycleMilliseconds) == duration
                    && sources[j].CostGjPerActivation == sources[i].CostGjPerActivation) members.Add(j);
            var period = Math.Truncate(duration / members.Count);
            if (period <= 0) issues.Add(new(sources[i].Path, DiscreteCapacitorUnavailable.ZeroScheduledPeriod));
            foreach (var member in members)
                sources[member] = sources[member] with
                { GroupPeriodMilliseconds = period, IdenticalModules = members.Count };
            if (period > 0) groups.Add(new(period, sources[i].CostGjPerActivation));
        }
        return groups;
    }
}
