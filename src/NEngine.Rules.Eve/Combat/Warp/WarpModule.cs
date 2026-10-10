using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Rules.Eve.Combat.Warp;

public sealed class WarpFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Warp);
    public ISimulationModule Create() => new WarpModule(definition);
}

internal enum WarpEvent { Activate = 1, Expire, Stop }

internal sealed class WarpModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<WarpRow> rows = null!;
    private AttributeTableWriter attributes = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private TargetingApi targeting = null!;
    private SpaceApi space = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new WarpCodec());
        attributes = context.CreateAttributeTable();
        var hasWarp = false;
        for (var m = 0; m < definition.Modules.Length; m++)
            hasWarp |= definition.Modules[m].Kind == ModuleKind.WarpDisruption;
        if (!hasWarp) return;
        for (var s = 0; s < definition.Ships.Length; s++)
            attributes.Attach(definition.Ship(s), definition.Ships[s].WarpFit!.Program!);
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.Kind != ModuleKind.WarpDisruption) continue;
            var entity = definition.Module(m);
            var target = definition.Ship(module.Target);
            var slot = definition.Ships[module.Target].WarpStatusSlot;
            var strength = attributes.AddDynamic(target, slot, "warp-disruption/104",
                ModifierOperation.ModAdd, false, 0, 0);
            var timer = context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity, 0, (int)WarpEvent.Activate));
            rows.Write(entity, new(module.Active, 0, -1, 0, -1, false, timer, default, strength));
        }
        context.Publish(new WarpApi(definition, rows.View, context.ReadAttributes(context.Id, 1)));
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
        if ((WarpEvent)item.Data.Code == WarpEvent.Activate) { Activate(entity, context); return; }
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        var stop = (WarpEvent)item.Data.Code == WarpEvent.Stop;
        if (stop)
        {
            context.CancelTimer(row.Activation);
            context.CancelTimer(row.Expiry);
            context.Emit((int)EveEvent.CommandAccepted, definition.Ship(module.Ship), EntityId.None, entity, 0);
            rows.Write(entity, row with { Active = false, RetryAtUs = -1, Activation = default, Expiry = default });
            if (!row.EffectActive) return;
        }
        if (stop || row.ExpiresAtUs <= context.TimeUs)
        {
            attributes.SetDynamicValue(definition.Ship(module.Target), row.Strength, 0);
            row = rows.Read(entity);
            rows.Write(entity, row with { EffectActive = false, Expiry = default });
        }
        context.Emit((int)EveEvent.EffectEnded, definition.Ship(module.Ship), definition.Ship(module.Target),
            entity, 0, reason: (int)(stop ? EveReason.SourceDeactivated : EveReason.Expired));
    }

    private void Activate(EntityId entity, ModuleContext context)
    {
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(module.Target);
        var now = context.TimeUs;
        var reason = capacitor.Amount(source, now) < module.CapacitorCost ? EveReason.InsufficientCapacitor
            : targeting.Failure(source, target);
        if (reason == EveReason.None && space.Distance(source, target) > module.Range) reason = EveReason.OutOfRange;
        if (reason != EveReason.None)
        {
            var retry = ModuleCycle.RetryAfterFailure(row.Active, now, module.CycleUs);
            var timer = context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity,
                ModuleCycle.Due(row.ReadyAtUs, retry), (int)WarpEvent.Activate));
            rows.Write(entity, row with { RetryAtUs = retry, Activation = timer });
            context.Emit((int)EveEvent.ActivationFailed, source, target, entity, 0, reason: (int)reason);
            return;
        }
        payments.Spend(source, entity, module.CapacitorCost);
        var activation = context.Emit((int)EveEvent.Activated, source, target, entity, module.CapacitorCost);
        var ready = checked(now + module.CycleUs);
        context.Emit((int)EveEvent.EffectAttempted, source, target, entity, 1, activation);
        context.Emit((int)EveEvent.EffectStarted, source, target, entity, 0, activation);
        var expiry = context.ScheduleTimer(new(ready, EvePhases.Id(EvePhase.ActivationRepair),
            entity.Index, context.Id, (int)WarpEvent.Expire, entity, 0, 0));
        var next = context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity, ready, (int)WarpEvent.Activate));
        rows.Write(entity, row with
        {
            ReadyAtUs = ready, RetryAtUs = -1, Activations = row.Activations + 1,
            ExpiresAtUs = ready, EffectActive = true, Activation = next, Expiry = expiry,
        });
        attributes.SetDynamicValue(target, row.Strength, module.Warp!.Strength);
    }

    public void Apply(in DeferredCommand command, ModuleContext context) { }
    public void Settle(ModuleContext context) { }
}
