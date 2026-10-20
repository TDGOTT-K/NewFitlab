using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Drones;

namespace NEngine.Rules.Eve.Combat.Space;

internal sealed partial class SpaceModule
{
    private TableWriter<WarpRow> warps = null!;
    private CapacitorApi capacitor = null!;
    private CapacitorCommands warpPayment = null!;

    private void InitializeWarp(ModuleContext context)
    {
        warps = context.CreateTable(new WarpCodec());
        for (var i = 0; i < definition.Ships.Length; i++) warps.Write(definition.Ship(i), default);
        context.Publish(new WarpTravelApi(warps.View));
    }

    private void CancelWarp(EntityId ship, ModuleContext context)
    {
        var row = warps.Read(ship);
        context.CancelTimer(row.Timer);
        if (row.Stage == WarpStage.Preparing)
            context.Emit((int)EveEvent.WarpCancelled, ship, navigation.Read(ship).Target, EntityId.None, 0);
        warps.Write(ship, default);
    }

    private void RequestWarp(in ScheduledEvent item, ModuleContext context)
    {
        var ship = item.Data.Entity;
        var target = definition.Ship((int)item.Data.Token);
        var defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var reason = !defense.InSpace(ship) ? EveReason.EntityNotInSpace
            : !defense.InSpace(target) ? EveReason.TargetUnavailable
            : !fitted.WarpTravelSupported(ship) || HasDeployedDrones(ship, context) ? EveReason.UnsupportedMechanism
            : WarpGeometry(ship, target, item.Data.Value, context.TimeUs).Distance is < WarpTravel.MinimumDistance
                or > WarpTravel.MaximumDistance
                ? EveReason.WarpTooShort : EveReason.None;
        ProjectionFacts.Command(definition, context, item, ship, target, EntityId.None,
            reason == EveReason.None, reason);
        if (reason != EveReason.None) return;
        var nav = navigation.Read(ship);
        if (nav.Mode == NavigationMode.Warp && nav.Target == target && nav.Range == item.Data.Value) return;
        Advance(ship, context.TimeUs);
        context.CancelTimer(nav.Guidance);
        CancelWarp(ship, context);
        navigation.Write(ship, new(NavigationMode.Warp, target, item.Data.Value));
        warps.Write(ship, new(WarpStage.Preparing, default, 0, 0, 0, default, item.Data.OrderKey));
        SetNavigationThrust(ship, context.TimeUs, defense);
        context.Emit((int)EveEvent.WarpRequested, ship, target, EntityId.None, item.Data.Value);
        ScheduleWarp(ship, context);
    }

    private bool HasDeployedDrones(EntityId ship, ModuleContext context)
    {
        if (!definition.HasDrones) return false;
        var drones = context.Api<DroneApi>(EveModules.Id(EveModule.Drones));
        for (var d = 0; d < definition.Drones.Length; d++)
            if (definition.Ship(definition.Drones[d].Owner) == ship && drones.InSpace(definition.Drone(d)))
                return true;
        return false;
    }

    // The approved target offset maps to the near-side point on the departure approach ray.
    // Recomputed while preparing; captured once at departure, never chases a target during transit.
    private (Vec3 Direction, Vec3 Endpoint, double Distance) WarpGeometry(EntityId ship, EntityId target,
        double offset, long now)
    {
        var source = Sample(ship, now).Position;
        var destination = Sample(target, now).Position;
        var delta = destination - source;
        var length = delta.Length();
        var direction = length == 0 ? Vec3.Zero : delta * (1 / length);
        return (direction, destination - direction * offset, length - offset);
    }

    private void ScheduleWarp(EntityId ship, ModuleContext context)
    {
        var timer = context.ScheduleTimer(new((context.TimeUs / 100_000 + 1) * 100_000,
            EvePhases.Id(EvePhase.PreDecisionRepair), long.MaxValue, context.Id, 9, ship, 0, 0));
        warps.Write(ship, warps.Read(ship) with { Timer = timer });
    }

