using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Sample;

/// <summary>Executable contract sample, not an EVE mechanic or combat acceptance fixture.</summary>
public sealed class AccumulatorFactory(ModuleId id, ModuleId receiver) : IModuleFactory
{
    public ModuleId Id => id;
    public ISimulationModule Create() => new AccumulatorModule(receiver);
}

public readonly record struct AccumulatorRow(double Value, long Applied);

internal sealed class AccumulatorCodec : IRowCodec<AccumulatorRow>
{
    public void Write(StateWriter writer, in AccumulatorRow row)
    {
        writer.Double(row.Value);
        writer.Int64(row.Applied);
    }
}

internal sealed class AccumulatorModule(ModuleId receiver) : ISimulationModule
{
    private readonly ModuleId receiver = receiver;
    private TableWriter<AccumulatorRow> rows = null!;

    public void Initialize(ModuleContext context) => rows = context.CreateTable(new AccumulatorCodec());
    public void Bind(ModuleContext context) { }

    public void Handle(in ScheduledEvent item, ModuleContext context) =>
        context.Send(receiver, new(item.Data.Entity, item.Data.Entity, EntityId.None, item.Data.Code, item.Data.Token,
            item.Data.Value));

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        var old = rows.Read(command.Data.Target);
        rows.Write(command.Data.Target, new AccumulatorRow(old.Value + command.Data.Value, old.Applied + 1));
    }

    public void Settle(ModuleContext context) { }
}
