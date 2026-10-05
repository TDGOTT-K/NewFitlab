namespace NEngine.Core;

public sealed record RangedEffectApplication(long TimeUs,Vec3 SourcePosition,Vec3 TargetPosition,double OptimalMeters,double FalloffMeters,
    double MaximumMeters,double DistanceMeters,double RangeMultiplier,double PercentAfterResistance,double EffectivePercent,
    string RuleVersion=RangedEffects.RuleVersion);

/// <summary>Explicit synthetic live-geometry strength policy; target resistance precedes range, then the ordinary stacking graph applies.</summary>
public static class RangedEffects
{
    public const string RuleVersion="live-geometry-effect-strength-v4";
    public static double Maximum(double optimal,double falloff)
    {
        if(!double.IsFinite(optimal)||!double.IsFinite(falloff)||optimal<0||falloff<0||optimal+3*falloff>1e9)
            throw new EngineException("RANGED_EFFECT_RANGE","Finite nonnegative optimal/falloff and a maximum range within 1e9 meters required.");
        return optimal+3*falloff;
    }
    public static double ActivationRange(AbilityState ability,double optimal)=>(ability.Effects.FirstOrDefault()?.Ecm?.FalloffMeters??ability.Effects.FirstOrDefault()?.FalloffMeters) is double falloff?Maximum(optimal,falloff):optimal;
    public static void Validate(EffectPayload p)
    {
        if(p.FalloffMeters is null)return;
        if((p.Channel is not (EffectChannel.MaxSpeed or EffectChannel.SignatureRadius or EffectChannel.LockRange or EffectChannel.ScanResolution)&&!SensorStrength.Manages(p.Channel)&&EffectSystem.WeaponAttribute(p.Channel) is null)||!p.MaintainRange||p.DurationMode!="fixed"||p.Chance!=1||p.Propulsion is not null)
            throw new EngineException("RANGED_EFFECT_DEFINITION","Live geometry requires maintained deterministic remote motion/signature, targeting or weapon application/flight effects.");
        _=Maximum(0,p.FalloffMeters.Value);
    }
    public static RangedEffectApplication Apply(long now,Vec3 source,Vec3 target,double optimal,double falloff,double percent)
    {
        var maximum=Maximum(optimal,falloff);WorldFactory.CheckVector(source);WorldFactory.CheckVector(target);
        if(now<0||!double.IsFinite(percent)||percent is < -100 or >1000)throw new EngineException("RANGED_EFFECT_VALUE","Bounded strength and nonnegative time required.");
        var distance=(target-source).Length();
        var factor=distance<=optimal?1:falloff==0||distance>maximum?0:Math.Pow(.5,Math.Pow((distance-optimal)/falloff,2));
        return new(now,source,target,optimal,falloff,maximum,distance,factor,percent,percent*factor);
    }
    public static RangedEffectApplication? Sample(WorldState world,EffectState effect)=>effect.FalloffMeters is double falloff
        ?Apply(world.TimeUs,world.Ships.Single(s=>s.Id==effect.SourceId).Position,world.Ships.Single(s=>s.Id==effect.TargetId).Position,effect.Range,falloff,effect.Percent):null;
}
