using NEngine.Kernel.Attributes;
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
    private AttributeTableWriter attributes = null!;
    private TableWriter<DynamicModifierHandle> handles = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private TargetingApi targeting = null!;
    private SpaceApi space = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new WebCodec());
        attributes = context.CreateAttributeTable();
        handles = context.CreateTable(new WebHandleCodec());
        var hasWeb = false;
        for (var m = 0; m < definition.Modules.Length; m++)
            hasWeb |= definition.Modules[m].Kind == ModuleKind.StasisWeb;
        if (!hasWeb) return;
        for (var s = 0; s < definition.Ships.Length; s++)
        {
            var ship = definition.Ship(s);
            var receiver = definition.Ships[s].WebReceiver!;
            attributes.Attach(ship, receiver.Program);
            handles.Write(ship, attributes.AddDynamic(ship, receiver.SpeedSlot, "stasis-web/37",
                ModifierOperation.PostPercent, true, 2, 0));
        }
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.Kind != ModuleKind.StasisWeb) continue;
            var entity = definition.Module(m);
            var timer = context.ScheduleTimer(ModuleCycle.Activation(context.Id, entity, 0, (int)WebEvent.Activate));
            rows.Write(entity, new(true, 0, -1, 0, -1, -1, false, timer, default));
        }
        context.Publish(new WebApi(definition, rows.View, context.ReadAttributes(context.Id, 1)));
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
        if ((WebEvent)item.Data.Code == WebEvent.Activate) { Activate(entity, context); return; }
        var stop = (WebEvent)item.Data.Code == WebEvent.Stop;
        if (stop)
        {
            context.CancelTimer(row.Activation);
            context.CancelTimer(row.Expiry);
            context.Emit((int)EveEvent.CommandAccepted, definition.Ship(module.Ship), EntityId.None, entity, 0);
            rows.Write(entity, row with { Active = false, RetryAtUs = -1, Activation = default, Expiry = default });
            if (!row.EffectActive) return;
        }
        // A paid refresh precedes the previous cycle's expiry. That historical end must not clear the new web.
        if (stop || row.ExpiresAtUs <= context.TimeUs)
        {
            Change(module.Target, 0);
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
        Change(module.Target, module.WebPercent.Value);
    }

    private void Change(int target, double percent)
    {
        var ship = definition.Ship(target);
        attributes.SetDynamicValue(ship, handles.Read(ship), percent);
    }

    public void Apply(in DeferredCommand command, ModuleContext context) { }
    public void Settle(ModuleContext context) { }
}
