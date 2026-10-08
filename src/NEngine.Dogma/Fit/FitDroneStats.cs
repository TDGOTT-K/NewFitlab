using System;
using System.Collections.Generic;

namespace NEngine.Dogma.Fit;

internal static class FitDroneStats
{
    public static void Output(CompiledFit fit, IReadOnlyDictionary<string, Dictionary<int, double>> items,
        List<FitIssue> issues, out double dps, out double volley)
    {
        const int MaxActive = 352, Bandwidth = 1271, BandwidthUsed = 1272;
        var maxActive = items["char"][MaxActive];
        var bandwidth = items["ship"].GetValueOrDefault(Bandwidth);
        var remainingCount = maxActive;
        var remainingBandwidth = bandwidth;
        double requestedCount = 0, requestedBandwidth = 0;
        dps = 0;
        volley = 0;
        foreach (var drone in fit.Items)
        {
            // Only admitted Drone-category items use this launch capacity; fighters have separate mechanics.
            if (drone.OutputKind != WeaponOutputKind.Drone || drone.ActiveDrones == 0) continue;
            var attributes = items[drone.Path!];
            var cost = attributes[BandwidthUsed];
            requestedCount += drone.ActiveDrones;
            requestedBandwidth += drone.ActiveDrones * cost;
            var count = Math.Min(drone.ActiveDrones, remainingCount);
            if (cost > 0) count = Math.Min(count, Math.Floor(remainingBandwidth / cost));
            remainingCount -= count;
            remainingBandwidth -= count * cost;
            // Utility drones consume launch capacity but do not deal damage.
            if (count == 0) continue;
            var damage = count * attributes.GetValueOrDefault(64) * (attributes.GetValueOrDefault(114)
                + attributes.GetValueOrDefault(116) + attributes.GetValueOrDefault(117)
                + attributes.GetValueOrDefault(118));
            if (damage == 0) continue;
            volley += damage;
            dps += damage / (attributes[51] / 1000);
        }
        if (requestedCount > maxActive)
            issues.Add(new(IssueSeverity.Warning, "DRONE_ACTIVE_LIMIT", "char",
                FormattableString.Invariant($"requested {requestedCount} active drones, limit {maxActive}")));
        if (requestedBandwidth > bandwidth)
            issues.Add(new(IssueSeverity.Warning, "DRONE_BANDWIDTH_OVERLOAD", "ship",
                FormattableString.Invariant($"requested bandwidth {requestedBandwidth}, limit {bandwidth}")));
    }
}
