using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveEcmProjection(string InstanceId,int TypeId,bool Active,SensorStrengths Strengths,double CycleSeconds,double CapacitorPerCycle,double OptimalMeters,double FalloffMeters,IReadOnlyList<string> AttributeKeys)
{
    public string RuleVersion=>"eve-ecm-input-v1";
    public int TargetResistanceAttributeId=>2253;
    public bool FullCombatSupported=>false;
    public string Scope=>"fitted_racial_ecm_source_parameters_no_target_or_runtime_policy";
}
public static class EveEcm
{
    public static bool Recognized(int id)=>id==6470;
    static bool Number(JsonElement e,string key,int expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
    static bool Text(JsonElement e,string key,string expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String&&v.GetString()==expected;
    static double Explicit(DogmaGraph graph,DogmaItem item,int id,int? unit){
        if(!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit||!item.Attributes.TryGetValue(id,out var value)||!double.IsFinite(value.Value))throw new EngineException("EVE_ECM_ATTRIBUTE","Explicit ECM attribute required: "+item.Id+"/"+id);
        return value.Value;
    }
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        if(!isDefault||module.CategoryId!=7||module.GroupId!=201||!module.RequiredSkills.ContainsKey(3427)||!Number(effect,"_key",6470)||!Text(effect,"name","remoteECMFalloff")
            ||!Number(effect,"effectCategoryID",2)||!Number(effect,"dischargeAttributeID",6)||!Number(effect,"durationAttributeID",73)||!Number(effect,"rangeAttributeID",54)||!Number(effect,"falloffAttributeID",2044)||!Number(effect,"distribution",1)||!Number(effect,"resistanceAttributeID",2253)
            ||!effect.TryGetProperty("isOffensive",out var offensive)||offensive.ValueKind!=JsonValueKind.True
            ||new[]{"rangeChance","electronicChance","propulsionChance","isAssistance","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||effect.TryGetProperty("modifierInfo",out var mods)&&(mods.ValueKind!=JsonValueKind.Array||mods.GetArrayLength()!=0)||Explicit(graph,module,2138,119)!=2253)
            throw new EngineException("EVE_ECM_METADATA","ECM source metadata differs from admitted rules.");
        foreach(var id in new[]{238,239,240,241})if(Explicit(graph,module,id,null)<0)throw new EngineException("EVE_ECM_VALUE","Negative ECM strength.");
        foreach(var (id,unit) in new[]{(6,114),(73,101),(54,1),(2044,1)})if(Explicit(graph,module,id,unit)<0)throw new EngineException("EVE_ECM_VALUE","Negative ECM activation input.");
    }
    public static EveEcmProjection Project(DogmaEvaluator evaluator,DogmaItem module,EveFitItem input){
        var keys=new List<string>();double Read(int id,int? unit){var t=evaluator.Evaluate(module.Id,id);if(t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("EVE_ECM_UNIT",t.Key);keys.Add(t.Key);return t.Value;}
        var strengths=new SensorStrengths(Read(241,null),Read(239,null),Read(240,null),Read(238,null));var cycle=Read(73,101)/1000;var cost=Read(6,114);var optimal=Read(54,1);var falloff=Read(2044,1);
        EcmSystem.Validate(new EcmSettings(strengths,falloff));
        if(Read(2138,119)!=2253||cycle<=0||cost<0||optimal<0)throw new EngineException("EVE_ECM_VALUE","Unsupported ECM activation input.");
        return new(input.Id,input.TypeId,input.Active,strengths,cycle,cost,optimal,falloff,keys);
    }
}
