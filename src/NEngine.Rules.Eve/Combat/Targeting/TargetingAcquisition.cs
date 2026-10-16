using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Targeting;

/// <summary>One pending target's timer and observable anchors; live sessions allocate independent slots.</summary>
public readonly record struct AcquisitionTimer(TimerHandle Completion, EntityId Target,
    long StartUs = 0, long CompleteUs = 0);

internal sealed class AcquisitionCodec(bool includeTimes = false) : IRowCodec<AcquisitionTimer>
{
    public void Write(StateWriter writer, in AcquisitionTimer row)
    {
        writer.Int32(row.Completion.Slot);
        writer.Int64(row.Completion.Generation);
        writer.Entity(row.Target);
        if (includeTimes) { writer.Int64(row.StartUs); writer.Int64(row.CompleteUs); }
    }
}

internal sealed partial class TargetingModule
{
    private TableWriter<AcquisitionTimer>? acquisitions;

    private void CancelAcquisition(EntityId ship, ModuleContext context)
    {
        context.CancelTimer(acquisitions!.Read(ship).Completion);
        acquisitions.Write(ship, new(default, EntityId.None));
    }

    private void ScheduleAcquisition(EntityId ship, EntityId target, long dueUs, long targetOrdinal,
        ModuleContext context)
    {
        CancelAcquisition(ship, context);
        var timer = context.ScheduleTimer(new(dueUs, EvePhases.Id(EvePhase.PreDecisionReload), 0,
            context.Id, 2, ship, targetOrdinal, 0));
        acquisitions!.Write(ship, new(timer, target, context.TimeUs, dueUs));
    }
}
