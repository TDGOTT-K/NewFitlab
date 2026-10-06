using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveDisruptionProjection(string InstanceId,int TypeId,int EffectId,int? ScriptTypeId,bool Active,
    Dictionary<EffectChannel,double> Strengths,double CycleSeconds,double CapacitorPerCycle,double OptimalMeters,double FalloffMeters,IReadOnlyList<string> AttributeKeys)
{
    public string RuleVersion=>"eve-disruption-input-v2";
    public int TargetResistanceAttributeId=>EffectId==6422?2112:2113;
    public bool FullCombatSupported=>false;
    public string Scope=>"fitted_source_and_fixed_script_parameters_no_target_or_runtime_policy";
}
public static class EveDisruption
{
    public static bool Recognized(int id)=>id is 6422 or 6423 or 6424;
    public static bool IsModule(SdeStore store,int type){var row=store.Read("typeDogma",type);return row.TryGetProperty("dogmaEffects",out var effects)&&effects.ValueKind==JsonValueKind.Array&&effects.EnumerateArray().Any(e=>Recognized(e.GetProperty("effectID").GetInt32()));}
    public static IEnumerable<EffectChannel> ReceiverChannels=>Channels(6424).Concat(Channels(6423)).Select(c=>c.Channel);
    public static IEnumerable<EffectChannel> SensorReceiverChannels=>Channels(6422).Select(c=>c.Channel);
    private static (EffectChannel Channel,int Attribute,int Unit)[] Channels(int effect)=>effect==6422?
        [(EffectChannel.LockRange,309,105),(EffectChannel.ScanResolution,566,105)]:effect==6424?
        [(EffectChannel.TurretTracking,767,105),(EffectChannel.TurretOptimal,351,105),(EffectChannel.TurretFalloff,349,105)]:
        [(EffectChannel.MissileFlightSpeed,547,105),(EffectChannel.MissileFlightTime,596,121),(EffectChannel.MissileExplosionVelocity,847,105),(EffectChannel.MissileExplosionRadius,848,105)];
    private static bool Number(JsonElement e,string key,int expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
    private static bool Text(JsonElement e,string key,string expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String&&v.GetString()==expected;
    private static double Explicit(DogmaGraph graph,DogmaItem item,int id,int unit){
        if(!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit||!item.Attributes.TryGetValue(id,out var value)||!double.IsFinite(value.Value))
            throw new EngineException("EVE_DISRUPTION_ATTRIBUTE","Explicit attribute with admitted unit required: "+item.Id+"/"+id);
        return value.Value;
    }
    public static void ValidateScript(SdeStore store,DogmaGraph graph,DogmaItem module,DogmaItem script,int effect)
    {
        var group=effect==6422?911:effect==6424?909:1569;
        if(module.GroupId!=(effect==6422?208:291)||script.GroupId!=group||Explicit(graph,module,604,115)!=group
            ||Explicit(graph,module,128,117)<=0
            ||Explicit(graph,module,128,117)!=Explicit(graph,script,128,117)
            ||Explicit(graph,script,161,9)<=0||Explicit(graph,module,38,9)<Explicit(graph,script,161,9))
            throw new EngineException("EVE_DISRUPTION_SCRIPT","Script group, size or volume does not match this module.");
        var expected=effect==6422?new[]{(3597,1314,566),(3598,1313,309)}:effect==6424?new[]{(3599,1316,767),(3600,1315,351),(3686,1332,349)}:
            new[]{(6128,2023,848),(6129,2024,847),(6130,2025,547),(6131,2026,596)};
        var references=store.Read("typeDogma",script.TypeId).GetProperty("dogmaEffects").EnumerateArray().ToArray();
        if(references.Length!=expected.Length||!references.Select(r=>r.GetProperty("effectID").GetInt32()).Order().SequenceEqual(expected.Select(e=>e.Item1).Order()))
            throw new EngineException("EVE_DISRUPTION_SCRIPT","Script effect set differs from admitted modifier bindings.");
        foreach(var (id,source,target) in expected){
            var e=store.Read("dogmaEffects",id);
            if(!Number(e,"effectCategoryID",0)||!e.TryGetProperty("modifierInfo",out var info)||info.ValueKind!=JsonValueKind.Array||info.GetArrayLength()!=1)
                throw new EngineException("EVE_DISRUPTION_SCRIPT","Script must contain one passive modifier per effect.");
            var m=info[0];
            if(!Text(m,"domain","otherID")||!Text(m,"func","ItemModifier")||!Number(m,"operation",6)||!Number(m,"modifyingAttributeID",source)||!Number(m,"modifiedAttributeID",target))
                throw new EngineException("EVE_DISRUPTION_SCRIPT","Script scope or operation differs.");
            var strength=Explicit(graph,script,source,105);
            if(strength is < -100 or >1000)throw new EngineException("EVE_DISRUPTION_SCRIPT","Script modifier strength is outside admitted bounds.");
        }
    }
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault)
    {
        var id=effect.GetProperty("_key").GetInt32();
        if(!isDefault||module.CategoryId!=7||module.GroupId!=(id==6422?208:291)||!module.RequiredSkills.ContainsKey(id==6422?3433:3434)
            ||!Text(effect,"name",id==6422?"remoteSensorDampFalloff":id==6424?"shipModuleTrackingDisruptor":"shipModuleGuidanceDisruptor")
            ||!Number(effect,"effectCategoryID",2)||!Number(effect,"durationAttributeID",73)||!Number(effect,"dischargeAttributeID",6)
            ||!Number(effect,"rangeAttributeID",54)||!Number(effect,"falloffAttributeID",2044)||!Number(effect,"distribution",1)
            ||(id==6422?effect.TryGetProperty("resistanceAttributeID",out _)||Explicit(graph,module,2138,119)!=2112:!Number(effect,"resistanceAttributeID",2113))
            ||new[]{"rangeChance","electronicChance","propulsionChance","isAssistance","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||!effect.TryGetProperty("isOffensive",out var offensive)||offensive.ValueKind!=JsonValueKind.True
            ||effect.TryGetProperty("modifierInfo",out var mods)&&(mods.ValueKind!=JsonValueKind.Array||mods.GetArrayLength()!=0))
            throw new EngineException("EVE_DISRUPTION_METADATA","Disruption metadata differs from admitted source rules.");
        foreach(var (_,attribute,unit) in Channels(id))_=Explicit(graph,module,attribute,unit);
        foreach(var (attribute,unit,positive) in new[]{(6,114,false),(73,101,true),(54,1,false),(2044,1,false)}){
            var value=Explicit(graph,module,attribute,unit);if(positive?value<=0:value<0)throw new EngineException("EVE_DISRUPTION_VALUE","Invalid activation or range input.");
        }
    }
    public static EveDisruptionProjection Project(DogmaEvaluator evaluator,DogmaItem module,EveFitItem input,int effect)
    {
        var keys=new List<string>();
        double Read(int id,int unit){var t=evaluator.Evaluate(module.Id,id);if(t.UnitId!=unit)throw new EngineException("EVE_DISRUPTION_UNIT",t.Key);keys.Add(t.Key);return t.Value;}
        var strengths=new Dictionary<EffectChannel,double>();
        foreach(var (channel,id,unit) in Channels(effect)){
            var value=Read(id,unit);
            if(!double.IsFinite(value)||value is < -100 or >1000||(channel==EffectChannel.MissileExplosionRadius?value<0:value>0))
                throw new EngineException("EVE_DISRUPTION_VALUE","Disruption strength has an unsupported sign or magnitude.");
            strengths.Add(channel,value);
        }
        var cycle=Read(73,101)/1000;var cost=Read(6,114);var optimal=Read(54,1);var falloff=Read(2044,1);
        if(effect==6422&&Read(2138,119)!=2112)throw new EngineException("EVE_DISRUPTION_RECEIVER","Fitted sensor module must still reference the admitted receiver.");
        if(cycle<=0||cost<0||optimal<0||falloff<0)throw new EngineException("EVE_DISRUPTION_VALUE","Invalid fitted activation or range.");
        return new(input.Id,input.TypeId,effect,input.ChargeTypeId,input.Active,strengths,cycle,cost,optimal,falloff,keys);
    }
    public static double Receiver(DogmaEvaluator evaluator,int attribute=2113){
        var t=evaluator.Evaluate("ship",attribute);
        if(t.UnitId!=108||!double.IsFinite(t.Value)||t.Value is <0 or >1)throw new EngineException("EVE_DISRUPTION_RECEIVER","Disruption strength multiplier must be in [0,1].");
        return t.Value;
    }
}
