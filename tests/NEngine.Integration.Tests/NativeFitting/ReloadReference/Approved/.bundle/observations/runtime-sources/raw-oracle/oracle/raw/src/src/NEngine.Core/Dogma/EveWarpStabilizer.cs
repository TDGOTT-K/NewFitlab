using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveWarpStabilizerProjection(string InstanceId,int TypeId,bool Active,double CapacitorPerActivation,
    double DurationSeconds,double ReactivationDelaySeconds,int Strength)
{
    public double NaturalRepeatSeconds=>DurationSeconds+ReactivationDelaySeconds;
    public string RuleVersion=>EveWarpStabilizer.RuleVersion;
    public string TimingScope=>"natural_completion_plus_declared_reactivation_delay_early_end_runtime_requires_explicit_policy";
    public CapacitorConsumer Consumer=>new(InstanceId,8121,CapacitorPerActivation,NaturalRepeatSeconds,CapacitorPerActivation/NaturalRepeatSeconds)
        {EffectDurationSeconds=DurationSeconds,ReactivationDelaySeconds=ReactivationDelaySeconds,TimingPolicy="natural_effect_end_plus_reactivation_delay"};
}
public static class EveWarpStabilizer
{
    public const string RuleVersion="native-warp-stabilizer-input-v1";
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        bool Number(string key,int n)=>effect.TryGetProperty(key,out var v)&&v.TryGetInt32(out var x)&&x==n;
        if(!isDefault||module.CategoryId!=7||module.GroupId!=315||!module.RequiredSkills.ContainsKey(3455)||module.Overheated
            ||effect.GetProperty("name").GetString()!="warpCoreStabilizerActive"||!Number("_key",8121)||!Number("effectCategoryID",1)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)
            ||new[]{"rangeChance","electronicChance","propulsionChance","disallowAutoRepeat","isAssistance","isOffensive","isWarpSafe"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||new[]{"rangeAttributeID","falloffAttributeID"}.Any(k=>effect.TryGetProperty(k,out _))
            ||!effect.TryGetProperty("modifierInfo",out var modifiers)||modifiers.GetArrayLength()!=1
            ||Wire.Hash(modifiers[0])!=Wire.Hash(new EveWarpTargetRule("shipID","ItemModifier",105,104,2).Metadata()))
            throw new EngineException("EVE_STABILIZER_METADATA","Exact conventional self stabilizer metadata required.");
        foreach(var (id,unit) in new (int,int?)[]{(6,114),(73,101),(669,101),(105,null)}){
            if(!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=unit||!module.Attributes.TryGetValue(id,out var v)||!double.IsFinite(v.Value))throw new EngineException("EVE_STABILIZER_ATTRIBUTE","Explicit source attribute and unit required.");
            if(id==105)_=WarpStabilizer.Strength(v.Value);else if(v.Value<0||id is 73 or 669&&v.Value==0)throw new EngineException("EVE_STABILIZER_ATTRIBUTE","Positive duration/delay and nonnegative cost required.");
        }
    }
    public static IReadOnlyList<DogmaModifier> Modifiers(DogmaItem module)=>[new(module.Id+".8121",module.Id,105,"ship",104,2,false,8121)];
    public static EveWarpStabilizerProjection Project(DogmaEvaluator e,DogmaItem module,EveFitItem input){
        if(input.ChargeTypeId is not null||input.Overheated)throw new EngineException("EVE_STABILIZER_INPUT","Unscripted cold conventional stabilizer required.");
        double Read(int id,int? unit){var t=e.Evaluate(module.Id,id);if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Origin=="declared_dogma_default")throw new EngineException("EVE_STABILIZER_ATTRIBUTE","Sourced fitted attribute required.");return t.Value;}
        var p=new EveWarpStabilizerProjection(input.Id,input.TypeId,input.Active,Read(6,114),Read(73,101)/1000,Read(669,101)/1000,WarpStabilizer.Strength(Read(105,null)));
        if(p.CapacitorPerActivation is <0 or >1e9||p.DurationSeconds<.001||p.ReactivationDelaySeconds<.001||p.NaturalRepeatSeconds>3600)throw new EngineException("EVE_STABILIZER_ATTRIBUTE","Bounded duration, delay and cost required.");return p;
    }
}
