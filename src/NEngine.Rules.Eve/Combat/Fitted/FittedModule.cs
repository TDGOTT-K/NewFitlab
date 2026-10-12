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
internal sealed class FittedModuleState(CombatDefinition definition) : ISimulationModule
{
    private AttributeTableWriter attributes = null!;
    private TableWriter<FittedHandles> handles = null!;

    public void Initialize(ModuleContext context)
    {
        attributes = context.CreateAttributeTable();
        handles = context.CreateTable(new FittedHandleCodec());
        for (var s = 0; s < definition.Ships.Length; s++)
            if (definition.Ships[s].Fitted is { } fit) attributes.Attach(definition.Ship(s), fit.Program);
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            var entity = definition.Module(m);
            if (module.TurretSlots is { } slots)
            {
                var ship = definition.Ship(module.Ship);
                handles.Write(entity, new(Percent(ship, slots.Tracking, "tracking-disruption/160"),
                    Percent(ship, slots.Optimal, "tracking-disruption/54"),
                    Percent(ship, slots.Falloff, "tracking-disruption/158")));
            }
            if (module.Kind is not (ModuleKind.SensorDamp or ModuleKind.WarpDisruption
                or ModuleKind.StasisWeb or ModuleKind.TargetPainter)) continue;
            var target = definition.Ship(module.Target);
            var fit = definition.Ships[module.Target].Fitted!;
            var row = module.Kind switch
            {
                ModuleKind.SensorDamp => new FittedHandles(Percent(target, fit.RangeSlot, "damp-range"),
                    Percent(target, fit.ScanSlot, "damp-scan"), default),
                ModuleKind.StasisWeb => new FittedHandles(Percent(target, fit.SpeedSlot, "stasis-web/37"),
                    default, default),
                ModuleKind.TargetPainter => new FittedHandles(Percent(target, fit.SignatureSlot, "target-painter/552"),
                    default, default),
                _ => new FittedHandles(attributes.AddDynamic(target, fit.WarpSlot, "warp-disruption/104",
                    ModifierOperation.ModAdd, false, 0, 0), default, default),
            };
            handles.Write(entity, row);
        }
        context.Publish(new FittedApi(definition, context.ReadAttributes(context.Id, 0)));
        if (definition.ReplayProjection)
            context.Publish(new FittedEffectsApi(definition, context.ReadAttributes(context.Id, 0), handles.View));
    }

    private DynamicModifierHandle Percent(EntityId ship, int slot, string id) =>
        attributes.AddDynamic(ship, slot, id, ModifierOperation.PostPercent, true,
            StackingRules.Group(ModifierOperation.PostPercent), 0);

    public void Bind(ModuleContext context) { }
    public void Handle(in ScheduledEvent item, ModuleContext context) { }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        var data = command.Data;
        if ((FittedCommand)data.Code == FittedCommand.Base)
        {
            attributes.SetBase(data.Target, checked((int)data.Token), data.Value);
            return;
        }
        ref readonly var source = ref definition.ModuleOf(data.Subject);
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
        attributes.SetDynamicValue(target, row.First, first);
        if (count >= 2) attributes.SetDynamicValue(target, row.Second, second);
        if (count == 3) attributes.SetDynamicValue(target, row.Third, third);
    }

    public void Settle(ModuleContext context) { }
}
