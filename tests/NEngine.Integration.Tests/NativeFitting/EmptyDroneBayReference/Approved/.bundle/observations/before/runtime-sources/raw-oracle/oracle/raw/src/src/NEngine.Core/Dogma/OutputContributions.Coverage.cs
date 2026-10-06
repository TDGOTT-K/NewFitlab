using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static partial class OutputContributions
{
    // Reuse the same selector as the compiler. Only declarative, fully resolved
    // target footprints can be isolated. Unknown imperative effects remain global blockers.
    internal static HashSet<string>? UnresolvedTargets(SdeStore store,DogmaGraph graph,EveFitAnalysis analysis){
        var keys=new HashSet<string>(StringComparer.Ordinal);
        foreach(var issue in analysis.Coverage.Where(c=>c.Status=="unsupported_static")){
            var effect=store.Read("dogmaEffects",issue.EffectId);
            var source=graph.Items.Single(i=>i.Id==issue.SourceId);
            if(EveStaticCommandBurst.Recognized(issue.EffectId)){
                HashSet<string>? footprint=null;
                if(issue.Reason=="COMMAND_BURST_STATIC_RECEIVERS_REQUIRE_RUNTIME"){
                    try{footprint=EveStaticCommandBurst.ReceiverFootprint(graph,source,effect);}
                    catch(EngineException){} // Unknown source/selector cannot certify unaffected attributes.
                }
                analysis.StaticDependencyIssues.Add(new(issue.SourceId,issue.EffectId,footprint is null?"UNKNOWN_STATIC_FOOTPRINT":"COMMAND_BURST_RECEIVER_ATTRIBUTES_UNRESOLVED",footprint?.Order(StringComparer.Ordinal).ToArray()??[]));
                if(footprint is null)return null;
                keys.UnionWith(footprint);continue;
            }
            // Reviewed utility signatures are already admitted by the shared adapter.
            // Reaching unsupported_static means that identity/semantics failed validation;
            // neither a familiar ID nor a declarative fragment proves a bounded footprint.
            if(source.CategoryId==7&&EveStaticUtilityActivation.Recognized(issue.EffectId)){
                analysis.StaticDependencyIssues.Add(new(issue.SourceId,issue.EffectId,"UNKNOWN_STATIC_FOOTPRINT",[]));
                return null;
            }
            if(issue.EffectId==6063||!effect.TryGetProperty("modifierInfo",out var modifiers)||modifiers.ValueKind!=System.Text.Json.JsonValueKind.Array||modifiers.GetArrayLength()==0){
                var footprint=EveStaticIsolation.Footprint(graph,source,effect);
                analysis.StaticDependencyIssues.Add(new(issue.SourceId,issue.EffectId,footprint is null?"UNKNOWN_STATIC_FOOTPRINT":footprint.Count==0?"TARGET_ACTION_NOT_FITTED_SELF_MODIFIER":"LOCAL_ACTIVATION_ATTRIBUTES_UNVERIFIED",footprint?.Order(StringComparer.Ordinal).ToArray()??[]));
                if(footprint is null)return null;
                keys.UnionWith(footprint);continue;
            }
            try{
                foreach(var modifier in modifiers.EnumerateArray()){
                    var attribute=modifier.GetProperty("modifiedAttributeID").GetInt32();if(!graph.Definitions.ContainsKey(attribute))return null;
                    var targets=EveSemanticTargets.Resolve(store,graph,source,issue.EffectId,0,modifier,[]);
                    foreach(var target in targets)keys.Add(target.Id+"/"+attribute);
                }
            }catch(EngineException){return null;}catch(InvalidOperationException){return null;}catch(KeyNotFoundException){return null;}
        }
        return keys;
    }
    internal static EveFitAnalysis Isolate(EveFitAnalysis analysis,OutputContributionAnalysis output,Dictionary<string,DogmaTrace> traces,HashSet<string> unresolved){
        bool changed;
        do{changed=false;foreach(var trace in traces.Values)if(trace.Dependencies.Any(unresolved.Contains)&&unresolved.Add(trace.Key))changed=true;}while(changed);
        bool Clear(params int[] ids)=>ids.All(id=>!unresolved.Contains("ship/"+id));
        bool KeysClear(IEnumerable<string> keys)=>keys.All(k=>!unresolved.Contains(k));
        bool ResourceClear(string id)=>id switch{
            "cpu"=>Clear(49,48),"powergrid"=>Clear(15,11),"calibration"=>Clear(1132)&&KeysClear(traces.Keys.Where(k=>k.EndsWith("/1153",StringComparison.Ordinal))),
            "droneBay"=>Clear(283)&&KeysClear(traces.Keys.Where(k=>k.StartsWith("drone.",StringComparison.Ordinal)&&k.EndsWith("/161",StringComparison.Ordinal))),
            "droneBandwidth"=>Clear(1271)&&KeysClear(traces.Keys.Where(k=>k.StartsWith("drone.",StringComparison.Ordinal)&&k.EndsWith("/1272",StringComparison.Ordinal))),
            "activeDrones"=>!unresolved.Contains("pilot/352"),
            "launcherHardpoints"=>Clear(101),"turretHardpoints"=>Clear(102),_=>false};
        foreach(var row in output.Items.Concat(output.Samples.SelectMany(s=>s.Items))){
            row.UnresolvedAttributeKeys=row.AttributeKeys.Where(unresolved.Contains).ToList();
            row.AttributeKeys=row.AttributeKeys.Where(k=>!unresolved.Contains(k)).ToList();
            if(row.UnresolvedAttributeKeys.Count==0)continue;
            row.Status="blocked_static_dependencies";row.Reason="UNSUPPORTED_EFFECT_IN_CONTRIBUTION_DEPENDENCIES";row.PerMemberComponents=null;
            row.Entropic=null;row.Crystal=null;
            row.UtilityDrone=null;
            row.Sacrifice=null;
            row.FighterSourceAttributes=null;
            row.LayerApplications.Clear();
            row.Application=new(){State="blocked_static_dependencies",Reason=row.Reason};
            foreach(var key in row.Metrics.Keys.ToArray())row.Metrics[key]=Missing(row.Status,row.Reason,row.Metrics[key].Unit);
            foreach(var key in row.Constraints.Keys.ToArray())row.Constraints[key]=Missing(row.Status,row.Reason,row.Constraints[key].Unit);
            row.Calculation.Clear();
        }
        output=output with{Selection=analysis.MetricContext.Output?.Selection is {} selection?Aggregate(output.Items,selection):null,
            Samples=output.Samples.Select(s=>s with{Selection=analysis.MetricContext.Output?.Selection is {} chosen?Aggregate(s.Items,chosen):null}).ToList(),
            StaticBlockers=analysis.Coverage.Where(c=>c.Status=="unsupported_static").ToList()};
        // Preserve only projections whose full numerical dependency roots are proven unaffected.
        var isolated=new EveFitAnalysis{BuildNumber=analysis.BuildNumber,SourceSha256=analysis.SourceSha256,FitHash=analysis.FitHash,MetricContext=analysis.MetricContext,
            StaticCommandBursts=analysis.StaticCommandBursts,
            MetricResourceSourceKeys=analysis.MetricResourceSourceKeys,
            StaticDependencyIssues=analysis.StaticDependencyIssues.Select(i=>i with{UnresolvedAttributeKeys=i.UnresolvedAttributeKeys.Where(traces.ContainsKey).ToArray()}).ToList(),
            Resources=analysis.Resources.Where(r=>ResourceClear(r.Id)).ToList(),
            Defense=Clear(9,263,265,271,272,273,274,267,268,269,270,113,111,109,110)?analysis.Defense:null,
            ShieldRecharge=Clear(263,479)?analysis.ShieldRecharge:null,
            SensorStrengths=Clear(208,209,210,211)?analysis.SensorStrengths:null,
            CapacitorRecharge=Clear(482,55)?analysis.CapacitorRecharge:null,
            Capacitor=Clear(482,55)&&analysis.CapacitorContributions.All(c=>KeysClear(c.AttributeKeys))?analysis.Capacitor:null,
            CapacitorUnavailableReason=Clear(482,55)&&analysis.CapacitorContributions.All(c=>KeysClear(c.AttributeKeys))?analysis.CapacitorUnavailableReason:"UNSUPPORTED_STATIC_CAPACITOR_DEPENDENCIES",
            CapacitorContributions=analysis.CapacitorContributions.Select(c=>KeysClear(c.AttributeKeys)?c:c with{Consumer=null,State="unavailable",Reason="UNSUPPORTED_STATIC_CAPACITOR_DEPENDENCIES"}).ToList(),
            Motion=Clear(4,70,37)?analysis.Motion:null,MotionUnsupportedReason=Clear(4,70,37)?analysis.MotionUnsupportedReason:"UNSUPPORTED_STATIC_MOTION_DEPENDENCIES",
            SignatureRadiusMeters=Clear(552)?analysis.SignatureRadiusMeters:null,
            // Binding is diagnostic evidence, not a claim that the isolated projection can execute.
            SemanticBindings=analysis.SemanticBindings,
            Coverage=analysis.Coverage,Errors=analysis.Errors.Where(e=>e.Details?.Dependencies is not {} dependencies||KeysClear(dependencies)).ToList(),
            Warnings=analysis.Warnings.Where(w=>w.Code!="RESOURCE_EXCEEDED"||w.Details?.ResourceId is {} id&&ResourceClear(id)).ToList(),OutputContributions=output,
            Attributes=traces.Where(p=>!unresolved.Contains(p.Key)).ToDictionary(p=>p.Key,p=>p.Value)};
        return isolated with{MetricReadouts=EveMetricReadouts.Build(isolated)};
    }
}
