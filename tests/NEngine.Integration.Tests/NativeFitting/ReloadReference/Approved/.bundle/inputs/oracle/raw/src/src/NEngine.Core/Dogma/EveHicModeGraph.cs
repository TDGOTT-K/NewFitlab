using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

/// <summary>A source union, not runtime admission: exactly one sphere or focused payload.</summary>
public sealed record EveHicModeSource(EveDataBinding Source,EveFitRequest Request,string ModuleId,int ModuleTypeId,
    int? ScriptTypeId,string Kind,int EffectId,ScriptNumber TotalCostGJ,EveInterdictionEmitterProjection? Sphere,
    EveFocusedInterdictionInput? Focused,EveFittingGraphSnapshot Inactive,EveFittingGraphSnapshot Active);

public sealed record EveHicModeGraphInput(EveDataBinding Source,string ModuleId,int? DestinationScriptTypeId,
    string? FocusedPaymentPolicy,EveHicModeSource Before,EveHicModeSource After,EveScriptGraphPatch Patch,
    DogmaTrace ReloadMillisecondsBefore,DogmaTrace ReloadMillisecondsAfter,DogmaTrace CapacityCubicMeters,
    DogmaTrace? ScriptVolumeBeforeCubicMeters,DogmaTrace? ScriptVolumeAfterCubicMeters,
    IReadOnlyList<string> ChangedAttributes,string BeforeTracesHash,string AfterTracesHash)
{
    public string RuleVersion {get;init;}=EveHicModeGraph.RuleVersion;
    public string Scope {get;init;}="hic_sphere_focused_source_substitution_only";
    public bool RuntimeConversionSupported {get;init;}=false;
}

