using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Ecm;
using NEngine.Rules.Eve.Combat.Damp;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat.Admission;

/// <summary>
/// External combat input with string identities, as produced by the static fitting pipeline (or, until
/// T112-T115 finish, derived from the frozen assembler). Admission validates it once and numbers entities.
/// </summary>
public sealed record CombatScenario(ulong Seed, IReadOnlyList<CombatShipInput> Ships,
    IReadOnlyList<CombatTargetCommand>? Commands = null, long? DampStopAtUs = null,
    IReadOnlyList<CombatReloadCommand>? ReloadCommands = null, StationInput? Station = null,
    IReadOnlyList<CombatDroneCommand>? DroneCommands = null,
    IReadOnlyList<CombatDroneGroup>? DroneGroups = null);

public enum ReloadCommandKind : byte { Reload, Activate }
public sealed record CombatReloadCommand(long TimeUs, string Ship, string Module, ReloadCommandKind Kind,
    string? Target = null);

/// <summary>Explicit scenario ActivateAbility intent, with time and stable external identities.</summary>
public sealed record CombatTargetCommand(long TimeUs, string Ship, string Module, string Target);

public sealed record CombatShipInput(
    string Id, string Team, Vec3 Position, Vec3 Velocity,
    double SignatureRadius, double LockRange, double DamageTakenMultiplier,
    double CapacitorCapacity, double CapacitorRechargeSeconds, double Capacitor,
    double ShieldRechargeSeconds, CombatLayerInput Shield, CombatLayerInput Armor, CombatLayerInput Hull,
    IReadOnlyList<string> LockedTargets, IReadOnlyList<CombatModuleInput> Modules,
    CombatMotionInput? Motion = null, CompiledFit? DroneFit = null, CombatDroneInput? Drone = null,
    CompiledFit? NeutralizerFit = null, CompiledFit? NosFit = null, CompiledFit? InjectionFit = null,
    CompiledFit? EcmFit = null, CompiledFit? DampFit = null, CompiledFit? DisruptionFit = null,
    CompiledFit? WarpFit = null, CompiledFit? WebFit = null, CompiledFit? PainterFit = null,
    CompiledFit? RepairFit = null, CompiledFit? RemoteCapacitorFit = null, CompiledFit? ReloadFit = null,
    StationFitInput? StationFit = null, CompiledFit? SessionFit = null,
    IReadOnlyDictionary<string, double>? InitialModuleHitpoints = null,
    IReadOnlyDictionary<string, string>? ThermalIdentities = null);

/// <summary>Compiled fitting and desired velocity as a fraction of settled maximum speed.
/// A zero vector brakes; a unit vector requests full speed in that direction.</summary>
public sealed record CombatMotionInput(CompiledFit Fit, Vec3 Thrust);

public sealed record CombatLayerInput(double Capacity, double Hitpoints, DamageVector Resonances);

/// <summary>
/// Profile contains relative damage weights; Admission normalizes them once using frozen arithmetic.
/// Kind-specific fields are ignored for other kinds; Admission rejects contradictory values.
/// </summary>
public sealed record CombatModuleInput(
    string Id, ModuleKind Kind, bool Active, string? Target,
    double Damage, long CycleUs, double Range, double CapacitorCost, DamageVector Profile,
    double Tracking = 0, double SignatureResolution = 0, double Falloff = 0,
    int Ammo = 0, int AmmoPerActivation = 0, int ReloadCapacity = 0, long ReloadDurationUs = 0,
    bool AutomaticReload = false, int ReloadReserve = 0,
    RepairLayer RepairLayer = RepairLayer.Armor, double RepairAmount = 0, bool RepairAtEnd = false,
    MissileParameters? Missile = null, string? FitPath = null, NeutralizerParameters? Neutralizer = null,
    NosParameters? Nos = null, InjectionParameters? Injection = null,
    EcmParameters? Ecm = null, DampParameters? Damp = null, DisruptionParameters? Disruption = null,
    TurretAttributeSlots? TurretSlots = null, long? StopAtUs = null, WarpParameters? Warp = null,
    double? WebPercent = null, double? PainterPercent = null, int RepairAmountSlot = -1,
    RemoteCapacitorSlots? RemoteCapacitor = null, int ReloadChargeTypeId = 0)
{
    internal MicroJumpParameters? MicroJump { get; init; }
}

public enum CombatAdmissionError : byte
{
    None,
    Identity,
    UnsupportedMotion,
    Value,
    Target,
    Ammunition,
    Capacity,
}

public sealed record CombatAdmissionResult(CombatSession? Value, CombatAdmissionError Error, string Location)
{
    public bool Accepted => Error == CombatAdmissionError.None;
}
