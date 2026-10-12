using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat.Repairs;

/// <summary>
/// One repairer (row index = module entity). Local amounts are sampled at activation; fitted remote amounts
/// are read from the shared attribute owner at completion. A paid cycle holds its pending completion here.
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

internal enum RepairEvent { Activate = 1, Complete = 2, Start = 3 }

/// <summary>
/// Local self repair (frozen RepairMechanism + RepairSystem, rule paid-repair-cycle-v7). Exemplar for every
/// "pay now, apply later" mechanism: the completion is a queue event, never a scan of pending lists.
/// Ordinary friendly remote repair shares this queue; falloff delivery and special variants are not admitted.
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
    private TargetingApi targeting = null!;
    private SpaceApi space = null!;
    private FittedApi fitted = null!;
    private StationCommands? stationCommands;
    private DefenseApi? defense;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new RepairCodec());
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.Kind is not (ModuleKind.LocalRepair or ModuleKind.RemoteRepair)) continue;
            var entity = definition.Module(m);
            rows.Write(entity, new RepairRow(module.Active, 0, ModuleCycle.NoTime, 0, -1, ModuleCycle.NoTime, 0));
            if (module.Active && (module.HasTarget || module.Kind == ModuleKind.LocalRepair))
                context.Schedule(ModuleCycle.Activation(context.Id, entity, 0, (int)RepairEvent.Activate));
        }
        context.Publish(new RepairApi(rows.View));
    }

    public void Bind(ModuleContext context)
    {
        capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        capacitorCommands = CapacitorCommands.Bind(context);
        defenseCommands = DefenseCommands.Bind(context);
        targeting = context.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        if (definition.ReplayProjection) defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        if (definition.StationLifecycle)
        {
            stationCommands = new(context);
            defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        }
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var control = rows.Read(item.Data.Entity);
        if (ReplayControls.Command(definition, context, item.Data.Entity, item.Data.Code,
            control.Active, ModuleCycle.Due(control.ReadyAtUs, control.RetryAtUs), out var active))
        {
            rows.Write(item.Data.Entity, item.Data.Code == ReplayControls.Death
                ? control with { Active = false, PendingCause = -1, PendingDueUs = -1, PendingAmount = 0 }
                : control with { Active = active,
                    ReadyAtUs = ReplayControls.StartedAt(control.ReadyAtUs, active, context.TimeUs) });
            return;
        }
        if ((RepairEvent)item.Data.Code == RepairEvent.Start)
        {
            var row = rows.Read(item.Data.Entity);
            var ship = definition.Ship(definition.ModuleOf(item.Data.Entity).Ship);
            if (!defense!.InSpace(ship) || row.Active || context.TimeUs < row.ReadyAtUs) return;
            rows.Write(item.Data.Entity, row with { Active = true });
        }
        if ((RepairEvent)item.Data.Code == RepairEvent.Complete) Complete(item.Data.Entity, context);
        else Activate(item.Data.Entity, context);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        if (definition.ReplayProjection) Handle(ReplayControls.Cleanup(context, command), context);
    }
    public void Settle(ModuleContext context) { }
}
