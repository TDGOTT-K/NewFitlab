using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Targeting;

internal readonly record struct LockSlot(int Target, bool Locked, AcquisitionTimer Pending)
{
    internal static LockSlot Empty => new(-1, false, new(default, EntityId.None));
}

internal sealed class LockSlotCodec : IRowCodec<LockSlot>
{
    public void Write(StateWriter writer, in LockSlot row)
    {
        writer.Int32(row.Target); writer.Int32(row.Locked ? 1 : 0);
        writer.Int32(row.Pending.Completion.Slot); writer.Int64(row.Pending.Completion.Generation);
        writer.Entity(row.Pending.Target); writer.Int64(row.Pending.StartUs); writer.Int64(row.Pending.CompleteUs);
    }
}

internal sealed partial class TargetingModule
{
    private TableWriter<LockSlot>[]? slots;

    private void InitializeSlots(ModuleContext context)
    {
        var capacity = 0;
        for (var i = 0; i < definition.Ships.Length; i++)
            capacity = Math.Max(capacity, Math.Min(checked((int)(definition.Ships[i].Fitted?.LockStorageCapacity
                ?? definition.BodyCount - 1)), definition.BodyCount - 1));
        slots = new TableWriter<LockSlot>[capacity];
        var views = new ITableView<LockSlot>[capacity];
        for (var slot = 0; slot < capacity; slot++)
        {
            slots[slot] = context.CreateTable(new LockSlotCodec());
            views[slot] = slots[slot].View;
            for (var i = 0; i < definition.BodyCount; i++)
            {
                var targets = definition.Body(i).LockedTargets;
                slots[slot].Write(definition.BodyEntity(i), slot < targets.Length
                    ? new(targets[slot], true, new(default, EntityId.None)) : LockSlot.Empty);
            }
        }
        api.Slots = views;
    }

    private void HandleSlots(in ScheduledEvent item, ModuleContext context)
    {
        var source = item.Data.Entity;
        var target = definition.Ship((int)item.Data.Token);
        var existing = Find(source, target.Index);
        if (item.Data.Code == 3)
        {
            if (existing >= 0) Release(source, existing, EveReason.SourceDeactivated, context);
            ProjectionFacts.Command(definition, context, item, source, target, EntityId.None);
            return;
        }
        var reason = api.Failure(source, target, context.TimeUs);
        if (reason == EveReason.TargetNotLocked) reason = EveReason.None;
        if (item.Data.Code == 2)
        {
            var index = checked((int)item.Data.Value);
            var row = slots![index].Read(source);
            if (row.Target != target.Index || row.Locked) return;
            if (reason != EveReason.None) { Release(source, index, reason, context); return; }
            slots[index].Write(source, row with { Locked = true, Pending = new(default, EntityId.None) });
            context.Emit((int)ProjectionFact.LockCompleted, source, target, EntityId.None, 0);
            return;
        }
        if (reason == EveReason.None) reason = api.AcquisitionFailure(source, target);
        ProjectionFacts.Command(definition, context, item, source, target, EntityId.None,
            reason == EveReason.None, reason);
        if (reason != EveReason.None || existing >= 0) return;
        stationCommands?.EndProtection(source);
        var slot = Find(source, -1);
        var duration = checked((long)Math.Ceiling(fitted.LockDurationSeconds(source, target) * 1_000_000));
        var due = checked(context.TimeUs + duration);
        var timer = context.ScheduleTimer(new(due, EvePhases.Id(EvePhase.PreDecisionReload), 0,
            context.Id, 2, source, item.Data.Token, slot));
        slots![slot].Write(source, new(target.Index, false, new(timer, target, context.TimeUs, due)));
        context.Emit((int)ProjectionFact.LockStarted, source, target, EntityId.None, duration);
    }

    private int Find(EntityId source, int target)
    {
        for (var slot = 0; slot < slots!.Length; slot++)
            if (slots[slot].Read(source).Target == target) return slot;
        return -1;
    }

    private void Release(EntityId source, int index, EveReason reason, ModuleContext context)
    {
        var row = slots![index].Read(source);
        context.CancelTimer(row.Pending.Completion);
        slots[index].Write(source, LockSlot.Empty);
        if (reason != EveReason.SourceDeactivated)
            context.Emit((int)EveEvent.LockLost, source, new(row.Target, 0), EntityId.None, 0, reason: (int)reason);
    }

    private void ApplySlots(in DeferredCommand command, ModuleContext context)
    {
        if (command.Data.Code == 2)
        {
            var index = Find(command.Data.Source, command.Data.Target.Index);
            if (index >= 0) Release(command.Data.Source, index, EveReason.OutOfRange, context);
            return;
        }
        var lost = command.Data.Target;
        var reason = command.Data.Token == (long)EveReason.TargetUnavailable
            ? EveReason.TargetUnavailable : EveReason.TargetDestroyed;
        for (var i = 0; i < definition.Ships.Length; i++)
        {
            var source = definition.Ship(i);
            for (var slot = 0; slot < slots!.Length; slot++)
            {
                var row = slots[slot].Read(source);
                if (row.Target >= 0 && (source == lost || row.Target == lost.Index))
                    Release(source, slot, source == lost ? EveReason.SourceUnavailable
                        : reason, context);
            }
        }
    }
}
