using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Fitted;

public sealed class FittedFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Fitted);
    public ISimulationModule Create() => new FittedModuleState(definition);
}

internal readonly record struct FittedHandles(DynamicModifierHandle First, DynamicModifierHandle Second,
    DynamicModifierHandle Third);

internal sealed class FittedHandleCodec : IRowCodec<FittedHandles>
{
    public void Write(StateWriter writer, in FittedHandles row)
    {
        writer.Int32(row.First.Index); writer.Int64(row.First.Generation);
        writer.Int32(row.Second.Index); writer.Int64(row.Second.Generation);
        writer.Int32(row.Third.Index); writer.Int64(row.Third.Generation);
    }
}

/// <summary>Exclusive owner of registered Dogma states and dynamic modifier identities across combat paths.</summary>
internal sealed partial class FittedModuleState(CombatDefinition definition) : ISimulationModule
{
    private AttributeTableWriter attributes = null!;
    private TableWriter<FittedHandles> handles = null!;

    public void Initialize(ModuleContext context)
    {
        attributes = context.CreateAttributeTable();
        handles = context.CreateTable(new FittedHandleCodec());
        if (definition.LiveControls) hullChanges = new bool[definition.BodyCount];
        if (definition.ReplayProjection) targets = context.CreateTable(new FittedTargetCodec());
        for (var s = 0; s < definition.Ships.Length; s++)
            if (definition.Ships[s].Fitted is { } fit) attributes.Attach(definition.Ship(s), fit.Program);
        InitializeThermal(context);
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            var entity = definition.Module(m);
            targets?.Write(entity, new(module.Target));
            if (module.TurretSlots is { } slots)
            {
                var ship = definition.Ship(module.Ship);
                handles.Write(entity, new(Percent(ship, slots.Tracking, "tracking-disruption/160"),
                    Percent(ship, slots.Optimal, "tracking-disruption/54"),
                    Percent(ship, slots.Falloff, "tracking-disruption/158")));
            }
            Register(entity, module);
        }
        context.Publish(new FittedApi(definition, context.ReadAttributes(context.Id, 0), targets?.View));
        if (definition.ReplayProjection)
            context.Publish(new FittedEffectsApi(definition, context.ReadAttributes(context.Id, 0), handles.View,
                targets!.View));
    }

    private DynamicModifierHandle Percent(EntityId ship, int slot, string id) =>
        attributes.AddDynamic(ship, slot, id, ModifierOperation.PostPercent, true,
            StackingRules.Group(ModifierOperation.PostPercent), 0);

    public void Bind(ModuleContext context)
    {
        if (!definition.ReplayProjection) return;
        targeting = context.Api<Targeting.TargetingApi>(EveModules.Id(EveModule.Targeting));
        space = context.Api<Space.SpaceApi>(EveModules.Id(EveModule.Space));
    }
    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        if (item.Data.Code is OverloadEvent or ThermalEnd or ThermalSelect)
        { HandleThermal(item, context); return; }
        if (item.Data.Code != 1) { StartTargeted(item, context); return; }
        var entity = item.Data.Entity;
        var previous = Resolve(entity);
        var target = checked((int)item.Data.Token);
        if (previous.Kind is ModuleKind.Turret or ModuleKind.Missile)
        {
            var failure = context.Api<Targeting.TargetingApi>(EveModules.Id(EveModule.Targeting))
                .Failure(definition.Ship(previous.Ship), definition.Ship(target), context.TimeUs);
            var weapon = context.Api<Turrets.TurretApi>(EveModules.Id(EveModule.Turrets)).Read(entity);
            if (failure != EveReason.None || weapon.ReloadDueUs >= 0) return;
        }
        targets!.Write(entity, new(target));
        if (!previous.HasTarget) Register(entity, Resolve(entity));
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (command.Data.Code == ThermalStart) { StartHeat(command, context); return; }
        if (command.Data.Code == ThermalDamage) { ApplyThermalDamage(command, context); return; }
        if (command.Data.Code is ActiveGuard or CancelHeat) { ControlHeat(command, context); return; }
        var data = command.Data;
        if ((FittedCommand)data.Code == FittedCommand.Base)
        {
            attributes.SetBase(data.Target, checked((int)data.Token), data.Value);
            HullChanged(data.Target);
            return;
        }
        var source = Resolve(data.Subject);
        if (source.Kind == ModuleKind.TrackingDisruption)
        {
            for (var m = 0; m < definition.Modules.Length; m++)
            {
                ref readonly var turret = ref definition.Modules[m];
                if (turret.Ship != source.Target || turret.TurretSlots is null) continue;
                Change(data.Target, handles.Read(definition.Module(m)), data.Value, data.A, data.B, 3);
            }
        }
        else Change(data.Target, handles.Read(data.Subject), data.Value, data.A, data.B,
            source.Kind == ModuleKind.SensorDamp ? 2 : 1);
    }

    private void Change(EntityId target, in FittedHandles row, double first, double second, double third, int count)
    {
        HullChanged(target);
        attributes.SetDynamicValue(target, row.First, first);
        if (count >= 2) attributes.SetDynamicValue(target, row.Second, second);
        if (count == 3) attributes.SetDynamicValue(target, row.Third, third);
    }

    public void Settle(ModuleContext context) => PublishHullChanges(context);
}
