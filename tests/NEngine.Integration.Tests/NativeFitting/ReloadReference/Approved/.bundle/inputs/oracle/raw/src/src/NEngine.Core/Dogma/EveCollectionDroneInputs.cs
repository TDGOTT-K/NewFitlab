using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record CollectionSourceValue(string State,double? Value,string Unit,string? Reason,DogmaTrace? Trace);
public sealed record EveCollectionDroneSource(string InstanceId,int TypeId,int BaseTypeId,string Role,int EffectId,
    JsonElement Effect,long CycleUs,double RangeMeters,CollectionSourceValue YieldCubicMeters,
    CollectionSourceValue WasteVolumeMultiplier,CollectionSourceValue WasteProbabilityPercent,CollectionSourceValue SalvageAccessBonus,
    CollectionSourceValue ActivationCostGJ,CollectionSourceValue CargoCapacityCubicMeters,CollectionSourceValue CombatAttackRangeMeters,
    IReadOnlyDictionary<int,CollectionSourceValue> PhysicalAttributes)
{
    public bool RuntimeSupported=>false;
    public string RuntimeUnavailableReason=>"COLLECTION_TARGET_INVENTORY_AND_DELIVERY_LIFECYCLE_REQUIRED";
    public double? SalvageSuccessProbability=>null;
    public string SalvageProbabilityState=>Role=="salvage"?"unknown":"not_applicable";
}
public sealed record EveCollectionDroneInput(EveDataBinding Source,EveFitRequest Request,string FitHash,
    IReadOnlyList<EveCollectionDroneSource> Drones,EveFittingGraphSnapshot Snapshot)
{
    public string RuleVersion {get;init;}=EveCollectionDroneInputs.RuleVersion;
    public bool NativeBattleAssemblySupported=>false;
    public string Scope=>"fitted_collection_sources_not_resource_extraction_salvage_roll_or_delivery";
}

