using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Ecm;
using NEngine.Rules.Eve.Combat.Damp;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat;

/// <summary>
/// Immutable admitted combat world. Hulls and independent combat entities have separate definitions, while
/// their physical body slots retain admission order for deterministic replay. Fitted modules follow body slots
/// in (body, module id) ordinal order; FittedModule.Ship remains the owning hull ordinal.
/// Shared by every module; never copied or mutated after admission. Only CombatAdmission constructs it.
/// </summary>
public sealed class CombatDefinition
{
    private readonly ShipDefinition[] ships;
    private readonly ShipDefinition[] bodies;
    private readonly int[] shipEntities;
    private readonly int[] droneEntities;
    private readonly int[] shipOrdinals;
    private readonly int[] droneOrdinals;
    private readonly FittedModule[] modules;
    private readonly DroneDefinition[] drones;
    private readonly DisplacementRequest[] displacements;
    private readonly DelayedRadialPulseRequest[] delayedPulses;

    internal CombatDefinition(ulong seed, ShipDefinition[] ships, ShipDefinition[] bodies, int[] shipEntities,
        int[] droneEntities, FittedModule[] modules, int missileCapacity, DroneDefinition[] drones,
        bool destructionLifecycle = false, bool reloadLifecycle = false, bool stationLifecycle = false,
        bool replayProjection = false, bool scriptControls = false, DisplacementRequest[]? displacements = null,
        int pulseHitCapacity = 0, DelayedRadialPulseRequest[]? delayedPulses = null)
    {
        Seed = seed;
        this.ships = ships;
        this.bodies = bodies;
        this.shipEntities = shipEntities;
        this.droneEntities = droneEntities;
        shipOrdinals = new int[bodies.Length];
        droneOrdinals = new int[bodies.Length];
        Array.Fill(shipOrdinals, -1);
        Array.Fill(droneOrdinals, -1);
        for (var i = 0; i < shipEntities.Length; i++) shipOrdinals[shipEntities[i]] = i;
        for (var i = 0; i < droneEntities.Length; i++) droneOrdinals[droneEntities[i]] = i;
        this.modules = modules;
        MissileCapacity = missileCapacity;
        this.drones = drones;
        this.displacements = displacements ?? [];
        PulseHitCapacity = pulseHitCapacity;
        this.delayedPulses = delayedPulses ?? [];
        DestructionLifecycle = destructionLifecycle;
        ReloadLifecycle = reloadLifecycle;
        StationLifecycle = stationLifecycle;
        ReplayProjection = replayProjection;
        ScriptControls = scriptControls;
        LiveControls = replayProjection;
    }

    public ulong Seed { get; }
    public ReadOnlySpan<ShipDefinition> Ships => ships;
    public ReadOnlySpan<FittedModule> Modules => modules;
    public int EntityCount => bodies.Length + Modules.Length;
    public int MissileCapacity { get; }
    public ReadOnlySpan<DroneDefinition> Drones => drones;
    public ReadOnlySpan<DisplacementRequest> Displacements => displacements;
    public ReadOnlySpan<DelayedRadialPulseRequest> DelayedPulses => delayedPulses;
    public bool HasDrones => Drones.Length != 0;
    public bool DestructionLifecycle { get; }
    public bool ReloadLifecycle { get; }
    public bool StationLifecycle { get; }
    public bool ReplayProjection { get; }
    public bool ScriptControls { get; }
    internal bool LiveControls { get; }
    internal int PulseHitCapacity { get; }
    public EntityId Ship(int ordinal) => new(shipEntities[ordinal], 0);
    public EntityId Drone(int ordinal) => new(droneEntities[ordinal], 0);
    public EntityId Module(int ordinal) => new(bodies.Length + ordinal, 0);
    public bool IsShip(EntityId entity) => entity.Index >= 0 && entity.Index < shipOrdinals.Length
        && shipOrdinals[entity.Index] >= 0;
    public bool IsDrone(EntityId entity) => entity.Index >= 0 && entity.Index < droneOrdinals.Length
        && droneOrdinals[entity.Index] >= 0;
    public int ShipOrdinal(EntityId entity) => shipOrdinals[entity.Index];
    public int DroneOrdinal(EntityId entity) => droneOrdinals[entity.Index];
    internal int BodyCount => bodies.Length;
    internal EntityId BodyEntity(int body) => new(body, 0);
    internal ShipDefinition Body(int entityIndex) => bodies[entityIndex];
    public ref readonly FittedModule ModuleOf(EntityId entity) => ref Modules[entity.Index - bodies.Length];

    /// <summary>External identity for outputs and projections (cold path).</summary>
    public string Name(EntityId entity) => entity == EntityId.None ? ""
        : IsShip(entity) ? Ships[ShipOrdinal(entity)].Id
        : IsDrone(entity) ? Drones[DroneOrdinal(entity)].Id : ModuleOf(entity).Id;
}

/// <summary>Initial and static per-body values, already compiled from the fitting by the static pipeline.</summary>
public sealed class ShipDefinition
{
    private readonly int[] lockedTargets;

