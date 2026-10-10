using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Rules.Eve.Combat.Disruption;

public sealed class DisruptionFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Disruption);
    public ISimulationModule Create() => new DisruptionModule(definition);
}

internal enum DisruptionEvent { Activate = 1, Expire, Stop }

internal sealed class DisruptionModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<DisruptionRow> rows = null!;
    private AttributeTableWriter attributes = null!;
    private TableWriter<DisruptionHandles> handles = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private TargetingApi targeting = null!;
    private SpaceApi space = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new DisruptionCodec());
        attributes = context.CreateAttributeTable();
        handles = context.CreateTable(new DisruptionHandleCodec());
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            var entity = definition.Module(m);
            if (module.TurretSlots is { } slots)
            {
                var ship = definition.Ship(module.Ship);
                attributes.Attach(ship, definition.Ships[module.Ship].DisruptionFit!.Program!);
                DynamicModifierHandle Add(int slot, string id) => attributes.AddDynamic(ship, slot, id,
                    ModifierOperation.PostPercent, true, 2, 0);
                handles.Write(entity, new(Add(slots.Tracking, "tracking-disruption/160"),
                    Add(slots.Optimal, "tracking-disruption/54"), Add(slots.Falloff, "tracking-disruption/158")));
            }
            if (module.Kind != ModuleKind.TrackingDisruption) continue;
            var timer = module.Active ? context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity, 0,
                (int)DisruptionEvent.Activate)) : default;
            rows.Write(entity, new(module.Active, 0, -1, 0, -1, false, timer, default));
        }
        context.Publish(new DisruptionApi(definition, rows.View, context.ReadAttributes(context.Id, 1)));
    }

    public void Bind(ModuleContext context)
    {
        capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        payments = CapacitorCommands.Bind(context);
        targeting = context.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        if ((DisruptionEvent)item.Data.Code == DisruptionEvent.Activate) { Activate(entity, context); return; }
        if ((DisruptionEvent)item.Data.Code == DisruptionEvent.Stop)
        {
            context.CancelTimer(row.Activation);
            context.CancelTimer(row.Expiry);
            context.Emit((int)EveEvent.CommandAccepted, definition.Ship(module.Ship), EntityId.None, entity, 0);
            rows.Write(entity, row with { Active = false, RetryAtUs = -1, Activation = default, Expiry = default });
            if (!row.EffectActive) return;
        }
        if ((DisruptionEvent)item.Data.Code == DisruptionEvent.Stop || row.ExpiresAtUs <= context.TimeUs)
        {
            Change(module.Target, 0, 0, 0);
            row = rows.Read(entity);
            rows.Write(entity, row with { EffectActive = false, Expiry = default });
        }
        for (var channel = 0; channel < 3; channel++)
            context.Emit((int)EveEvent.EffectEnded, definition.Ship(module.Ship), definition.Ship(module.Target),
                entity, 0, reason: (int)((DisruptionEvent)item.Data.Code == DisruptionEvent.Stop
                    ? EveReason.SourceDeactivated : EveReason.Expired));
    }

    private void Activate(EntityId entity, ModuleContext context)
    {
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(module.Target);
        var now = context.TimeUs;
        var p = module.Disruption!;
        var distance = space.Distance(source, target);
        var reason = capacitor.Amount(source, now) < module.CapacitorCost ? EveReason.InsufficientCapacitor
            : targeting.Failure(source, target);
        if (reason == EveReason.None && distance > module.Range) reason = EveReason.OutOfRange;
        if (reason != EveReason.None)
        {
            var retry = ModuleCycle.RetryAfterFailure(row.Active, now, module.CycleUs);
            var timer = context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity,
                ModuleCycle.Due(row.ReadyAtUs, retry), (int)DisruptionEvent.Activate));
            rows.Write(entity, row with { RetryAtUs = retry, Activation = timer });
            context.Emit((int)EveEvent.ActivationFailed, source, target, entity, 0, reason: (int)reason);
            return;
        }
        payments.Spend(source, entity, module.CapacitorCost);
        var activation = context.Emit((int)EveEvent.Activated, source, target, entity, module.CapacitorCost);
        var ready = checked(now + module.CycleUs);
        for (var channel = 0; channel < 3; channel++)
        {
            context.Emit((int)EveEvent.EffectAttempted, source, target, entity, 1, activation);
            context.Emit((int)EveEvent.EffectStarted, source, target, entity, channel, activation);
        }
        var expiry = context.ScheduleTimer(new(ready, EvePhases.Id(EvePhase.ActivationRepair),
            entity.Index, context.Id, (int)DisruptionEvent.Expire, entity, 0, 0));
        var next = context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity, ready,
            (int)DisruptionEvent.Activate));
        rows.Write(entity, row with
        {
            ReadyAtUs = ready, RetryAtUs = -1, Activations = row.Activations + 1,
            ExpiresAtUs = ready, EffectActive = true, Activation = next, Expiry = expiry,
        });
        Change(module.Target, p.Tracking, p.Optimal, p.Falloff);
    }

    private void Change(int target, double tracking, double optimal, double falloff)
    {
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.Ship != target || module.TurretSlots is null) continue;
            var h = handles.Read(definition.Module(m));
            var ship = definition.Ship(target);
            attributes.SetDynamicValue(ship, h.Tracking, tracking);
            attributes.SetDynamicValue(ship, h.Optimal, optimal);
            attributes.SetDynamicValue(ship, h.Falloff, falloff);
        }
    }

    public void Apply(in DeferredCommand command, ModuleContext context) { }
    public void Settle(ModuleContext context) { }
}
