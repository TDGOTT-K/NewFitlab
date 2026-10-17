using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Cycles;

namespace NEngine.Rules.Eve.Combat.Turrets;

/// <summary>C5-only cancellation state; older slice snapshots and hashes retain their existing tables.</summary>
internal readonly record struct TurretTimer(TimerHandle Activation);

internal sealed class TurretTimerCodec : IRowCodec<TurretTimer>
{
    public void Write(StateWriter writer, in TurretTimer row)
    {
        writer.Int32(row.Activation.Slot);
        writer.Int64(row.Activation.Generation);
    }
}

internal sealed partial class TurretModule
{
    private TableWriter<TurretTimer>? timers;

    internal static EveReason RetargetFailure(CombatDefinition definition, ModuleContext context,
        EntityId entity, int targetOrdinal)
    {
        var module = definition.ModuleOf(entity);
        var ship = definition.Ship(module.Ship);
        var target = definition.Ship(targetOrdinal);
        var defense = context.Api<Defense.DefenseApi>(EveModules.Id(EveModule.Defense));
        var row = context.Api<TurretApi>(EveModules.Id(EveModule.Turrets)).Read(entity);
        return !defense.InSpace(ship) ? EveReason.EntityDestroyed
            : row.ReloadDueUs != ModuleCycle.NoTime ? EveReason.ReloadInProgress
            : !defense.InSpace(target) ? EveReason.TargetUnavailable
            : context.Api<Targeting.TargetingApi>(EveModules.Id(EveModule.Targeting))
                .Failure(ship, target, context.TimeUs);
    }

    private void ScheduleActivation(ModuleContext context, EntityId entity, long timeUs)
    {
        var timer = context.ScheduleTimer(
            ModuleCycle.Activation(context.Id, entity, timeUs, (int)TurretEvent.Activate));
        if (timers is not null) timers.Write(entity, new(timer));
    }

    private void Stop(EntityId entity, ModuleContext context)
    {
        var row = rows.Read(entity);
        rows.Write(entity, row with { Active = false, Target = -1, RetryAtUs = ModuleCycle.NoTime });
        context.CancelTimer(timers!.Read(entity).Activation);
        timers.Write(entity, default);
    }

    private void Retarget(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        var targetOrdinal = (int)item.Data.Token;
        ref readonly var module = ref definition.ModuleOf(entity);
        var ship = definition.Ship(module.Ship);
        var target = definition.Ship(targetOrdinal);
        var row = rows.Read(entity);
        var failure = RetargetFailure(definition, context, entity, targetOrdinal);
        ProjectionFacts.Command(definition, context, item, ship, target, entity, failure == EveReason.None, failure);
        if (failure != EveReason.None) return;
        context.CancelTimer(timers!.Read(entity).Activation);
        rows.Write(entity, row with { Active = true, Target = targetOrdinal, RetryAtUs = ModuleCycle.NoTime });
        ScheduleActivation(context, entity, System.Math.Max(context.TimeUs, row.ReadyAtUs));
    }
}
