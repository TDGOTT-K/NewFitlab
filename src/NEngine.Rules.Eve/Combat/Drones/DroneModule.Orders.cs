using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Rules.Eve.Combat.Drones;

internal sealed partial class DroneModule
{
    private TargetingApi targeting = null!;

    private void Order(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        ref readonly var drone = ref definition.Drones[definition.DroneOrdinal(entity)];
        var owner = definition.Ship(drone.Owner);
        var row = rows.Read(entity);
        var body = space.Read(entity);
        if (row.Status is DroneStatus.Deployed or DroneStatus.Returning or DroneStatus.Abandoned)
            body = DroneMotion.Sample(row.Motion, drone.Parameters, context.TimeUs);
        row = row with { AnchorUs = context.TimeUs };
        var order = item.Data.Code == 3 ? DroneOrder.ReturnToBay : (DroneOrder)item.Data.Code;
        var target = order == DroneOrder.Engage && item.Data.Token >= 0
            ? definition.Ship((int)item.Data.Token) : EntityId.None;
        var reason = OrderFailure(drone, row, order, target, body);
        if (reason == EveReason.None)
        {
            if (order == DroneOrder.Launch)
            {
                row = row with { Status = DroneStatus.Deployed, AnchorUs = context.TimeUs,
                    DesiredVelocity = space.Read(owner).Velocity, MotionEpoch = checked(row.MotionEpoch + 1) };
                body = space.Read(owner);
                row = DroneMotion.Reconcile(row, body, context.TimeUs, reset: true);
                Lifecycle(entity, drone, row.Status, body, context);
                ScheduleRuntimeTick(entity, row.MotionEpoch, context);
            }
            else if (order == DroneOrder.Engage)
            {
                row = EndTask(entity, row, context) with { Target = (int)item.Data.Token, Task = 1 };
            }
            else if (row.Status != DroneStatus.Returning)
            {
                row = EndTask(entity, row, context) with { Status = DroneStatus.Returning, Task = 0 };
                Lifecycle(entity, drone, row.Status, body, context);
            }
        }
        rows.Write(entity, row);
        ProjectionFacts.Command(definition, context, item, order == DroneOrder.Engage ? entity : owner,
            order == DroneOrder.Engage ? target : entity, definition.Module(drone.Weapon),
            reason == EveReason.None, reason);
        // The command changes guidance at this boundary, not at the next guidance sample.
        GuideRuntime(entity, context, false, body, reason == EveReason.None && order == DroneOrder.Engage);
    }

    private EveReason OrderFailure(DroneDefinition drone, DroneRow row,
        DroneOrder order, EntityId target, SpaceRow body)
    {
        if (row.Status == DroneStatus.Destroyed) return EveReason.DroneDestroyed;
        if (row.Status == DroneStatus.Abandoned) return EveReason.DroneUncontrolled;
        if (!defense.InSpace(definition.Ship(drone.Owner))) return EveReason.SourceUnavailable;
        if (order == DroneOrder.Launch)
        {
            if (row.Status != DroneStatus.InBay) return EveReason.DroneAlreadyDeployed;
            var active = 0;
            var bandwidth = 0d;
            for (var i = 0; i < definition.Drones.Length; i++)
                if (definition.Drones[i].Owner == drone.Owner
                    && rows.Read(definition.Drone(i)).Status is DroneStatus.Deployed or DroneStatus.Returning)
                {
                    active++;
                    bandwidth += definition.Drones[i].Parameters.Bandwidth;
                }
            if (active >= drone.Parameters.ActiveLimit) return EveReason.DroneActiveLimit;
            return bandwidth + drone.Parameters.Bandwidth > drone.Parameters.BandwidthLimit
                ? EveReason.DroneBandwidth : EveReason.None;
        }
        if (order == DroneOrder.ReturnToBay)
            return row.Status is DroneStatus.Deployed or DroneStatus.Returning
                ? EveReason.None : EveReason.DroneNotDeployed;
        if (row.Status == DroneStatus.InBay) return EveReason.DroneNotDeployed;
        if (row.Status == DroneStatus.Returning) return EveReason.DroneReturning;
        var owner = definition.Ship(drone.Owner);
        if ((space.Read(owner).Position - body.Position).Length() > drone.Parameters.ControlRange)
            return EveReason.DroneControlRange;
        if (target == EntityId.None || !defense.InSpace(target)) return EveReason.TargetUnavailable;
        if (!targeting.Contains(owner, target)) return EveReason.DroneOwnerLockRequired;
        return space.Distance(owner, target) > drone.Parameters.ControlRange
            ? EveReason.DroneTargetControlRange : EveReason.None;
    }