/// <summary>Full-fit HIC sphere/load/replace/unload proof over the shared script graph patch.</summary>
public static class EveHicModeGraph
{
    public const string RuleVersion="hic-mode-source-graph-v1";
    public static DogmaGraph ApplyAll(DogmaGraph graph,IEnumerable<EveScriptGraphPatch> patches)=>EveScriptGraph.ApplyHic(graph,patches);
    static EveHicModeSource Source(SdeStore store,EveFitRequest request,string moduleId,string? paymentPolicy)
    {
        var fit=Wire.Clone(request);var selected=fit.Items.Where(i=>i.Id==moduleId).ToArray();
        if(string.IsNullOrWhiteSpace(moduleId)||selected.Length!=1||selected[0] is not {Online:true,Active:false,Overheated:false,Mutation:null}
            ||selected[0].ChargeTypeId is not (null or 29003 or 45010)||store.Manifest.Source.BuildNumber!=3503375)
            throw new EngineException("HIC_MODE_SOURCE_SELECTION","A cold inactive online pinned HIC source with no script or an admitted focused script is required.");
        var item=selected[0];
        if(item.ChargeTypeId is not null){
            var focused=EveFocusedInterdictionInputs.Compile(store,fit,moduleId,paymentPolicy);
            return new(focused.Source,fit,moduleId,item.TypeId,item.ChargeTypeId,"focused",focused.TargetEffectId,
                focused.Payment.TotalCostGJ,null,focused,focused.Inactive,focused.Active);
        }
        var calculator=new EveFitting(store);
        EveCompiledFit State(EveFitRequest value){
            var compiled=calculator.Compile(value);var analysis=compiled.Analysis;
            if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
                throw new EngineException("HIC_MODE_SOURCE_FIT","Both HIC states require complete resource-valid fitting coverage."){Issues=[..analysis.Errors,..analysis.Warnings]};
            return compiled;
        }
        var cold=State(fit);var hot=State(fit with{Items=fit.Items.Select(i=>i.Id==moduleId?i with{Active=true}:i).ToList()});
        if(!cold.Analysis.InterdictionEmitters.TryGetValue(moduleId,out var sphere))
            throw new EngineException("HIC_MODE_SOURCE_SELECTION","The selected module is not a native unscripted HIC generator.");
        var inactive=cold.ExportGraph();var active=hot.ExportGraph();var module=inactive.Graph.Items.Single(n=>n.Id=="module."+moduleId);
        EveInterdictionEmitter.Validate(inactive.Graph,module,store.Read("dogmaEffects",3380),true);
        if(Wire.Hash(inactive.Graph.Items)!=Wire.Hash(active.Graph.Items)
            ||Wire.Hash(inactive.Graph.Modifiers)!=Wire.Hash(active.Graph.Modifiers.Where(m=>m.SourceId!=module.Id||m.EffectId!=3380).ToList()))
            throw new EngineException("HIC_MODE_SOURCE_GRAPH_PAIR","Sphere activation changed unrelated native inputs.");
        return new(cold.Source,fit,moduleId,item.TypeId,null,"sphere",3380,ScriptNumber.Known(sphere.CapacitorPerCycle),sphere,null,inactive,active);
    }
    public static EveHicModeGraphInput Compile(SdeStore store,EveFitRequest request,string moduleId,int? scriptTypeId,string? paymentPolicy=null)
    {
        if(scriptTypeId is not (null or 29003 or 45010))throw new EngineException("HIC_MODE_SOURCE_SELECTION","Destination must be sphere (null) or an admitted focused script.");
        if(paymentPolicy is not null&&paymentPolicy!=EveFocusedInterdictionInputs.PaymentPolicy)
            throw new EngineException("HIC_PAYMENT_POLICY","Unknown focused payment policy.");
        var before=Source(store,request,moduleId,paymentPolicy);
        var after=Source(store,request with{Items=request.Items.Select(i=>i.Id==moduleId?i with{ChargeTypeId=scriptTypeId}:i).ToList()},moduleId,paymentPolicy);
        var patch=EveScriptGraph.DifferenceHic(before.Inactive.Graph,after.Inactive.Graph,"module."+moduleId);
        var applied=ApplyAll(before.Inactive.Graph,[patch]);var evaluator=new DogmaEvaluator(applied);
        foreach(var key in after.Inactive.EvaluationKeys){var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        if(Wire.Hash(evaluator.Traces())!=after.Inactive.BaseTracesHash)
            throw new EngineException("HIC_MODE_SOURCE_EQUIVALENCE","Shared graph substitution differs from full HIC recompilation.");
        var original=before.Inactive.EvaluateBase(before.Source);var alternative=after.Inactive.EvaluateBase(after.Source);
        var changed=original.Keys.Union(alternative.Keys).Where(k=>Wire.Hash(original.GetValueOrDefault(k))!=Wire.Hash(alternative.GetValueOrDefault(k))).Order(StringComparer.Ordinal).ToArray();
        DogmaTrace Read(EveHicModeSource source,string node,int attribute,int unit){
            var trace=new DogmaEvaluator(source.Inactive.Graph).Evaluate(node,attribute);
            if(trace.UnitId!=unit||!double.IsFinite(trace.Value)||trace.Value<0)
                throw new EngineException("HIC_MODE_SOURCE_VALUE","Finite source with expected unit required: "+trace.Key);
            return trace;
        }
        var reloadBefore=Read(before,"module."+moduleId,1795,101);var reloadAfter=Read(after,"module."+moduleId,1795,101);
        var capacity=Read(after,"module."+moduleId,38,9);
        var firstVolume=before.ScriptTypeId is null?null:Read(before,"charge."+moduleId,161,9);
        var lastVolume=after.ScriptTypeId is null?null:Read(after,"charge."+moduleId,161,9);
        if(reloadBefore.Value>3600000||reloadAfter.Value>3600000||capacity.Value<=0
            ||!DogmaTraceComparison.Exact(capacity,Read(before,"module."+moduleId,38,9))
            ||new[]{firstVolume,lastVolume}.Any(v=>v is not null&&(v.Value<=0||v.Value>capacity.Value)))
            throw new EngineException("HIC_MODE_SOURCE_VALUE","Source reload or script capacity bounds differ.");
        return new(before.Source,moduleId,scriptTypeId,paymentPolicy,before,after,patch,reloadBefore,reloadAfter,capacity,
            firstVolume,lastVolume,changed,before.Inactive.BaseTracesHash,after.Inactive.BaseTracesHash);
    }
    public static EveHicModeGraphInput Verify(SdeStore store,EveHicModeGraphInput input)
    {
        if(input?.Before?.Request is null||string.IsNullOrWhiteSpace(input.ModuleId))throw new EngineException("HIC_MODE_SOURCE_INPUT","Complete retained HIC source required.");
        var expected=Compile(store,input.Before.Request,input.ModuleId,input.DestinationScriptTypeId,input.FocusedPaymentPolicy);
        if(Wire.Hash(expected)!=Wire.Hash(input))throw new EngineException("HIC_MODE_SOURCE_BINDING","Source union, graph, identity, clocks, payment or scope differs from full recompilation.");
        return expected;
    }
}
