using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Defense;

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
        var now = context.TimeUs;
        var ship = definition.Ship(module.Ship);
        if (capacitor.Amount(ship, now) < module.CapacitorCost)
        {
            var retry = ModuleCycle.RetryAfterFailure(row.Active, now, module.CycleUs);
            rows.Write(entity, row with { RetryAtUs = retry });
            context.Emit((int)EveEvent.ActivationFailed, ship, ship, entity, 0,
                reason: (int)EveReason.InsufficientCapacitor);
            if (row.Active)
                context.Schedule(ModuleCycle.Activation(context.Id, entity, ModuleCycle.Due(row.ReadyAtUs, retry),
                    (int)RepairEvent.Activate));
            return;
        }
        context.Send(EveModules.Id(EveModule.Capacitor), CapacitorApi.Spend(ship, entity, module.CapacitorCost));
        var ready = checked(now + module.CycleUs);
        var activation = context.Emit((int)EveEvent.Activated, ship, ship, entity, module.CapacitorCost);
        var due = module.RepairAtEnd ? ready : now;
        rows.Write(entity, row with
        {
            Activations = row.Activations + 1, ReadyAtUs = ready, RetryAtUs = ModuleCycle.NoTime,
            PendingCause = activation, PendingDueUs = due, PendingAmount = module.RepairAmount,
        });
        context.Emit((int)EveEvent.RepairScheduled, ship, ship, entity, module.RepairAmount, activation,
            (int)(module.RepairAtEnd ? EveReason.RepairAtEnd : EveReason.RepairAtStart));
        var phase = module.RepairAtEnd ? EvePhase.PreDecisionRepair : EvePhase.ActivationRepair;
        // Frozen order of simultaneous completions: (DueAtUs, "repair-" + cause) ordinal.
        context.Schedule(new(due, EvePhases.Id(phase), EveSequence.OrdinalKey(activation), context.Id,
            (int)RepairEvent.Complete, entity, activation, 0));
        context.Schedule(ModuleCycle.Activation(context.Id, entity, ready, (int)RepairEvent.Activate));
    }

    /// <summary>Frozen RepairSystem.Resolve for an applied self repair: clamp to missing hitpoints, then add.</summary>
    private void Complete(EntityId entity, ModuleContext context)
    {
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        var ship = definition.Ship(module.Ship);
        var now = defense.Hitpoints(ship, context.TimeUs);
        var current = module.RepairLayer switch
        {
            RepairLayer.Shield => now.Shield,
            RepairLayer.Armor => now.Armor,
            _ => now.Hull,
        };
        var applied = DetMath.Min(row.PendingAmount, defense.Capacity(ship, module.RepairLayer) - current);
        rows.Write(entity, row with { PendingCause = -1, PendingDueUs = ModuleCycle.NoTime, PendingAmount = 0 });
        context.Send(EveModules.Id(EveModule.Defense),
            DefenseApi.Repair(ship, ship, entity, module.RepairLayer, applied));
        context.Emit((int)EveEvent.RepairApplied, ship, ship, entity, applied, row.PendingCause);
    }
}
