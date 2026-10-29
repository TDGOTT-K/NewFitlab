using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Turrets;

namespace NEngine.Rules.Eve.Combat.Drones;

internal sealed partial class DroneModule
{
    private void RuntimeTick(EntityId entity, ModuleContext context)
    {
        GuideRuntime(entity, context, true);
        var row = rows.Read(entity);
        if (row.Status is DroneStatus.Deployed or DroneStatus.Returning or DroneStatus.Abandoned)
            ScheduleRuntimeTick(entity, row.MotionEpoch, context);
    }

    private static void ScheduleRuntimeTick(EntityId entity, long epoch, ModuleContext context) =>
        context.Schedule(new(checked((context.TimeUs / TickUs + 1) * TickUs),
            EvePhases.Id(EvePhase.PreDecisionReload),
            entity.Index, context.Id, 1, entity, epoch, 0));

    private void GuideRuntime(EntityId entity, ModuleContext context, bool advance,
        SpaceRow? atCommand = null, bool newTask = false)
    {
        ref readonly var drone = ref definition.Drones[definition.DroneOrdinal(entity)];
        var p = drone.Parameters;
        var module = definition.Module(drone.Weapon);
        var controlRange = fitted.DroneCarrier(drone, 458, p.ControlRange);
        var row = rows.Read(entity);
        if (row.Status == DroneStatus.Destroyed) return;
        var owner = space.Read(definition.Ship(drone.Owner));
        var body = atCommand ?? space.Read(entity);
        var now = context.TimeUs;
        if (advance && row.Status is DroneStatus.Deployed or DroneStatus.Returning or DroneStatus.Abandoned)
            body = DroneMotion.Sample(row.Motion, p, now);
        if (row.Status == DroneStatus.Returning && (body.Position - owner.Position).Length() <= p.DockRange
            && (body.Velocity - owner.Velocity).Length() <= p.DockSpeed)
        {
            row = row with { Status = DroneStatus.InBay, DesiredVelocity = Vec3.Zero,
                MotionEpoch = checked(row.MotionEpoch + 1) };
            body = new(owner.Position, Vec3.Zero);
            Lifecycle(entity, drone, row.Status, body, context);
        }
        if (row.Status == DroneStatus.InBay) body = new(owner.Position, Vec3.Zero);
        if (row.Task == 1 && !defense.InSpace(definition.Ship(row.Target))
            || row.Task is 1 or 3 && (!defense.InSpace(definition.Ship(drone.Owner))
                || (owner.Position - body.Position).Length() > controlRange))
            row = EndTask(entity, row, context);
        if (row.Status == DroneStatus.Deployed && now == 0)
            Lifecycle(entity, drone, row.Status, body, context);
        if (row.Status == DroneStatus.Returning || row.Status == DroneStatus.Deployed && row.Task is 1 or 3)
        {
            var returning = row.Status == DroneStatus.Returning;
            var orbit = row.Task == 3;
            var target = returning || orbit ? owner : space.Read(definition.Ship(row.Target));
            var weapon = fitted.Resolve(definition.Module(drone.Weapon));
            var distance = (target.Position - body.Position).Length();
            // An accepted engage clears navigation before the frozen capability reconciliation. Its first
            // guidance sample uses cruise; subsequent samples (and recall) can use the chase speed.
            var speed = now != 0 && !newTask && distance > fitted.Source(module, 665, p.ChaseDistance)
                ? fitted.Source(module, 37, p.MaxSpeed) : fitted.Source(module, 508, p.CruiseSpeed);
            var range = returning ? 0 : Math.Min(fitted.Source(module, 416, p.FlyRange), weapon.Range * .8);
            var error = distance - range;
            if (returning) error = Math.Max(0, error);
            var direction = distance < 1e-9 ? new Vec3(1, 0, 0)
                : (body.Position - target.Position) * (1 / distance);
            var desired = target.Velocity - direction * (error / Math.Max(1, 2 * p.Mass * p.Inertia / 1_000_000));
            if (orbit)
            {
                var offset = body.Position - owner.Position;
                var planar = new Vec3(offset.X, offset.Y, 0);
                var radius = planar.Length();
                var radial = radius < 1e-9 ? new Vec3(0, 1, 0) : planar * (1 / radius);
                var horizon = Math.Max(1, 2 * p.Mass * p.Inertia / 1_000_000);
                desired = owner.Velocity + Vec3.Cross(new(0, 0, 1), radial) * speed
                    - radial * ((radius - p.DockRange) / horizon) - new Vec3(0, 0, offset.Z / horizon);
            }
            var magnitude = desired.Length();
            if (magnitude > speed) desired *= speed / magnitude;
            row = row with { DesiredVelocity = desired };
            if (!returning && !orbit)
            {
                if (row.LockDueUs == 0 && distance <= DroneLifecyclePolicy.AcquisitionRange)
                {
                    row = row with { LockDueUs = checked(now + DroneLifecyclePolicy.LockDurationUs) };
                    context.Schedule(new(row.LockDueUs, EvePhases.Id(EvePhase.PreDecisionRepair), entity.Index,
                        context.Id, 7, entity, row.Target, 0));
                    context.Emit((int)ProjectionFact.LockStarted, entity, definition.Ship(row.Target),
                        EntityId.None, DroneLifecyclePolicy.LockDurationUs);
                }
                if (row.LockTarget < 0 && row.LockDueUs != 0 && now >= row.LockDueUs)
                {
                    row = row with { LockTarget = row.Target };
                    context.Emit((int)ProjectionFact.LockCompleted, entity, definition.Ship(row.Target),
                        EntityId.None, 0);
                }
                row = row with { Active = row.LockTarget == row.Target && distance <= weapon.Range };
                if (row.Active && now >= row.ReadyAtUs && distance > 0)
                    // Guidance commits before decisions; all explicit orders precede paid drone attacks.
                    context.Schedule(new(now, EvePhases.Id(EvePhase.OrdinaryActivation),
                        long.MaxValue / 2 + entity.Index, context.Id, 2, entity, 0, 0));
            }
        }
        row = DroneMotion.Reconcile(row, body, now, row.Status == DroneStatus.InBay);
        rows.Write(entity, row with { AnchorUs = now });
        kinematics.SetKinematics(entity, body);
    }

