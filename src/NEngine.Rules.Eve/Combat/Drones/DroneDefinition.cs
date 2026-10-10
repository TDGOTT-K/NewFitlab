namespace NEngine.Rules.Eve.Combat.Drones;

/// <summary>
/// Identity and recall command for the bounded conventional combat-drone slice.
/// Bandwidth is checked against the fit. Motion capabilities are retained capture evidence, not overrides;
/// admission obtains them from the compiled fit. DockRange (m) and DockSpeed (relative m/s) are likewise
/// non-authoritative wire evidence; admission uses the captured fixed DroneLifecyclePolicy instead.
/// </summary>
public sealed record CombatDroneInput(string Owner, string Target, long RecallAtUs, double BandwidthMegabits,
    double MaxSpeed, double CruiseSpeed, double Mass, double Inertia, double ChaseDistance, double FlyRange,
    double DockRange, double DockSpeed, string FitPath = "drone:0");

/// <summary>Admitted fitted capabilities and fixed lifecycle policy; runtime never reads wire overrides.</summary>
public sealed record DroneRuntimeParameters(long RecallAtUs, double MaxSpeed, double CruiseSpeed, double Mass,
    double Inertia, double ChaseDistance, double FlyRange, double DockRange, double DockSpeed, string FitPath);

/// <summary>
/// Fixed thresholds from combat-drone-lifecycle's frozen scripted-two-speed-live-carrier-v2 experiment.
/// Neither threshold is a Dogma slot or a universal server rule. Decision and source evidence: issue #254.
/// </summary>
internal static class DroneLifecyclePolicy
{
    public const double DockRange = 100;
    public const double DockSpeed = 100;
}

public sealed record DroneDefinition(string Id, int Owner, int Target, int Weapon,
    DroneRuntimeParameters Parameters);

public enum DroneStatus : byte { InBay, Deployed, Returning }
