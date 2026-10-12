using NEngine.Kernel.Attributes;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Fitted;

/// <summary>Only published source of settled fitted hull and weapon capabilities; no lifecycle state.</summary>
public sealed class FittedApi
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
        return module with { Target = target, HitSample = target >= 0 && module.TargetSamples is not null
            ? module.TargetSamples[target] : module.HitSample };
    }
    public double Attribute(EntityId ship, int slot) => attributes.Get(ship, slot);
    public double MaxSpeed(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.SpeedSlot);
    public double Inertia(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.InertiaSlot);
    public double Mass(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.MassSlot);
    public double ScanResolution(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.ScanSlot);
    public double WarpStatus(EntityId ship) => Attribute(ship, definition.Body(ship.Index).Fitted!.WarpSlot);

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
