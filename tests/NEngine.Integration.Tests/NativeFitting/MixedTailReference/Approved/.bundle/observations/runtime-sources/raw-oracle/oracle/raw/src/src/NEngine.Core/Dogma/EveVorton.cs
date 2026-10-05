using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveVortonProjection(double OptimalMeters,double ArcRadiusMeters,int MaximumTargets,MissileApplicationSettings Application,
    IReadOnlyList<string> AttributeKeys)
{
    public string RuleVersion=>EveVorton.RuleVersion;
    public bool RuntimeSupported=>true;
    public string RequiredBattlePolicy=>NativeVorton.Policy;
    public int MaximumSecondaryTargets=>MaximumTargets-1;
    public int TargetResistanceAttributeId=>6186;
    public string Scope=>"single_target_nominal_dps_before_application_and_receiver_resistance_no_assumed_secondary_targets";
    public string Topology=>"primary_centered_secondary_selection_not_recursive_chain";
}
public sealed record EveVortonInput(EveDataBinding Source,EveFitRequest Request,string FitHash,EveFittingGraphSnapshot Snapshot,
    Dictionary<string,EveWeaponProjection> Weapons,IReadOnlyDictionary<string,DogmaTrace> Attributes)
{
    public string RuleVersion { get; init; }=EveVorton.RuleVersion;
    public bool RuntimeSupported=>true;
    public string RequiredBattlePolicy=>NativeVorton.Policy;
}
public static class EveVorton
{
    public const string RuleVersion="native-vorton-input-v2";
    static bool Number(JsonElement e,string key,int value)=>e.TryGetProperty(key,out var v)&&v.TryGetInt32(out var n)&&n==value;
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        if(module.CategoryId!=7||module.GroupId!=4060||!isDefault||!module.RequiredSkills.ContainsKey(55033)||!Number(effect,"_key",8037)
            ||effect.GetProperty("name").GetString()!="ChainLightning"||!Number(effect,"effectCategoryID",2)||!Number(effect,"dischargeAttributeID",6)
            ||!Number(effect,"durationAttributeID",51)||!Number(effect,"rangeAttributeID",54)||!Number(effect,"distribution",2)
            ||effect.TryGetProperty("trackingSpeedAttributeID",out _)||effect.TryGetProperty("falloffAttributeID",out _)
            ||effect.TryGetProperty("modifierInfo",out var mods)&&mods.GetArrayLength()!=0)
            throw new EngineException("VORTON_METADATA","Exact ship Vorton activation binding required.");
        foreach(var (id,unit) in new (int,int?)[]{(6,114),(51,101),(54,1),(64,104),(653,10),(654,1),(1353,null),(3036,1),(3037,null),(1795,101),(56,null)})
            if(!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=unit||!module.Attributes.TryGetValue(id,out var v)||!double.IsFinite(v.Value)||v.Value<=0)
                throw new EngineException("VORTON_ATTRIBUTE","Explicit positive source parameter required: "+id);
        var restrictions=module.Attributes.Where(p=>graph.Definitions[p.Key].Name.StartsWith("canFitShipType",StringComparison.Ordinal)).ToArray();
        if(restrictions.Length==0||restrictions.Any(p=>graph.Definitions[p.Key].UnitId!=116||p.Value.Value<=0||p.Value.Value>int.MaxValue||p.Value.Value!=Math.Truncate(p.Value.Value))
            ||!restrictions.Any(p=>p.Value.Value==graph.Items.Single(i=>i.Id=="ship").TypeId))throw new EngineException("VORTON_HULL","Hull must match the native projector restriction.");
    }
    public static EveVortonProjection Project(DogmaEvaluator evaluator,string module,string charge){
        var keys=new List<string>();
        double Read(int id,int? unit){var t=evaluator.Evaluate(module,id);keys.Add(t.Key);
            if(t.UnitId!=unit||t.Origin=="declared_dogma_default"||!double.IsFinite(t.Value)||t.Value<=0)throw new EngineException("VORTON_VALUE","Positive sourced Vorton parameter required: "+t.Key);return t.Value;}
        var optimal=Read(54,1);var radius=Read(3036,1);var count=Read(3037,null);var application=new MissileApplicationSettings(Read(654,1),Read(653,10),Read(1353,null));MissileMath.Validate(application);
        if(count!=Math.Truncate(count)||count is <1 or >32||optimal>1e9||radius>1e9)throw new EngineException("VORTON_VALUE","Bounded exact total target count and ranges required.");
        foreach(var id in new[]{6,51,64,1795,38,56,128})keys.Add(module+"/"+id);
        foreach(var id in new[]{114,116,117,118,161,128}){_=evaluator.Evaluate(charge,id);keys.Add(charge+"/"+id);}
        return new(optimal,radius,(int)count,application,keys.Distinct().ToArray());
    }
    public static EveVortonInput Compile(SdeStore store,EveFitRequest input){
        var request=Wire.Clone(input);if(request.Boosters.Count!=0)throw new EngineException("VORTON_INPUT","Timed booster consumption requires a separate input policy.");
        var compiled=new EveFitting(store).Compile(request);var weapons=compiled.Analysis.Weapons.Where(p=>p.Value.Vorton is not null).ToDictionary(p=>p.Key,p=>p.Value);
        if(weapons.Count==0)throw new EngineException("VORTON_INPUT","At least one loaded online Vorton required.");
        var traces=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);var queue=new Queue<string>(weapons.Values.SelectMany(w=>w.Vorton!.AttributeKeys));
        while(queue.TryDequeue(out var key)){
            if(traces.ContainsKey(key))continue;
            if(!compiled.Analysis.Attributes.TryGetValue(key,out var t))throw new EngineException("VORTON_TRACE","Missing source dependency: "+key);
            traces.Add(key,t);foreach(var dependency in t.Dependencies)queue.Enqueue(dependency);
        }
        return new(compiled.Source,request,compiled.FitHash,compiled.ExportGraph(),weapons,traces);
    }
    public static void Verify(SdeStore store,EveVortonInput input){
        if(input.RuleVersion!=RuleVersion||Wire.Hash(Compile(store,input.Request))!=Wire.Hash(input))throw new EngineException("VORTON_BINDING","Vorton input differs from its pinned fitting and source graph.");
    }
}
