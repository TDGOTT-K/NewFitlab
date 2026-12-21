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

/// <summary>Commands the capacitor module accepts. Other modules never write capacitor rows.</summary>
public enum CapacitorCommand { Spend = 1 }

/// <summary>Read API published to other modules. It reads; it never writes.</summary>
public sealed class CapacitorApi
{
    private readonly CombatDefinition definition;
    private readonly ITableView<CapacitorRow> rows;

    internal CapacitorApi(CombatDefinition definition, ITableView<CapacitorRow> rows)
    {
        this.definition = definition;
        this.rows = rows;
    }

    public double Amount(EntityId ship, long nowUs)
    {
        var row = rows.Read(ship);
        var recharge = definition.ShipOf(ship).Capacitor;
        return Recharge.At(recharge.Capacity, recharge.RechargeSeconds, row.AnchorAmount, row.AnchorUs, nowUs);
    }

    /// <summary>Builds the spend command; the caller sends it to <see cref="EveModule.Capacitor"/>.</summary>
    public static CommandData Spend(EntityId ship, EntityId module, double amount) =>
        new(ship, ship, module, (int)CapacitorCommand.Spend, 0, amount);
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

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new CapacitorCodec());
        for (var i = 0; i < definition.ShipCount; i++)
        {
            var ship = definition.Ship(i);
            rows.Write(ship, new CapacitorRow(definition.ShipOf(ship).CapacitorAmount, 0));
        }
        api = new CapacitorApi(definition, context.ReadTable<CapacitorRow>(context.Id, 0));
        context.Publish(api);
    }

    public void Bind(ModuleContext context) { }
    public void Handle(in ScheduledEvent item, ModuleContext context) { }

    /// <summary>Frozen SpendCapacitor: subtract from the current amount and re-anchor at now.</summary>
    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        var ship = command.Data.Source;
        var amount = command.Data.Value;
        if (amount == 0) return;
        rows.Write(ship, new CapacitorRow(api.Amount(ship, context.TimeUs) - amount, context.TimeUs));
    }

    public void Settle(ModuleContext context) { }
}
