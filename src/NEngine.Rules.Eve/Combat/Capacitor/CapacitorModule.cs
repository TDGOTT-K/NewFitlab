using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Capacitor;

/// <summary>Anchor of one ship's capacitor. Amount at time t is <see cref="Recharge.At"/>.</summary>
public readonly record struct CapacitorRow(double AnchorAmount, long AnchorUs);

internal sealed class CapacitorCodec : IRowCodec<CapacitorRow>
{
    public void Write(StateWriter writer, in CapacitorRow row)
    {
        writer.Double(row.AnchorAmount);
        writer.Int64(row.AnchorUs);
    }
}

/// <summary>Read API published to other modules. It reads; it never writes.</summary>
public sealed class CapacitorApi
{
    private readonly CombatDefinition definition;
    private readonly ITableView<CapacitorRow> rows;
    internal ITableView<StoppedRecharge>? Stopped { get; set; }

    internal CapacitorApi(CombatDefinition definition, ITableView<CapacitorRow> rows)
    {
        this.definition = definition;
        this.rows = rows;
    }

    public double Amount(EntityId ship, long nowUs)
    {
        var row = rows.Read(ship);
        var recharge = definition.Body(ship.Index).Capacitor;
        return Stopped?.Read(ship).Stopped == true ? row.AnchorAmount
            : Recharge.At(recharge.Capacity, recharge.RechargeSeconds, row.AnchorAmount, row.AnchorUs, nowUs);
    }

}

/// <summary>
/// Owns ship capacitors. It schedules nothing: the amount is analytic between anchors, so no per-tick work
/// exists. This is the pattern for every passive resource (shield recharge works the same way).
/// </summary>
public sealed class CapacitorFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Capacitor);
    public ISimulationModule Create() => new CapacitorModule(definition);
}

internal sealed class CapacitorModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<CapacitorRow> rows = null!;
    private CapacitorApi api = null!;
    private TableWriter<StoppedRecharge>? stopped;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new CapacitorCodec());
        for (var i = 0; i < definition.BodyCount; i++)
            rows.Write(definition.BodyEntity(i), new CapacitorRow(definition.Body(i).CapacitorAmount, 0));
        api = new CapacitorApi(definition, rows.View);
        if (definition.DestructionLifecycle)
        {
            stopped = context.CreateTable(new StoppedRechargeCodec());
            api.Stopped = stopped.View;
        }
        context.Publish(api);
    }

    public void Bind(ModuleContext context) { }
    public void Handle(in ScheduledEvent item, ModuleContext context) { }

    /// <summary>Frozen SpendCapacitor: subtract from the current amount and re-anchor at now.</summary>
    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (command.Data.Code == Destruction.Command)
        {
            var destroyed = command.Data.Target;
            rows.Write(destroyed, new(api.Amount(destroyed, context.TimeUs), context.TimeUs));
            stopped!.Write(destroyed, new(true));
            return;
        }
        var kind = (CapacitorCommand)command.Data.Code;
        if (kind is not (CapacitorCommand.Spend or CapacitorCommand.Gain))
            throw new KernelFaultException(KernelFault.Registration);
        var ship = command.Data.Target;
        var amount = command.Data.Value;
        if (amount == 0) return;
        var delta = kind == CapacitorCommand.Gain ? amount : -amount;
        rows.Write(ship, new CapacitorRow(api.Amount(ship, context.TimeUs) + delta, context.TimeUs));
    }

    public void Settle(ModuleContext context) { }
}
