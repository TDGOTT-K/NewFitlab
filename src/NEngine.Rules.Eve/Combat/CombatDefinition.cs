using System.Collections.Immutable;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Diagnostics;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat;

/// <summary>
/// The admitted combat world, deeply immutable: every reachable field is readonly and every collection is an
/// <see cref="ImmutableArray{T}"/>, so the one instance shared by all modules, forks and restores cannot drift
/// from what was admitted and hashed (architecture test <c>DefinitionsAreDeeplyImmutable</c>).
/// Entities are numbered by Admission: ships first in ordinal order of their external id, then fitted modules
/// in (ship, module id) ordinal order. That numbering IS the frozen iteration order, so rules use entity
/// indices as order keys and never sort strings at runtime. Only NEngine.Admission constructs it.
/// </summary>
public sealed class CombatDefinition
{
    private readonly ImmutableArray<ShipDefinition> ships;
    private readonly ImmutableArray<FittedModule> modules;

    internal CombatDefinition(ulong seed, ImmutableArray<ShipDefinition> ships, ImmutableArray<FittedModule> modules)
    {
        Seed = seed;
        this.ships = ships;
        this.modules = modules;
    }

    public ulong Seed { get; }

    [WorldSized] public int ShipCount => ships.Length;
    [WorldSized] public int ModuleCount => modules.Length;
    [WorldSized] public int EntityCount => ships.Length + modules.Length;

    public EntityId Ship(int ordinal) => new(ordinal, 0);
    public EntityId Module(int ordinal) => new(ships.Length + ordinal, 0);
    public bool IsShip(EntityId entity) => entity.Index < ships.Length;

    public ShipDefinition ShipOf(EntityId ship) => ships[ship.Index];
    public ref readonly FittedModule ModuleOf(EntityId module) => ref modules.ItemRef(module.Index - ships.Length);

    /// <summary>External identity for outputs and projections.</summary>
    [ColdPath]
    public string Name(EntityId entity) => entity == EntityId.None ? ""
        : IsShip(entity) ? ShipOf(entity).Id : ModuleOf(entity).Id;
}

/// <summary>Initial and static per-ship values, already compiled from the fitting by the static pipeline.</summary>
public sealed record ShipDefinition(
    string Id, string Team, Vec3 Position, Vec3 Velocity,
    double SignatureRadius, double LockRange, double DamageTakenMultiplier,
    RechargeDefinition Capacitor, double CapacitorAmount,
    RechargeDefinition ShieldRecharge, LayerDefinition Shield, LayerDefinition Armor, LayerDefinition Hull,
    ImmutableArray<int> LockedTargets)
{
    public LayerDefinition Layer(RepairLayer layer) => layer switch
    {
        RepairLayer.Shield => Shield,
        RepairLayer.Armor => Armor,
        RepairLayer.Hull => Hull,
        _ => throw new System.ArgumentOutOfRangeException(nameof(layer)),
    };
}

public readonly record struct RechargeDefinition(double Capacity, double RechargeSeconds);

public readonly record struct LayerDefinition(double Capacity, double Hitpoints, DamageVector Resonances);

/// <summary>
/// Fitted-module kinds of this slice. Every defined value must have exactly one owning module, and Admission
/// rejects any other value (test <c>EveryModuleKindHasAnOwnerThatRunsIt</c>). Append only.
/// </summary>
public enum ModuleKind : byte { Turret, LocalRepair }

/// <summary>
/// One fitted module. Kind-specific fields are only read by the owning module. Values are the frozen
/// engine's sampled capabilities (Capabilities.Abilities[id]) because no effects modify them in this slice.
/// </summary>
public readonly record struct FittedModule(
    string Id, int Ship, ModuleKind Kind, bool Active, int Target,
    double Damage, long CycleUs, double Range, double CapacitorCost,
    DamageProfile Profile, double Tracking, double SignatureResolution, double Falloff,
    int Ammo, int AmmoPerActivation, int ReloadCapacity, long ReloadDurationUs, bool AutomaticReload,
    int ReloadReserve, RepairLayer RepairLayer, double RepairAmount, bool RepairAtEnd, CompiledSampleKey? HitSample)
{
    public bool HasTarget => Target >= 0;
}

public enum RepairLayer : byte { Shield, Armor, Hull }
