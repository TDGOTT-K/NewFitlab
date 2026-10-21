using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Turrets;

namespace NEngine.Rules.Eve.Combat.Drones;

public sealed class DroneFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Drones);
    public ISimulationModule Create() => new DroneModule(definition);
}

/// <summary>Explicit fixed-target deploy/engage/recall slice of frozen two-speed drone policy.
/// Guidance samples every 100 ms as in the sole reference implementation; reuses the motion integral.
/// Positions remain owned by Space and damage by Defense. All lifecycle and cycle state is snapshotted.</summary>
internal sealed partial class DroneModule(CombatDefinition definition) : ISimulationModule
{
    private const long TickUs = 100_000;
    private TableWriter<DroneRow> rows = null!;
    private SpaceApi space = null!;
    private SpaceCommands kinematics = null!;
    private DefenseCommands damage = null!;
    private DefenseApi defense = null!;

    public void Initialize(ModuleContext context)
    {
        var runtime = false;
        foreach (var drone in definition.Drones) runtime |= drone.Parameters.RuntimeOrders;
        rows = context.CreateTable(new DroneCodec(runtime));
        for (var i = 0; i < definition.Drones.Length; i++)
        {
            var entity = definition.Drone(i);
            var drone = definition.Drones[i];
            var body = definition.Body(entity.Index);
            rows.Write(entity, new(drone.Parameters.RuntimeOrders ? drone.Parameters.InitialStatus
                : DroneStatus.InBay, Vec3.Zero, 0, 0, 0,
                Target: drone.Parameters.RuntimeOrders ? drone.Target : -1,
                Task: drone.Parameters.RuntimeOrders && drone.Target >= 0 ? 1 : 0,
                Motion: new(0, body.Position, body.Velocity, Vec3.Zero)));
            if (!drone.Parameters.RuntimeOrders || drone.Parameters.InitialStatus == DroneStatus.Deployed)
                Schedule(context, entity, 0, 1, EvePhase.PreDecisionReload);
        }
        context.Publish(new DroneApi(rows.View));
    }

    public void Bind(ModuleContext context)
    {
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        kinematics = SpaceCommands.BindKinematics(context);
        damage = DefenseCommands.Bind(context);
        defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        targeting = context.Api<Targeting.TargetingApi>(EveModules.Id(EveModule.Targeting));
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        if (definition.Drones[definition.DroneOrdinal(item.Data.Entity)].Parameters.RuntimeOrders)
        {
            if (item.Data.Code == 7)
            {
                var row = rows.Read(item.Data.Entity);
                if (row.Task == 1 && row.Target == item.Data.Token && row.LockDueUs == context.TimeUs)
                    GuideRuntime(item.Data.Entity, context, true);
            }
            else if (item.Data.Code >= 3) Order(item, context);
            else if (item.Data.Code == 2) RuntimeAttack(item.Data.Entity, context);
            else if (rows.Read(item.Data.Entity).MotionEpoch == item.Data.Token)
                RuntimeTick(item.Data.Entity, context);
            return;
        }
        if (item.Data.Code == 3)
        {
            var row = rows.Read(item.Data.Entity);
            if (row.Status == DroneStatus.Deployed)
            {
                rows.Write(item.Data.Entity, row with { Status = DroneStatus.Returning });
                var drone = definition.Drones[definition.DroneOrdinal(item.Data.Entity)];
                context.Emit((int)EveEvent.DroneStateChanged, definition.Ship(drone.Owner), item.Data.Entity,
                    EntityId.None, (int)DroneStatus.Returning);
            }
            return;
        }
        if (item.Data.Code == 2) Attack(item.Data.Entity, context);
        else Tick(item.Data.Entity, context);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        for (var i = 0; i < definition.Drones.Length; i++)
        {
            ref readonly var drone = ref definition.Drones[i];
            var entity = definition.Drone(i);
            var row = rows.Read(entity);
            if (drone.Parameters.RuntimeOrders)
            {
                RuntimeUnavailable(entity, command.Data.Target, context, command.Data.Code == Destruction.Command);
                continue;
            }
            if (row.Status == DroneStatus.InBay) continue;
            var dead = command.Data.Target;
            if (entity == dead || definition.Ship(drone.Owner) == dead)
            {
                rows.Write(entity, row with { Status = DroneStatus.InBay, DesiredVelocity = Vec3.Zero });
                var removed = context.Emit((int)EveEvent.DroneStateChanged, definition.Ship(drone.Owner), entity,
                    EntityId.None, (int)DroneStatus.InBay, reason: (int)EveReason.TargetDestroyed);
                ProjectionFacts.Position(context, definition.Ship(drone.Owner), entity, EntityId.None,
                    removed, space.Read(entity).Position, 2);
            }
            else if (definition.Ship(drone.Target) == dead)
            {
                rows.Write(entity, row with { Status = DroneStatus.Returning });
                context.Emit((int)EveEvent.DroneStateChanged, definition.Ship(drone.Owner), entity,
                    EntityId.None, (int)DroneStatus.Returning);
            }
        }
    }
    public void Settle(ModuleContext context) { }

