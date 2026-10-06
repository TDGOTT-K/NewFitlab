using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveHeatModule(string Id,int TypeId,bool Online,bool Active,bool Overheated,DogmaTrace StructureCapacity,
    DogmaTrace? GenerationCoefficient,DogmaTrace? DamagePerSuccessfulRoll,IReadOnlyList<int> OverloadEffectIds);
public sealed record EveHeatSlot(int Index,EveHeatModule? Module);
public sealed record EveHeatRack(string Name,DogmaTrace SlotCount,DogmaTrace Capacity,DogmaTrace Dissipation,DogmaTrace Attenuation,IReadOnlyList<EveHeatSlot> Slots);
public sealed record EveHeatInput(EveDataBinding Source,EveFitRequest Request,string FitHash,int ThermodynamicsLevel,
    DogmaTrace GenerationMultiplier,DogmaTrace RigSlots,IReadOnlyList<EveHeatRack> Racks,IReadOnlyList<string> ExcludedRigModuleIds)
{
    public string RuleVersion { get; init; }=EveHeat.RuleVersion;
    public int OnlineRackModules=>Racks.Sum(r=>r.Slots.Count(s=>s.Module?.Online==true));
    public int TotalHighMidLowAndRigSlots=>Racks.Sum(r=>r.Slots.Count)+(int)RigSlots.Value;
    public bool RuntimeOverheatingSupported=>false;
}
public static class EveHeat
{
    public const string RuleVersion="eve-heat-input-v1";
    public static EveHeatInput Compile(SdeStore store,EveFitRequest request){
        var fit=Wire.Clone(request);if(fit.Boosters.Count!=0)throw new EngineException("EVE_HEAT_INPUT","Timed boosters require a separate heat adapter.");
        var compiled=new EveFitting(store).Compile(fit);var a=compiled.Analysis;
        if(!a.StaticCoverageComplete||a.Errors.Count!=0||a.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))throw new EngineException("EVE_HEAT_FIT","Complete resource-valid fitting required.");
        var graph=compiled.ExportGraph().Graph;var e=new DogmaEvaluator(graph);
        DogmaTrace Read(string id,int attribute,int? unit){
            var item=graph.Items.Single(i=>i.Id==id);
            if(!item.Attributes.ContainsKey(attribute))throw new EngineException("EVE_HEAT_EXPLICIT_INPUT","Explicit heat input required: "+id+"/"+attribute);
            var t=e.Evaluate(id,attribute);if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("EVE_HEAT_VALUE","Invalid heat value/unit: "+t.Key);return t;
        }
        int Count(DogmaTrace t){if(t.Value>32||Math.Truncate(t.Value)!=t.Value)throw new EngineException("EVE_HEAT_SLOTS","Bounded integer slot count required.");return (int)t.Value;}
        var rigSlots=Read("ship",1137,122);_=Count(rigSlots);var multiplier=Read("ship",1224,null);var excluded=new List<string>();
        var modules=new Dictionary<(string,int),EveHeatModule>();
        foreach(var item in fit.Items){
            var refs=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Select(r=>r.GetProperty("effectID").GetInt32()).ToArray();
            var markers=refs.Select(EveFitting.SlotMarker).Where(m=>m.HasValue).Select(m=>m!.Value).ToArray();
            if(markers.Length!=1)throw new EngineException("EVE_HEAT_SLOTS","Exactly one supported module slot marker required.");
            if(markers[0].Slot=="rig"){excluded.Add(item.Id);continue;}
            var id="module."+item.Id;var node=graph.Items.Single(n=>n.Id==id);var hp=Read(id,9,113);if(hp.Value<=0)throw new EngineException("EVE_HEAT_VALUE","Positive module structure capacity required.");
            var overload=refs.Where(effect=>store.Read("dogmaEffects",effect).GetProperty("effectCategoryID").GetInt32()==5).Order().ToArray();
            var generation=node.Attributes.ContainsKey(1180)||overload.Length!=0?Read(id,1180,null):null;
            var damage=node.Attributes.ContainsKey(1211)||overload.Length!=0?Read(id,1211,113):null;
            modules.Add((markers[0].Slot,item.SlotIndex),new(item.Id,item.TypeId,item.Online,item.Active,item.Overheated,hp,generation,damage,overload));
        }
        var racks=new List<EveHeatRack>();
        foreach(var (name,slots,capacity,dissipation,attenuation) in new[]{("high",14,1178,1179,1259),("mid",13,1199,1196,1261),("low",12,1200,1198,1262)}){
            var count=Read("ship",slots,122);var cap=Read("ship",capacity,null);var loss=Read("ship",dissipation,null);var atten=Read("ship",attenuation,null);
            if(cap.Value<=0||atten.Value>1)throw new EngineException("EVE_HEAT_VALUE","Positive rack capacity and attenuation in [0,1] required.");
            racks.Add(new(name,count,cap,loss,atten,Enumerable.Range(0,Count(count)).Select(i=>new EveHeatSlot(i,modules.GetValueOrDefault((name,i)))).ToArray()));
        }
        return new(compiled.Source,fit,compiled.FitHash,fit.Skills.GetValueOrDefault(28164),multiplier,rigSlots,racks,excluded.Order(StringComparer.Ordinal).ToArray());
    }
    public static void Verify(SdeStore store,EveHeatInput input){if(Wire.Hash(Compile(store,input.Request))!=Wire.Hash(input))throw new EngineException("EVE_HEAT_BINDING","Heat input differs from retained fitting and source.");}
}
