using System.Buffers.Binary;
using System.Text.Json.Serialization;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record TurretDefinition(string TrackingRef,string SignatureResolutionRef,string FalloffRef);
public sealed record TurretSettings(double Tracking,double SignatureResolutionMeters,double FalloffMeters);
public sealed record TurretProjection(double OptimalMeters,TurretSettings Settings);
public sealed record TurretEngagement([property: JsonRequired] double DistanceMeters,[property: JsonRequired] double AngularRadiansPerSecond,[property: JsonRequired] double TargetSignatureMeters);
public sealed record TurretChance(double DistanceMeters,double AngularRadiansPerSecond,double TargetSignatureMeters,double OptimalMeters,
    TurretSettings Settings,double TrackingRatio,double? FalloffRatio,double HitChance,double ExpectedMultiplier,string? Limit);
public sealed record TurretShot(TurretChance Chance,double Sample,bool Hit,bool Wrecking,double Multiplier,double NominalDamage,double AppliedBeforeResistances)
{ public IReadOnlyList<EffectContribution> SourceEffects { get; init; } = []; }

public static class TurretMath
{
    public const string RuleVersion="turret-hit-quality-v1";
    public static object Describe(EveFitAnalysis fit,string weaponId,TurretEngagement engagement)
    {
        if(!fit.StaticCoverageComplete||fit.Errors.Count!=0||!fit.Weapons.TryGetValue(weaponId,out var weapon)||weapon.Turret is null)
            throw new EngineException("TURRET_COVERAGE","A covered native turret fit and weapon instance required.");
        var p=weapon.Turret;var chance=Chance(engagement.DistanceMeters,engagement.AngularRadiansPerSecond,engagement.TargetSignatureMeters,p.OptimalMeters,p.Settings);
        return new{ruleVersion=RuleVersion,staticRuleVersion=fit.RuleVersion,fit.BuildNumber,fit.SourceSha256,fit.FitHash,weaponId,weapon.NominalDps,weapon.Entropic,chance,
            expectedDpsBeforeResistances=AttributeEvaluator.Finite(weapon.NominalDps*chance.ExpectedMultiplier),
            expectedMaximumDpsBeforeResistances=AttributeEvaluator.Finite((weapon.Entropic?.MaximumDps??weapon.NominalDps)*chance.ExpectedMultiplier),
            scope="fixed_engagement_expectation_before_resistances_reload_resources_and_target_survival",fullCombatSupported=false};
    }
    public static void Validate(TurretSettings p)
    {
        if(!double.IsFinite(p.Tracking)||p.Tracking<=0||!double.IsFinite(p.SignatureResolutionMeters)||p.SignatureResolutionMeters<=0
            ||!double.IsFinite(p.FalloffMeters)||p.FalloffMeters<0)
            throw new EngineException("TURRET_PARAMETERS","Positive tracking/resolution and nonnegative falloff required.");
    }
    public static TurretChance Chance(double distance,double angular,double signature,double optimal,TurretSettings settings)
    {
        Validate(settings);
        if(!double.IsFinite(distance)||distance<0||!double.IsFinite(angular)||angular<0||!double.IsFinite(signature)||signature<=0||!double.IsFinite(optimal)||optimal<0)
            throw new EngineException("TURRET_GEOMETRY","Finite distance, angular velocity, positive signature and nonnegative optimal required.");
        var tracking=AttributeEvaluator.Finite(angular/settings.Tracking*(settings.SignatureResolutionMeters/signature));
        var excess=Math.Max(0,distance-optimal);
        if(excess>0&&settings.FalloffMeters==0)return new(distance,angular,signature,optimal,settings,tracking,null,0,0,"BEYOND_ZERO_FALLOFF");
        var range=excess==0?0:AttributeEvaluator.Finite(excess/settings.FalloffMeters);
        var chance=Math.Pow(.5,tracking*tracking+range*range);
        return new(distance,angular,signature,optimal,settings,tracking,range,chance,ExpectedMultiplier(chance),null);
    }
    public static double ExpectedMultiplier(double chance)
    {
        if(!double.IsFinite(chance)||chance<0||chance>1)throw new EngineException("TURRET_CHANCE","Chance must be in [0,1].");
        return chance<=.01?3*chance:.5*chance*chance+.49*chance+.02505;
    }
    public static TurretShot Roll(TurretChance chance,double sample,double damage)
    {
        _=ExpectedMultiplier(chance.HitChance);
        if(!double.IsFinite(sample)||sample<0||sample>=1||!double.IsFinite(damage)||damage<0)
            throw new EngineException("TURRET_ROLL","Sample must be in [0,1); damage must be finite and nonnegative.");
        var hit=sample<chance.HitChance;var wreck=hit&&sample<.01;var multiplier=!hit?0:wreck?3:sample+.49;
        return new(chance,sample,hit,wreck,multiplier,damage,AttributeEvaluator.Finite(damage*multiplier));
    }
    public static (double Distance,double Angular) Geometry(Vec3 position,Vec3 velocity,Vec3 targetPosition,Vec3 targetVelocity)
    {
        WorldFactory.CheckVector(position);WorldFactory.CheckVector(velocity);WorldFactory.CheckVector(targetPosition);WorldFactory.CheckVector(targetVelocity);
        var r=targetPosition-position;var v=targetVelocity-velocity;var distance=r.Length();
        if(distance==0)throw new EngineException("TURRET_GEOMETRY","Coincident ship centers do not define an angular velocity.");
        var cross=new Vec3(r.Y*v.Z-r.Z*v.Y,r.Z*v.X-r.X*v.Z,r.X*v.Y-r.Y*v.X);
        return(distance,AttributeEvaluator.Finite(cross.Length()/(distance*distance)));
    }
    public static double Sample(ulong seed,string source,string ability,long ordinal,string target)
    {
        var hash=Convert.FromHexString(Wire.Hash(new{domain=RuleVersion,seed,source,ability,ordinal,target}));
        return (BinaryPrimitives.ReadUInt64BigEndian(hash)>>11)/9007199254740992d;
    }
}
