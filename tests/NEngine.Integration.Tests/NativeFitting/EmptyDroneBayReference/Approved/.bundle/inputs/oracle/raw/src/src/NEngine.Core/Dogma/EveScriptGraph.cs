using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveScriptProjection(string ModuleId,int ModuleTypeId,int EffectId,int? ScriptTypeId,bool Active,
    Dictionary<EffectChannel,double> Strengths,double CycleSeconds,double CapacitorPerCycle,double OptimalMeters,double FalloffMeters,
    DogmaTrace ReloadMilliseconds,DogmaTrace CapacityCubicMeters,DogmaTrace? ScriptVolumeCubicMeters);
public sealed record EveScriptGraphPatch(DogmaItem ModuleBefore,DogmaItem ModuleAfter,DogmaItem? ScriptBefore,DogmaItem? ScriptAfter,
    List<DogmaModifier> Removed,List<DogmaModifier> Added,Dictionary<int,DogmaAttribute> Definitions);
public sealed record EveScriptGraphInput(EveDataBinding Source,EveFitRequest Request,string ModuleId,int? RequestedScriptTypeId,
    string BaseFitHash,string ChangedFitHash,EveScriptGraphPatch Patch,EveScriptProjection Before,EveScriptProjection After,IReadOnlyList<string> ChangedAttributes)
{
    public string RuleVersion { get; init; }=EveScriptGraph.RuleVersion;
    public string Scope=>"native_script_load_replace_unload_graph_no_runtime_transition";
    public bool RuntimeSwitchingSupported=>false;
}
public static class EveScriptGraph
{
    public const string RuleVersion="eve-script-graph-v1";
    public static EveScriptGraphInput Compile(SdeStore store,EveFitRequest request,string moduleId,int? scriptTypeId)
    {
        var fit=Wire.Clone(request);var item=fit.Items.SingleOrDefault(i=>i.Id==moduleId);
        if(item is null||!item.Online||scriptTypeId is <=0||fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated)
            ||(!EveDisruption.IsModule(store,item.TypeId)&&!EveSensorBoost.IsModule(store,item.TypeId)&&!EveWeaponComputer.IsModule(store,item.TypeId)&&!EveRemoteTracking.IsModule(store,item.TypeId)))
            throw new EngineException("EVE_SCRIPT_GRAPH_INPUT","An admitted online cold scriptable sensor/disruption module and fixed fit are required.");
        var calculator=new EveFitting(store);var baseline=calculator.Compile(fit);
        var changed=calculator.Compile(fit with{Items=fit.Items.Select(i=>i.Id==moduleId?i with{ChargeTypeId=scriptTypeId}:i).ToList()});
        foreach(var a in new[]{baseline.Analysis,changed.Analysis})
            if(!a.StaticCoverageComplete||a.Errors.Count!=0||a.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))throw new EngineException("EVE_SCRIPT_GRAPH_COVERAGE","Both script configurations require complete resource-valid fitting coverage.");
        var original=baseline.ExportGraph();var alternative=changed.ExportGraph();var patch=Difference(original.Graph,alternative.Graph,"module."+moduleId);
        var applied=ApplyAll(original.Graph,[patch]);var evaluator=new DogmaEvaluator(applied);
        foreach(var key in alternative.EvaluationKeys){var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        if(Wire.Hash(evaluator.Traces())!=alternative.BaseTracesHash)throw new EngineException("EVE_SCRIPT_GRAPH_EQUIVALENCE","Script patch differs from complete fitting recompilation.");
        var before=Project(baseline.Analysis,original.Graph,item);var after=Project(changed.Analysis,alternative.Graph,item with{ChargeTypeId=scriptTypeId});
        var attributes=baseline.Analysis.Attributes.Keys.Union(changed.Analysis.Attributes.Keys).Where(k=>Wire.Hash(baseline.Analysis.Attributes.GetValueOrDefault(k))!=Wire.Hash(changed.Analysis.Attributes.GetValueOrDefault(k))).Order(StringComparer.Ordinal).ToArray();
        return new(baseline.Source,fit,moduleId,scriptTypeId,baseline.FitHash,changed.FitHash,patch,before,after,attributes);
    }
    public static void Verify(SdeStore store,EveScriptGraphInput input){
        if(Wire.Hash(Compile(store,input.Request,input.ModuleId,input.RequestedScriptTypeId))!=Wire.Hash(input))throw new EngineException("EVE_SCRIPT_GRAPH_BINDING","Script input differs from its retained request and pinned source.");
    }
    static EveScriptProjection Project(EveFitAnalysis a,DogmaGraph graph,EveFitItem item)=>ProjectNative(graph,item,a.Disruption.TryGetValue(item.Id,out var d)?d.EffectId:a.SensorBoosts.ContainsKey(item.Id)?6427:a.Coverage.Any(c=>c.SourceId=="module."+item.Id&&c.EffectId==6428)?6428:a.Coverage.Any(c=>c.SourceId=="module."+item.Id&&c.EffectId==2670)?2670:a.Coverage.FirstOrDefault(c=>c.SourceId=="module."+item.Id&&EveWeaponComputer.Recognized(c.EffectId))?.EffectId??throw new EngineException("EVE_SCRIPT_GRAPH_INPUT","No admitted scripted module projection."));
    public static EveScriptProjection ProjectNative(DogmaGraph graph,EveFitItem item,int effect){
        var evaluator=new DogmaEvaluator(graph);var id="module."+item.Id;
        var module=graph.Items.Single(i=>i.Id==id);
        DogmaTrace Read(string node,int attr,int unit){var t=evaluator.Evaluate(node,attr);if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("EVE_SCRIPT_GRAPH_VALUE","Invalid script input: "+t.Key);return t;}
        var reload=Read(id,1795,101);var capacity=Read(id,38,9);var volume=item.ChargeTypeId is null?null:Read("charge."+item.Id,161,9);
        if(reload.Value>3600000||capacity.Value<=0||volume is not null&&(volume.Value<=0||volume.Value>capacity.Value))throw new EngineException("EVE_SCRIPT_GRAPH_VALUE","Unsupported script reload or volume bounds.");
        if(EveDisruption.Recognized(effect)){var d=EveDisruption.Project(evaluator,module,item,effect);return new(item.Id,item.TypeId,d.EffectId,item.ChargeTypeId,item.Active,new(d.Strengths),d.CycleSeconds,d.CapacitorPerCycle,d.OptimalMeters,d.FalloffMeters,reload,capacity,volume);}
        if(effect==6427){var b=EveSensorBoost.Project(evaluator,module,item);return new(item.Id,item.TypeId,6427,item.ChargeTypeId,item.Active,new(b.Strengths),b.CycleSeconds,b.CapacitorPerCycle,b.OptimalMeters,b.FalloffMeters,reload,capacity,volume);}
        if(effect==6428){
            var bonuses=EveRemoteTracking.Channels.ToDictionary(c=>c.Channel,c=>Read(id,c.Attribute,105).Value);
            return new(item.Id,item.TypeId,effect,item.ChargeTypeId,item.Active,bonuses,Read(id,73,101).Value/1000,Read(id,6,114).Value,Read(id,54,1).Value,Read(id,2044,1).Value,reload,capacity,volume);
        }
        if(EveWeaponComputer.Recognized(effect)){
            var computer=EveWeaponComputer.Mappings(effect).ToDictionary(m=>m.Channel,m=>{var t=evaluator.Evaluate(id,m.Source);if(t.UnitId!=m.Unit||!double.IsFinite(t.Value)||t.Value is < -100 or >1000)throw new EngineException("EVE_SCRIPT_GRAPH_VALUE","Invalid computer strength.");return t.Value;});
            return new(item.Id,item.TypeId,effect,item.ChargeTypeId,item.Active,computer,Read(id,73,101).Value/1000,Read(id,6,114).Value,0,0,reload,capacity,volume);
        }
        if(effect!=2670)throw new EngineException("EVE_SCRIPT_GRAPH_INPUT","No admitted scripted module projection.");
        var strengths=EveLocalSensorBoost.Mappings.ToDictionary(m=>m.Channel,m=>Read(id,m.Source,105).Value);
        return new(item.Id,item.TypeId,2670,item.ChargeTypeId,item.Active,strengths,Read(id,73,101).Value/1000,Read(id,6,114).Value,0,0,reload,capacity,volume);
    }
    public static EveScriptGraphPatch Difference(DogmaGraph before,DogmaGraph after,string moduleId)=>Difference(before,after,moduleId,false);
    internal static EveScriptGraphPatch DifferenceHic(DogmaGraph before,DogmaGraph after,string moduleId)=>Difference(before,after,moduleId,true);
    static EveScriptGraphPatch Difference(DogmaGraph before,DogmaGraph after,string moduleId,bool hicPair){
        if(!moduleId.StartsWith("module.",StringComparison.Ordinal))throw new EngineException("EVE_SCRIPT_GRAPH_SCOPE","Module identity required.");
        var scriptId="charge."+moduleId[7..];
        var first=before.Items.SingleOrDefault(i=>i.Id==moduleId);var last=after.Items.SingleOrDefault(i=>i.Id==moduleId);
        if(first is null||last is null||Wire.Hash(before.Items.Where(i=>i.Id!=scriptId&&i.Id!=moduleId).OrderBy(i=>i.Id,StringComparer.Ordinal))!=Wire.Hash(after.Items.Where(i=>i.Id!=scriptId&&i.Id!=moduleId).OrderBy(i=>i.Id,StringComparer.Ordinal)))
            throw new EngineException("EVE_SCRIPT_GRAPH_SCOPE","Script substitution changed an unrelated stored item.");
        var old=before.Modifiers.ToDictionary(m=>m.Id);var fresh=after.Modifiers.ToDictionary(m=>m.Id);
        var removed=old.Values.Where(m=>!fresh.TryGetValue(m.Id,out var v)||Wire.Hash(m)!=Wire.Hash(v)).OrderBy(m=>m.Id,StringComparer.Ordinal).ToList();
        var added=fresh.Values.Where(m=>!old.TryGetValue(m.Id,out var v)||Wire.Hash(m)!=Wire.Hash(v)).OrderBy(m=>m.Id,StringComparer.Ordinal).ToList();
        var patch=new EveScriptGraphPatch(first,last,before.Items.SingleOrDefault(i=>i.Id==scriptId),after.Items.SingleOrDefault(i=>i.Id==scriptId),removed,added,after.Definitions);
        ValidateShape(patch,hicPair);return Wire.Clone(patch);
    }
    static void ValidateShape(EveScriptGraphPatch p,bool hicPair){
        var first=p.ModuleBefore;var last=p.ModuleAfter;
        if(!first.Id.StartsWith("module.",StringComparison.Ordinal)||first.CategoryId!=7||!first.Online||first.Overheated||Wire.Hash(first with{OtherId=last.OtherId})!=Wire.Hash(last))
            throw new EngineException("EVE_SCRIPT_GRAPH_SCOPE","Only the selected module's script link may change.");
        var id="charge."+first.Id[7..];
        void Link(DogmaItem module,DogmaItem? script){
            if(script is null){if(module.OtherId is not null)throw new EngineException("EVE_SCRIPT_GRAPH_SCOPE","Empty module retains a script link.");return;}
            if(module.OtherId!=id||script.Id!=id||script.CategoryId!=8||script.OtherId!=module.Id||script.LocationId!=module.Id||script.OwnerId!=module.OwnerId||script.ShipId!=module.ShipId)
                throw new EngineException("EVE_SCRIPT_GRAPH_SCOPE","Script identity or module relationship differs.");
        }
        Link(first,p.ScriptBefore);Link(last,p.ScriptAfter);
        if(hicPair&&(first.GroupId!=899||new[]{p.ScriptBefore,p.ScriptAfter}.Any(s=>s is not null&&(s.GroupId!=908||s.TypeId is not (29003 or 45010)))))
            throw new EngineException("EVE_SCRIPT_GRAPH_SCOPE","HIC bidirectional links require a native generator and focused script pair.");
        // HIC passive effects bind module attributes back to the loaded script. Keep this
        // separate from ordinary script scope; all fields, including penalty metadata, match.
        bool HicLink(DogmaModifier m)=>hicPair&&(m==new DogmaModifier(first.Id+".3615.0."+id,first.Id,1319,id,6,7,true,3615)
            ||m==new DogmaModifier(first.Id+".4894.0."+id,first.Id,103,id,1317,-1,true,4894));
        if(p.Removed.Concat(p.Added).Any(m=>(m.SourceId!=id||m.TargetId!=first.Id)&&!HicLink(m))||p.ScriptBefore is null&&p.Removed.Count!=0||p.ScriptAfter is null&&p.Added.Count!=0)
            throw new EngineException("EVE_SCRIPT_GRAPH_SCOPE","Script modifiers must target their own module.");
    }
    public static DogmaGraph ApplyAll(DogmaGraph input,IEnumerable<EveScriptGraphPatch> patches)=>ApplyAll(input,patches,false);
    internal static DogmaGraph ApplyHic(DogmaGraph input,IEnumerable<EveScriptGraphPatch> patches)=>ApplyAll(input,patches,true);
    static DogmaGraph ApplyAll(DogmaGraph input,IEnumerable<EveScriptGraphPatch> patches,bool hicPair){
        var graph=DogmaGraphCopy.Copy(input);
        foreach(var p in patches){
            ValidateShape(p,hicPair);var moduleAt=graph.Items.FindIndex(i=>i.Id==p.ModuleBefore.Id);var scriptId="charge."+p.ModuleBefore.Id[7..];var scriptAt=graph.Items.FindIndex(i=>i.Id==scriptId);
            if(moduleAt<0||Wire.Hash(graph.Items[moduleAt])!=Wire.Hash(p.ModuleBefore)||Wire.Hash(scriptAt<0?null:graph.Items[scriptAt])!=Wire.Hash(p.ScriptBefore))throw new EngineException("EVE_SCRIPT_GRAPH_PATCH","Script patch no longer matches its module and loaded script.");
            foreach(var (id,definition) in p.Definitions){if(graph.Definitions.TryGetValue(id,out var current)&&current!=definition)throw new EngineException("EVE_SCRIPT_GRAPH_PATCH","Conflicting attribute definition.");graph.Definitions[id]=definition;}
            foreach(var removed in p.Removed){var at=graph.Modifiers.FindIndex(m=>m.Id==removed.Id);if(at<0||Wire.Hash(graph.Modifiers[at])!=Wire.Hash(removed))throw new EngineException("EVE_SCRIPT_GRAPH_PATCH","Expected script modifier missing or changed.");graph.Modifiers.RemoveAt(at);}
            foreach(var added in p.Added){if(graph.Modifiers.Any(m=>m.Id==added.Id))throw new EngineException("EVE_SCRIPT_GRAPH_PATCH","Script modifier identity collision.");graph.Modifiers.Add(Wire.Clone(added));}
            graph.Items[moduleAt]=Wire.Clone(p.ModuleAfter);
            if(scriptAt>=0)graph.Items.RemoveAt(scriptAt);
            if(p.ScriptAfter is not null)graph.Items.Add(Wire.Clone(p.ScriptAfter));
            if(p.ScriptAfter is null&&graph.Modifiers.Any(m=>m.SourceId==scriptId||m.TargetId==scriptId))throw new EngineException("EVE_SCRIPT_GRAPH_PATCH","Unloaded script retains graph modifiers.");
        }
        return graph;
    }
}
