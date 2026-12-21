using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;

namespace NEngine.Rules.Eve.Combat.Missiles;

/// <summary>One admitted launcher and its current missile, held in a stable flight row.</summary>
public readonly record struct MissileRow(
    bool Active, int Target, long ReadyAtUs, long ExpiryAtUs, long AgeUs, long Activations, int Ammo, int Reserve,
    Vec3 Position, long LaunchUs, double AccelerationTime, double LaunchSample);

internal sealed class MissileCodec : IRowCodec<MissileRow>
{
    public void Write(StateWriter writer, in MissileRow row)
    {
        writer.Int32(row.Active ? 1 : 0); writer.Int32(row.Target); writer.Int64(row.ReadyAtUs);
        writer.Int64(row.ExpiryAtUs); writer.Int64(row.AgeUs); writer.Int64(row.Activations);
        writer.Int32(row.Ammo); writer.Int32(row.Reserve);
        writer.Double(row.Position.X); writer.Double(row.Position.Y); writer.Double(row.Position.Z);
        writer.Int64(row.LaunchUs); writer.Double(row.AccelerationTime); writer.Double(row.LaunchSample);
    }
}

public sealed class MissileApi(ITableView<MissileRow> rows)
{
    public MissileRow Read(EntityId launcher) => rows.Read(launcher);
}

internal enum MissileEvent { Activate = 1, Flight = 2 }

public sealed class MissileFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Missiles);
    public ISimulationModule Create() => new MissileModule(definition);
}

