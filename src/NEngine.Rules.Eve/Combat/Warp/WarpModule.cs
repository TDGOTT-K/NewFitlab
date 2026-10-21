using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Fitted;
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
    private FittedCommands attributes = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private TargetingApi targeting = null!;
    private SpaceApi space = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new WarpCodec());
        var hasWarp = false;
        for (var m = 0; m < definition.Modules.Length; m++)
            hasWarp |= definition.Modules[m].Kind == ModuleKind.WarpDisruption;
        if (!hasWarp) return;
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.Kind != ModuleKind.WarpDisruption) continue;
            var entity = definition.Module(m);
            var timer = !definition.ReplayProjection || module.Active && module.HasTarget
                ? context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity, 0, (int)WarpEvent.Activate))
                : default;
            rows.Write(entity, new(module.Active, 0, -1, 0, -1, false, timer, default));
        }
        context.Publish(new WarpApi(rows.View));
    }

    private FittedApi fitted = null!;

    public void Bind(ModuleContext context)
    {
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        attributes = FittedCommands.Bind(context, definition);
        capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        payments = CapacitorCommands.Bind(context);
        targeting = context.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        if ((WarpEvent)item.Data.Code == WarpEvent.Activate) { Activate(entity, context); return; }
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        if (definition.ReplayProjection && item.Data.Code == 4)
        {
            if (!row.Active || row.Activation == default || row.ReadyAtUs <= context.TimeUs)
            {
                context.CancelTimer(row.Activation);
                var timer = context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity,
                    Math.Max(context.TimeUs, row.ReadyAtUs), 1));
                rows.Write(entity, row with { Active = true, Activation = timer, RetryAtUs = -1 });
            }
            ProjectionFacts.Command(definition, context, item, definition.Ship(module.Ship),
                definition.Ship(module.Target), entity);
            return;
        }
        var stop = (WarpEvent)item.Data.Code == WarpEvent.Stop || item.Data.Code == ReplayControls.Death;
        if (stop)
        {
            context.CancelTimer(row.Activation);
            context.CancelTimer(row.Expiry);
            if (item.Data.Code != ReplayControls.Death)
                ProjectionFacts.Command(definition, context, item, definition.Ship(module.Ship), EntityId.None, entity);
            ReplayControls.Deactivated(definition, context, entity, row.Active);
            rows.Write(entity, row with { Active = false, RetryAtUs = -1, Activation = default, Expiry = default });
            if (!row.EffectActive) return;
        }
        if (stop || row.ExpiresAtUs <= context.TimeUs)
        {
            attributes.SetEffect(entity, 0);
            row = rows.Read(entity);
            rows.Write(entity, row with { EffectActive = false, Expiry = default });
        }
        context.Emit((int)EveEvent.EffectEnded, definition.Ship(module.Ship), definition.Ship(module.Target),
            entity, 0, reason: (int)(stop ? EveReason.SourceDeactivated : EveReason.Expired));
    }

    private void Activate(EntityId entity, ModuleContext context)
    {
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        if (definition.ReplayProjection && !row.Active) return;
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
        attributes.SetEffect(entity, fitted.Source(entity, 105, module.Warp!.Strength));
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (definition.ReplayProjection) Handle(ReplayControls.Cleanup(context, command), context);
    }
    public void Settle(ModuleContext context) { }
}
