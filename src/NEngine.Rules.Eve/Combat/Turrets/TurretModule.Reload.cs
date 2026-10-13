using System;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Cycles;

namespace NEngine.Rules.Eve.Combat.Turrets;

internal sealed partial class TurretModule
{
    // The turret remains the sole owner of magazine, reserve, reservation and consumption state.
    private void Reload(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        var failure = row.ReloadDueUs != ModuleCycle.NoTime ? EveReason.ReloadInProgress
            : row.ReadyAtUs > context.TimeUs ? EveReason.CycleInProgress
            : row.Ammo >= module.ReloadCapacity ? EveReason.MagazineFull
            : row.Reserve == 0 ? EveReason.NoReserveAmmo : EveReason.None;
        if (failure == EveReason.None)
        {
            context.CancelTimer(timers!.Read(entity).Activation);
            timers.Write(entity, default);
            StartReload(entity, module, row, context);
        }
        ProjectionFacts.Command(definition, context, item, definition.Ship(module.Ship), EntityId.None,
            entity, failure == EveReason.None, failure);
    }

    /// <summary>
    /// Frozen ReloadSystem.Start (rule cycle-end-reserved-reload-v4) from the activation path: an empty
    /// automatic turret reserves charges instead of failing. The turret stays active; its cycle clock is not
    /// touched, so it fires in the same boundary the reload completes.
    /// </summary>
    private void StartReload(EntityId entity, in FittedModule module, in TurretRow row, ModuleContext context)
    {
        var count = Math.Min(module.ReloadCapacity - row.Ammo, row.Reserve);
        var due = checked(context.TimeUs + module.ReloadDurationUs);
        rows.Write(entity, row with
        {
            Reserve = row.Reserve - count, Reserved = count, ReloadDueUs = due, RetryAtUs = ModuleCycle.NoTime,
        });
        context.Emit((int)EveEvent.ReloadStarted, definition.Ship(module.Ship), EntityId.None, entity, count,
            reason: (int)EveReason.ReloadRule);
        context.Schedule(new(due, EvePhases.Id(EvePhase.PreDecisionReload), entity.Index, context.Id,
            (int)TurretEvent.ReloadDone, entity, 0, 0));
    }

    /// <summary>Frozen ReloadSystem.Finish at Boundary.cs:209, then the turret is due in the same boundary.</summary>
    private void FinishReload(EntityId entity, ModuleContext context)
    {
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        rows.Write(entity, row with { Ammo = row.Ammo + row.Reserved, Reserved = 0, ReloadDueUs = ModuleCycle.NoTime });
        context.Emit((int)EveEvent.ReloadCompleted, definition.Ship(module.Ship), EntityId.None, entity,
            row.Reserved,
            reason: (int)EveReason.ReloadRule);
        if (row.Active) Reschedule(context, entity, row.ReadyAtUs, row.RetryAtUs);
    }
}
