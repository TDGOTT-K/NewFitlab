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
        foreach (var drone in fit.Drones)
        {
            var path = $"drone:{drone.Index}";
            // Invalid counts are rejected at admission; fighters have separate launch and damage mechanics.
            if (drone.Active == 0 || !items.TryGetValue(path, out var attributes)
                || fit.Data.Type(drone.TypeId).CategoryId != 18) continue;
            var cost = attributes[BandwidthUsed];
            requestedCount += drone.Active;
            requestedBandwidth += drone.Active * cost;
            var count = Math.Min(drone.Active, remainingCount);
            if (cost > 0) count = Math.Min(count, Math.Floor(remainingBandwidth / cost));
            remainingCount -= count;
            remainingBandwidth -= count * cost;
            // Utility drones consume launch capacity but do not deal damage.
            if (count == 0 || fit.Data.Type(drone.TypeId).GroupId != 100) continue;
            var damage = count * attributes[64] * (attributes.GetValueOrDefault(114)
                + attributes.GetValueOrDefault(116) + attributes.GetValueOrDefault(117)
                + attributes.GetValueOrDefault(118));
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
