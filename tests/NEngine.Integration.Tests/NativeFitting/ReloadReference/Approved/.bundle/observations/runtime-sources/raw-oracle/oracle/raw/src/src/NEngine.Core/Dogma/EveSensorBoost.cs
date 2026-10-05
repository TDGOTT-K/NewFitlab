using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveSensorBoostProjection(string InstanceId,int TypeId,int? ScriptTypeId,bool Active,
    Dictionary<EffectChannel,double> Strengths,double CycleSeconds,double CapacitorPerCycle,double OptimalMeters,double FalloffMeters,IReadOnlyList<string> AttributeKeys)
{
    public string RuleVersion=>"eve-remote-sensor-boost-input-v1";
    public bool FullCombatSupported=>false;
    public int TargetResistanceAttributeId=>2135;
    public bool DisallowAgainstEwImmuneTarget=>true;
    public string Scope=>"fitted_remote_sensor_source_and_fixed_scripts_no_runtime_policy";
}
public static class EveSensorBoost
{
    public static readonly (EffectChannel Channel,int Attribute)[] Channels=[(EffectChannel.LockRange,309),(EffectChannel.ScanResolution,566),
        (EffectChannel.RadarStrength,1030),(EffectChannel.LadarStrength,1028),(EffectChannel.MagnetometricStrength,1029),(EffectChannel.GravimetricStrength,1027)];
    public static bool Recognized(int id)=>id==6427;
    public static bool IsModule(SdeStore store,int type)=>store.Read("typeDogma",type).TryGetProperty("dogmaEffects",out var effects)&&effects.EnumerateArray().Any(e=>Recognized(e.GetProperty("effectID").GetInt32())||EveLocalSensorBoost.Recognized(e.GetProperty("effectID").GetInt32()));
    static bool Number(JsonElement e,string key,int expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
    static bool Text(JsonElement e,string key,string expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String&&v.GetString()==expected;
    static double Explicit(DogmaGraph graph,DogmaItem item,int id,int unit){
        if(!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit||!item.Attributes.TryGetValue(id,out var value)||!double.IsFinite(value.Value))throw new EngineException("EVE_SENSOR_BOOST_ATTRIBUTE","Explicit sensor boost attribute required: "+item.Id+"/"+id);
        return value.Value;
    }
    public static void ValidateScript(SdeStore store,DogmaGraph graph,DogmaItem module,DogmaItem script){
        if(module.GroupId is not (212 or 290)||script.GroupId!=910||Explicit(graph,module,604,115)!=910||Explicit(graph,module,128,117)!=1||Explicit(graph,script,128,117)!=1
            ||Explicit(graph,script,161,9)<=0||Explicit(graph,module,38,9)<Explicit(graph,script,161,9))throw new EngineException("EVE_SENSOR_BOOST_SCRIPT","Incompatible sensor boost script size, group or volume.");
        var references=store.Read("typeDogma",script.TypeId).GetProperty("dogmaEffects").EnumerateArray().Select(e=>e.GetProperty("effectID").GetInt32()).Order().ToArray();
        if(!references.SequenceEqual(new[]{3597,3598,6488}))throw new EngineException("EVE_SENSOR_BOOST_SCRIPT","Sensor boost script effect set differs.");
        foreach(var (id,source,targets) in new[]{(3597,1314,new[]{566}),(3598,1313,new[]{309}),(6488,2282,new[]{1027,1028,1029,1030})}){
            var effect=store.Read("dogmaEffects",id);var mods=effect.TryGetProperty("modifierInfo",out var info)&&info.ValueKind==JsonValueKind.Array?info.EnumerateArray().ToArray():[];
            if(!Number(effect,"effectCategoryID",0)||mods.Length!=targets.Length||!mods.Select(m=>m.GetProperty("modifiedAttributeID").GetInt32()).Order().SequenceEqual(targets.Order())
                ||mods.Any(m=>!Text(m,"domain","otherID")||!Text(m,"func","ItemModifier")||!Number(m,"operation",6)||!Number(m,"modifyingAttributeID",source)))throw new EngineException("EVE_SENSOR_BOOST_SCRIPT","Sensor script scope or operation differs.");
            if(Explicit(graph,script,source,105) is < -100 or >1000)throw new EngineException("EVE_SENSOR_BOOST_SCRIPT","Unsupported script strength.");
        }
    }
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        if(!isDefault||module.CategoryId!=7||module.GroupId!=290||!module.RequiredSkills.ContainsKey(3433)||!Number(effect,"_key",6427)||!Text(effect,"name","remoteSensorBoostFalloff")
            ||!Number(effect,"effectCategoryID",2)||!Number(effect,"dischargeAttributeID",6)||!Number(effect,"durationAttributeID",73)||!Number(effect,"rangeAttributeID",54)||!Number(effect,"falloffAttributeID",2044)||!Number(effect,"distribution",1)
            ||!effect.TryGetProperty("isAssistance",out var assist)||assist.ValueKind!=JsonValueKind.True
            ||new[]{"rangeChance","electronicChance","propulsionChance","isOffensive","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||effect.TryGetProperty("resistanceAttributeID",out _)||effect.TryGetProperty("modifierInfo",out var mods)&&(mods.ValueKind!=JsonValueKind.Array||mods.GetArrayLength()!=0)
            ||Explicit(graph,module,2138,119)!=2135||Explicit(graph,module,1798,137)!=1)throw new EngineException("EVE_SENSOR_BOOST_METADATA","Remote sensor source metadata differs from admitted rules.");
        foreach(var c in Channels)_=Explicit(graph,module,c.Attribute,105);
        foreach(var (id,unit) in new[]{(6,114),(73,101),(54,1),(2044,1)})if(Explicit(graph,module,id,unit)<0)throw new EngineException("EVE_SENSOR_BOOST_VALUE","Negative sensor boost activation input.");
    }
    public static EveSensorBoostProjection Project(DogmaEvaluator evaluator,DogmaItem module,EveFitItem input){
        var keys=new List<string>();double Read(int id,int unit){var t=evaluator.Evaluate(module.Id,id);if(t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("EVE_SENSOR_BOOST_UNIT",t.Key);keys.Add(t.Key);return t.Value;}
        var strengths=Channels.ToDictionary(c=>c.Channel,c=>Read(c.Attribute,105));
        if(strengths.Values.Any(v=>v is <0 or >1000)||Read(2138,119)!=2135||Read(1798,137)!=1)throw new EngineException("EVE_SENSOR_BOOST_VALUE","Unsupported sensor boost strength or receiver.");
        var cycle=Read(73,101)/1000;var cost=Read(6,114);var optimal=Read(54,1);var falloff=Read(2044,1);
        if(cycle<=0||cost<0||optimal<0||falloff<0)throw new EngineException("EVE_SENSOR_BOOST_VALUE","Unsupported sensor activation inputs.");
        return new(input.Id,input.TypeId,input.ChargeTypeId,input.Active,strengths,cycle,cost,optimal,falloff,keys);
    }
}
