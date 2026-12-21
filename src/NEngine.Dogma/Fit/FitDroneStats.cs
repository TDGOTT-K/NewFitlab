using System;
using System.Collections.Generic;

namespace NEngine.Dogma.Fit;

internal static class FitDroneStats
{
    public static void Add(CompiledFit fit, IReadOnlyDictionary<string, Dictionary<int, double>> items,
        List<FitIssue> issues, Dictionary<string, double> stats)
    {
        const int MaxActive = 352, BandwidthUsed = 1272;
        var maxActive = items["char"][MaxActive];
        var bandwidth = stats["drone.bandwidth_total_mbit_s"];
        var capacity = new FitDroneCapacity(maxActive, bandwidth);
        double requestedCount = 0, requestedBandwidth = 0;
        double dps = 0, volley = 0;
        var hasDrones = false;
        foreach (var drone in fit.Items)
        {
            // Only admitted Drone-category items use this launch capacity; fighters have separate mechanics.
            if (drone.OutputKind != WeaponOutputKind.Drone) continue;
            hasDrones = true;
            if (drone.ActiveDrones == 0) continue;
            var attributes = items[drone.Path!];
            var cost = attributes[BandwidthUsed];
            requestedCount += drone.ActiveDrones;
            requestedBandwidth += drone.ActiveDrones * cost;
            var count = capacity.Take(drone.ActiveDrones, cost);
            // Utility drones consume launch capacity but do not deal damage.
            if (count == 0) continue;
            var damage = count * attributes.GetValueOrDefault(64) * (attributes.GetValueOrDefault(114)
                + attributes.GetValueOrDefault(116) + attributes.GetValueOrDefault(117)
                + attributes.GetValueOrDefault(118));
            if (damage == 0) continue;
            volley += damage;
            dps += damage / (attributes[51] / 1000);
        }
        stats["dps.drone"] = dps;
        stats["volley.drone"] = volley;

        // A hull without bandwidth or fitted conventional drones has no launch budget to display.
        if (!hasDrones && bandwidth == 0) return;
        stats["drone.active_limit"] = maxActive;
        stats["drone.active_requested"] = requestedCount;
        stats["drone.bandwidth_requested_mbit_s"] = requestedBandwidth;
        // Partial groups can leave usable capacity for cheaper groups later in fitting order.
        stats["drone.active_remaining"] = capacity.RemainingCount;
        stats["drone.bandwidth_remaining_mbit_s"] = capacity.RemainingBandwidth;

        if (requestedCount > maxActive)
            issues.Add(new(IssueSeverity.Warning, "DRONE_ACTIVE_LIMIT", "char",
                FormattableString.Invariant($"requested {requestedCount} active drones, limit {maxActive}")));
        if (requestedBandwidth > bandwidth)
            issues.Add(new(IssueSeverity.Warning, "DRONE_BANDWIDTH_OVERLOAD", "ship",
                FormattableString.Invariant($"requested bandwidth {requestedBandwidth}, limit {bandwidth}")));
    }
}
