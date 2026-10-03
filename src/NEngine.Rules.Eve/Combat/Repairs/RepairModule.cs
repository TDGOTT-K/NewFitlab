using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Defense;

namespace NEngine.Rules.Eve.Combat.Repairs;

/// <summary>
/// One local repairer (row index = module entity). A paid cycle holds its pending completion here, with the
/// amount sampled at activation (frozen AmountSampling=activation), so nothing is re-derived from history.
/// </summary>
public readonly record struct RepairRow(
    bool Active, long ReadyAtUs, long RetryAtUs, long Activations, long PendingCause, long PendingDueUs,
    double PendingAmount);

internal sealed class RepairCodec : IRowCodec<RepairRow>
{
    public void Write(StateWriter writer, in RepairRow row)
    {
        writer.Int32(row.Active ? 1 : 0);
        writer.Int64(row.ReadyAtUs);
        writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations);
        writer.Int64(row.PendingCause);
        writer.Int64(row.PendingDueUs);
        writer.Double(row.PendingAmount);
    }
}

public sealed class RepairApi(ITableView<RepairRow> rows)
{
    public RepairRow Read(EntityId module) => rows.Read(module);
}

internal enum RepairEvent { Activate = 1, Complete = 2 }

/// <summary>
/// Local self repair (frozen RepairMechanism + RepairSystem, rule paid-repair-cycle-v7). Exemplar for every
/// "pay now, apply later" mechanism: the completion is a queue event, never a scan of pending lists.
/// Remote repair, falloff, ancillary and mutadaptive variants extend this directory, not the kernel.
/// </summary>
public sealed class RepairFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Repairs);
    public ISimulationModule Create() => new RepairModule(definition);
}

internal sealed partial class RepairModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<RepairRow> rows = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands capacitorCommands = null!;
    private DefenseCommands defenseCommands = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new RepairCodec());
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.Kind != ModuleKind.LocalRepair) continue;
            var entity = definition.Module(m);
            rows.Write(entity, new RepairRow(module.Active, 0, ModuleCycle.NoTime, 0, -1, ModuleCycle.NoTime, 0));
            if (module.Active)
                context.Schedule(ModuleCycle.Activation(context.Id, entity, 0, (int)RepairEvent.Activate));
        }
        context.Publish(new RepairApi(rows.View));
    }

    public void Bind(ModuleContext context)
    {
        capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        capacitorCommands = CapacitorCommands.Bind(context);
        defenseCommands = DefenseCommands.Bind(context);
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        if ((RepairEvent)item.Data.Code == RepairEvent.Complete) Complete(item.Data.Entity, context);
        else Activate(item.Data.Entity, context);
    }

    public void Apply(in DeferredCommand command, ModuleContext context) { }
    public void Settle(ModuleContext context) { }
}
