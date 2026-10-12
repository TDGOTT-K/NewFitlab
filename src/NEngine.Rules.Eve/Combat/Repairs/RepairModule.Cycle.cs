using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Cycles;

namespace NEngine.Rules.Eve.Combat.Repairs;

internal sealed partial class RepairModule
{
    /// <summary>
    /// Frozen ActivateDueAbilities for a self repair: capacitor check, pay, Activated, RepairScheduled. The
    /// completion is queued for its exact due time; a start-timing repair completes in this same boundary
    /// at the end of activation (<see cref="EvePhase.ActivationRepair"/>), an end-timing one before the next
    /// boundary's decisions (<see cref="EvePhase.PreDecisionRepair"/>), ahead of that boundary's re-activation.
    /// </summary>
    private void Activate(EntityId entity, ModuleContext context)
    {
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        if (definition.ReplayProjection && (!row.Active
            || context.TimeUs < ModuleCycle.Due(row.ReadyAtUs, row.RetryAtUs))) return;
        var now = context.TimeUs;
        var ship = definition.Ship(module.Ship);
        if (defense is not null && (!defense.InSpace(ship) || !row.Active))
        {
            rows.Write(entity, row with { Active = false });
            return;
        }
        var target = module.Kind == ModuleKind.RemoteRepair ? definition.Ship(module.Target) : ship;
        var failure = capacitor.Amount(ship, now) < module.CapacitorCost
            ? EveReason.InsufficientCapacitor : Eligibility(module, ship, target);
        if (failure != EveReason.None)
        {
            var retry = ModuleCycle.RetryAfterFailure(row.Active, now, module.CycleUs);
            rows.Write(entity, row with { RetryAtUs = retry });
            context.Emit((int)EveEvent.ActivationFailed, ship, target, entity, 0, reason: (int)failure);
            if (row.Active)
                context.Schedule(ModuleCycle.Activation(context.Id, entity, ModuleCycle.Due(row.ReadyAtUs, retry),
                    (int)RepairEvent.Activate));
            return;
        }
        capacitorCommands.Spend(ship, entity, module.CapacitorCost);
        var ready = checked(now + module.CycleUs);
        var activation = context.Emit((int)EveEvent.Activated, ship, target, entity, module.CapacitorCost);
        stationCommands?.EndProtection(ship);
        var due = module.RepairAtEnd ? ready : now;
        var amount = module.Kind == ModuleKind.RemoteRepair
            ? fitted.Attribute(ship, module.RepairAmountSlot) : module.RepairAmount;
        rows.Write(entity, row with
        {
            Activations = row.Activations + 1, ReadyAtUs = ready, RetryAtUs = ModuleCycle.NoTime,
            PendingCause = activation, PendingDueUs = due, PendingAmount = amount,
        });
        context.Emit((int)EveEvent.RepairScheduled, ship, target, entity, amount, activation,
            (int)(module.RepairAtEnd ? EveReason.RepairAtEnd : EveReason.RepairAtStart));
        var phase = module.RepairAtEnd ? EvePhase.PreDecisionRepair : EvePhase.ActivationRepair;
        // Frozen order of simultaneous completions: (DueAtUs, "repair-" + cause) ordinal.
        context.Schedule(new(due, EvePhases.Id(phase), EveSequence.OrdinalKey(activation), context.Id,
            (int)RepairEvent.Complete, entity, activation, 0));
        context.Schedule(ModuleCycle.Activation(context.Id, entity, ready, (int)RepairEvent.Activate));
    }

    /// <summary>Deliver the paid amount; Defense owns clamping, layer writes and the applied fact.</summary>
    private void Complete(EntityId entity, ModuleContext context)
    {
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        var ship = definition.Ship(module.Ship);
        var target = module.Kind == ModuleKind.RemoteRepair ? definition.Ship(module.Target) : ship;
        rows.Write(entity, row with { PendingCause = -1, PendingDueUs = ModuleCycle.NoTime, PendingAmount = 0 });
        if (definition.ReplayProjection && row.PendingCause < 0) return;
        var failure = Eligibility(module, ship, target);
        if (failure != EveReason.None)
        {
            context.Emit((int)EveEvent.RepairCancelled, ship, target, entity, 0, row.PendingCause, (int)failure);
            return;
        }
        var amount = module.Kind == ModuleKind.RemoteRepair
            ? fitted.Attribute(ship, module.RepairAmountSlot) : row.PendingAmount;
        defenseCommands.Repair(ship, target, entity, row.PendingCause, module.RepairLayer, amount);
    }

    private EveReason Eligibility(in FittedModule module, EntityId ship, EntityId target)
    {
        if (definition.ReplayProjection && (!defense!.InSpace(ship) || !defense.InSpace(target)))
            return EveReason.TargetUnavailable;
        if (module.Kind != ModuleKind.RemoteRepair) return EveReason.None;
        var failure = targeting.Failure(ship, target);
        if (failure != EveReason.None) return failure;
        return space.Distance(ship, target) > module.Range + 3 * module.Falloff
            ? EveReason.OutOfRange : EveReason.None;
    }
}
