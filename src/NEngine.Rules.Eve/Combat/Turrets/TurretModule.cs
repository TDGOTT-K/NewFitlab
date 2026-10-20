using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Missiles;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat.Turrets;

/// <summary>
/// Mutable state of one fitted turret (row index = module entity). Everything that affects future behavior
/// is here, so snapshots and hashes cover it automatically.
/// </summary>
public readonly record struct TurretRow(
    bool Active, int Target, long ReadyAtUs, long RetryAtUs, long Activations,
    int Ammo, int Reserve, int Reserved, long ReloadDueUs, long Consumed);

internal sealed class TurretCodec : IRowCodec<TurretRow>
{
    public void Write(StateWriter writer, in TurretRow row)
    {
        writer.Int32(row.Active ? 1 : 0);
        writer.Int32(row.Target);
        writer.Int64(row.ReadyAtUs);
        writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations);
        writer.Int32(row.Ammo);
        writer.Int32(row.Reserve);
        writer.Int32(row.Reserved);
        writer.Int64(row.ReloadDueUs);
        writer.Int64(row.Consumed);
    }
}

public sealed class TurretApi(ITableView<TurretRow> rows)
{
    public TurretRow Read(EntityId module) => rows.Read(module);
}

/// <summary>Queue event codes of this module. Each turret has at most one pending event of each kind.</summary>
internal enum TurretEvent { Activate = 1, ReloadDone = 2, Retarget = 3, Reload = 4 }

/// <summary>
/// Hybrid/projectile turrets (frozen DirectMechanism with Turret settings, plus per-activation ammunition and
/// cycle-end reload). Exemplar for every cycling weapon: the module schedules its own next activation, so
/// a boundary only touches turrets that are actually due. It never writes another module's state:
/// capacitor payment and damage are commands, targets are read through published APIs.
/// </summary>
public sealed class TurretFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Turrets);
    public ISimulationModule Create() => new TurretModule(definition);
}

internal sealed partial class TurretModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<TurretRow> rows = null!;
    private CapacitorApi capacitor = null!;
    private DefenseApi defense = null!;
    private SpaceApi space = null!;
    private TargetingApi targeting = null!;
    private FittedApi fitted = null!;
    private CapacitorCommands capacitorCommands = null!;
    private DefenseCommands defenseCommands = null!;
    private MissileCommands? missileCommands;
    private StationCommands? stationCommands;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new TurretCodec());
        if (definition.DestructionLifecycle || definition.ReloadLifecycle || definition.StationLifecycle
            || definition.ReplayProjection)
            timers = context.CreateTable(new TurretTimerCodec());
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.Kind is not (ModuleKind.Turret or ModuleKind.Missile)) continue;
            if (module.IsDroneWeapon) continue;
            var entity = definition.Module(m);
            rows.Write(entity, new TurretRow(module.Active, module.Target, 0, ModuleCycle.NoTime, 0,
                module.Ammo, module.ReloadReserve, 0, ModuleCycle.NoTime, 0));
            if (module.Active && module.HasTarget)
                ScheduleActivation(context, entity, 0);
        }
        context.Publish(new TurretApi(rows.View));
    }

    public void Bind(ModuleContext context)
    {
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        targeting = context.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        capacitorCommands = CapacitorCommands.Bind(context);
        defenseCommands = DefenseCommands.Bind(context);
        if (definition.StationLifecycle) stationCommands = new(context);
        for (var i = 0; i < definition.Modules.Length; i++)
            if (definition.Modules[i].Kind == ModuleKind.Missile)
            {
                missileCommands = MissileCommands.Bind(context);
                break;
            }
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        if (definition.ReplayProjection && item.Data.Code == 5)
        {
            ReplayControls.Deactivated(definition, context, item.Data.Entity, rows.Read(item.Data.Entity).Active);
            Stop(item.Data.Entity, context);
            ref readonly var module = ref definition.ModuleOf(item.Data.Entity);
            ProjectionFacts.Command(definition, context, item, definition.Ship(module.Ship), EntityId.None,
                item.Data.Entity);
            return;
        }
        if ((TurretEvent)item.Data.Code == TurretEvent.Retarget)
            Retarget(item, context);
        else if ((TurretEvent)item.Data.Code == TurretEvent.Reload) Reload(item, context);
        else if ((TurretEvent)item.Data.Code == TurretEvent.ReloadDone) FinishReload(item.Data.Entity, context);
        else Activate(item.Data.Entity, context);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            ref readonly var module = ref definition.Modules[i];
            if (module.Kind is not (ModuleKind.Turret or ModuleKind.Missile) || module.IsDroneWeapon) continue;
            var entity = definition.Module(i);
            if (command.Data.Subject != EntityId.None && command.Data.Subject != entity) continue;
            var row = rows.Read(entity);
            var sourceRemoved = definition.Ship(module.Ship) == command.Data.Target;
            // Docking also removes incoming cycles. Destruction retains its established weapon semantics.
            var targetDocked = definition.LiveControls && command.Data.Code == 1 && row.Target >= 0
                && definition.Ship(row.Target) == command.Data.Target;
            if (!sourceRemoved && !targetDocked) continue;
            if (definition.LiveControls && command.Data.Code == 1)
                ReplayControls.Deactivated(definition, context, entity, row.Active);
            Stop(entity, context);
        }
    }
    public void Settle(ModuleContext context) { }
}