    private void RuntimeAttack(EntityId entity, ModuleContext context)
    {
        ref readonly var drone = ref definition.Drones[definition.DroneOrdinal(entity)];
        var weapon = fitted.Resolve(definition.Module(drone.Weapon));
        var row = rows.Read(entity);
        if (!row.Active || row.Status != DroneStatus.Deployed || context.TimeUs < row.ReadyAtUs) return;
        var target = definition.Ship(row.Target);
        if (!defense.InSpace(target)) return;
        var body = space.Read(entity);
        var victim = space.Read(target);
        var ordinal = row.Activations + 1;
        var angular = TurretMath.Angular(body.Position, body.Velocity, victim.Position, victim.Velocity,
            out var distance);
        var chance = TurretMath.Chance(distance, angular, fitted.Signature(target),
            weapon.Range, weapon.Tracking, weapon.SignatureResolution, weapon.Falloff);
        var shot = TurretMath.Roll(chance, weapon.TargetSamples![row.Target].Sample(ordinal), weapon.Damage);
        rows.Write(entity, row with { Activations = ordinal, ReadyAtUs = checked(context.TimeUs + weapon.CycleUs) });
        var module = definition.Module(drone.Weapon);
        var cause = context.Emit((int)EveEvent.Activated, entity, target, module, 0);
        context.Emit((int)EveEvent.WeaponSampled, entity, target, module, weapon.Damage, cause);
        var resolved = context.Emit((int)EveEvent.TurretResolved, entity, target, module, shot.Applied, cause,
            (int)(shot.Wrecking ? EveReason.Wrecking : shot.Hit ? EveReason.Hit : EveReason.Miss));
        if (definition.ReplayProjection)
        {
            ProjectionFacts.Position(context, entity, target, module, resolved, body.Position, 1);
            ProjectionFacts.Position(context, entity, target, module, resolved, victim.Position, 2);
        }
        if (shot.Hit) damage.Damage(entity, target, module, cause, shot.Applied, weapon.Profile);
    }
}
