using System.Buffers.Binary;

namespace NEngine.Core;

public sealed record VortonDefinition(string ArcRadiusRef,int MaximumSecondaryTargets,string SecondaryPolicy,MissileApplicationDefinition Application)
{ public bool NativeReceiverRequired { get; init; } }
public sealed record VortonSettings(double ArcRadiusMeters,int MaximumSecondaryTargets,string SecondaryPolicy,MissileApplicationSettings Application)
{ public bool NativeReceiverRequired { get; init; } }
public sealed record VortonCandidate(string TargetId,double DistanceFromPrimary,bool Eligible,string? Rejection,double? Rank);
public sealed record VortonHit(string TargetId,bool Primary,MissileApplicationResult Application)
{
    public NEngine.Core.Dogma.DogmaTrace? ReceiverTrace { get; init; }
    public double ReceiverMultiplier=>ReceiverTrace?.Value??1;
    public double DamageBeforeLayers=>AttributeEvaluator.Finite(Application.AppliedBeforeResistances*ReceiverMultiplier);
}
public sealed record VortonOutcome(string PrimaryId,Vec3 ArcCenter,VortonSettings Settings,IReadOnlyList<VortonCandidate> Candidates,IReadOnlyList<VortonHit> Hits,
    string RuleVersion=VortonSystem.RuleVersion)
{ public double TotalBeforeResistances=>AttributeEvaluator.Finite(Hits.Sum(h=>h.DamageBeforeLayers)); }

public static class VortonSystem
{
    public const string RuleVersion="primary-centered-vorton-v3";
    public static void Validate(VortonSettings s)
    {
        if(!double.IsFinite(s.ArcRadiusMeters)||s.ArcRadiusMeters<0||s.ArcRadiusMeters>1e9||s.MaximumSecondaryTargets<0||s.MaximumSecondaryTargets>31
            ||s.SecondaryPolicy is not ("all_other_ships" or "opposing_teams"))
            throw new EngineException("VORTON_PARAMETERS","Explicit bounded arc radius/count and supported synthetic secondary policy required.");
        MissileMath.Validate(s.Application);
    }
    private static double Rank(ulong seed,string source,string ability,long ordinal,string primary,string candidate)
    {
        var hash=Convert.FromHexString(Wire.Hash(new{domain=RuleVersion,seed,source,ability,ordinal,primary,candidate}));
        return (BinaryPrimitives.ReadUInt64BigEndian(hash)>>11)/9007199254740992d;
    }
    public static VortonOutcome Resolve(ActivationContext c)
    {
        var settings=c.Ability.Vorton??throw new EngineException("VORTON_PARAMETERS","Vorton settings absent.");Validate(settings);
        var ships=c.Ships??throw new EngineException("VORTON_WORLD","A ship snapshot is required.");
        if(ships.Count>32||ships.Select(s=>s.Id).Distinct().Count()!=ships.Count)throw new EngineException("VORTON_WORLD","Unique bounded ship snapshots required.");
        var primary=c.Target??throw new EngineException("VORTON_TARGET","Primary target required.");
        if(!DroneSystem.InSpace(primary)||primary.Id==c.Source.Id)throw new EngineException("VORTON_TARGET","Alive primary other than source required.");
        if(NativeVorton.TargetFailure(c.Source,primary,ships,settings) is {} failure)throw new EngineException(failure,"Native Vorton requires sourced receivers for every eligible target.");
        var candidates=new List<VortonCandidate>();
        foreach(var target in ships.OrderBy(s=>s.Id,StringComparer.Ordinal))
        {
            if(target.Id==primary.Id)continue;
            var distance=(target.Position-primary.Position).Length();
            var reason=target.Id==c.Source.Id?"SOURCE_EXCLUDED":target.Destroyed?"TARGET_DESTROYED":!DroneSystem.InSpace(target)?"TARGET_NOT_IN_SPACE":distance>settings.ArcRadiusMeters?"OUTSIDE_PRIMARY_RADIUS"
                :settings.SecondaryPolicy=="opposing_teams"&&target.Team==c.Source.Team?"TEAM_POLICY"
                :target.Capabilities?.SignatureRadiusMeters is null?"TARGET_SIGNATURE_REQUIRED":null;
            candidates.Add(new(target.Id,distance,reason is null,reason,reason is null?Rank(c.Seed,c.Source.Id,c.Ability.Id,c.Ability.Activations,primary.Id,target.Id):null));
        }
        var selected=candidates.Where(x=>x.Eligible).OrderBy(x=>x.Rank).ThenBy(x=>x.TargetId,StringComparer.Ordinal).Take(settings.MaximumSecondaryTargets).ToArray();
        var hits=new List<VortonHit>();
        void Add(ShipState target,bool isPrimary)
        {
            var application=MissileMath.Apply(settings.Application,target.Capabilities?.SignatureRadiusMeters??throw new EngineException("TARGET_SIGNATURE","Explicit target signature required."),target.Velocity.Length(),c.Ability.Damage)
                with{TargetEffects=target.Capabilities.Contributions.Where(e=>e.Channel is EffectChannel.SignatureRadius or EffectChannel.MaxSpeed or EffectChannel.Propulsion or EffectChannel.Mass or EffectChannel.InertiaModifier).ToArray()};
            var receiver=target.Capabilities.VortonReceiverTrace;
            if(receiver is not null)VortonReceiver.Validate(receiver);
            hits.Add(new(target.Id,isPrimary,application){ReceiverTrace=receiver});
        }
        Add(primary,true);
        foreach(var candidate in selected)Add(ships.Single(s=>s.Id==candidate.TargetId),false);
        return new(primary.Id,primary.Position,settings,candidates,hits);
    }
}
