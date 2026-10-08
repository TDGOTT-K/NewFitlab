using System;
using System.Collections.Generic;

namespace NEngine.Dogma.Fit;

/// <summary>Input-order identity admission for structured drone groups.</summary>
internal sealed class FitDroneAdmission
{
    private readonly Dictionary<int, int> occupants = new();

    /// <summary>
    /// A group index names one output path, independently of its type, count or launch state.
    /// Position and count/active errors are independent and never reserve an identity.
    /// The first otherwise-admitted group owns the index, including stowed and zero-count groups.
    /// Category classification and final launch capacity remain downstream of this decision;
    /// fighters retain their existing classification and do not enter ordinary drone damage.
    /// </summary>
    public bool Admit(FitInput fit, int input, List<FitIssue> issues)
    {
        var drone = fit.Drones[input];
        // Retain count diagnostics even when the raw group position is rejected.
        var position = FitPositions.Drone(fit, input, issues);
        var counts = ValidCounts(drone, issues);
        if (!position || !counts) return false;

        if (occupants.TryGetValue(drone.Index, out var first))
        {
            // Ordinals distinguish even identical types claiming the same original output path.
            issues.Add(new(IssueSeverity.Error, "DRONE_GROUP_INDEX_OCCUPIED", Path(drone),
                Identity(input, drone) + ": group index already occupied by "
                    + Identity(first, fit.Drones[first])));
            return false;
        }

        // Reserve only after existing admission succeeds. No rejected group can allocate an instance
        // or contribute modifier sources, launch requests, bandwidth or damage.
        occupants.Add(drone.Index, input);
        return true;
    }

    private static bool ValidCounts(FitDrone drone, List<FitIssue> issues)
    {
        if (drone.Count < 0 || drone.Active < 0 || drone.Active > drone.Count)
        {
            issues.Add(new(IssueSeverity.Error, "DRONE_ACTIVE_COUNT", Path(drone),
                $"requested {drone.Active} active of {drone.Count} drones"));
            return false;
        }
        return true;
    }

    private static string Path(FitDrone drone) => $"drone:{drone.Index}";

    // Keep the existing FitIssue shape while identifying both winner and rejected input.
    private static string Identity(int input, FitDrone drone)
        => FormattableString.Invariant($"input {input}, drone {drone.TypeId}");
}
