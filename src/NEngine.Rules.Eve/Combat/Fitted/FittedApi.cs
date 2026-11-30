using NEngine.Kernel.Attributes;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Fitted;

/// <summary>Only published source of settled fitted hull and weapon capabilities; no lifecycle state.</summary>
public sealed partial class FittedApi
{
    private readonly CombatDefinition definition;
    private readonly IAttributeView attributes;
    private readonly ITableView<FittedTarget>? targets;
    public FittedApi(CombatDefinition definition, IAttributeView attributes) : this(definition, attributes, null) { }
    internal FittedApi(CombatDefinition definition, IAttributeView attributes, ITableView<FittedTarget>? targets)
    { this.definition = definition; this.attributes = attributes; this.targets = targets; }

    public FittedModule Resolve(EntityId entity)
    {
        var module = definition.ModuleOf(entity);
        var target = targets is null ? module.Target : targets.Read(entity).Ordinal;
        if (module.LiveWeapon is { } slots)
        {
            var ship = definition.Ship(module.Ship);
            module = module with { CycleUs = checked((long)(Attribute(ship, slots.Cycle) * 1000)),
                CapacitorCost = Attribute(ship, slots.Cost),
                Damage = slots.ChargeDamage * Attribute(ship, slots.Damage) };
        }
        if (module.LiveSource is not null)
            module = module with
            {
                CycleUs = checked((long)(Source(entity,
                    module.Kind is ModuleKind.Turret or ModuleKind.Missile ? 51 : 73, module.CycleUs / 1000d) * 1000)),
                CapacitorCost = Source(entity, 6, module.CapacitorCost),
                Range = Source(entity, module.Kind == ModuleKind.Smartbomb ? 99 : 54, module.Range),
                Damage = module.Kind == ModuleKind.Smartbomb ? Source(entity, 114, module.Damage) : module.Damage,
                SignatureResolution = Source(entity, 620, module.SignatureResolution),
                RepairAmount = module.Kind is ModuleKind.LocalRepair or ModuleKind.RemoteRepair
                    ? Source(entity, module.RepairLayer == RepairLayer.Armor ? 84 : 68, module.RepairAmount)
                    : module.RepairAmount,
                Falloff = module.Kind == ModuleKind.RemoteRepair
                    ? Source(entity, 2044, module.Falloff) : module.Falloff,
                WebPercent = module.Kind == ModuleKind.StasisWeb ? Source(entity, 20, module.WebPercent!.Value)
                    : module.WebPercent,
                PainterPercent = module.Kind == ModuleKind.TargetPainter
                    ? Source(entity, 554, module.PainterPercent!.Value) : module.PainterPercent,
            };
        if (module.IsDroneWeapon && module.LiveSource is not null) module = ResolveDrone(entity, module);
        return module with { Target = target, HitSample = target >= 0 && module.TargetSamples is not null
            ? module.TargetSamples[target] : module.HitSample };
    }
    public double Attribute(EntityId ship, int slot) => attributes.Get(ship, slot);
    public int MaximumLocks(EntityId ship)
    {
        var fit = definition.Body(ship.Index).Fitted;
        return checked((int)(fit is { HullLockCountSlot: >= 0, CharacterLockCountSlot: >= 0 }
            ? Math.Min(Attribute(ship, fit.HullLockCountSlot), Attribute(ship, fit.CharacterLockCountSlot))
            : fit?.LockStorageCapacity ?? definition.BodyCount - 1));
    }
    public double Hull(EntityId ship, int attribute, double scalar)
    {
        if (definition.Body(ship.Index).Fitted?.Hull is not { } live) return scalar;
        for (var i = 0; i < live.Attributes.Length; i++)
            if (live.Attributes[i] == attribute) return Attribute(ship, live.Slots[i]);
        return scalar;
    }
    public double Source(EntityId entity, int attribute, double scalar)
    {
        var module = definition.ModuleOf(entity);
        if (module.LiveSource is not { } live) return scalar;
        for (var i = 0; i < live.Attributes.Length; i++)
            if (live.Attributes[i] == attribute && live.Slots[i] >= 0)
                return Attribute(definition.Ship(module.Ship), live.Slots[i]);
        return scalar;
    }
    public double MaxSpeed(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.SpeedSlot);
    public double Inertia(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.InertiaSlot);
    public double Mass(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.MassSlot);
    public double ScanResolution(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.ScanSlot);
    public double WarpStatus(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.WarpSlot);

    public bool WarpTravelSupported(EntityId ship) => definition.Body(ship.Index).Fitted is
        { WarpBaseSpeedSlot: >= 0, WarpMultiplierSlot: >= 0, WarpCostSlot: >= 0 }
        && WarpSpeed(ship) is >= 0.01 and <= 100 && double.IsFinite(WarpCost(ship)) && WarpCost(ship) >= 0;
    public double WarpSpeed(EntityId ship)
    {
        var fit = definition.Body(ship.Index).Fitted!;
        return Attribute(ship, fit.WarpBaseSpeedSlot) * Attribute(ship, fit.WarpMultiplierSlot);
    }
    public double WarpCost(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.WarpCostSlot);

    /// <summary>
    /// Current settled receiver 2116, shared by repair and capacitor delivery.
    /// This scales incoming amounts; it is not an activation permission or a source-ship bonus.
    /// </summary>
    /// <remarks>
    /// Call at delivery, not activation: a paid armor cycle may outlive an attribute change.
    /// Legacy scalar fixtures have no receiver program and retain unity. Assistance admission binds
    /// the compiled slot even for hulls without an explicit 2116 base attribute.
    /// </remarks>
    public double AssistanceImpedance(EntityId ship)
    {
        var fit = definition.Body(ship.Index).Fitted;
        return fit is { AssistanceImpedanceSlot: >= 0 }
            ? Attribute(ship, fit.AssistanceImpedanceSlot) : 1;
    }

    public double LockRange(EntityId ship)
    {
        var body = definition.Body(ship.Index);
        return body.Fitted is { RangeSlot: >= 0 } fit ? Attribute(ship, fit.RangeSlot) : body.LockRange;
    }

    public double Signature(EntityId ship)
    {
        var body = definition.Body(ship.Index);
        return body.Fitted is { SignatureSlot: >= 0 } fit ? Attribute(ship, fit.SignatureSlot) : body.SignatureRadius;
    }

    public double LockDurationSeconds(EntityId ship, EntityId target)
    {
        var signature = Signature(target);
        var inverse = DetMath.Log(signature + DetMath.Sqrt(signature * signature + 1));
        return (40000 / (inverse * inverse)) / ScanResolution(ship);
    }

    public double Tracking(EntityId turret)
    {
        ref readonly var module = ref definition.ModuleOf(turret);
        return module.TurretSlots is { } slots
            ? Attribute(definition.Ship(module.Ship), slots.Tracking) : module.Tracking;
    }

    public double Optimal(EntityId turret)
    {
        ref readonly var module = ref definition.ModuleOf(turret);
        return module.TurretSlots is { } slots
            ? Attribute(definition.Ship(module.Ship), slots.Optimal) : module.Range;
    }

    public double Falloff(EntityId turret)
    {
        ref readonly var module = ref definition.ModuleOf(turret);
        return module.TurretSlots is { } slots
            ? Attribute(definition.Ship(module.Ship), slots.Falloff) : module.Falloff;
    }
}
