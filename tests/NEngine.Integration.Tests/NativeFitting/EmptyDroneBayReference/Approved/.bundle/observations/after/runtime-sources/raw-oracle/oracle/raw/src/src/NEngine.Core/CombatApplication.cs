namespace NEngine.Core;

public sealed record FighterWeaponProjection(double PerMemberDamage,int LivingMembers,double OptimalMeters,FighterAttackSettings Settings);
public sealed record CombatApplicationReport(long TimeUs,long Revision,string SourceId,string AbilityId,string TargetId,string Mechanism,
    double DistanceMeters,double ColdNominalDps,double NextNominalVolley,double NextNominalDps,double ApplicationMultiplier,
    double NextAppliedVolleyBeforeResistances,double NextAppliedDpsBeforeResistances,
    TurretChance? Turret,MissileApplicationResult? Missile,FighterAttackResult? Fighter)
{
    public string RuleVersion=>CombatApplication.RuleVersion;
    public double SpoolMultiplier { get; init; } = 1;
    public bool TargetSwitchResetsSpool { get; init; }
    public double? NextDamageBeforeLayers { get; init; }
    public string Scope=>"current_geometry_fixed_attributes_next_shot_potential_before_resistances_not_observed_dps";
    public string Exclusions=>"No activation admission, locking, ammunition, capacitor, reload, busy/cooldown, flight/interception, target survival or future movement; turret values are expectations, not random samples.";
    public bool FullCombatSupported=>false;
}

/// <summary>Read-only potential using the same application mathematics as battle, never consumes a random draw.</summary>
public static class CombatApplication
{
    public const string RuleVersion="current-target-application-v2";
    public static CombatApplicationReport Describe(WorldState world,string sourceId,string abilityId,string targetId)
    {
        var source=world.Ships.SingleOrDefault(s=>s.Id==sourceId);var target=world.Ships.SingleOrDefault(s=>s.Id==targetId);
        var ability=source?.Abilities.SingleOrDefault(a=>a.Id==abilityId);
        if(source is null||target is null||ability is null||source.Id==target.Id)
            throw new EngineException("COMBAT_APPLICATION_SELECTION","Choose an existing source weapon and a different target.");
        if(source.Destroyed||target.Destroyed||!DroneSystem.InSpace(source)||!DroneSystem.InSpace(target))
            throw new EngineException("COMBAT_APPLICATION_SPACE","Current geometry requires two living entities in space.");
        if(source.Capabilities is null||target.Capabilities is null)throw new EngineException("CAPABILITIES_MISSING","Current capability snapshots required.");
        var stats=source.Capabilities.Abilities[abilityId];var distance=(target.Position-source.Position).Length();
        var resetsSpool=ability.SpoolSettings is not null&&ability.Spool.TargetId is not null&&ability.Spool.TargetId!=targetId;
        var spoolMultiplier=resetsSpool?1:Spooling.Multiplier(ability);
        var seconds=stats.CycleUs/1e6;var next=AttributeEvaluator.Finite(stats.Damage*spoolMultiplier);
        var signature=target.Capabilities.SignatureRadiusMeters??throw new EngineException("TARGET_SIGNATURE","Explicit current target signature required.");
        TurretChance? turret=null;MissileApplicationResult? missile=null;FighterAttackResult? fighter=null;double multiplier;
        if(ability.Mechanism=="fighterAttack"&&stats.FighterAttack is {} primary&&source.Fighter is {} squadron){
            var perMember=stats.FighterPerMemberDamage??ability.Damage;
            next=AttributeEvaluator.Finite(perMember*squadron.LivingMembers);
            fighter=FighterAttackMath.Apply(primary,perMember,stats.Range,new(squadron.LivingMembers,distance,signature,target.Velocity.Length()));
            if(primary.ReceiverAttributeId is not null)fighter=FighterMissileReceiver.Apply(fighter,target.Capabilities.FighterMissileReceiverTrace
                ??throw new EngineException("FIGHTER_MISSILE_RECEIVER_REQUIRED","Target requires a sourced anti-fighter missile receiver."));
            multiplier=fighter.RangeMultiplier*fighter.Application.Multiplier;
        }else if(ability.Mechanism is "direct" or "spool"&&stats.Turret is {} tracking){
            var geometry=TurretMath.Geometry(source.Position,source.Velocity,target.Position,target.Velocity);
            turret=TurretMath.Chance(geometry.Distance,geometry.Angular,signature,stats.Range,tracking);multiplier=turret.ExpectedMultiplier;
        }else if(ability.Mechanism=="missile"&&stats.MissileApplication is {} application){
            missile=MissileMath.Apply(application,signature,target.Velocity.Length(),next);multiplier=missile.Multiplier;
        }else throw new EngineException("COMBAT_APPLICATION_UNSUPPORTED","Only configured conventional turrets, missiles and fighter primary attacks have a single-target application projection.");
        var applied=fighter?.AppliedBeforeResistances??missile?.AppliedBeforeResistances??AttributeEvaluator.Finite(next*multiplier);
        return new(world.TimeUs,world.Revision,sourceId,abilityId,targetId,ability.Mechanism,distance,stats.Damage/seconds,next,next/seconds,multiplier,
            applied,applied/seconds,turret,missile,fighter){SpoolMultiplier=spoolMultiplier,TargetSwitchResetsSpool=resetsSpool,NextDamageBeforeLayers=fighter?.DamageBeforeLayers};
    }
}
