namespace NEngine.Core.Data;

public sealed record EveFighterMwdResult(int BuildNumber,string SourceSha256,int TypeId,double BaseSpeed,double BaseSignature,
    double SpeedBonusPercent,double SignatureBonusPercent,double DurationSeconds,double CooldownSeconds,string CooldownAnchor,
    double RestartIntervalSeconds,FighterAbilitySlotMetadata Metadata,IReadOnlyList<SdeValue> Inputs,IReadOnlyList<int> UnappliedEffects)
{
    public string RuleVersion=>"bare-fighter-mwd-input-v1";
    public double ActiveMaximumSpeed=>BaseSpeed*(1+SpeedBonusPercent/100);
    public double ActiveSignatureRadius=>BaseSignature*(1+SignatureBonusPercent/100);
    public string Scope=>"bare_type_no_skills_carrier_modules_or_server_cooldown_anchor_certification";
    public bool FullCombatSupported=>false;
}
public static class EveFighterMwd
{
    public static EveFighterMwdResult Analyze(SdeStore store,int id,string cooldownAnchor){
        if(cooldownAnchor is not ("activation" or "planned_effect_end"))throw new EngineException("FIGHTER_MWD_COOLDOWN_POLICY","Explicit experimental cooldown anchor required.");
        var type=store.Read("types",id);var group=SdeCompiler.Integer(type,"groupID");
        var effects=SdeCompiler.Array(store.Read("typeDogma",id),"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).ToArray();
        var catalog=FighterAbilityMetadata.Analyze(store,id);var slots=catalog.Abilities.Where(a=>a.AbilityId==4).ToArray();var effect=store.Read("dogmaEffects",6441);
        if(group is not (1652 or 1653)||!type.GetProperty("published").GetBoolean()||!effects.Contains(6441)||slots.Length!=1
            ||slots[0].Duration is not {EffectId:6441}||slots[0].CooldownSeconds is null||slots[0].TargetMode!="untargeted"||slots[0].Charges is not null||slots[0].UninterpretedFields.Count!=0
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=2157||SdeCompiler.Integer(effect,"effectCategoryID")!=1||effect.GetProperty("name").GetString()!="fighterAbilityMicroWarpDrive"
            ||effect.TryGetProperty("modifierInfo",out _))throw new EngineException("EVE_FIGHTER_MWD","Published light/heavy fighter MWD with explicit known ability metadata required.");
        var inputs=new List<SdeValue>();
        double Read(int attribute,int unit){var v=store.Attribute(id,attribute);if(v.UnitId!=unit||!double.IsFinite(v.Value)||v.Value<=0)throw new EngineException("EVE_FIGHTER_MWD_VALUE","Positive explicit base parameter with expected unit required.");inputs.Add(v);return v.Value;}
        var speed=Read(37,11);var signature=Read(552,1);var boost=Read(2152,124);var signatureBoost=Read(2153,124);var duration=Read(2157,101)/1000;var cooldown=slots[0].CooldownSeconds!.Value;
        var cycle=cooldownAnchor=="activation"?Math.Max(duration,cooldown):duration+cooldown;
        if(boost>1000||signatureBoost>1000||cycle is <.001 or >3600||duration!=slots[0].Duration!.Seconds)throw new EngineException("EVE_FIGHTER_MWD_VALUE","Source values exceed runtime bounds or duration binding differs.");
        return new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,id,speed,signature,boost,signatureBoost,duration,cooldown,cooldownAnchor,cycle,slots[0],inputs,effects.Where(e=>e!=6441).ToArray());
    }
}