    private DroneRow EndTask(EntityId entity, DroneRow row, ModuleContext context,
        EveReason reason = EveReason.DroneTaskChanged)
    {
        if (row.Target >= 0 && row.LockDueUs != 0)
            context.Emit((int)EveEvent.LockLost, entity, definition.Ship(row.Target), EntityId.None, 0,
                reason: (int)reason);
        return row with { Target = -1, Task = row.Task == 0 ? 0 : 2, Active = false,
            LockTarget = -1, LockDueUs = 0, DesiredVelocity = Vec3.Zero };
    }

    private void Lifecycle(EntityId entity, DroneDefinition drone, DroneStatus status, SpaceRow body,
        ModuleContext context, EveReason reason = EveReason.None)
    {
        var cause = context.Emit((int)EveEvent.DroneStateChanged, definition.Ship(drone.Owner), entity,
            EntityId.None, (int)status, reason: (int)reason);
        if (definition.ReplayProjection)
            ProjectionFacts.Position(context, definition.Ship(drone.Owner), entity, EntityId.None,
                cause, body.Position, 2);
    }

    private void RuntimeUnavailable(EntityId entity, EntityId dead, ModuleContext context, bool destroyed)
    {
        ref readonly var drone = ref definition.Drones[definition.DroneOrdinal(entity)];
        var row = rows.Read(entity);
        if (row.Status == DroneStatus.Destroyed) return;
        if (entity == dead || definition.Ship(drone.Owner) == dead)
        {
            // Leaving space is not death: carried in-bay identities/resources survive the trip.
            if (!destroyed) return;
            var carried = entity != dead && row.Status == DroneStatus.InBay;
            // Defense settles the whole damage batch before notifications: an already killed member
            // must not briefly become abandoned merely because its owner's notification arrives first.
            var memberKilled = entity == dead || defense.Hitpoints(entity, context.TimeUs).Hull == 0;
            var status = memberKilled || carried ? DroneStatus.Destroyed : DroneStatus.Abandoned;
            var reason = memberKilled ? EveReason.DroneDamage : carried
                ? EveReason.CarrierLostInBay
                : EveReason.CarrierDestroyed;
            var body = space.Read(entity);
            if (row.Status is DroneStatus.Deployed or DroneStatus.Returning or DroneStatus.Abandoned)
                body = drone.Parameters.RuntimeOrders ? DroneMotion.Sample(row.Motion, drone.Parameters, context.TimeUs)
                    : Motion.Advance(body, row.DesiredVelocity, 1, drone.Parameters.Inertia, drone.Parameters.Mass,
                        (context.TimeUs - row.AnchorUs) / 1_000_000d);
            if (status == DroneStatus.Destroyed) body = body with { Velocity = Vec3.Zero };
            row = EndTask(entity, row, context, EveReason.DroneControlReset) with { Status = status, Task = 0,
                AnchorUs = context.TimeUs, MotionEpoch = checked(row.MotionEpoch + 1) };
            if (drone.Parameters.RuntimeOrders) row = DroneMotion.Reconcile(row, body, context.TimeUs, reset: true);
            rows.Write(entity, row);
            kinematics.SetKinematics(entity, body);
            if (carried) damage.DestroyCarriedDrone(entity);
            if (status == DroneStatus.Abandoned && drone.Parameters.RuntimeOrders)
                ScheduleRuntimeTick(entity, row.MotionEpoch, context);
            Lifecycle(entity, drone, row.Status, body, context, reason);
        }
        else if (row.Target >= 0 && definition.Ship(row.Target) == dead)
        {
            var body = DroneMotion.Sample(row.Motion, drone.Parameters, context.TimeUs);
            row = EndTask(entity, row, context, destroyed ? EveReason.TargetDestroyed : EveReason.TargetUnavailable);
            rows.Write(entity, DroneMotion.Reconcile(row, body, context.TimeUs));
            kinematics.SetKinematics(entity, body);
        }
    }
}
