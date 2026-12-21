using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Rules.Eve.Combat.Web;

public sealed class WebFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Web);
    public ISimulationModule Create() => new WebModule(definition);
}

internal enum WebEvent { Activate = 1, Expire, Stop }

internal sealed class WebModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<WebRow> rows = null!;
    private FittedCommands attributes = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private TargetingApi targeting = null!;
    private SpaceApi space = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new WebCodec());
        var hasWeb = false;
        for (var m = 0; m < definition.Modules.Length; m++)
            hasWeb |= definition.Modules[m].Kind == ModuleKind.StasisWeb;
        if (!hasWeb) return;
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.Kind != ModuleKind.StasisWeb) continue;
            var entity = definition.Module(m);
            var active = !definition.ReplayProjection || module.Active;
            var timer = active && module.HasTarget ? context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity, 0,
                (int)WebEvent.Activate)) : default;
            rows.Write(entity, new(active, 0, -1, 0, -1, -1, false, timer, default));
        }
        context.Publish(new WebApi(rows.View));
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
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        if (definition.ReplayProjection && item.Data.Code == 4)
        {
            if (!row.Active || row.Activation == default || row.ReadyAtUs <= context.TimeUs)
            {
                context.CancelTimer(row.Activation);
                var timer = context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity,
                    Math.Max(context.TimeUs, row.ReadyAtUs), (int)WebEvent.Activate));
                rows.Write(entity, row with { Active = true, Activation = timer, RetryAtUs = -1 });
            }
            ProjectionFacts.Command(definition, context, item, definition.Ship(module.Ship),
                definition.Ship(module.Target), entity);
            return;
        }
        if ((WebEvent)item.Data.Code == WebEvent.Activate) { Activate(entity, context); return; }
        var stop = (WebEvent)item.Data.Code == WebEvent.Stop || item.Data.Code == ReplayControls.Death;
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
        // A paid refresh precedes the previous cycle's expiry. That historical end must not clear the new web.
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
        if (!row.Active) return;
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
                ModuleCycle.Due(row.ReadyAtUs, retry), (int)WebEvent.Activate));
            rows.Write(entity, row with { RetryAtUs = retry, Activation = timer });
            context.Emit((int)EveEvent.ActivationFailed, source, target, entity, 0, reason: (int)reason);
            return;
        }
        payments.Spend(source, entity, module.CapacitorCost);
        var activation = context.Emit((int)EveEvent.Activated, source, target, entity, module.CapacitorCost);
        var ready = checked(now + module.CycleUs);
        context.Emit((int)EveEvent.EffectAttempted, source, target, entity, 1, activation);
        context.Emit((int)EveEvent.EffectStarted, source, target, entity, module.WebPercent!.Value, activation);
        var expiry = context.ScheduleTimer(new(ready, EvePhases.Id(EvePhase.ActivationRepair),
            entity.Index, context.Id, (int)WebEvent.Expire, entity, 0, 0));
        var next = context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity, ready, (int)WebEvent.Activate));
        rows.Write(entity, row with
        {
            ReadyAtUs = ready, RetryAtUs = -1, Activations = row.Activations + 1, StartedAtUs = now,
            ExpiresAtUs = ready, EffectActive = true, Activation = next, Expiry = expiry,
        });
        attributes.SetEffect(entity, module.WebPercent.Value);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (definition.ReplayProjection) Handle(ReplayControls.Cleanup(context, command), context);
    }
    public void Settle(ModuleContext context) { }
}
