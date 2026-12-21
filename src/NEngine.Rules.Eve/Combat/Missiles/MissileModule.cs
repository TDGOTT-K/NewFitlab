using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Rules.Eve.Combat.Missiles;

public sealed class MissileFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Missiles);
    public ISimulationModule Create() => new MissileModule(definition);
}

public sealed class MissileCommands
{
    private readonly ModuleContext producer;
    private MissileCommands(ModuleContext producer) => this.producer = producer;
    public static MissileCommands Bind(ModuleContext producer)
    {
        _ = producer.Api<MissileApi>(EveModules.Id(EveModule.Missiles));
        return new(producer);
    }

    public void Launch(EntityId source, EntityId target, EntityId weapon, long cause) =>
        producer.Send(EveModules.Id(EveModule.Missiles), new(source, target, weapon, 1, cause, 0));
}

/// <summary>One queued tick per live projectile. Ship motion runs first, then contact, then expiry.</summary>
internal sealed class MissileModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<MissileRow> flights = null!;
    private TableWriter<MissileObservation> observations = null!;
    private SpaceApi space = null!;
    private TurretApi launchers = null!;
    private DefenseCommands damage = null!;
    private WarpTravelApi? warp;
    private FittedApi fitted = null!;
    private TableWriter<MissilePayload>? payloads;

    public void Initialize(ModuleContext context)
    {
        flights = context.CreateTable(new MissileCodec());
        observations = context.CreateTable(new MissileObservationCodec());
        if (definition.LiveControls) payloads = context.CreateTable(new MissilePayloadCodec());
        context.Publish(new MissileApi(observations.View));
    }

    public void Bind(ModuleContext context)
    {
        space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        launchers = context.Api<TurretApi>(EveModules.Id(EveModule.Turrets));
        damage = DefenseCommands.Bind(context);
        fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        if (definition.LiveControls) warp = context.Api<WarpTravelApi>(EveModules.Id(EveModule.Space));
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        var c = command.Data;
        ref readonly var module = ref definition.ModuleOf(c.Subject);
        var ordinal = launchers.Read(c.Subject).Activations;
        var sample = (module.TargetSamples is null ? module.HitSample!
            : module.TargetSamples[definition.ShipOrdinal(c.Target)]).Sample(ordinal);
        var payload = definition.LiveControls ? fitted.Missile(c.Subject) : MissilePayload.Admitted(module);
        var lifetime = MissileMath.LifetimeUs(payload.FlightSeconds, sample);
        var projectile = context.CreateEntity();
        payloads?.Write(projectile, payload);
        var position = space.Read(c.Source).Position;
        flights.Write(projectile, new(c.Subject, c.Target, position, context.TimeUs,
            checked(context.TimeUs + lifetime), ordinal, c.Token));
        var previous = observations.Read(c.Subject);
        observations.Write(c.Subject, previous with
        {
            Position = position, Speed = 0, Sample = sample, LifetimeUs = lifetime, Flying = previous.Flying + 1,
            Factor = 0, Damage = 0, Signature = 0, TargetSpeed = 0,
        });
        var launched = context.Emit((int)EveEvent.MissileLaunched, c.Source, c.Target, c.Subject, lifetime, c.Token);
        if (definition.ReplayProjection)
        {
            var spawn = context.Emit((int)ProjectionFact.ProjectileSpawned, c.Source, c.Target, projectile,
                c.Subject.Index, launched);
            ProjectionFacts.Position(context, c.Source, c.Target, projectile, spawn, position, 1);
            ProjectionFacts.Position(context, c.Source, c.Target, projectile, spawn, Vec3.Zero, 4);
            var direction = space.Read(c.Target).Position - position;
            ProjectionFacts.Position(context, c.Source, c.Target, projectile, spawn,
                direction == Vec3.Zero ? new(1, 0, 0) : direction * (1 / direction.Length()), 5);
        }
        if (lifetime == 0 || space.Distance(c.Source, c.Target) <= Signature(c.Target))
            Resolve(projectile, context);
        else Schedule(projectile, context, context.TimeUs + 1_000_000);
    }

    public void Handle(in ScheduledEvent item, ModuleContext context) => Resolve(item.Data.Entity, context);
    public void Settle(ModuleContext context) { }

    private void Resolve(EntityId projectile, ModuleContext context)
    {
        var flight = flights.Read(projectile);
        // Frozen53ac loses unavailable targets, but already-fired packets do not require a present source.
        // End the flight before steering/contact at its next owned resolution; it cannot revive on arrival.
        if (warp is not null && warp.InTransit(flight.Target))
        {
            Expire(projectile, flight, observations.Read(flight.Weapon) with { Position = flight.Position },
                context, EveReason.TargetUnavailable);
            return;
        }
        ref readonly var module = ref definition.ModuleOf(flight.Weapon);
        var p = payloads is null ? MissilePayload.Admitted(module) : payloads.Read(projectile);
        var age = (context.TimeUs - flight.LaunchUs) / 1_000_000d;
        var step = MissileMath.Distance(p, age) - MissileMath.Distance(p, Math.Max(0, age - 1));
        var victim = space.Read(flight.Target);
        var delta = victim.Position - flight.Position;
        var distance = delta.Length();
        if (!double.IsFinite(distance) || !double.IsFinite(step))
            throw new ArithmeticException("Non-finite missile flight state.");
        var travel = Math.Min(distance, step);
        var position = distance == 0 ? victim.Position : flight.Position + delta * (travel / distance);
        var source = definition.Ship(module.Ship);
        var observed = observations.Read(flight.Weapon) with { Position = position, Speed = MissileMath.Speed(p, age) };
        var advanced = context.Emit((int)EveEvent.MissileAdvanced, source, flight.Target, flight.Weapon,
            travel, flight.Cause);
        if (definition.ReplayProjection)
        {
            ProjectionFacts.Position(context, source, flight.Target, projectile, advanced, position, 3);
            var heading = distance == 0 ? new Vec3(1, 0, 0) : delta * (1 / distance);
            ProjectionFacts.Position(context, source, flight.Target, projectile, advanced,
                heading * observed.Speed, 4);
            ProjectionFacts.Position(context, source, flight.Target, projectile, advanced, heading, 5);
        }
        // Contact is signature radius per user decision; no Kernel collision rule exists.
        if (distance - travel <= Signature(flight.Target))
        {
            var signature = Signature(flight.Target);
            var speed = victim.Velocity.Length();
            var factor = MissileMath.Application(p, signature, speed);
            var applied = p.Damage * factor;
            observations.Write(flight.Weapon, observed with
            {
                Signature = signature, TargetSpeed = speed, Factor = factor, Damage = applied,
                Impacts = observed.Impacts + 1, Flying = observed.Flying - 1,
            });
            context.Emit((int)EveEvent.MissileApplicationResolved, source, flight.Target, flight.Weapon,
                factor, flight.Cause);
            var impacted = context.Emit((int)EveEvent.MissileImpacted, source, flight.Target, flight.Weapon,
                applied, flight.Cause);
            if (definition.ReplayProjection)
            {
                ProjectionFacts.Position(context, source, flight.Target, projectile, impacted, position, 2);
                context.Emit((int)ProjectionFact.ProjectileRemoved, source, flight.Target, projectile, 1, impacted);
            }
            damage.Damage(source, flight.Target, flight.Weapon, flight.Cause, applied, p.Profile);
            context.DestroyEntity(projectile);
        }
        else if (context.TimeUs >= flight.ExpiresUs)
        {
            Expire(projectile, flight with { Position = position }, observed, context);
        }
        else
        {
            observations.Write(flight.Weapon, observed);
            flights.Write(projectile, flight with { Position = position });
            Schedule(projectile, context, checked(context.TimeUs + 1_000_000));
        }
    }

    private void Expire(EntityId projectile, MissileRow flight, MissileObservation observed,
        ModuleContext context, EveReason reason = EveReason.None)
    {
        var source = definition.Ship(definition.ModuleOf(flight.Weapon).Ship);
        observations.Write(flight.Weapon, observed with
        { Expiries = observed.Expiries + 1, Flying = observed.Flying - 1 });
        var expired = context.Emit((int)EveEvent.MissileExpired, source, flight.Target, flight.Weapon,
            0, flight.Cause, (int)reason);
        if (definition.ReplayProjection)
        {
            ProjectionFacts.Position(context, source, flight.Target, projectile, expired, flight.Position, 2);
            context.Emit((int)ProjectionFact.ProjectileRemoved, source, flight.Target, projectile, 0, expired);
        }
        context.DestroyEntity(projectile);
    }

    private double Signature(EntityId target) => definition.LiveControls
        ? fitted.Signature(target) : definition.Body(target.Index).SignatureRadius;

    private static void Schedule(EntityId projectile, ModuleContext context, long time) =>
        context.Schedule(new(time, EvePhases.Id(EvePhase.PreDecisionReload), projectile.Index,
            context.Id, 1, projectile, 0, 0));
}
