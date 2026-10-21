using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Rules.Eve.Combat.Damp;

public sealed class DampFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Damp);
    public ISimulationModule Create() => new DampModule(definition);
}

internal enum DampEvent { Activate = 1, Expire, Stop }

/// <summary>One stationary fitted dampener, paid cycles and an explicit stop; attributes settle via Dogma.</summary>
internal sealed class DampModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<DampRow> rows = null!;
    private FittedCommands attributes = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private TargetingApi targeting = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new DampCodec());
        var hasDamp = false;
        for (var i = 0; i < definition.Modules.Length; i++)
            hasDamp |= definition.Modules[i].Kind == ModuleKind.SensorDamp;
        if (!hasDamp) return;
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            ref readonly var module = ref definition.Modules[i];
            if (module.Kind != ModuleKind.SensorDamp) continue;
            var entity = definition.Module(i);
            var active = !definition.ReplayProjection || module.Active;
            rows.Write(entity, new(active, 0, -1, 0, -1, -1, false));
            if (active && module.HasTarget)
                context.Schedule(ModuleCycle.Activation(context.Id, entity, 0, (int)DampEvent.Activate));
            if (!definition.ReplayProjection)
                context.Schedule(new(module.Damp!.StopAtUs, EvePhases.Id(EvePhase.PreDecisionRepair),
                    entity.Index, context.Id, (int)DampEvent.Stop, entity, 0, 0));
        }
        context.Publish(new DampApi(rows.View));
    }

    private FittedApi fitted = null!;

    public void Bind(ModuleContext context)
    {
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        attributes = FittedCommands.Bind(context, definition);
        capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        payments = CapacitorCommands.Bind(context);
        targeting = context.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        var control = rows.Read(entity);
        if (item.Data.Code != ReplayControls.Death
            && ReplayControls.Command(definition, context, item,
            control.Active, control.ReadyAtUs, out var active))
        {
            rows.Write(entity, control with { Active = active, RetryAtUs = -1,
                ReadyAtUs = ReplayControls.StartedAt(control.ReadyAtUs, active, context.TimeUs) });
            return;
        }
        if ((DampEvent)item.Data.Code == DampEvent.Activate) { Activate(entity, context); return; }
        var row = rows.Read(entity);
        var module = fitted.Resolve(entity);
        var stop = (DampEvent)item.Data.Code == DampEvent.Stop || item.Data.Code == ReplayControls.Death;
        if (stop)
        {
            if (item.Data.Code != ReplayControls.Death)
                ProjectionFacts.Command(definition, context, item, definition.Ship(module.Ship), EntityId.None, entity);
            ReplayControls.Deactivated(definition, context, entity, row.Active);
            rows.Write(entity, row with { Active = false });
        }
        if (!row.EffectActive) return;
        if (stop || row.ExpiresAtUs == context.TimeUs)
        {
            attributes.SetEffect(entity, 0, 0);
            rows.Write(entity, row with { Active = !stop && row.Active, EffectActive = false });
        }
        for (var channel = 0; channel < 2; channel++)
            context.Emit((int)EveEvent.EffectEnded, definition.Ship(module.Ship), definition.Ship(module.Target),
                entity, channel, reason: (int)(stop ? EveReason.SourceDeactivated : EveReason.Expired));
    }

    private void Activate(EntityId entity, ModuleContext context)
    {
        var row = rows.Read(entity);
        if (!row.Active) return;
        if (definition.ReplayProjection && context.TimeUs < ModuleCycle.Due(row.ReadyAtUs, row.RetryAtUs)) return;
        var module = fitted.Resolve(entity);
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(module.Target);
        var now = context.TimeUs;
        var reason = capacitor.Amount(source, now) < module.CapacitorCost
            ? EveReason.InsufficientCapacitor : targeting.Failure(source, target);
        if (reason != EveReason.None)
        {
            var retry = ModuleCycle.RetryAfterFailure(row.Active, now, module.CycleUs);
            rows.Write(entity, row with { RetryAtUs = retry });
            context.Emit((int)EveEvent.ActivationFailed, source, target, entity, 0, reason: (int)reason);
            context.Schedule(ModuleCycle.Activation(context.Id, entity, ModuleCycle.Due(row.ReadyAtUs, retry),
                (int)DampEvent.Activate));
            return;
        }
        payments.Spend(source, entity, module.CapacitorCost);
        var activation = context.Emit((int)EveEvent.Activated, source, target, entity, module.CapacitorCost);
        var ready = checked(now + module.CycleUs);
        attributes.SetEffect(entity, fitted.Source(entity, 309, module.Damp!.RangePercent),
            fitted.Source(entity, 566, module.Damp.ScanPercent));
        rows.Write(entity, new(true, ready, -1, row.Activations + 1, now, ready, true));
        for (var channel = 0; channel < 2; channel++)
        {
            context.Emit((int)EveEvent.EffectAttempted, source, target, entity, 1, activation);
            context.Emit((int)EveEvent.EffectStarted, source, target, entity, channel, activation);
        }
        context.Schedule(new(ready, EvePhases.Id(EvePhase.ActivationRepair), entity.Index,
            context.Id, (int)DampEvent.Expire, entity, 0, 0));
        context.Schedule(ModuleCycle.Activation(context.Id, entity, ready, (int)DampEvent.Activate));
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (definition.ReplayProjection) Handle(ReplayControls.Cleanup(context, command), context);
    }

    public void Settle(ModuleContext context)
    {
        // Read the settled program; targeting owns removal of locks invalidated by the new range.
        for (var i = 0; i < definition.Ships.Length; i++)
        {
            var ship = definition.Ship(i);
            for (var t = 0; t < definition.Ships.Length; t++)
            {
                var other = definition.Ship(t);
                if (targeting.Contains(ship, other) && targeting.Failure(ship, other) == EveReason.OutOfRange)
                    context.Send(EveModules.Id(EveModule.Targeting), new(ship, other, EntityId.None, 2, 0, 0));
            }
        }
    }
}
