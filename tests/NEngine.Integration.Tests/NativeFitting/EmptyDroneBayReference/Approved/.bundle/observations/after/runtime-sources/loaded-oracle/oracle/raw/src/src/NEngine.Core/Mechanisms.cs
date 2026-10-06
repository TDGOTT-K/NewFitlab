namespace NEngine.Core;

public record DamageRequest(string SourceId, string TargetId, double Amount, string CauseId, Dogma.DamageProfile? Profile=null);
public record PulseRequest(string SourceId, Vec3 Position, double Radius, double Damage, string CauseId, Dogma.DamageProfile? Profile=null,bool IncludeSource=false,double? ExplosionRadiusMeters=null)
{
    internal DeployedProbeDamageOrigin? ProbeDamageOrigin {get;init;}
}
public sealed record ActivationPlan
{
    public ShipMicroJumpPlan? ShipJump { get; init; }
    public FighterJumpState? FighterJump { get; init; }
    public FighterAttackResult? FighterAttack { get; init; }
    public List<FighterShot> FighterShots { get; init; } = [];
    public VortonOutcome? Vorton { get; init; }
    public List<BombState> Bombs { get; init; } = [];
    public TurretShot? Turret { get; init; }
    public List<EnergyRequest> Energy { get; init; } = [];
    public List<RepairState> Repairs { get; init; } = [];
    public List<DamageRequest> Damage { get; init; } = [];
    public List<PulseRequest> Pulses { get; init; } = [];
    public List<MissileState> Missiles { get; init; } = [];
    public List<EffectRequest> Effects { get; init; } = [];
    public List<BurstJammerRequest> BurstJammers { get; init; } = [];
}
public record ActivationContext(long TimeUs, string ActivationId, ShipState Source, ShipState? Target, AbilityState Ability,ulong Seed=1,IReadOnlyList<ShipState>? Ships=null,string? EmitterId=null,long PriorSpoolCycles=0)
{
    public AncillaryRepairPayment? AncillaryPayment { get; init; }
    public MutadaptiveRepairPayment? MutadaptivePayment { get; init; }
}
public interface IMechanism { ActivationPlan Activate(ActivationContext context); }

