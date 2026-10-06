namespace NEngine.Core;

public sealed record FighterAttackDefinition(MissileApplicationDefinition Application,string FalloffRef){public int? ReceiverAttributeId { get; init; }}
public sealed record FighterAttackSettings(MissileApplicationSettings Application,double FalloffMeters){public int? ReceiverAttributeId { get; init; }}
public sealed record FighterEngagement(int Members,double DistanceMeters,double TargetSignatureMeters,double TargetSpeedMetersPerSecond);
public sealed record FighterAttackResult(string RuleVersion,double PerMemberDamage,int Members,double OptimalMeters,double FalloffMeters,double DistanceMeters,
    double RangeMultiplier,MissileApplicationResult Application,double AppliedBeforeResistances){
    public Dogma.DogmaTrace? ReceiverTrace { get; init; }
    public double? DamageBeforeLayers { get; init; }
}

/// <summary>Fighter primary application is deterministic signature/speed application times continuous range falloff.</summary>
public static class FighterAttackMath
{
    public const string RuleVersion="fighter-primary-application-v2";
    public static double Exponent(double reduction,double sensitivity)
    {
        if(!double.IsFinite(reduction)||!double.IsFinite(sensitivity)||reduction<=1||sensitivity<=1)
            throw new EngineException("FIGHTER_REDUCTION","Fighter reduction and sensitivity must be finite and greater than one.");
        return AttributeEvaluator.Finite(Math.Log(reduction)/Math.Log(sensitivity));
    }
    public static void Validate(FighterAttackSettings s)
    {
        if(s.Application is null||!double.IsFinite(s.FalloffMeters)||s.FalloffMeters is <0 or >1e9||s.ReceiverAttributeId is not(null or FighterMissileReceiver.AttributeId))
            throw new EngineException("FIGHTER_ATTACK","Explicit application and bounded nonnegative falloff required.");
        MissileMath.Validate(s.Application);
    }
    public static FighterAttackResult Apply(FighterAttackSettings s,double perMemberDamage,double optimal,FighterEngagement e)
    {
        Validate(s);
        if(!double.IsFinite(perMemberDamage)||perMemberDamage is <0 or >1e9||!double.IsFinite(optimal)||optimal is <0 or >1e9
            ||e.Members is <1 or >12||!double.IsFinite(e.DistanceMeters)||e.DistanceMeters is <0 or >1e9)
            throw new EngineException("FIGHTER_ATTACK","Invalid member damage, count or range geometry.");
        var range=e.DistanceMeters<=optimal?1:s.FalloffMeters==0?0:Math.Pow(.5,Math.Pow((e.DistanceMeters-optimal)/s.FalloffMeters,2));
        var application=MissileMath.Apply(s.Application,e.TargetSignatureMeters,e.TargetSpeedMetersPerSecond,AttributeEvaluator.Finite(perMemberDamage*e.Members));
        return new(RuleVersion,perMemberDamage,e.Members,optimal,s.FalloffMeters,e.DistanceMeters,range,application,
            AttributeEvaluator.Finite(application.AppliedBeforeResistances*range));
    }
    public static ActivationPlan Activate(ActivationContext c)
    {
        var target=c.Target!;
        var result=Apply(c.Ability.FighterAttack!,NativeFighterDamage.Sample(c.Source,c.Source.Abilities.Single(a=>a.Id==c.Ability.Id)),c.Ability.Range,
            new(c.Source.Fighter!.LivingMembers,(target.Position-c.Source.Position).Length(),target.Capabilities!.SignatureRadiusMeters??throw new EngineException("TARGET_SIGNATURE","Explicit fighter target signature required."),target.Velocity.Length()));
        if(c.Ability.FighterAttack!.ReceiverAttributeId is not null)result=FighterMissileReceiver.Apply(result,target.Capabilities!.FighterMissileReceiverTrace
            ??throw new EngineException("FIGHTER_MISSILE_RECEIVER_REQUIRED","Target requires a sourced anti-fighter missile receiver."));
        return new(){FighterAttack=result,Damage=[new(c.Source.Id,target.Id,result.DamageBeforeLayers??result.AppliedBeforeResistances,c.ActivationId,c.Ability.DamageProfile)]};
    }
}