    private void Tick(EntityId entity, ModuleContext context)
    {
        ref readonly var drone = ref definition.Drones[definition.DroneOrdinal(entity)];
        var p = drone.Parameters;
        var row = rows.Read(entity);
        var owner = space.Read(definition.Ship(drone.Owner));
        var body = space.Read(entity);
        var now = context.TimeUs;
        if (now == 0)
        {
            row = row with { Status = DroneStatus.Deployed };
            body = owner;
            var deployed = context.Emit((int)EveEvent.DroneStateChanged, definition.Ship(drone.Owner), entity,
                EntityId.None, (int)DroneStatus.Deployed);
            if (definition.ReplayProjection)
                ProjectionFacts.Position(context, definition.Ship(drone.Owner), entity, EntityId.None,
                    deployed, body.Position, 2);
        }
        else if (row.Status != DroneStatus.InBay)
        {
            body = Motion.Advance(body, row.DesiredVelocity, 1, p.Inertia, p.Mass,
                (now - row.AnchorUs) / 1_000_000d);
        }
        if (now >= p.RecallAtUs && row.Status == DroneStatus.Deployed)
        {
            row = row with { Status = DroneStatus.Returning };
            context.Emit((int)EveEvent.DroneStateChanged, definition.Ship(drone.Owner), entity,
                EntityId.None, (int)DroneStatus.Returning);
        }
        if (row.Status == DroneStatus.Returning && (body.Position - owner.Position).Length() <= p.DockRange
            && (body.Velocity - owner.Velocity).Length() <= p.DockSpeed)
        {
            row = row with { Status = DroneStatus.InBay, DesiredVelocity = Vec3.Zero };
            body = new(owner.Position, Vec3.Zero);
            var recalled = context.Emit((int)EveEvent.DroneStateChanged, definition.Ship(drone.Owner), entity,
                EntityId.None, (int)DroneStatus.InBay);
            if (definition.ReplayProjection)
                ProjectionFacts.Position(context, definition.Ship(drone.Owner), entity, EntityId.None,
                    recalled, body.Position, 2);
        }
        if (row.Status != DroneStatus.InBay)
        {
            var target = row.Status == DroneStatus.Returning ? owner : space.Read(definition.Ship(drone.Target));
            ref readonly var weapon = ref definition.Modules[drone.Weapon];
            var distance = (target.Position - body.Position).Length();
            var speed = now != 0 && distance > p.ChaseDistance ? p.MaxSpeed : p.CruiseSpeed;
            var range = row.Status == DroneStatus.Returning ? 0 : Math.Min(p.FlyRange, weapon.Range * .8);
            var offset = body.Position - target.Position;
            var error = distance - range;
            if (row.Status == DroneStatus.Returning) error = Math.Max(0, error);
            var direction = distance < 1e-9 ? new Vec3(1, 0, 0) : offset * (1 / distance);
            var desired = target.Velocity - direction * (error / Math.Max(1, 2 * p.Mass * p.Inertia / 1_000_000));
            var magnitude = desired.Length();
            if (magnitude > speed) desired *= speed / magnitude;
            row = row with { DesiredVelocity = desired };
            if (row.Status == DroneStatus.Deployed && now >= 1_000_000 && now >= row.ReadyAtUs
                && distance > 0 && distance <= weapon.Range && distance <= definition.Body(entity.Index).LockRange)
                Schedule(context, entity, now, 2, EvePhase.OrdinaryActivation);
        }
        rows.Write(entity, row with { AnchorUs = now });
        kinematics.SetKinematics(entity, body);
        if (row.Status != DroneStatus.InBay) Schedule(context, entity, checked(now + TickUs), 1,
            EvePhase.PreDecisionReload);
    }

    private void Attack(EntityId entity, ModuleContext context)
    {
        ref readonly var drone = ref definition.Drones[definition.DroneOrdinal(entity)];
        ref readonly var weapon = ref definition.Modules[drone.Weapon];
        var row = rows.Read(entity);
        var target = definition.Ship(drone.Target);
        if (definition.ReplayProjection && (row.Status != DroneStatus.Deployed || !defense.InSpace(target))) return;
        var body = space.Read(entity);
        var victim = space.Read(target);
        var ordinal = row.Activations + 1;
        var angular = TurretMath.Angular(body.Position, body.Velocity, victim.Position, victim.Velocity,
            out var distance);
        var chance = TurretMath.Chance(distance, angular, definition.Body(target.Index).SignatureRadius,
            weapon.Range, weapon.Tracking, weapon.SignatureResolution, weapon.Falloff);
        var shot = TurretMath.Roll(chance, weapon.HitSample!.Sample(ordinal), weapon.Damage);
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

    private static void Schedule(ModuleContext context, EntityId entity, long time, int code, EvePhase phase) =>
        context.Schedule(new(time, EvePhases.Id(phase), entity.Index, context.Id, code, entity, 0, 0));
}
