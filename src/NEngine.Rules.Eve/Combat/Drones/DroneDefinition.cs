namespace NEngine.Rules.Eve.Combat.Drones;

/// <summary>Bounded conventional combat drone; final fitted parameters and explicit legacy docking policy.</summary>
public sealed record CombatDroneInput(string Owner, string Target, long RecallAtUs, double BandwidthMegabits,
    double MaxSpeed, double CruiseSpeed, double Mass, double Inertia, double ChaseDistance, double FlyRange,
    double DockRange, double DockSpeed, string FitPath = "drone:0");

public sealed record DroneRuntimeParameters(long RecallAtUs, double MaxSpeed, double CruiseSpeed, double Mass,
    double Inertia, double ChaseDistance, double FlyRange, string FitPath);

public sealed record DroneDefinition(string Id, int Owner, int Target, int Weapon,
    DroneRuntimeParameters Parameters);

public enum DroneStatus : byte { InBay, Deployed, Returning }
