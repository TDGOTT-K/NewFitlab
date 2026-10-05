using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveOverloadGraphPatch(string ModuleId,List<EveOnlineNodeChange> Nodes,List<DogmaModifier> Removed,List<DogmaModifier> Added,Dictionary<int,DogmaAttribute> Definitions);
public sealed record EveOverloadGraphInput(EveDataBinding Source,EveFitRequest Request,string ModuleId,bool Overheated,string BaseFitHash,string ChangedFitHash,
    EveOverloadGraphPatch Patch,EveFitAnalysis Before,EveFitAnalysis After,IReadOnlyList<string> ChangedAttributes)
{
    public string RuleVersion { get; init; }=EveOverloadGraph.RuleVersion;
    public bool RuntimeOverheatingSupported=>false;
    public string Scope=>"native_overload_attribute_graph_no_paid_cycle_or_thermal_damage";
}
public static class EveOverloadGraph
{
    public const string RuleVersion="eve-overload-graph-v1";
    public static EveOverloadGraphInput Compile(SdeStore store,EveFitRequest request,string moduleId,bool overheated){
        var fit=Wire.Clone(request);var item=fit.Items.SingleOrDefault(i=>i.Id==moduleId);
        if(item is null||!item.Online||fit.Boosters.Count!=0||fit.Skills.GetValueOrDefault(28164)<1)
            throw new EngineException("EVE_OVERLOAD_GRAPH_INPUT","Online module, trained Thermodynamics and fixed fitting required.");
        var refs=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Select(e=>e.GetProperty("effectID").GetInt32()).ToArray();
        var slots=refs.Select(EveFitting.SlotMarker).Where(s=>s.HasValue).Select(s=>s!.Value).ToArray();
        if(slots.Length!=1||slots[0].Slot=="rig"||!refs.Any(e=>store.Read("dogmaEffects",e).GetProperty("effectCategoryID").GetInt32()==5))
            throw new EngineException("EVE_OVERLOAD_GRAPH_MODULE","Overload-capable high, mid or low slot module required.");
        var calculator=new EveFitting(store);var baseline=calculator.Compile(fit);var changed=calculator.Compile(fit with{Items=fit.Items.Select(i=>i.Id==moduleId?i with{Overheated=overheated}:i).ToList()});
        var before=baseline.Analysis;var after=changed.Analysis;var original=baseline.ExportGraph();var alternative=changed.ExportGraph();
        var patch=Difference(original.Graph,alternative.Graph,"module."+moduleId);var evaluator=new DogmaEvaluator(ApplyAll(original.Graph,[patch]));
        foreach(var key in alternative.EvaluationKeys){var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        if(Wire.Hash(evaluator.Traces())!=alternative.BaseTracesHash)throw new EngineException("EVE_OVERLOAD_GRAPH_EQUIVALENCE","Overload patch differs from complete fitting recompilation.");
        var keys=before.Attributes.Keys.Union(after.Attributes.Keys).Where(k=>Wire.Hash(before.Attributes.GetValueOrDefault(k))!=Wire.Hash(after.Attributes.GetValueOrDefault(k))).Order(StringComparer.Ordinal).ToArray();
        return new(baseline.Source,fit,moduleId,overheated,baseline.FitHash,changed.FitHash,patch,before,after,keys);
    }
    public static void Verify(SdeStore store,EveOverloadGraphInput input){if(Wire.Hash(Compile(store,input.Request,input.ModuleId,input.Overheated))!=Wire.Hash(input))throw new EngineException("EVE_OVERLOAD_GRAPH_BINDING","Overload transition differs from retained fitting and source.");}
    public static EveOverloadGraphPatch Difference(DogmaGraph before,DogmaGraph after,string moduleId){
        var p=EveOnlineGraph.DifferenceCore(before,after,moduleId,true);return new(p.ModuleId,p.Nodes,p.Removed,p.Added,p.Definitions);
    }
    public static DogmaGraph ApplyAll(DogmaGraph input,IEnumerable<EveOverloadGraphPatch> patches)
        =>EveOnlineGraph.ApplyCore(input,patches.Select(p=>new EveOnlineGraphPatch(p.ModuleId,p.Nodes,p.Removed,p.Added,p.Definitions)),true);
}
