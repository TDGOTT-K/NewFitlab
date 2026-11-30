using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;

namespace NEngine.Rules.Eve.Combat.Space;

public readonly record struct SmartbombCycle(long StartUs, long EndUs);

internal sealed class SmartbombCodec : IRowCodec<SmartbombCycle>
{
    public void Write(StateWriter writer, in SmartbombCycle row)
    {
        writer.Int64(row.StartUs);
        writer.Int64(row.EndUs);
    }
}

public sealed class SmartbombApi(ITableView<SmartbombCycle> rows)
{
    public SmartbombCycle Read(EntityId module) => rows.Read(module);
}

internal sealed partial class SpaceModule
{
    private const int PaySmartbomb = 21;
    private TableWriter<SmartbombCycle>? smartbombs;

    private void InitializeSmartbombs(ModuleContext context)
    {
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.Kind != ModuleKind.Smartbomb) continue;
            smartbombs ??= context.CreateTable(new SmartbombCodec());
            var entity = definition.Module(m);
            smartbombs.Write(entity, default);
            if (module.Active)
                context.Schedule(new(0, EvePhases.Id(EvePhase.OrdinaryActivation), entity.Index,
                    context.Id, PaySmartbomb, entity, 0, -2));
        }
        if (smartbombs is not null) context.Publish(new SmartbombApi(smartbombs.View));
    }

    private void HandleSmartbomb(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        var module = fitted.Resolve(entity);
        var ship = definition.Ship(module.Ship);
        var time = context.TimeUs;
        var cycling = smartbombs!.Read(entity).EndUs > time;
        if (item.Data.Code == ReplayControls.Start)
        {
            context.Schedule(item.Data with { Phase = EvePhases.Id(EvePhase.OrdinaryActivation), Code = PaySmartbomb });
            return;
        }
        if (item.Data.Code == ReplayControls.Stop)
        {
            ProjectionFacts.Command(definition, context, item, ship, EntityId.None, entity, !cycling,
                cycling ? EveReason.CycleInProgress : EveReason.None);
            return;
        }
        var defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var reason = !defense.InSpace(ship) ? EveReason.EntityNotInSpace : !module.Online ? EveReason.ModuleOffline
            : thermal.Burned(entity) ? EveReason.ModuleBurnedOut : cycling ? EveReason.CycleInProgress
            : capacitor.Amount(ship, time) < module.CapacitorCost ? EveReason.InsufficientCapacitor : EveReason.None;
        ProjectionFacts.Command(definition, context, item, ship, EntityId.None, entity, reason == EveReason.None,
            reason);
        if (reason != EveReason.None) return;
        warpPayment.Spend(ship, entity, module.CapacitorCost);
        smartbombs.Write(entity, new(time, checked(time + module.CycleUs)));
        var cause = context.Emit((int)EveEvent.Activated, ship, EntityId.None, entity, module.CapacitorCost);
        var origin = Sample(ship, time).Position;
        for (var i = 0; i < definition.Ships.Length; i++)
        {
            var target = definition.Ship(i);
            if (target == ship || !defense.InSpace(target)) continue;
            if (RadialPulse.Includes(Sample(target, time).Position - origin, module.Range))
                pulseDamage!.Damage(ship, target, entity, cause, module.Damage, module.Profile);
        }
    }
}
