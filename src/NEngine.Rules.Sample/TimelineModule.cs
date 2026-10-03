using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Sample;

public enum TimelineInput : byte { Arm, Cancel, Add, Fire }
public enum TimelineOutput : byte { Armed, Cancelled, CancelMissed, Changed }
public readonly record struct TimelineRow(double Value, TimerHandle Timer, long LastEvent);

public sealed class TimelineFactory(ModuleId id, int initialEntities) : IModuleFactory
{
    public ModuleId Id => id;
    public ISimulationModule Create() => new TimelineModule(initialEntities);
}

internal sealed class TimelineCodec : IRowCodec<TimelineRow>
{
    public void Write(StateWriter writer, in TimelineRow row)
    {
        writer.Double(row.Value);
        writer.Int32(row.Timer.Slot);
        writer.Int64(row.Timer.Generation);
        writer.Int64(row.LastEvent);
    }
}

/// <summary>Executable timer/output/replay contract, not a game mechanic or public user command language.</summary>
internal sealed class TimelineModule(int initialEntities) : ISimulationModule
{
    private TableWriter<TimelineRow> rows = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new TimelineCodec());
        for (var i = 0; i < initialEntities; i++) rows.Write(new(i, 0), new TimelineRow(0, default, -1));
    }

    public void Bind(ModuleContext context) { }
    public void Apply(in DeferredCommand command, ModuleContext context) { }
    public void Settle(ModuleContext context) { }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        var row = rows.Read(entity);
        TimelineOutput code;
        switch ((TimelineInput)item.Data.Code)
        {
            case TimelineInput.Arm:
                context.CancelTimer(row.Timer);
                row = row with { Timer = context.ScheduleTimer(item.Data with
                {
                    TimeUs = item.Data.Token, Code = (int)TimelineInput.Fire
                }) };
                code = TimelineOutput.Armed;
                break;
            case TimelineInput.Cancel:
                code = context.CancelTimer(row.Timer) ? TimelineOutput.Cancelled : TimelineOutput.CancelMissed;
                row = row with { Timer = default };
                break;
            case TimelineInput.Add:
            case TimelineInput.Fire:
                row = row with { Value = row.Value + item.Data.Value };
                code = TimelineOutput.Changed;
                break;
            default: throw new KernelFaultException(KernelFault.Registration);
        }
        var last = context.Emit((int)code, entity, EntityId.None, EntityId.None, row.Value, row.LastEvent);
        row = row with { LastEvent = last };
        rows.Write(entity, row);
    }
}