internal sealed class MissileModule(CombatDefinition definition) : ISimulationModule
{
    private const long TickUs = 1_000_000;
    private TableWriter<MissileRow> rows = null!;
    private CapacitorApi capacitor = null!;
    private DefenseApi defense = null!;
    private SpaceApi space = null!;
    private TargetingApi targeting = null!;
    private DefenseCommands defenseCommands = null!;
    private CapacitorCommands capacitorCommands = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new MissileCodec());
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            ref readonly var module = ref definition.Modules[i];
            if (module.Kind != ModuleKind.Missile) continue;
            var entity = definition.Module(i);
            rows.Write(entity, new(false, module.Target, 0, -1, 0, 0, module.Ammo,
                module.ReloadReserve, default, 0, 0, 0));
            if (module.Active) context.Schedule(new(0, EvePhases.Id(EvePhase.OrdinaryActivation),
                entity.Index, context.Id, (int)MissileEvent.Activate, entity, 0, 0));
        }
        context.Publish(new MissileApi(rows.View));
    }

    public void Bind(ModuleContext context)
    {
        capacitor = context.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        targeting = context.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        defenseCommands = DefenseCommands.Bind(context);
        capacitorCommands = CapacitorCommands.Bind(context);
    }

    public void Handle(in ScheduledEvent item, ModuleContext context)
    {
        if ((MissileEvent)item.Data.Code == MissileEvent.Flight) Advance(item.Data.Entity, context);
        else Activate(item.Data.Entity, context);
    }

    public void Apply(in DeferredCommand command, ModuleContext context) { }
    public void Settle(ModuleContext context) { }

    private void Activate(EntityId entity, ModuleContext context)
    {
        ref readonly var module = ref definition.ModuleOf(entity);
        var row = rows.Read(entity);
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(module.Target);
        var failure = Failure(module, row, source, target, context.TimeUs);
        if (failure != EveReason.None)
        {
            var active = row.Active && failure is not (EveReason.NoAmmo or EveReason.TargetUnavailable);
            rows.Write(entity, row with { Active = active });
            context.Emit((int)EveEvent.ActivationFailed, source, target, entity, 0, reason: (int)failure);
            if (active) ScheduleActivation(entity, context, checked(context.TimeUs + module.CycleUs));
            return;
        }
        if (module.CapacitorCost != 0) capacitorCommands.Spend(source, entity, module.CapacitorCost);
        var activation = context.Emit((int)EveEvent.Activated, source, target, entity, module.CapacitorCost);
        context.Emit((int)EveEvent.AmmunitionConsumed, source, EntityId.None, entity,
            module.AmmoPerActivation, activation);
        context.Emit((int)EveEvent.WeaponSampled, source, target, entity, module.Damage, activation);
        var flight = module.ExplosionDelayMs / 1000d;
        var sample = module.HitSample!.Sample(row.Activations + 1);
        var lifetime = checked(MissileMath.LifetimeSeconds(flight, sample) * TickUs);
        var now = context.TimeUs;
        var position = space.Read(source).Position;
        var next = row with
        {
            Active = true, Target = module.Target, ReadyAtUs = checked(now + module.CycleUs),
            ExpiryAtUs = checked(now + lifetime), AgeUs = 0, Activations = row.Activations + 1,
            Ammo = row.Ammo - module.AmmoPerActivation, Position = position, LaunchUs = now,
            AccelerationTime = MissileMath.AccelerationTime(flight, module.Mass, module.Agility),
            LaunchSample = sample,
        };
        rows.Write(entity, next);
        context.Emit((int)EveEvent.MissileLaunched, source, target, entity, 0, activation);
        context.Schedule(new(checked(now + TickUs), EvePhases.Id(EvePhase.MissileFlight), entity.Index,
            context.Id, (int)MissileEvent.Flight, entity, 0, 0));
        ScheduleActivation(entity, context, next.ReadyAtUs);
    }

    private void Advance(EntityId entity, ModuleContext context)
    {
        var row = rows.Read(entity);
        if (!row.Active) return;
        ref readonly var module = ref definition.ModuleOf(entity);
        var source = definition.Ship(module.Ship);
        var target = definition.Ship(row.Target);
        if (row.AgeUs == 0 && context.TimeUs >= row.ExpiryAtUs)
        {
            rows.Write(entity, row with { Active = false });
            context.Emit((int)EveEvent.MissileExpired, source, target, entity, 0,
                reason: (int)EveReason.Expired);
            return;
        }
        var targetPosition = space.Read(target).Position;
        var offset = targetPosition - row.Position;
        var separation = offset.Length();
        var age = row.AgeUs + TickUs;
        var distance = MissileMath.DistanceAt(age / 1_000_000d, module.MaxVelocity, row.AccelerationTime)
            - MissileMath.DistanceAt(row.AgeUs / 1_000_000d, module.MaxVelocity, row.AccelerationTime);
        var contact = separation <= definition.Ships[target.Index].SignatureRadius;
        var position = row.Position;
        if (!contact && separation > 0)
        {
            var travel = DetMath.Min(distance, separation);
            position += offset * (travel / separation);
            contact = separation - travel <= definition.Ships[target.Index].SignatureRadius;
        }
        if (contact)
        {
            var speed = space.Read(target).Velocity.Length();
            var multiplier = MissileMath.ApplicationMultiplier(definition.Ships[target.Index].SignatureRadius, speed,
                module.ExplosionRadius, module.ExplosionVelocity, module.DamageReductionFactor);
            var applied = module.Damage * multiplier;
            rows.Write(entity, row with { Active = false, AgeUs = age, Position = position });
            var impact = context.Emit((int)EveEvent.MissileImpacted, source, target, entity, applied,
                reason: (int)EveReason.Hit);
            defenseCommands.Damage(source, target, entity, impact, applied, module.Profile);
            return;
        }
        if (context.TimeUs >= row.ExpiryAtUs)
        {
            rows.Write(entity, row with { Active = false, AgeUs = age, Position = position });
            context.Emit((int)EveEvent.MissileExpired, source, target, entity, 0,
                reason: (int)EveReason.Expired);
            return;
        }
        rows.Write(entity, row with { AgeUs = age, Position = position });
        context.Schedule(new(checked(context.TimeUs + TickUs), EvePhases.Id(EvePhase.MissileFlight), entity.Index,
            context.Id, (int)MissileEvent.Flight, entity, 0, 0));
    }

    private EveReason Failure(in FittedModule module, in MissileRow row, EntityId source, EntityId target, long now)
    {
        if (row.Ammo < module.AmmoPerActivation) return EveReason.NoAmmo;
        if (capacitor.Amount(source, now) < module.CapacitorCost) return EveReason.InsufficientCapacitor;
        if (!defense.InSpace(target)) return EveReason.TargetUnavailable;
        return targeting.Failure(source, target);
    }

    private static void ScheduleActivation(EntityId entity, ModuleContext context, long time) =>
        context.Schedule(new(time, EvePhases.Id(EvePhase.OrdinaryActivation), entity.Index, context.Id,
            (int)MissileEvent.Activate, entity, 0, 0));
}