    private void PrepareWarp(in ScheduledEvent item, ModuleContext context)
    {
        var ship = item.Data.Entity;
        var warp = warps.Read(ship);
        if (warp.Stage != WarpStage.Preparing) return;
        var nav = navigation.Read(ship);
        var defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        if (!defense.InSpace(ship) || !defense.InSpace(nav.Target))
        { FailWarp(ship, context, EveReason.TargetUnavailable); return; }
        if (HasDeployedDrones(ship, context))
        { FailWarp(ship, context, EveReason.UnsupportedMechanism); return; }
        var route = WarpGeometry(ship, nav.Target, nav.Range, context.TimeUs);
        if (route.Distance < WarpTravel.MinimumDistance || route.Distance > WarpTravel.MaximumDistance)
        { FailWarp(ship, context, EveReason.WarpTooShort); return; }
        var body = Sample(ship, context.TimeUs);
        if (fitted.WarpStatus(ship) > 0 || !WarpTravel.Ready(body.Velocity, route.Direction, fitted.MaxSpeed(ship)))
        {
            Advance(ship, context.TimeUs);
            SetNavigationThrust(ship, context.TimeUs, defense);
            ScheduleWarp(ship, context);
            return;
        }
        var cost = WarpTravel.Cost(fitted.Mass(ship), fitted.WarpCost(ship), route.Distance);
        if (!double.IsFinite(cost) || cost < 0) throw new ArithmeticException("Invalid settled warp cost.");
        if (capacitor.Amount(ship, context.TimeUs) < cost)
        { FailWarp(ship, context, EveReason.InsufficientCapacitor); return; }
        var duration = WarpTravel.DurationUs(route.Distance, fitted.WarpSpeed(ship), fitted.MaxSpeed(ship));
        var arrival = checked(context.TimeUs + duration);
        warpPayment.Spend(ship, EntityId.None, cost);
        Advance(ship, context.TimeUs);
        rows.Write(ship, new(body.Position, Vec3.Zero));
        controls.Write(ship, new(Vec3.Zero, context.TimeUs));
        var timer = context.ScheduleTimer(new(arrival, EvePhases.Id(EvePhase.PreDecisionRepair),
            long.MinValue + 2, context.Id, 10, ship, 0, 0));
        warps.Write(ship, warp with { Stage = WarpStage.InTransit, Endpoint = route.Endpoint,
            DepartUs = context.TimeUs, ArriveUs = arrival, PaidGJ = cost, Timer = timer });
        var leftSpace = new CommandData(ship, ship, EntityId.None, 1, (long)EveReason.TargetUnavailable, 0);
        context.Send(EveModules.Id(EveModule.Targeting), leftSpace);
        context.Send(EveModules.Id(EveModule.Turrets), leftSpace);
        if (definition.HasDrones) context.Send(EveModules.Id(EveModule.Drones), leftSpace);
        CycleLifecycle.Notify(definition, fitted, context, ship);
        context.Emit((int)EveEvent.WarpPaid, ship, nav.Target, EntityId.None, cost);
        context.Emit((int)EveEvent.WarpDeparted, ship, nav.Target, EntityId.None, duration);
    }

    private void FailWarp(EntityId ship, ModuleContext context, EveReason reason)
    {
        Advance(ship, context.TimeUs);
        context.Emit((int)EveEvent.WarpFailed, ship, navigation.Read(ship).Target, EntityId.None, 0,
            reason: (int)reason);
        warps.Write(ship, warps.Read(ship) with { Stage = WarpStage.Failed, Timer = default });
        navigation.Write(ship, new(NavigationMode.Stop, EntityId.None, 0));
        controls.Write(ship, new(Vec3.Zero, context.TimeUs));
    }

    private void ArriveWarp(in ScheduledEvent item, ModuleContext context)
    {
        var ship = item.Data.Entity;
        var warp = warps.Read(ship);
        var target = navigation.Read(ship).Target;
        rows.Write(ship, new(warp.Endpoint, Vec3.Zero));
        controls.Write(ship, new(Vec3.Zero, context.TimeUs));
        navigation.Write(ship, new(NavigationMode.Stop, EntityId.None, 0));
        warps.Write(ship, warp with { Stage = WarpStage.Arrived, Timer = default });
        context.Emit((int)EveEvent.WarpArrived, ship, target, EntityId.None, 0);
    }
}
