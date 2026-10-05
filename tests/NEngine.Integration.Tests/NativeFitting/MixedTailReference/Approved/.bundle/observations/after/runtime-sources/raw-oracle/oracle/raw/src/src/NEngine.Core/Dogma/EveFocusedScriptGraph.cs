using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveFocusedScriptGraphInput(EveDataBinding Source,string ModuleId,int DestinationScriptTypeId,
    EveFocusedInterdictionInput Before,EveFocusedInterdictionInput After,EveScriptGraphPatch Patch,
    DogmaTrace ReloadMilliseconds,DogmaTrace CapacityCubicMeters,DogmaTrace ScriptVolumeCubicMeters,
    IReadOnlyList<string> ChangedAttributes,string BeforeTracesHash,string AfterTracesHash)
{
    public string RuleVersion {get;init;}=EveFocusedScriptGraph.RuleVersion;
    public string Scope {get;init;}="focused_script_substitution_source_only_no_runtime_exchange";
}

/// <summary>Typed HIC adapter over the shared script graph patch. Does not grant runtime switching.</summary>
public static class EveFocusedScriptGraph
{
    public const string RuleVersion="focused-hic-script-graph-v1";
    public static EveFocusedScriptGraphInput Compile(SdeStore store,EveFitRequest fit,string moduleId,int scriptTypeId,string? paymentPolicy=null)
    {
        if(scriptTypeId is not (29003 or 45010))throw new EngineException("HIC_SCRIPT_GRAPH_SELECTION","A supported focused destination script is required; sphere conversion is a separate transition.");
        var before=EveFocusedInterdictionInputs.Compile(store,fit,moduleId,paymentPolicy);
        var changed=Wire.Clone(fit) with{Items=fit.Items.Select(i=>i.Id==moduleId?i with{ChargeTypeId=scriptTypeId}:Wire.Clone(i)).ToList()};
        var after=EveFocusedInterdictionInputs.Compile(store,changed,moduleId,paymentPolicy);
        var patch=EveScriptGraph.Difference(before.Inactive.Graph,after.Inactive.Graph,"module."+moduleId);
        var graph=EveScriptGraph.ApplyAll(before.Inactive.Graph,[patch]);var evaluator=new DogmaEvaluator(graph);
        foreach(var key in after.Inactive.EvaluationKeys){var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        if(Wire.Hash(evaluator.Traces())!=after.Inactive.BaseTracesHash)
            throw new EngineException("HIC_SCRIPT_GRAPH_EQUIVALENCE","Shared patch differs from full fitted source recompilation.");
        var original=before.Inactive.EvaluateBase(before.Source);var alternative=after.Inactive.EvaluateBase(after.Source);
        var attributes=original.Keys.Union(alternative.Keys).Where(k=>Wire.Hash(original.GetValueOrDefault(k))!=Wire.Hash(alternative.GetValueOrDefault(k))).Order(StringComparer.Ordinal).ToArray();
        DogmaTrace Read(string node,int attribute,int unit){var t=evaluator.Evaluate(node,attribute);
            if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("HIC_SCRIPT_GRAPH_VALUE","Finite source with expected unit required: "+t.Key);return t;}
        var reload=Read("module."+moduleId,1795,101);var capacity=Read("module."+moduleId,38,9);var volume=Read("charge."+moduleId,161,9);
        if(reload.Value>3600000||capacity.Value<=0||volume.Value<=0||volume.Value>capacity.Value)
            throw new EngineException("HIC_SCRIPT_GRAPH_VALUE","Script clock or cargo bounds are unsupported.");
        return new(before.Source,moduleId,scriptTypeId,before,after,patch,reload,capacity,volume,attributes,before.Inactive.BaseTracesHash,after.Inactive.BaseTracesHash);
    }
    public static EveFocusedScriptGraphInput Verify(SdeStore store,EveFocusedScriptGraphInput input)
    {
        if(input?.Before?.Request is null||input.Before.Payment is null||string.IsNullOrWhiteSpace(input.ModuleId))
            throw new EngineException("HIC_SCRIPT_GRAPH_INPUT","Complete retained source and payment policy required.");
        var policy=input.Before.Payment.Policy=="unselected"?null:input.Before.Payment.Policy;
        var expected=Compile(store,input.Before.Request,input.ModuleId,input.DestinationScriptTypeId,policy);
        if(Wire.Hash(input)!=Wire.Hash(expected))throw new EngineException("HIC_SCRIPT_GRAPH_BINDING","Source, script substitution, units, payment or full traces differ from recompilation.");
        return expected;
    }
}
