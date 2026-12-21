using NEngine.Rules.Eve.Combat;

namespace NEngine.Admission.Combat;

/// <summary>
/// External combat input with string identities, as produced by the static fitting pipeline (or, until
/// T112-T115 finish, derived from the frozen assembler). Nothing here is trusted: Admission reads every field
/// once through <see cref="AdmissionReader"/>, normalizes what the frozen engine normalizes, and numbers entities.
/// </summary>
public sealed record CombatScenario(ulong Seed, IReadOnlyList<CombatShipInput> Ships);

public sealed record CombatShipInput(
    string Id, string Team, Vec3 Position, Vec3 Velocity,
    double SignatureRadius, double LockRange, double DamageTakenMultiplier,
    double CapacitorCapacity, double CapacitorRechargeSeconds, double Capacitor,
    double ShieldRechargeSeconds, CombatLayerInput Shield, CombatLayerInput Armor, CombatLayerInput Hull,
    IReadOnlyList<string> LockedTargets, IReadOnlyList<CombatModuleInput> Modules);

public sealed record CombatLayerInput(double Capacity, double Hitpoints, DamageVector Resonances);

/// <summary>
/// One fitted module. Fields belonging to another kind must stay at their defaults; Admission rejects a module
/// that carries values its kind would ignore. <see cref="Profile"/> holds raw damage weights; Admission
/// normalizes them with the frozen rule, so callers never pre-normalize.
/// </summary>
public sealed record CombatModuleInput(
    string Id, ModuleKind Kind, bool Active, string? Target,
    double Damage, long CycleUs, double Range, double CapacitorCost, DamageVector Profile,
    double Tracking = 0, double SignatureResolution = 0, double Falloff = 0,
    int Ammo = 0, int AmmoPerActivation = 0, int ReloadCapacity = 0, long ReloadDurationUs = 0,
    bool AutomaticReload = false, int ReloadReserve = 0,
    RepairLayer? RepairLayer = null, double RepairAmount = 0, bool RepairAtEnd = false);

public enum CombatAdmissionError : byte
{
    None,
    Identity,
    /// <summary>A behavior this build has not migrated (motion, an unknown kind or layer).</summary>
    Unsupported,
    Value,
    Target,
    Ammunition,
    Capacity,
}

/// <summary>Location is the path of the first offending field, for example "ships[a].modules[g].cycleUs".</summary>
public sealed record CombatAdmissionResult(CombatSession? Value, CombatAdmissionError Error, string Location)
{
    public bool Accepted => Error == CombatAdmissionError.None;
}