    internal ShipDefinition(string id, string team, Vec3 position, Vec3 velocity,
        double signatureRadius, double lockRange, double damageTakenMultiplier,
        RechargeDefinition capacitor, double capacitorAmount, RechargeDefinition shieldRecharge,
        LayerDefinition shield, LayerDefinition armor, LayerDefinition hull, int[] lockedTargets,
        MotionDefinition? motion, double energyResistance = 1, EcmReceiverParameters? ecmReceiver = null,
        FittedDefinition? fitted = null, double dampMultiplier = 1, double fittedMaxSpeed = 0,
        StationDefinition? station = null)
    {
        Id = id;
        Team = team;
        Position = position;
        Velocity = velocity;
        SignatureRadius = signatureRadius;
        LockRange = lockRange;
        DamageTakenMultiplier = damageTakenMultiplier;
        Capacitor = capacitor;
        CapacitorAmount = capacitorAmount;
        ShieldRecharge = shieldRecharge;
        Shield = shield;
        Armor = armor;
        Hull = hull;
        this.lockedTargets = lockedTargets;
        Motion = motion;
        EnergyResistance = energyResistance;
        EcmReceiver = ecmReceiver;
        Fitted = fitted;
        DampMultiplier = dampMultiplier;
        FittedMaxSpeed = fittedMaxSpeed;
        Station = station;
    }

    public string Id { get; }
    public string Team { get; }
    public Vec3 Position { get; }
    public Vec3 Velocity { get; }
    public double SignatureRadius { get; }
    public double LockRange { get; }
    public double DamageTakenMultiplier { get; }
    public RechargeDefinition Capacitor { get; }
    public double CapacitorAmount { get; }
    public RechargeDefinition ShieldRecharge { get; }
    public LayerDefinition Shield { get; }
    public LayerDefinition Armor { get; }
    public LayerDefinition Hull { get; }
    public ReadOnlySpan<int> LockedTargets => lockedTargets;
    public MotionDefinition? Motion { get; }
    public double EnergyResistance { get; }
    public EcmReceiverParameters? EcmReceiver { get; }
    public FittedDefinition? Fitted { get; }
    public double DampMultiplier { get; }
    public double FittedMaxSpeed { get; }
    public StationDefinition? Station { get; }
}

public readonly record struct RechargeDefinition(double Capacity, double RechargeSeconds);

public readonly record struct LayerDefinition(double Capacity, double Hitpoints, DamageVector Resonances);

public enum ModuleKind : byte
{
    Turret, LocalRepair, Missile, Neutralizer, Nos, Injection, Ecm, SensorDamp, TrackingDisruption,
    WarpDisruption, StasisWeb, TargetPainter, RemoteRepair, RemoteCapacitor, MicroJumpDrive, Smartbomb,
}

/// <summary>
/// One fitted module. Ship is the owning hull ordinal; drone weapons also carry their independent Drone
/// ordinal. Kind-specific fields are only read by the owning module. Values are the frozen engine's sampled
/// capabilities for C1/C2; C3 carries final fitted Pyfa charge parameters under #147.
/// </summary>
public readonly record struct FittedModule(
    string Id, int Ship, ModuleKind Kind, bool Active, int Target,
    double Damage, long CycleUs, double Range, double CapacitorCost,
    DamageVector Profile, double Tracking, double SignatureResolution, double Falloff,
    int Ammo, int AmmoPerActivation, int ReloadCapacity, long ReloadDurationUs, bool AutomaticReload,
    int ReloadReserve, RepairLayer RepairLayer, double RepairAmount, bool RepairAtEnd, CompiledSampleKey? HitSample,
    MissileParameters? Missile = null, int Drone = -1, CompiledSampleKey[]? TargetSamples = null,
    NeutralizerParameters? Neutralizer = null, NosParameters? Nos = null, InjectionParameters? Injection = null,
    EcmParameters? Ecm = null, DampParameters? Damp = null, DisruptionParameters? Disruption = null,
    TurretAttributeSlots? TurretSlots = null, long? StopAtUs = null, WarpParameters? Warp = null,
    double? WebPercent = null, double? PainterPercent = null, int RepairAmountSlot = -1,
    RemoteCapacitorSlots? RemoteCapacitor = null, int ReloadChargeTypeId = 0)
{
    public bool HasTarget => Target >= 0;
    public bool IsDroneWeapon => Drone >= 0;
    public int ThermalMember { get; init; } = -1;
    public LiveWeaponSlots? LiveWeapon { get; init; }
    public LiveSourceSlots? LiveSource { get; init; }
    public bool Online { get; init; } = true;
    internal MicroJumpParameters? MicroJump { get; init; }
}

public enum RepairLayer : byte { Shield, Armor, Hull }

/// <summary>Final fitted charge attributes: 37, 281/1000, 4, 70, 654, 653, 1353; ship ball radius 162.</summary>
public sealed record MissileParameters(double MaxVelocity, double FlightSeconds, double Mass, double Agility,
    double ExplosionRadius, double ExplosionVelocity, double ReductionFactor, double LaunchRadius = 0);

/// <summary>Final fitted 97 amount and 2044 falloff; optimal/cycle/payment use the common module fields.</summary>
public sealed record NeutralizerParameters(double Amount, double Falloff);

/// <summary>Final fitted ordinary NOS 90 amount and 2044 falloff; admission requires 1945 override zero.</summary>
public sealed record NosParameters(double Amount, double Falloff);

/// <summary>Source slots in the owning hull's shared fitted AttributeState.</summary>
public sealed record RemoteCapacitorSlots(int Amount, int Cycle, int Cost, int Range);

/// <summary>Final fitted charge 67 amount and installed charge identity; stock is explicit scenario state.</summary>
public sealed record InjectionParameters(double Amount, int ChargeTypeId);

/// <summary>Final fitted effect 6424 strengths; admission bounds range and receiver 2113/872.</summary>
public sealed record DisruptionParameters(double Tracking, double Optimal, double Falloff);

public sealed record TurretAttributeSlots(int Tracking, int Optimal, int Falloff);

/// <summary>Fitted warp disruption strength (105), applied additively to recipient status (104).</summary>
public sealed record WarpParameters(int Strength)
{
    internal bool ScramblesMicroJump { get; init; }
}

internal sealed record MicroJumpParameters(long CooldownUs, double SignaturePercent);
