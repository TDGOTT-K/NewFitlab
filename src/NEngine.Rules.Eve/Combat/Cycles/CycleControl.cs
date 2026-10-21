using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Rules.Eve.Combat.Cycles;

/// <summary>Run intent and repeat configuration are independent of the paid cycle's lifetime.</summary>
public readonly record struct CycleControlRow(bool DesiredActive, bool AutoRepeat, long StartUs, long EndUs);

internal sealed class CycleControlCodec : IRowCodec<CycleControlRow>
{
    public void Write(StateWriter writer, in CycleControlRow row)
    {
        writer.Int32(row.DesiredActive ? 1 : 0); writer.Int32(row.AutoRepeat ? 1 : 0);
        writer.Int64(row.StartUs); writer.Int64(row.EndUs);
    }
}

public sealed class CycleControlApi(ITableView<CycleControlRow> rows)
{
    public CycleControlRow Read(EntityId module) => rows.Read(module);
}

/// <summary>
/// Per-owner control adapter. The underlying owner still pays, delivers, retries and schedules its cycles.
/// Old capture slices keep their exact tables/events; live sessions use the approved #539 control model.
/// </summary>
internal sealed class CycleControl(CombatDefinition definition, ISimulationModule owner) : ISimulationModule
{
    internal const int SetAutoRepeat = 93;
    private TableWriter<CycleControlRow> rows = null!;
    private FittedApi fitted = null!;
    private ThermalApi thermal = null!;

    internal static ISimulationModule Wrap(CombatDefinition definition, ISimulationModule owner) =>
        definition.LiveControls ? new CycleControl(definition, owner) : owner;

    public void Initialize(ModuleContext context)
    {
        owner.Initialize(context);
        rows = context.CreateTable(new CycleControlCodec());
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.IsDroneWeapon || EveModules.Id(ReplayControls.Owner(module.Kind)) != context.Id) continue;
            rows.Write(definition.Module(m), new(module.Active, true, -1, -1));
        }
        context.Publish(new CycleControlApi(rows.View));
    }

    public void Bind(ModuleContext context)
    {
        owner.Bind(context);
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        thermal = context.Api<ThermalApi>(EveModules.Id(EveModule.Fitted));
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        var module = fitted.Resolve(entity);
        var row = rows.Read(entity);
        var before = CycleReadout.Read(context, module.Kind, entity);
        var stop = StopCode(module.Kind);
        var start = StartCode(module.Kind);
        var code = item.Data.Code;
        if (!module.Online && code == start)
        {
            ProjectionFacts.Command(definition, context, item, definition.Ship(module.Ship),
                EntityId.None, entity, false, EveReason.ModuleOffline);
            return;
        }
        if (thermal.Burned(entity) && code != stop && code != SetAutoRepeat)
        {
            if (code == start)
                ProjectionFacts.Command(definition, context, item, definition.Ship(module.Ship),
                    EntityId.None, entity, false, EveReason.ModuleBurnedOut);
            return;
        }
        if (code == SetAutoRepeat)
        {
            row = row with { AutoRepeat = item.Data.Token != 0 };
            rows.Write(entity, row);
            ProjectionFacts.Command(definition, context, item, definition.Ship(module.Ship),
                EntityId.None, entity);
            if (!row.AutoRepeat && before.Active && row.EndUs <= context.TimeUs)
                Stop(item, stop, context);
            return;
        }
        if (code == stop)
        {
            rows.Write(entity, row with { DesiredActive = false });
            if (before.Active && row.EndUs > context.TimeUs)
            {
                ProjectionFacts.Command(definition, context, item, definition.Ship(module.Ship),
                    EntityId.None, entity);
                return;
            }
        }
        if (code == 1 && row.EndUs >= 0 && row.EndUs <= context.TimeUs
            && (!row.DesiredActive || !row.AutoRepeat))
        {
            Stop(item, stop, context);
            return;
        }
        var acceptedStart = code == start && (module.Kind is not (ModuleKind.Turret or ModuleKind.Missile)
            || Turrets.TurretModule.RetargetFailure(definition, context, entity, (int)item.Data.Token)
                == EveReason.None);
        owner.Handle(item, context);
        var after = CycleReadout.Read(context, module.Kind, entity);
        row = rows.Read(entity);
        if (acceptedStart && after.Active)
            row = row with { DesiredActive = true,
                StartUs = row.EndUs <= context.TimeUs ? -1 : row.StartUs,
                EndUs = row.EndUs <= context.TimeUs ? -1 : row.EndUs };
        if (!after.Active) row = row with { DesiredActive = false };
        if (after.Active != before.Active) ActiveGuard(entity, after.Active, false, context);
        if (after.Activations > before.Activations)
        {
            row = row with { StartUs = context.TimeUs, EndUs = after.ReadyUs };
            context.Send(EveModules.Id(EveModule.Fitted), new(definition.Ship(module.Ship),
                definition.Ship(module.Ship), entity, FittedModuleState.ThermalStart, after.ReadyUs, 0));
        }
        rows.Write(entity, row);
    }

    private void Stop(in ScheduledEvent item, int code, ModuleContext context)
    {
        // Not a second command: the request was acknowledged when accepted, not when the cycle ended.
        var completion = item with { Data = item.Data with { Code = code, Value = -2 } };
        owner.Handle(completion, context);
        ActiveGuard(item.Data.Entity, false, false, context);
        var row = rows.Read(item.Data.Entity);
        rows.Write(item.Data.Entity, row with { DesiredActive = false });
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        owner.Apply(command, context);
        // Non-weapon owners receive a specific module; weapons receive a whole-ship removal.
        if (command.Data.Subject != EntityId.None)
        {
            ReconcileRemoval(command.Data.Subject, context);
            return;
        }
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.IsDroneWeapon || EveModules.Id(ReplayControls.Owner(module.Kind)) != context.Id) continue;
            ReconcileRemoval(definition.Module(m), context);
        }
    }

    private void ReconcileRemoval(EntityId entity, ModuleContext context)
    {
        var module = fitted.Resolve(entity);
        if (CycleReadout.Read(context, module.Kind, entity).Active) return;
        // Lifecycle removal ends the cycle, unlike a user stop which retains its paid deadline.
        rows.Write(entity, rows.Read(entity) with { DesiredActive = false, StartUs = -1, EndUs = -1 });
        ActiveGuard(entity, false, true, context);
    }

    private void ActiveGuard(EntityId entity, bool active, bool cancel, ModuleContext context)
    {
        var ship = definition.Ship(definition.ModuleOf(entity).Ship);
        context.Send(EveModules.Id(EveModule.Fitted), new(ship, ship, entity,
            cancel ? FittedModuleState.CancelHeat : FittedModuleState.ActiveGuard, 0, active ? 1 : 0));
    }

    public void Settle(ModuleContext context) => owner.Settle(context);

    private static int StopCode(ModuleKind kind) => kind switch
    {
        ModuleKind.Turret or ModuleKind.Missile => 5,
        ModuleKind.SensorDamp or ModuleKind.TrackingDisruption or ModuleKind.WarpDisruption
            or ModuleKind.StasisWeb or ModuleKind.TargetPainter => 3,
        _ => ReplayControls.Stop,
    };

    private static int StartCode(ModuleKind kind) => kind switch
    {
        ModuleKind.Turret or ModuleKind.Missile => 3,
        ModuleKind.TrackingDisruption or ModuleKind.WarpDisruption
            or ModuleKind.StasisWeb or ModuleKind.TargetPainter => 4,
        _ => ReplayControls.Start,
    };
}
