using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Rules.Eve.Combat.Drones;

/// <summary>
/// Identity and recall command for the bounded conventional combat-drone slice.
/// Bandwidth is checked against the fit. Motion capabilities are retained capture evidence, not overrides;
/// admission obtains them from the compiled fit. DockRange (m) and DockSpeed (relative m/s) are likewise
/// non-authoritative wire evidence; admission uses the captured fixed DroneLifecyclePolicy instead.
/// </summary>
public sealed record CombatDroneInput(string Owner, string? Target = null, long RecallAtUs = long.MaxValue,
    double BandwidthMegabits = 0, double MaxSpeed = 0, double CruiseSpeed = 0, double Mass = 0,
    double Inertia = 0, double ChaseDistance = 0, double FlyRange = 0,
    double DockRange = 0, double DockSpeed = 0, string FitPath = "drone:0", string? InitialStatus = null);

/// <summary>Admitted fitted capabilities and fixed lifecycle policy; runtime never reads wire overrides.</summary>
public sealed record DroneRuntimeParameters(long RecallAtUs, double MaxSpeed, double CruiseSpeed, double Mass,
    double Inertia, double ChaseDistance, double FlyRange, double DockRange, double DockSpeed, string FitPath,
    bool RuntimeOrders = false, DroneStatus InitialStatus = DroneStatus.Deployed, double Bandwidth = 0,
    double BandwidthLimit = 0, int ActiveLimit = 0, double ControlRange = 0, double Volume = 0);

/// <summary>
/// Fixed thresholds from combat-drone-lifecycle's frozen scripted-two-speed-live-carrier-v2 experiment.
/// These values are not Dogma slots or universal server rules. Decision and source evidence: issue #254.
/// Runtime acquisition uses the same explicit experiment captured for #633, not drone SDE attribute 76.
/// </summary>
internal static class DroneLifecyclePolicy
{
    public const double DockRange = 100;
    public const double DockSpeed = 100;
    public const double AcquisitionRange = 60_000;
    public const long LockDurationUs = 1_000_000;
}

public sealed record DroneDefinition(string Id, int Owner, int Target, int Weapon,
    DroneRuntimeParameters Parameters)
{
    internal LiveSourceSlots? Carrier { get; init; }
}

public enum DroneStatus : byte { InBay, Deployed, Returning, Destroyed, Abandoned }

// 7 is the existing acquisition callback, not an order wire value.
public enum DroneOrder : byte { Launch = 4, Engage, ReturnToBay, ReturnAndOrbit = 8 }
public sealed record CombatDroneCommand(string Id, long TimeUs, string Ship, string Group, string Kind,
    string? Target = null);
public sealed record CombatDroneGroup(string Ship, string Path, string[] Members);
