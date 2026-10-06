using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveSmartbombProjection(string InstanceId,int TypeId,double CycleSeconds,double CapacitorPerCycle,
    double RadiusMeters,DamageVector Components,IReadOnlyList<string> AttributeKeys)
{
    public string RuleVersion=>EveSmartbomb.RuleVersion;
    public double VolleyDamage=>Components.Total;
    public double NominalDps=>AttributeEvaluator.Finite(VolleyDamage/CycleSeconds);
    public string Scope=>"per_target_before_resistances_within_radius_no_target_count_multiplier";
}

public static class EveSmartbomb
{
    public const string RuleVersion="native-smartbomb-input-v1";
    public static IReadOnlyList<int> Attributes { get; }=Array.AsReadOnly(new[]{73,6,99,114,116,117,118});
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault)
    {
        bool Number(string key,int expected)=>effect.TryGetProperty(key,out var v)&&v.TryGetInt32(out var n)&&n==expected;
        if(module.CategoryId!=7||module.GroupId!=72||!module.RequiredSkills.ContainsKey(3421)||!isDefault
            ||!Number("_key",38)||!Number("effectCategoryID",1)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)||!Number("rangeAttributeID",99)
            ||effect.GetProperty("name").GetString()!="empWave"||!effect.GetProperty("isOffensive").GetBoolean()||effect.GetProperty("isAssistance").GetBoolean()
            ||new[]{"rangeChance","electronicChance","propulsionChance","disallowAutoRepeat","isWarpSafe"}.Any(k=>!effect.TryGetProperty(k,out var flag)||flag.ValueKind!=JsonValueKind.False)
            ||new[]{"falloffAttributeID","trackingSpeedAttributeID","resistanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _))
            ||effect.TryGetProperty("modifierInfo",out var mods)&&mods.GetArrayLength()!=0)
            throw new EngineException("SMARTBOMB_METADATA","Expected untargeted native smartbomb activation metadata.");
        foreach(var id in Attributes){
            var unit=id==73?101:id==6?114:id==99?1:113;
            if(!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=unit)throw new EngineException("SMARTBOMB_ATTRIBUTE","Missing smartbomb attribute definition.");
            var value=module.Attributes.TryGetValue(id,out var a)?a.Value:id>=114&&d.DefaultValue==0?0:double.NaN;
            if(!double.IsFinite(value)||value<0||(id is 73 or 99)&&value<=0)throw new EngineException("SMARTBOMB_ATTRIBUTE","Explicit radius, duration, cost and declared damage defaults required.");
        }
    }
    public static EveSmartbombProjection Project(DogmaEvaluator evaluator,string module,string instance,int type)
    {
        var traces=new Dictionary<string,DogmaTrace>();foreach(var id in Attributes){var t=evaluator.Evaluate(module,id);traces.Add(t.Key,t);}
        return Read(traces,module,instance,type);
    }
    public static EveSmartbombProjection Read(IReadOnlyDictionary<string,DogmaTrace> traces,string module,string instance,int type)
    {
        double Read(int id,int unit){if(!traces.TryGetValue(module+"/"+id,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)
            throw new EngineException("SMARTBOMB_ATTRIBUTE","Missing or invalid smartbomb parameter.");return t.Value;}
        var cycle=Read(73,101)/1000;var radius=Read(99,1);var cost=Read(6,114);
        var damage=new DamageVector(Read(114,113),Read(116,113),Read(117,113),Read(118,113));damage.Validate();
        if(cycle<.001||radius<=0||damage.Total<=0)throw new EngineException("SMARTBOMB_ATTRIBUTE","Positive damage, radius and at least 1 ms cycle required.");
        return new(instance,type,cycle,cost,radius,damage,Attributes.Select(id=>module+"/"+id).ToArray());
    }
}
