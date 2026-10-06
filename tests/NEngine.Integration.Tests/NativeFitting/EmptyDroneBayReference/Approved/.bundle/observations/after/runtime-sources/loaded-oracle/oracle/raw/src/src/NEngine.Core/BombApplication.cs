namespace NEngine.Core;

public sealed record BombApplicationResult(double IncomingDamage,double TargetSignatureMeters,double ExplosionRadiusMeters,double Multiplier,double AppliedBeforeResistances)
{
    public IReadOnlyList<EffectContribution> TargetEffects { get; init; } = [];
    public string RuleVersion=>BombApplication.RuleVersion;
    public string Scope=>"signature_only_at_detonation_before_target_resistances_no_utility_application";
}
public static class BombApplication
{
    public const string RuleVersion="bomb-signature-application-v1";
    public static BombApplicationResult Apply(double damage,double targetSignatureMeters,double explosionRadiusMeters){
        if(!double.IsFinite(damage)||damage is <0 or >1e9||!double.IsFinite(targetSignatureMeters)||targetSignatureMeters is <=0 or >1e9
            ||!double.IsFinite(explosionRadiusMeters)||explosionRadiusMeters is <=0 or >1e9)throw new EngineException("BOMB_APPLICATION","Finite bounded damage and positive signature/explosion radius required.");
        var fraction=Math.Min(1,targetSignatureMeters/explosionRadiusMeters);
        return new(damage,targetSignatureMeters,explosionRadiusMeters,fraction,AttributeEvaluator.Finite(damage*fraction));
    }
}
