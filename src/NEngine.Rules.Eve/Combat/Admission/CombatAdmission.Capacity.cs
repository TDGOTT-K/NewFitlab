namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    /// <summary>
    /// Host resource envelope for non-drone replay inputs, shared by scripts, input and manual sources.
    /// Measured after expansion: targeted weapons use two seeds, other admitted commands use one.
    /// Drone groups retain their separate command/member budget. This is not a game frequency rule.
    /// </summary>
    public const int ReplayCommandSeedLimit = 128;

    /// <summary>Bound delayed completions retained across any number of command ticks.</summary>
    public const int ScenarioDisplacementLimit = 128;

    public const int ScenarioDelayedPulseLimit = 2;

    private static int ReplayCapacity(CombatDefinition combat, ref int events)
    {
        var droneCommandEvents = 0;
        var groups = new Dictionary<(int Owner, string Path), int>();
        foreach (var member in combat.Drones)
        {
            var group = (member.Owner, member.Parameters.FitPath);
            groups[group] = groups.GetValueOrDefault(group) + 1;
            droneCommandEvents = Math.Max(droneCommandEvents, groups[group] * DroneCommandLimit);
        }
        // Drone seeds may create guidance, lock and attack clocks. Preserve their existing reserve,
        // including previous-tick guidance and one-second acquisition deadlines.
        events += 6 * droneCommandEvents;
        for (var s = 0; s < combat.Ships.Length; s++)
            events += Math.Min(combat.Ships.Length - 1, checked((int)combat.Ships[s].Fitted!.LockStorageCapacity));

        // Partition enqueues the entire next-tick batch while earlier cycles and timers remain live.
        // Reserve the external seeds plus one forwarded activation/start per seed. Persistent cycle,
        // expiry/reload/completion, projectile, ship-navigation/service and lock-slot clocks already
        // have the per-module/projectile/ship/slot reserves above and in Compile. Timer cancellation
        // removes queue entries immediately; switching intents does not accumulate tombstones.
        events += 2 * ReplayCommandSeedLimit;
        // Include command handling, deferred sends and settlement in the existing per-work allowance,
        // even when all seeds share one time/phase. Never borrow from the ongoing simulation budget.
        return droneCommandEvents + ReplayCommandSeedLimit;
    }
}