/// <summary>Compiles collector families without fabricating combat AI, cargo capacity or target-dependent outcomes.</summary>
public static class EveCollectionDroneInputs
{
    public const string RuleVersion="native-collection-drone-input-v1";
    public static bool Recognized(int effect)=>effect is 17 or 5163;
    static CollectionSourceValue NotApplicable(string unit)=>new("not_applicable",null,unit,null,null);
    public static EveCollectionDroneInput Compile(SdeStore store,EveFitRequest input){
        if(store.Manifest.Source.BuildNumber!=3503375||input.Boosters.Count!=0)throw new EngineException("COLLECTION_DRONE_INPUT","Pinned3503375 source and fixed booster-free fitting required.");
        var request=Wire.Clone(input);var compiled=new EveFitting(store).Compile(request);var snapshot=compiled.ExportGraph();var eval=new DogmaEvaluator(snapshot.Graph);var result=new List<EveCollectionDroneSource>();
        if(compiled.Analysis.Errors.Count!=0||!compiled.Analysis.StaticCoverageComplete)throw new EngineException("COLLECTION_DRONE_FIT","A fully admitted fitting is required.");
        foreach(var drone in request.Drones.OrderBy(d=>d.Id,StringComparer.Ordinal)){
            var node=snapshot.Graph.Items.Single(n=>n.Id=="drone."+drone.Id);var role=EveUtilityDrones.Validate(store,node);
            if(role is null||!Recognized(role.EffectId))continue;
            var effect=store.Read("dogmaEffects",role.EffectId);var mining=role.EffectId==17;
            if(!store.Read("types",node.TypeId).GetProperty("published").GetBoolean()||effect.GetProperty("isOffensive").GetBoolean()||effect.GetProperty("isAssistance").GetBoolean()
                ||effect.GetProperty("isWarpSafe").GetBoolean()==mining||new[]{"rangeChance","electronicChance","propulsionChance","disallowAutoRepeat"}.Any(k=>effect.GetProperty(k).GetBoolean())
                ||(mining?effect.TryGetProperty("dischargeAttributeID",out _)||SdeCompiler.Integer(effect,"distribution")!=2:SdeCompiler.Integer(effect,"dischargeAttributeID")!=6))
                throw new EngineException("COLLECTION_DRONE_METADATA","Collection effect metadata differs from the pinned role.");
            DogmaTrace Required(int id,int? unit){var t=eval.Evaluate(node.Id,id);if(t.UnitId!=unit||t.Origin=="declared_dogma_default"||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("COLLECTION_DRONE_ATTRIBUTE","Explicit finite dimensioned source required: "+t.Key);return t;}
            CollectionSourceValue Known(int id,int? unit,string label){var t=Required(id,unit);return new("known",t.Value,label,null,t);}
            CollectionSourceValue Optional(int id,int? unit,string label)=>node.Attributes.ContainsKey(id)?Known(id,unit,label):new("unknown",null,label,"ATTRIBUTE_NOT_EXPLICIT",null);
            var ms=Required(73,101);var range=Required(54,1);if(ms.Value is <1 or >3600000||range.Value<=0)throw new EngineException("COLLECTION_DRONE_ATTRIBUTE","Positive bounded cycle and range required.");
            var basis=drone.Mutation?.BaseTypeId??drone.TypeId;var basisAttributes=store.ExplicitAttributes(basis);
            var skills=new[]{182,183,184,1285,1289,1290}.Where(basisAttributes.ContainsKey).Select(a=>(int)basisAttributes[a]).ToArray();
            var family=!mining?"salvage":skills.Contains(3438)&&!skills.Contains(43702)?"ore":skills.Contains(43702)&&!skills.Contains(3438)?"ice":throw new EngineException("COLLECTION_DRONE_RESOURCE_ROLE","Unambiguous source mining-operation or ice-harvesting skill binding required.");
            var yield=mining?Known(77,9,"m3"):NotApplicable("m3");var waste=mining?Known(3153,104,"multiplier"):NotApplicable("multiplier");var chance=mining?Known(3154,121,"percent"):NotApplicable("percent");
            var salvage=mining?NotApplicable("percent"):Known(902,121,"percent");
            if(yield.Value is <=0||chance.Value is >100)throw new EngineException("COLLECTION_DRONE_ATTRIBUTE","Positive yield and bounded waste chance required.");
            var cost=new CollectionSourceValue("unknown",null,"GJ",mining?"EFFECT_HAS_NO_DISCHARGE_BINDING":"REFERENCED_DISCHARGE_ATTRIBUTE_NOT_EXPLICIT",null);
            if(!mining&&node.Attributes.ContainsKey(6))cost=Known(6,114,"GJ");
            var physical=new Dictionary<int,CollectionSourceValue>();foreach(var (id,unit) in new (int,int?)[]{(161,9),(1272,128),(4,2),(70,104),(37,11),(508,11),(552,1),(263,113),(265,113),(9,113),(479,101),(482,114),(55,101),(416,null),(665,1),(154,1)})physical[id]=Optional(id,unit,unit switch{9=>"m3",128=>"Mbit/s",2=>"kg",104=>"multiplier",11=>"m/s",1=>"m",113=>"HP",101=>"ms",114=>"GJ",_=>"legacy_unitless"});
            result.Add(new(drone.Id,node.TypeId,basis,family,role.EffectId,effect,checked((long)Math.Round(ms.Value*1000)),range.Value,yield,waste,chance,salvage,cost,Optional(38,9,"m3"),Optional(247,null,"m"),physical));
        }
        if(result.Count==0)throw new EngineException("COLLECTION_DRONE_INPUT","At least one admitted collection drone required.");
        return new(compiled.Source,request,compiled.FitHash,result,snapshot);
    }
    public static void Verify(SdeStore store,EveCollectionDroneInput input){
        if(input is null||input.Request is null||Wire.Hash(input)!=Wire.Hash(Compile(store,input.Request)))throw new EngineException("COLLECTION_DRONE_BINDING","Collection source differs from its complete fitting, mutation instance, typed values or pinned records.");
    }
}
