using System;
using System.Collections.Generic;

namespace NEngine.Dogma.Fit;

public enum CapacitorAverageUnavailable : byte
{
    OwnUsageIncomplete, ReceiptModelRequired, MissingHullAttribute, UnsupportedHullUnits,
    InvalidHullValue, InvalidModelValue
}

public sealed record FitCapacitorAverageIssue(string? Path, CapacitorAverageUnavailable Reason);
public sealed record FitCapacitorAverageResult(bool Complete, double? CapacityGj, double? RechargeSeconds,
    double? PeakRechargeGjPerSecond, double? PeakSurplusGjPerSecond, bool? StableFromFullInAverageModel,
    double? StableFraction, double? UnstableFraction, IReadOnlyList<FitCapacitorAverageIssue> Unavailable);

/// <summary>Constant own-load equilibrium, not discrete affordability, depletion time or Pyfa capState.</summary>
public static class FitCapacitorAverage
{
    /// <summary>Consumes the same admitted compilation, final attributes and initial-cycle usage.</summary>
    public static FitCapacitorAverageResult Compute(CompiledFit compiled, FitResult result, FitCapacitorResult usage)
    {
        var unavailable = new List<FitCapacitorAverageIssue>();
        if (!usage.Complete) unavailable.Add(new(null, CapacitorAverageUnavailable.OwnUsageIncomplete));
        foreach (var module in usage.Modules)
            // Own-cost zero/excluded does not make an unmodelled receipt a zero net contribution.
            if (module.State >= ModuleState.Active && module.Source?.EffectId is 48 or 6197)
                unavailable.Add(new(module.Path, CapacitorAverageUnavailable.ReceiptModelRequired));
        if (!result.Items.TryGetValue("ship", out var ship)
            || !ship.TryGetValue(482, out var capacity) || !ship.TryGetValue(55, out var milliseconds))
        {
            unavailable.Add(new("ship", CapacitorAverageUnavailable.MissingHullAttribute));
            return Missing(unavailable);
        }
        if (!compiled.Data.TryGetAttribute(482, out var capacityDef) || capacityDef.UnitId != 114
            || !compiled.Data.TryGetAttribute(55, out var rechargeDef) || rechargeDef.UnitId != 101)
            unavailable.Add(new("ship", CapacitorAverageUnavailable.UnsupportedHullUnits));
        var seconds = milliseconds / 1000;
        if (!double.IsFinite(capacity) || capacity <= 0 || !double.IsFinite(seconds) || seconds <= 0)
            unavailable.Add(new("ship", CapacitorAverageUnavailable.InvalidHullValue));
        if (unavailable.Count != 0) return Missing(unavailable);
        var demand = usage.TotalOwnUsageGjPerSecond!.Value;
        var peak = 2.5 * capacity / seconds;
        if (!double.IsFinite(demand) || demand < 0 || !double.IsFinite(peak) || peak <= 0
            || !double.IsFinite(peak - demand))
        {
            unavailable.Add(new(null, CapacitorAverageUnavailable.InvalidModelValue));
            return Missing(unavailable);
        }
        return Solve(capacity, seconds, demand);
    }

    // Positive finite hull parameters and complete finite own demand are admitted above.
    // Frozen legacy53ac ShipMetrics.RechargeMath.Capacitor is the reference for this named model.
    internal static FitCapacitorAverageResult Solve(double capacity, double seconds, double demand)
    {
        var peak = 2.5 * capacity / seconds;
        var stable = demand <= peak;
        double? high = null, low = null;
        if (stable)
        {
            var root = Math.Sqrt(1 - demand / peak);
            var upper = (1 + root) / 2;
            var lower = (1 - root) / 2;
            high = upper * upper;
            low = lower * lower;
        }
        return new(true, capacity, seconds, peak, peak - demand, stable, high, low, []);
    }

    private static FitCapacitorAverageResult Missing(IReadOnlyList<FitCapacitorAverageIssue> unavailable)
        => new(false, null, null, null, null, null, null, null, unavailable);
}
