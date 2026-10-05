using System.Text.Json.Serialization;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record MissileApplicationDefinition(string ExplosionRadiusRef,string ExplosionVelocityRef,string ReductionExponentRef);
public sealed record MissileApplicationSettings(double ExplosionRadiusMeters,double ExplosionVelocityMetersPerSecond,double ReductionExponent);
public sealed record MissileFlightProjection(double SpeedMetersPerSecond,double LifetimeSeconds,double Hitpoints)
{
    public double? SignatureRadiusMeters { get; init; }
    public string VelocityUnitBinding { get; init; } = "explicit_m_per_s";
    public double NominalPathMeters=>AttributeEvaluator.Finite(SpeedMetersPerSecond*LifetimeSeconds);
    public string Scope=>"straight_path_estimate_without_acceleration_or_target_motion";
}
public sealed record MissileEngagement([property: JsonRequired] double TargetSignatureMeters,[property: JsonRequired] double TargetSpeedMetersPerSecond);
public sealed record MissileApplicationResult(MissileApplicationSettings Settings,double TargetSignatureMeters,double TargetSpeedMetersPerSecond,
    double SignatureRatio,double SignatureLimit,double? VelocityLimit,double Multiplier,double NominalDamage,double AppliedBeforeResistances,
    string LimitingFactor,string RuleVersion=MissileMath.RuleVersion)
{
    public IReadOnlyList<EffectContribution> TargetEffects { get; init; } = [];
    public IReadOnlyList<string> SourceEffectIds { get; init; } = [];
}

public static class MissileMath
{
    public const string RuleVersion="missile-signature-speed-v1";
    public static void Validate(MissileApplicationSettings s)
    {
        if(!double.IsFinite(s.ExplosionRadiusMeters)||s.ExplosionRadiusMeters<=0||!double.IsFinite(s.ExplosionVelocityMetersPerSecond)||s.ExplosionVelocityMetersPerSecond<=0
            ||!double.IsFinite(s.ReductionExponent)||s.ReductionExponent<=0)
            throw new EngineException("MISSILE_APPLICATION_PARAMETERS","Positive finite explosion radius, velocity and reduction exponent required.");
    }
    public static MissileApplicationResult Apply(MissileApplicationSettings s,double signature,double speed,double damage)
    {
        Validate(s);
        if(!double.IsFinite(signature)||signature<=0||!double.IsFinite(speed)||speed<0||!double.IsFinite(damage)||damage<0)
            throw new EngineException("MISSILE_TARGET","Positive signature, nonnegative target speed and damage required.");
        var ratio=AttributeEvaluator.Finite(signature/s.ExplosionRadiusMeters);var size=Math.Min(1,ratio);double? velocity=null;
        // The modern SDE factor is already the exponent. No historic log(DRF)/log(5.5) conversion.
        if(speed>0) {
            var log=s.ReductionExponent*(Math.Log(signature)-Math.Log(s.ExplosionRadiusMeters)+Math.Log(s.ExplosionVelocityMetersPerSecond)-Math.Log(speed));
            velocity=log>=0?1:Math.Exp(log);
        }
        var factor=Math.Min(size,velocity??1);
        var limiting=factor==1?"FULL_APPLICATION":velocity is double v&&v<size?"TARGET_SPEED":"TARGET_SIGNATURE";
        return new(s,signature,speed,ratio,size,velocity,factor,damage,AttributeEvaluator.Finite(damage*factor),limiting);
    }
    public static object Describe(EveFitAnalysis fit,string weaponId,MissileEngagement engagement)
    {
        if(!fit.StaticCoverageComplete||fit.Errors.Count!=0||!fit.Weapons.TryGetValue(weaponId,out var weapon)||weapon.MissileApplication is null)
            throw new EngineException("MISSILE_APPLICATION_COVERAGE","Covered real missile fit and weapon instance required.");
        var application=Apply(weapon.MissileApplication,engagement.TargetSignatureMeters,engagement.TargetSpeedMetersPerSecond,weapon.VolleyDamage);
        return new{ruleVersion=RuleVersion,staticRuleVersion=fit.RuleVersion,fit.BuildNumber,fit.SourceSha256,fit.FitHash,weaponId,weapon.NominalDps,weapon.MissileFlight,application,
            appliedDpsBeforeResistances=AttributeEvaluator.Finite(weapon.NominalDps*application.Multiplier),
            scope="fixed_target_application_before_flight_interception_resistances_reload_and_resources",fullCombatSupported=false};
    }
}
