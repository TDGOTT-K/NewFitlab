using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveWarpTargetRule(string Domain,string Function,int? SourceAttribute=null,int? TargetAttribute=null,int? Operation=null,int? RequiredSkillType=null,int? StoppedEffect=null)
{
    internal Dictionary<string,object> Metadata(){
        var m=new Dictionary<string,object>{{"domain",Domain},{"func",Function}};
        if(SourceAttribute is int s)m.Add("modifyingAttributeID",s);if(TargetAttribute is int t)m.Add("modifiedAttributeID",t);if(Operation is int o)m.Add("operation",o);
        if(RequiredSkillType is int k)m.Add("skillTypeID",k);if(StoppedEffect is int e)m.Add("effectID",e);return m;
    }
}
public sealed record EveWarpStoppedEffect(int EffectId,string Name,int DurationAttribute,int? RangeAttribute);
public sealed record EveWarpDisruptionProjection(string InstanceId,int TypeId,int EffectId,string Kind,bool Active,bool Overheated,
    double CycleSeconds,double CapacitorPerCycle,double OptimalMeters,int Strength,int? ActivationBlockStrength,double? TargetVelocityMultiplier,
    IReadOnlyList<EveWarpTargetRule> TargetRules,IReadOnlyList<EveWarpStoppedEffect> StoppedEffects,IReadOnlyList<string> AttributeKeys)
{
    public string RuleVersion=>EveWarpDisruption.RuleVersion;
    public bool RuntimeSupported=>Strength>0&&EffectId is 39 or 5934;
    public string Scope=>RuntimeSupported?"verified_complete_rules_experimental_maintained_lifecycle_native_ship_or_bound_bare_fighter_receivers":"static_source_only_zero_strength_runtime_not_admitted";
}
public sealed record EveWarpDisruptionInput(EveDataBinding Source,EveFitRequest Request,string FitHash,
    Dictionary<string,EveWarpDisruptionProjection> Modules,IReadOnlyDictionary<string,DogmaTrace> Attributes)
{
    public string RuleVersion { get; init; }=EveWarpDisruption.RuleVersion;
    public bool RuntimeSupported=>Modules.Count>0&&Modules.Values.All(p=>p.RuntimeSupported);
    public string Scope=>RuntimeSupported?"verified_source_inputs_native_ship_or_bound_bare_fighter_receivers_no_drone_bubbles_or_full_EVE_entry_certification":"static_source_only_zero_strength_runtime_not_admitted";
}
public static class EveWarpDisruption
{
    public const string RuleVersion="eve-warp-disruption-input-v5";
    public static bool Recognized(int effect)=>effect is 39 or 5934;
    static IReadOnlyList<EveWarpTargetRule> Rules(int effect)=>effect switch{
        39=>[new("targetID","ItemModifier",105,104,2)],
        5934=>[new("targetID","ItemModifier",105,104,2),new("targetID","LocationRequiredSkillModifier",1350,1349,2,3454),
            new("targetID","ItemModifier",1470,1470,7),new("target","EffectStopper",StoppedEffect:6441),new("target","EffectStopper",StoppedEffect:6442)],
        _=>throw new EngineException("EVE_WARP_UNSUPPORTED","Only conventional warp disruption source effects are bound.")};
    static IReadOnlyList<EveWarpStoppedEffect> Stops(int effect)=>effect==5934?[new(6441,"fighterAbilityMicroWarpDrive",2157,null),new(6442,"fighterAbilityMicroJumpDrive",2155,2154)]:[];
    static bool Number(JsonElement e,string key,int expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
    static bool Text(JsonElement e,string key,string expected)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String&&v.GetString()==expected;
    static double Explicit(DogmaGraph graph,DogmaItem module,int id,int? unit){
        if(!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=unit||!module.Attributes.TryGetValue(id,out var v)||v.Origin=="declared_dogma_default"||!double.IsFinite(v.Value))throw new EngineException("EVE_WARP_ATTRIBUTE","Explicit source attribute with admitted unit required: "+module.Id+"/"+id);
        return v.Value;
    }
    public static void Validate(SdeStore store,DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        var id=effect.GetProperty("_key").GetInt32();var expected=Rules(id);
        // Civilian effect39 sources declare zero strength and no required skills.
        // Do not invent a Propulsion Jamming prerequisite or its skill-scoped cost bonus.
        var civilianZero=id==39&&module.RequiredSkills.Count==0&&Explicit(graph,module,105,null)==0;
        if(!isDefault||module.CategoryId!=7||module.GroupId!=52||(!module.RequiredSkills.ContainsKey(3435)&&!civilianZero)
            ||!Text(effect,"name",id==39?"warpDisrupt":"warpScrambleBlockMWDWithNPCEffect")||!Number(effect,"effectCategoryID",2)
            ||!Number(effect,"durationAttributeID",73)||!Number(effect,"dischargeAttributeID",6)||!Number(effect,"rangeAttributeID",54)||!Number(effect,"distribution",1)
            ||new[]{"rangeChance","electronicChance","propulsionChance","disallowAutoRepeat","isAssistance","isWarpSafe"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||!effect.TryGetProperty("isOffensive",out var offensive)||offensive.ValueKind!=JsonValueKind.True
            ||new[]{"falloffAttributeID","resistanceAttributeID","fittingUsageChanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _))
            ||!effect.TryGetProperty("modifierInfo",out var modifiers)||modifiers.ValueKind!=JsonValueKind.Array||modifiers.GetArrayLength()!=expected.Count
            ||modifiers.EnumerateArray().Where((m,i)=>Wire.Hash(m)!=Wire.Hash(expected[i].Metadata())).Any())throw new EngineException("EVE_WARP_METADATA","Warp disruption activation or complete target modifier set differs from admitted metadata.");
        foreach(var s in Stops(id)){
            var e=store.Read("dogmaEffects",s.EffectId);
            if(!Text(e,"name",s.Name)||!Number(e,"effectCategoryID",1)||!Number(e,"durationAttributeID",s.DurationAttribute)
                ||(s.RangeAttribute is int range?!Number(e,"rangeAttributeID",range):e.TryGetProperty("rangeAttributeID",out _)))throw new EngineException("EVE_WARP_STOP_EFFECT","Referenced fighter propulsion effect identity or timing metadata differs.");
        }
        foreach(var (attribute,unit) in new (int,int?)[]{(6,114),(73,101),(54,1),(105,null)}){
            var v=Explicit(graph,module,attribute,unit);if(v<0||(attribute==73||attribute==105&&id==5934)&&v==0)throw new EngineException("EVE_WARP_VALUE","Positive duration/scrambler strength and nonnegative disruptor strength/cost/range required.");
        }
        _=Whole(Explicit(graph,module,105,null),id==39);
        if(id==5934){_=Whole(Explicit(graph,module,1350,null));if(Explicit(graph,module,1470,104)!=1)throw new EngineException("EVE_WARP_VALUE","Only the pinned target velocity reset to one is admitted.");}
    }
    static int Whole(double value,bool allowZero=false){if(!double.IsFinite(value)||value<(allowZero?0:1)||value>1e9||value!=Math.Truncate(value))throw new EngineException("EVE_WARP_STRENGTH","Explicit bounded integral strength required; only disruptor source strength may be zero.");return checked((int)value);}
    public static EveWarpDisruptionProjection Project(DogmaEvaluator evaluator,DogmaItem module,EveFitItem input,int effect){
        _=Rules(effect);if(input.ChargeTypeId is not null)throw new EngineException("EVE_WARP_CHARGE","Conventional tackle source projection does not accept charges or scripts.");
        var keys=new List<string>();double Read(int id,int? unit){var t=evaluator.Evaluate(module.Id,id);if(t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("EVE_WARP_UNIT",t.Key);keys.Add(t.Key);return t.Value;}
        var cycle=Read(73,101)/1000;var cost=Read(6,114);var range=Read(54,1);var strength=Whole(Read(105,null),effect==39);int? block=null;double? velocity=null;
        if(effect==5934){block=Whole(Read(1350,null));velocity=Read(1470,104);if(velocity!=1)throw new EngineException("EVE_WARP_VALUE","Unsupported fitted target velocity reset.");}
        if(cycle is <.001 or >3600||cost is <0 or >1e9||range is <0 or >1e9)throw new EngineException("EVE_WARP_VALUE","Bounded fitted timing, cost and range required.");
        return new(input.Id,input.TypeId,effect,effect==39?"warpDisruptor":"warpScrambler",input.Active,input.Overheated,cycle,cost,range,strength,block,velocity,Rules(effect),Stops(effect),keys);
    }
    public static EveWarpDisruptionInput Compile(SdeStore store,EveFitRequest request){
        var fit=Wire.Clone(request);if(fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated)&&fit.Skills.GetValueOrDefault(28164)<1)throw new EngineException("EVE_WARP_INPUT","Fixed fitting and trained Thermodynamics for hot input required.");
        var compiled=new EveFitting(store).Compile(fit);var modules=compiled.Analysis.WarpDisruption;if(modules.Count==0)throw new EngineException("EVE_WARP_INPUT","At least one online admitted warp disruption module required.");
        var attributes=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);
        var pending=new Queue<string>(modules.Values.SelectMany(p=>p.AttributeKeys));
        while(pending.TryDequeue(out var key)){
            if(attributes.ContainsKey(key))continue;
            if(!compiled.Analysis.Attributes.TryGetValue(key,out var trace))throw new EngineException("EVE_WARP_TRACE","Missing dependency: "+key);
            attributes.Add(key,trace);
            foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);
        }
        return new(compiled.Source,fit,compiled.FitHash,Wire.Clone(modules),attributes);
    }
    public static void Verify(SdeStore store,EveWarpDisruptionInput input){if(Wire.Hash(Compile(store,input.Request))!=Wire.Hash(input))throw new EngineException("EVE_WARP_BINDING","Warp source input differs from retained fitting and pinned data.");}
}