/// <summary>Handlers return plans; resource payment and world mutation stay in the scheduler.</summary>
public static class Mechanisms
{
    public static readonly IReadOnlyDictionary<string, IMechanism> Registry = new Dictionary<string, IMechanism>
    {
        ["burstProjector"] = new BastionMechanism(), ["reactiveArmor"] = new BastionMechanism(), ["defender"] = new BastionMechanism(), ["breacherPod"] = new MissileMechanism(),
        ["stasisProbeLauncher"] = new BastionMechanism(), ["warpProbeLauncher"] = new BastionMechanism(), ["probeLauncher"] = new BastionMechanism(), ["transportDoomsday"] = new BastionMechanism(), ["beamDoomsday"] = new BastionMechanism(), ["doomsday"] = new BastionMechanism(), ["commandBurst"] = new CommandBurstMechanism(), ["phenomena"] = new PhenomenaMechanism(), ["bastion"] = new BastionMechanism(), ["cycleMode"] = new BastionMechanism(),
        ["shipMicroJump"] = new ShipJumpMechanism(), ["fighterJump"] = new FighterJumpMechanism(), ["fighterAttack"] = new FighterPrimaryMechanism(), ["direct"] = new DirectMechanism(), ["missile"] = new MissileMechanism(), ["pulse"] = new PulseMechanism(),
        ["burstJammer"] = new BurstJammerMechanism(), ["effect"] = new EffectMechanism(), ["selfEffect"] = new EffectMechanism(), ["spool"] = new DirectMechanism(), ["repair"] = new RepairMechanism(), ["energy"] = new EnergyMechanism(),["bomb"] = new BombMechanism(),["vorton"] = new VortonMechanism()
    };
    public static IEnumerable<string> Known => Registry.Keys;
    private sealed class CommandBurstMechanism : IMechanism { public ActivationPlan Activate(ActivationContext c)=>CommandBursts.Activate(c); }
    private sealed class PhenomenaMechanism : IMechanism { public ActivationPlan Activate(ActivationContext c)=>NativePhenomena.Activate(c); }
    private sealed class BurstJammerMechanism : IMechanism { public ActivationPlan Activate(ActivationContext c)=>new(){BurstJammers=NativeBurstJammer.Capture(c)}; }
    private sealed class BastionMechanism : IMechanism {public ActivationPlan Activate(ActivationContext c)=>new();}
    public static bool IsDamage(string mechanism)=>mechanism is "defender" or "beamDoomsday" or "doomsday" or "direct" or "spool" or "missile" or "pulse" or "bomb" or "vorton" or "fighterAttack";
    private sealed class ShipJumpMechanism : IMechanism {public ActivationPlan Activate(ActivationContext c)=>new(){ShipJump=ShipMicroJump.Prepare(c.Source.Id,c.Ability.Id,long.Parse(c.ActivationId,System.Globalization.CultureInfo.InvariantCulture),c.TimeUs,c.Ability.ShipJump!)};}
    private sealed class FighterJumpMechanism : IMechanism {public ActivationPlan Activate(ActivationContext c)=>new(){FighterJump=NEngine.Core.FighterJump.Schedule(c)};}
    private sealed class FighterPrimaryMechanism : IMechanism {public ActivationPlan Activate(ActivationContext c)=>FighterAttackMath.Activate(c);}
    private sealed class VortonMechanism : IMechanism
    {
        public ActivationPlan Activate(ActivationContext c){var result=VortonSystem.Resolve(c);return new(){Vorton=result,
            Damage=result.Hits.Select(h=>new DamageRequest(c.Source.Id,h.TargetId,h.DamageBeforeLayers,c.ActivationId,c.Ability.DamageProfile)).ToList()};}
    }
    private sealed class BombMechanism : IMechanism { public ActivationPlan Activate(ActivationContext c)=>new(){Bombs=[BombSystem.Launch(c)]}; }
    public static bool SelfTargeted(AbilityState a)=>RepairSystem.Self(a)||EnergySystem.Self(a)||a.Mechanism is "burstProjector" or "reactiveArmor" or "defender" or "phenomena" or "burstJammer" or "transportDoomsday" or "beamDoomsday" or "commandBurst" or "selfEffect" or "fighterJump" or "shipMicroJump" or "bastion" or "cycleMode";
    private sealed class EnergyMechanism : IMechanism
    {
        public ActivationPlan Activate(ActivationContext c)=>new(){Energy=[new(c.Source.Id,c.Target!.Id,c.Ability.Id,c.ActivationId,c.Ability.Energy!,c.Ability.Energy!.FalloffMeters is null?null:c.Ability.Range)]};
    }
    private sealed class RepairMechanism : IMechanism
    {
        public ActivationPlan Activate(ActivationContext c)=>new(){Repairs=[RepairSystem.Schedule(c)]};
    }
    private sealed class EffectMechanism : IMechanism
    {
        public ActivationPlan Activate(ActivationContext c) => new() {
            Effects = c.Ability.Effects.Select(e => new EffectRequest(c.Source.Id, c.Ability.Id, e.IntrinsicSourceRestriction?c.Source.Id:c.Target!.Id,
                c.ActivationId, c.Ability.Activations, c.Ability.Range, e.DurationMode=="paid_cycle"?e with{DurationUs=c.Ability.CycleUs}:e, c.Source.CurrentModeId){Ecm=EcmSystem.Capture(c,e)}).ToList() };
    }
    private sealed class DirectMechanism : IMechanism
    {
        public ActivationPlan Activate(ActivationContext c)
        {
            if(c.Ability.Turret is null)return new(){Damage=[new(c.Source.Id,c.Target!.Id,c.Ability.Damage,c.ActivationId,c.Ability.DamageProfile)]};
            var (distance,angular)=TurretMath.Geometry(c.Source.Position,c.Source.Velocity,c.Target!.Position,c.Target.Velocity);
            var chance=TurretMath.Chance(distance,angular,c.Target.Capabilities!.SignatureRadiusMeters??throw new EngineException("TARGET_SIGNATURE","Explicit target signature required."),c.Ability.Range,c.Ability.Turret);
            var shot=TurretMath.Roll(chance,TurretMath.Sample(c.Seed,c.Source.Id,c.EmitterId is null?c.Ability.Id:"fighter/"+Wire.Hash(new{ability=c.Ability.Id,member=c.EmitterId}),c.Ability.Activations,c.Target.Id),c.Ability.Damage)
                with{SourceEffects=c.Source.Capabilities!.Contributions.Where(e=>EffectSystem.WeaponEligible(e.Channel,c.Ability)).ToArray()};
            return new(){Turret=shot,Damage=shot.Hit?[new(c.Source.Id,c.Target.Id,shot.AppliedBeforeResistances,c.ActivationId,c.Ability.DamageProfile)]:[]};
        }
    }
    private sealed class PulseMechanism : IMechanism
    {
        public ActivationPlan Activate(ActivationContext c) => new()
        { Pulses = [new(c.Source.Id, c.Source.Position, c.Ability.Range, c.Ability.Damage, c.ActivationId,c.Ability.DamageProfile)] };
    }
    private sealed class MissileMechanism : IMechanism
    {
        public ActivationPlan Activate(ActivationContext c) => new()
        {
            Missiles = [new() { Breacher=c.Ability.Breacher,Id = (c.Ability.Breacher is null?"missile-":"breacher-") + c.ActivationId+(c.EmitterId is null?"":"-"+c.EmitterId), EmitterId=c.EmitterId, SourceId = c.Source.Id, AbilityId=c.Ability.Id,
                LaunchedAtUs=c.TimeUs,
                LaunchCycleUs=c.Ability.CycleUs,LaunchSpoolCycles=c.PriorSpoolCycles,LaunchChargeKey=c.Ability.ReloadSettings?.CargoKey,
                LaunchPosition=c.Source.Position,LaunchRangeSamples=MissileLaunchEffects.Capture(c.Source,c.Ability),
                TargetId = c.Target!.Id, ActivationId = c.ActivationId, Position = c.Source.Position,
                Speed = c.Ability.MissileSpeed, Damage = c.Ability.Damage, DamageProfile=c.Ability.DamageProfile, Application=c.Ability.MissileApplication, Hitpoints = c.Ability.MissileHp,SignatureRadiusMeters=c.Ability.MissileSignatureRadiusMeters,
                LaunchEffectIds=c.Source.Capabilities!.Contributions.Where(e=>EffectSystem.WeaponEligible(e.Channel,c.Ability)).Select(e=>e.EffectId).ToArray(),
                ExpiresAtUs = checked(c.TimeUs + c.Ability.FlightLifetimeUs) }]
        };
    }
}
