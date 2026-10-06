namespace NEngine.Core.Data;

public sealed record EveFighterJumpResult(int BuildNumber,string SourceSha256,int TypeId,double DistanceMeters,double PreparationSeconds,
    double CooldownSeconds,string CooldownAnchor,double RestartIntervalSeconds,FighterAbilitySlotMetadata Metadata,IReadOnlyList<SdeValue> Inputs)
{
    public double SignatureBonusPercent { get; init; }
    public string RuleVersion=>"bare-fighter-microjump-input-v1";
    public string Scope=>"bare_official_inputs_explicit_geometry_and_cooldown_experiment_no_skills_carrier_or_server_timing_certification";
    public bool FullCombatSupported=>false;
}
public static class EveFighterJump
{
    public static EveFighterJumpResult Analyze(SdeStore store,int id,string cooldownAnchor){
        if(cooldownAnchor is not ("activation" or "planned_effect_end"))throw new EngineException("FIGHTER_JUMP_COOLDOWN_POLICY","Explicit experimental cooldown anchor required.");
        var catalog=FighterAbilityMetadata.Analyze(store,id);var slots=catalog.Abilities.Where(a=>a.AbilityId==5).ToArray();var effect=store.Read("dogmaEffects",6442);
        if(!store.Read("types",id).GetProperty("published").GetBoolean()||slots.Length!=1||slots[0].Duration is not {EffectId:6442}
            ||slots[0].CooldownSeconds is null||slots[0].TargetMode!="pointTargeted"||slots[0].Charges is not null||slots[0].UninterpretedFields.Count!=0
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=2155||SdeCompiler.Integer(effect,"rangeAttributeID")!=2154||SdeCompiler.Integer(effect,"effectCategoryID")!=1
            ||effect.GetProperty("name").GetString()!="fighterAbilityMicroJumpDrive"||effect.TryGetProperty("modifierInfo",out _))
            throw new EngineException("EVE_FIGHTER_JUMP","Published fighter with known point-targeted microjump metadata required.");
        var distance=store.Attribute(id,2154);var duration=store.Attribute(id,2155);var signature=store.Attribute(id,2156);
        if(distance.UnitId!=1||duration.UnitId!=101||signature.UnitId!=124||!double.IsFinite(signature.Value)||signature.Value is <0 or >1000||!double.IsFinite(distance.Value)||distance.Value is <=0 or >1e9||duration.Value is <1 or >3600000)
            throw new EngineException("EVE_FIGHTER_JUMP_VALUE","Explicit bounded meter distance and millisecond duration required.");
        var seconds=duration.Value/1000;var cooldown=slots[0].CooldownSeconds!.Value;var cycle=cooldownAnchor=="activation"?Math.Max(seconds,cooldown):seconds+cooldown;
        if(cycle>3600||seconds!=slots[0].Duration!.Seconds)throw new EngineException("EVE_FIGHTER_JUMP_VALUE","Bounded restart interval and matching duration required.");
        return new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,id,distance.Value,seconds,cooldown,cooldownAnchor,cycle,slots[0],[distance,duration,signature]){SignatureBonusPercent=signature.Value};
    }
}
