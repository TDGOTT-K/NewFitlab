using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveOnlineNodeChange(DogmaItem Before,DogmaItem After);
public sealed record EveOnlineGraphPatch(string ModuleId,List<EveOnlineNodeChange> Nodes,List<DogmaModifier> Removed,List<DogmaModifier> Added,Dictionary<int,DogmaAttribute> Definitions);
public sealed record EveOnlineGraphInput(EveDataBinding Source,EveFitRequest Request,string ModuleId,bool Online,string BaseFitHash,string ChangedFitHash,
    EveOnlineGraphPatch Patch,EveFitAnalysis Before,EveFitAnalysis After,IReadOnlyList<string> ChangedAttributes)
{
    public string RuleVersion { get; init; }=EveOnlineGraph.RuleVersion;
    public bool RuntimeOnlineChangesSupported=>false;
    public string Scope=>"native_module_online_state_graph_no_runtime_burnout_or_resource_transition";
}
public static class EveOnlineGraph
{
    public const string RuleVersion="eve-online-graph-v2";
    public static EveOnlineGraphInput Compile(SdeStore store,EveFitRequest request,string moduleId,bool online){
        var fit=Wire.Clone(request);var item=fit.Items.SingleOrDefault(i=>i.Id==moduleId);
        if(item is null||fit.Boosters.Count!=0)throw new EngineException("EVE_ONLINE_GRAPH_INPUT","Existing module and fixed fitting required.");
        var refs=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects").Select(e=>EveFitting.SlotMarker(e.GetProperty("effectID").GetInt32())).Where(s=>s.HasValue).Select(s=>s!.Value).ToArray();
        if(refs.Length!=1||refs[0].Slot=="rig")throw new EngineException("EVE_ONLINE_GRAPH_SLOT","High, mid or low slot module required; rigs cannot be offlined.");
        var calculator=new EveFitting(store);var baseline=calculator.CompileOnlineTransition(fit);var changed=calculator.CompileOnlineTransition(fit with{Items=fit.Items.Select(i=>i.Id==moduleId?i with{Online=online,Active=online&&i.Active,Overheated=online&&i.Overheated}:i).ToList()});
        var before=baseline.Analysis;var after=changed.Analysis;
        foreach(var a in new[]{before,after})if(!a.StaticCoverageComplete||a.Errors.Count!=0)throw new EngineException("EVE_ONLINE_GRAPH_COVERAGE","Both configurations require complete supported fitting graphs without installation errors.");
        var original=baseline.ExportGraph();var alternative=changed.ExportGraph();var patch=Difference(original.Graph,alternative.Graph,"module."+moduleId);
        var applied=ApplyAll(original.Graph,[patch]);var evaluator=new DogmaEvaluator(applied);
        foreach(var key in alternative.EvaluationKeys){var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        if(Wire.Hash(evaluator.Traces())!=alternative.BaseTracesHash)throw new EngineException("EVE_ONLINE_GRAPH_EQUIVALENCE","Online-state patch differs from complete fitting recompilation.");
        var keys=before.Attributes.Keys.Union(after.Attributes.Keys).Where(k=>Wire.Hash(before.Attributes.GetValueOrDefault(k))!=Wire.Hash(after.Attributes.GetValueOrDefault(k))).Order(StringComparer.Ordinal).ToArray();
        return new(baseline.Source,fit,moduleId,online,baseline.FitHash,changed.FitHash,patch,before,after,keys);
    }
    public static void Verify(SdeStore store,EveOnlineGraphInput input){if(Wire.Hash(Compile(store,input.Request,input.ModuleId,input.Online))!=Wire.Hash(input))throw new EngineException("EVE_ONLINE_GRAPH_BINDING","Online transition differs from retained fitting and fixed source.");}
    public static EveOnlineGraphPatch Difference(DogmaGraph before,DogmaGraph after,string moduleId)=>DifferenceCore(before,after,moduleId,false);
    // Shared identity/modifier transaction machinery; overload has a separate public payload and receipt.
    internal static EveOnlineGraphPatch DifferenceCore(DogmaGraph before,DogmaGraph after,string moduleId,bool overload){
        if(!moduleId.StartsWith("module.",StringComparison.Ordinal))throw new EngineException("EVE_ONLINE_GRAPH_SCOPE","Module graph identity required.");
        var chargeId="charge."+moduleId[7..];var ids=new HashSet<string>{moduleId,chargeId};
        if(Wire.Hash(before.Items.Where(i=>!ids.Contains(i.Id)).OrderBy(i=>i.Id,StringComparer.Ordinal))!=Wire.Hash(after.Items.Where(i=>!ids.Contains(i.Id)).OrderBy(i=>i.Id,StringComparer.Ordinal)))throw new EngineException("EVE_ONLINE_GRAPH_SCOPE","Online transition changed unrelated stored items.");
        var nodes=new List<EveOnlineNodeChange>();
        foreach(var id in new[]{moduleId,chargeId}){var first=before.Items.SingleOrDefault(i=>i.Id==id);var last=after.Items.SingleOrDefault(i=>i.Id==id);if(first is null&&last is null&&id==chargeId)continue;if(first is null||last is null)throw new EngineException("EVE_ONLINE_GRAPH_SCOPE","Online transition cannot add or remove items.");nodes.Add(new(first,last));}
        var old=before.Modifiers.ToDictionary(m=>m.Id);var fresh=after.Modifiers.ToDictionary(m=>m.Id);
        var removed=old.Values.Where(m=>!fresh.TryGetValue(m.Id,out var v)||Wire.Hash(m)!=Wire.Hash(v)).OrderBy(m=>m.Id,StringComparer.Ordinal).ToList();
        var added=fresh.Values.Where(m=>!old.TryGetValue(m.Id,out var v)||Wire.Hash(m)!=Wire.Hash(v)).OrderBy(m=>m.Id,StringComparer.Ordinal).ToList();
        var patch=new EveOnlineGraphPatch(moduleId,nodes,removed,added,after.Definitions);ValidateShape(patch,overload);return Wire.Clone(patch);
    }
    static void ValidateShape(EveOnlineGraphPatch p,bool overload){
        if(!p.ModuleId.StartsWith("module.",StringComparison.Ordinal)||p.Nodes.Count is <1 or >2||p.Nodes[0].Before.Id!=p.ModuleId||p.Nodes[0].Before.CategoryId!=7)throw new EngineException("EVE_ONLINE_GRAPH_SCOPE","Selected module node required.");
        var module=p.Nodes[0];var chargeId="charge."+p.ModuleId[7..];
        if(overload? !module.Before.Online||!module.After.Online : module.Before.Overheated&&!module.Before.Online||module.After.Overheated!=(module.After.Online&&module.Before.Overheated))throw new EngineException("EVE_ONLINE_GRAPH_SCOPE","Overload requires online nodes; offlining must clear overload and onlining cannot invent it.");
        foreach(var change in p.Nodes){
            var expected=overload?change.Before with{Overheated=change.After.Overheated}:change.Before with{Online=change.After.Online,Overheated=change.After.Online&&change.Before.Overheated};
            if(change.Before.Online!=module.Before.Online||change.After.Online!=module.After.Online||change.Before.Overheated!=module.Before.Overheated||change.After.Overheated!=module.After.Overheated||Wire.Hash(expected)!=Wire.Hash(change.After))throw new EngineException("EVE_ONLINE_GRAPH_SCOPE","Only matching module and loaded charge flags in the selected transition may change.");
        }
        if(p.Nodes.Count==1?module.Before.OtherId is not null:p.Nodes[1].Before.Id!=chargeId||p.Nodes[1].Before.CategoryId!=8||module.Before.OtherId!=chargeId||p.Nodes[1].Before.OtherId!=p.ModuleId||p.Nodes[1].Before.LocationId!=p.ModuleId)
            throw new EngineException("EVE_ONLINE_GRAPH_SCOPE","Loaded charge relationships must be retained.");
        if(p.Removed.Concat(p.Added).Any(m=>m.SourceId!=p.ModuleId&&m.SourceId!=chargeId))throw new EngineException("EVE_ONLINE_GRAPH_SCOPE","Changed modifiers must originate from selected module or charge.");
    }
    public static DogmaGraph ApplyAll(DogmaGraph input,IEnumerable<EveOnlineGraphPatch> patches)=>ApplyCore(input,patches,false);
    internal static DogmaGraph ApplyCore(DogmaGraph input,IEnumerable<EveOnlineGraphPatch> patches,bool overload){
        var graph=DogmaGraphCopy.Copy(input);
        foreach(var p in patches){ValidateShape(p,overload);
            foreach(var change in p.Nodes){var at=graph.Items.FindIndex(i=>i.Id==change.Before.Id);if(at<0||Wire.Hash(graph.Items[at])!=Wire.Hash(change.Before))throw new EngineException("EVE_ONLINE_GRAPH_PATCH","Transition no longer matches stored module/charge identity or state.");graph.Items[at]=Wire.Clone(change.After);}
            foreach(var (id,definition) in p.Definitions){if(graph.Definitions.TryGetValue(id,out var current)&&current!=definition)throw new EngineException("EVE_ONLINE_GRAPH_PATCH","Conflicting attribute definition.");graph.Definitions[id]=definition;}
            foreach(var removed in p.Removed){var at=graph.Modifiers.FindIndex(m=>m.Id==removed.Id);if(at<0||Wire.Hash(graph.Modifiers[at])!=Wire.Hash(removed))throw new EngineException("EVE_ONLINE_GRAPH_PATCH","Expected online modifier missing or changed.");graph.Modifiers.RemoveAt(at);}
            foreach(var added in p.Added){if(graph.Modifiers.Any(m=>m.Id==added.Id))throw new EngineException("EVE_ONLINE_GRAPH_PATCH","Online modifier identity collision.");graph.Modifiers.Add(Wire.Clone(added));}
        }
        return graph;
    }
}
