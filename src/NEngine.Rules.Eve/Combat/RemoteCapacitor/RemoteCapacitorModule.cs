using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Rules.Eve.Combat.RemoteCapacitor;

/// <summary>Paid cycle and last post-payment delivery, retained for observations and replay.</summary>
public readonly record struct RemoteCapacitorRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long PendingCause, long ResolvedAtUs, double Requested, double Applied, double SourceAmount,
    double TargetBefore, double TargetAfter);

internal sealed class RemoteCapacitorCodec : IRowCodec<RemoteCapacitorRow>
{
    public void Write(StateWriter writer, in RemoteCapacitorRow row)
    {
        writer.Int32(row.Active ? 1 : 0);
        writer.Int64(row.ReadyAtUs);
        writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations);
        writer.Int64(row.PendingCause);
        writer.Int64(row.ResolvedAtUs);
        writer.Double(row.Requested);
        writer.Double(row.Applied);
        writer.Double(row.SourceAmount);
        writer.Double(row.TargetBefore);
        writer.Double(row.TargetAfter);
    }
}

public sealed class RemoteCapacitorApi(ITableView<RemoteCapacitorRow> rows)
{
    public RemoteCapacitorRow Read(EntityId module) => rows.Read(module);
}

public sealed class RemoteCapacitorFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.RemoteCapacitor);
    public ISimulationModule Create() => new RemoteCapacitorModule(definition);
}

/// <summary>Conventional friendly transmission using fitted sources and the exclusive capacitor owner.</summary>
internal sealed class RemoteCapacitorModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<RemoteCapacitorRow> rows = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands payments = null!;
    private FittedApi fitted = null!;
    private SpaceApi space = null!;
    private TargetingApi targeting = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new RemoteCapacitorCodec());
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            ref readonly var module = ref definition.Modules[i];
            if (module.Kind != ModuleKind.RemoteCapacitor) continue;
            var entity = definition.Module(i);
            rows.Write(entity, new(module.Active, 0, -1, 0, -1, -1, 0, 0, 0, 0, 0));
            if (module.Active && module.HasTarget)
                context.Schedule(ModuleCycle.Activation(context.Id, entity, 0, 1));
        }
        context.Publish(new RemoteCapacitorApi(rows.View));
    }

    public void Bind(ModuleContext context)
    {
        capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        payments = CapacitorCommands.Bind(context);
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        targeting = context.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var control = rows.Read(item.Data.Entity);
        if (ReplayControls.Command(definition, context, item,
            control.Active, control.ReadyAtUs, out var active))
        {
            rows.Write(item.Data.Entity, control with { Active = active, RetryAtUs = -1,
                PendingCause = item.Data.Code == ReplayControls.Death ? -1 : control.PendingCause,
                ReadyAtUs = ReplayControls.StartedAt(control.ReadyAtUs, active, context.TimeUs) });
            return;
        }
        if (item.Data.Code == 1) Activate(item.Data.Entity, context);
        else Resolve(item.Data.Entity, context);
    }

    private void Activate(EntityId entity, ModuleContext context)
    {
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        if (definition.ReplayProjection && (!row.Active
            || context.TimeUs < ModuleCycle.Due(row.ReadyAtUs, row.RetryAtUs))) return;
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(module.Target);
        var slots = module.RemoteCapacitor!;
        var cycle = (long)(fitted.Attribute(source, slots.Cycle) * 1000);
        var cost = fitted.Attribute(source, slots.Cost);
        var range = fitted.Attribute(source, slots.Range);
        var now = context.TimeUs;
        var reason = capacitor.Amount(source, now) < cost ? EveReason.InsufficientCapacitor
            : targeting.Failure(source, target);
        if (reason == EveReason.None && space.Distance(source, target) > range) reason = EveReason.OutOfRange;
        if (reason != EveReason.None)
        {
            var active = reason != EveReason.OutOfRange && row.Active;
            var retry = ModuleCycle.RetryAfterFailure(active, now, cycle);
            rows.Write(entity, row with { Active = active, RetryAtUs = retry });
            context.Emit((int)EveEvent.ActivationFailed, source, target, entity, 0, reason: (int)reason);
            if (active && module.HasTarget) context.Schedule(ModuleCycle.Activation(context.Id, entity,
                ModuleCycle.Due(row.ReadyAtUs, retry), 1));
            return;
        }
        payments.Spend(source, entity, cost);
        var activation = context.Emit((int)EveEvent.Activated, source, target, entity, cost);
        var ready = checked(now + cycle);
        rows.Write(entity, row with
        {
            ReadyAtUs = ready, RetryAtUs = -1, Activations = row.Activations + 1, PendingCause = activation,
        });
        context.Schedule(new(now, EvePhases.Id(EvePhase.ActivationRepair), entity.Index, context.Id,
            2, entity, 0, 0));
        context.Schedule(ModuleCycle.Activation(context.Id, entity, ready, 1));
    }

    private void Resolve(EntityId entity, ModuleContext context)
    {
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(module.Target);
        var sourceAmount = capacitor.Amount(source, context.TimeUs);
        if (definition.ReplayProjection && row.PendingCause < 0) return;
        var targetBefore = capacitor.Amount(target, context.TimeUs);
        var requested = fitted.Attribute(source, module.RemoteCapacitor!.Amount) * fitted.AssistanceImpedance(target);
        var applied = Math.Min(requested, capacitor.Capacity(target) - targetBefore);
        payments.Gain(target, entity, applied);
        rows.Write(entity, row with
        {
            PendingCause = -1, ResolvedAtUs = context.TimeUs, Requested = requested, Applied = applied,
            SourceAmount = sourceAmount, TargetBefore = targetBefore, TargetAfter = targetBefore + applied,
        });
        var resolved = context.Emit((int)EveEvent.EnergyResolved, source, target, entity, applied, row.PendingCause,
            (int)(applied == 0 ? EveReason.RecipientFull : EveReason.None));
        ProjectionFacts.Beam(context, definition, resolved, source, target, entity);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (definition.ReplayProjection) Handle(ReplayControls.Cleanup(context, command), context);
    }
    public void Settle(ModuleContext context) { }
}
