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
internal sealed class DroneModule(CombatDefinition definition) : ISimulationModule
{
    private const long TickUs = 100_000;
    private TableWriter<DroneRow> rows = null!;
    private SpaceApi space = null!;
    private SpaceCommands kinematics = null!;
    private DefenseCommands damage = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new DroneCodec());
        for (var i = 0; i < definition.Drones.Length; i++)
        {
            var entity = definition.Drone(i);
            rows.Write(entity, new(DroneStatus.InBay, Vec3.Zero, 0, 0, 0));
            Schedule(context, entity, 0, 1, EvePhase.PreDecisionReload);
        }
        context.Publish(new DroneApi(rows.View));
    }

    public void Bind(ModuleContext context)
    {
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        kinematics = SpaceCommands.BindKinematics(context);
        damage = DefenseCommands.Bind(context);
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        if (item.Data.Code == 2) Attack(item.Data.Entity, context);
        else Tick(item.Data.Entity, context);
    }

    public void Apply(in DeferredCommand command, ModuleContext context) { }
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
            context.Emit((int)EveEvent.DroneStateChanged, definition.Ship(drone.Owner), entity,
                EntityId.None, (int)DroneStatus.Deployed);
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
            context.Emit((int)EveEvent.DroneStateChanged, definition.Ship(drone.Owner), entity,
                EntityId.None, (int)DroneStatus.InBay);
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
        context.Emit((int)EveEvent.TurretResolved, entity, target, module, shot.Applied, cause,
            (int)(shot.Wrecking ? EveReason.Wrecking : shot.Hit ? EveReason.Hit : EveReason.Miss));
        if (shot.Hit) damage.Damage(entity, target, module, cause, shot.Applied, weapon.Profile);
    }

    private static void Schedule(ModuleContext context, EntityId entity, long time, int code, EvePhase phase) =>
        context.Schedule(new(time, EvePhases.Id(phase), entity.Index, context.Id, code, entity, 0, 0));
}
