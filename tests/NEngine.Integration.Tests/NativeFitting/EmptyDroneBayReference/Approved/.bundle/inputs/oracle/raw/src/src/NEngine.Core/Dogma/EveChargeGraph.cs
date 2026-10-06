using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveChargeGraphPatch(string ChargeId,DogmaItem Before,DogmaItem After,
    List<DogmaModifier> Removed,List<DogmaModifier> Added,Dictionary<int,DogmaAttribute> Definitions);
public sealed record EveChargeGraphInput(EveDataBinding Source,string BaseFitHash,string ChangedFitHash,
    EveChargeGraphPatch Patch,EveWeaponProjection BeforeWeapon,EveWeaponProjection AfterWeapon,
    IReadOnlyList<string> ChangedAttributes)
{
    public string RuleVersion=>EveChargeGraph.RuleVersion;
    public string Scope=>"composable_charge_graph_input_no_runtime_reload_transition";
}
public static class EveChargeGraph
{
    public const string RuleVersion="eve-charge-graph-v1";
    public static EveChargeGraphInput Compile(SdeStore store,EveFitRequest request,string moduleId,int chargeTypeId)
    {
        var prepared=Prepare(store,request,moduleId,chargeTypeId,compiled=>{
            var analysis=compiled.Analysis;
            if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")||!analysis.Weapons.ContainsKey(moduleId))
                throw new EngineException("EVE_CHARGE_GRAPH_COVERAGE","Both charge configurations need complete admitted weapon fittings.");
        });
        return new(prepared.Before.Source,prepared.Before.FitHash,prepared.After.FitHash,prepared.Patch,
            prepared.Before.Analysis.Weapons[moduleId],prepared.After.Analysis.Weapons[moduleId],prepared.ChangedAttributes);
    }
    // Shared full-fit substitution proof. Mechanism adapters validate their own source domains;
    // this layer owns patch scope and equivalence, never a second reload state machine.
    internal sealed record Preparation(EveCompiledFit Before,EveCompiledFit After,EveChargeGraphPatch Patch,IReadOnlyList<string> ChangedAttributes);
    internal static Preparation Prepare(SdeStore store,EveFitRequest request,string moduleId,int chargeTypeId,Action<EveCompiledFit> validate)
    {
        var fit=Wire.Clone(request);var item=fit.Items.SingleOrDefault(i=>i.Id==moduleId);
        if(item is null||!item.Online||item.ChargeTypeId is null||chargeTypeId<=0||fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated))
            throw new EngineException("EVE_CHARGE_GRAPH_INPUT","Online loaded module and fixed cold fit required.");
        var calculator=new EveFitting(store);
        var baseline=calculator.Compile(fit);
        var changed=calculator.Compile(fit with{Items=fit.Items.Select(i=>i.Id==moduleId?i with{ChargeTypeId=chargeTypeId}:i).ToList()});
        validate(baseline);validate(changed);
        var original=baseline.ExportGraph();var alternative=changed.ExportGraph();
        var patch=Difference(original.Graph,alternative.Graph,"charge."+moduleId);
        var applied=Apply(original.Graph,patch);var evaluator=new DogmaEvaluator(applied);
        foreach(var key in alternative.EvaluationKeys){var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        if(Wire.Hash(evaluator.Traces())!=alternative.BaseTracesHash)
            throw new EngineException("EVE_CHARGE_GRAPH_EQUIVALENCE","Charge patch does not reproduce complete recompiled traces.");
        var before=baseline.Analysis;var after=changed.Analysis;
        var attributes=before.Attributes.Keys.Union(after.Attributes.Keys).Where(k=>Wire.Hash(before.Attributes.GetValueOrDefault(k))!=Wire.Hash(after.Attributes.GetValueOrDefault(k))).Order(StringComparer.Ordinal).ToArray();
        return new(baseline,changed,patch,attributes);
    }
    public static EveChargeGraphPatch Difference(DogmaGraph before,DogmaGraph after,string chargeId)
    {
        if(!chargeId.StartsWith("charge.",StringComparison.Ordinal)||Wire.Hash(before.Items.Where(i=>i.Id!=chargeId).OrderBy(i=>i.Id,StringComparer.Ordinal))!=Wire.Hash(after.Items.Where(i=>i.Id!=chargeId).OrderBy(i=>i.Id,StringComparer.Ordinal)))
            throw new EngineException("EVE_CHARGE_GRAPH_SCOPE","Charge substitution changed another stored item; a broader fitting transition is required.");
        var previous=before.Items.SingleOrDefault(i=>i.Id==chargeId);var next=after.Items.SingleOrDefault(i=>i.Id==chargeId);
        if(previous is null||next is null||previous.CategoryId!=8||next.CategoryId!=8)
            throw new EngineException("EVE_CHARGE_GRAPH_SCOPE","Exactly one existing charge item must be replaced.");
        var old=before.Modifiers.ToDictionary(m=>m.Id);var fresh=after.Modifiers.ToDictionary(m=>m.Id);
        var removed=old.Values.Where(m=>!fresh.TryGetValue(m.Id,out var v)||Wire.Hash(m)!=Wire.Hash(v)).OrderBy(m=>m.Id,StringComparer.Ordinal).ToList();
        var added=fresh.Values.Where(m=>!old.TryGetValue(m.Id,out var v)||Wire.Hash(m)!=Wire.Hash(v)).OrderBy(m=>m.Id,StringComparer.Ordinal).ToList();
        if(removed.Concat(added).Any(m=>m.SourceId!=chargeId&&m.TargetId!=chargeId))
            throw new EngineException("EVE_CHARGE_GRAPH_SCOPE","Changed modifiers must belong to the replaced charge.");
        return Wire.Clone(new EveChargeGraphPatch(chargeId,previous,next,removed,added,after.Definitions));
    }
    public static DogmaGraph Apply(DogmaGraph input,EveChargeGraphPatch patch)
        =>ApplyAll(input,[patch]);
    public static DogmaGraph ApplyAll(DogmaGraph input,IEnumerable<EveChargeGraphPatch> patches)
    {
        var graph=DogmaGraphCopy.Copy(input);
        foreach(var patch in patches)ApplyOwned(graph,patch);
        return graph;
    }
    private static void ApplyOwned(DogmaGraph graph,EveChargeGraphPatch patch)
    {
        var index=graph.Items.FindIndex(i=>i.Id==patch.ChargeId);
        if(index<0||patch.Before.Id!=patch.ChargeId||patch.After.Id!=patch.ChargeId||patch.Before.CategoryId!=8||patch.After.CategoryId!=8
            ||Wire.Hash(graph.Items[index])!=Wire.Hash(patch.Before)||patch.Removed.Concat(patch.Added).Any(m=>m.SourceId!=patch.ChargeId&&m.TargetId!=patch.ChargeId))
            throw new EngineException("EVE_CHARGE_GRAPH_PATCH","Charge patch does not match current graph or its allowed scope.");
        foreach(var (id,definition) in patch.Definitions){
            if(graph.Definitions.TryGetValue(id,out var current)&&current!=definition)throw new EngineException("EVE_CHARGE_GRAPH_PATCH","Conflicting attribute definition.");
            graph.Definitions[id]=definition;
        }
        foreach(var removed in patch.Removed){var at=graph.Modifiers.FindIndex(m=>m.Id==removed.Id);
            if(at<0||Wire.Hash(graph.Modifiers[at])!=Wire.Hash(removed))throw new EngineException("EVE_CHARGE_GRAPH_PATCH","Expected charge modifier is missing or changed.");
            graph.Modifiers.RemoveAt(at);
        }
        foreach(var added in patch.Added){
            if(graph.Modifiers.Any(m=>m.Id==added.Id))throw new EngineException("EVE_CHARGE_GRAPH_PATCH","Charge modifier identity collision.");
            graph.Modifiers.Add(Wire.Clone(added));
        }
        graph.Items[index]=Wire.Clone(patch.After);
    }
}
