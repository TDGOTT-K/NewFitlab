using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveStaticRepairEmitter(string Id,EveFitRequest Fit,string ModuleId,double DistanceMeters,int CompletedCycles=0);
public sealed record EveStaticRepairDroneEmitter(string Id,EveFitRequest Fit,string DroneId,double DistanceMeters,string TargetRelation);
public sealed record EveStaticRemoteRepairSource(string Id,string SourceFitHash,string ModuleId,int CompletedCycles,
    EveRepairProjection Source,RemoteRepairApplication? Application,InspectorRepair Nominal,InspectorRepair Active,
    IReadOnlyDictionary<string,DogmaTrace> Inputs,string? Reason=null);
public sealed record EveStaticRemoteRepairDroneSource(string Id,string SourceFitHash,string DroneId,string TargetRelation,bool Deployed,
    EveUtilityDroneProjection Source,RepairPayload Payload,RemoteRepairApplication? Application,InspectorRepair Nominal,InspectorRepair Active,
    IReadOnlyDictionary<string,DogmaTrace> Inputs,string? Reason=null);
public sealed record EveStaticRemoteRepairLayer(string Layer,InspectorRepair Nominal,InspectorRepair Active,
    IReadOnlyList<string> Sources);
public sealed record EveStaticRemoteRepairResult(EveDataBinding Data,string TargetFitHash,string TargetGraphHash,
    RemoteAssistanceSettings Receiver,
    IReadOnlyList<EveStaticRemoteRepairSource> Sources,IReadOnlyList<EveStaticRemoteRepairLayer> Layers,
    IReadOnlyDictionary<string,DogmaTrace> Traces)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EveStaticRemoteRepairDroneSource>? DroneSources { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? RepairDronePolicy { get; init; }
    public string RuleVersion=>"static-remote-repair-v2";
    public string Scope=>"static-potential-before-runtime-delivery-no-paid-capacitor-supply-spool-lifecycle-lock-or-hp-clipping";
    public bool FullCombatSupported=>false;
}

public static class EveStaticRemoteRepair
{
    internal static EveStaticRemoteRepairResult Calculate(SdeStore store,EveFitting calculator,DogmaGraph graph,
        EveFitAnalysis target,IReadOnlyList<EveStaticRepairEmitter> inputs)
    {
        var droneInputs=target.MetricContext.RemoteRepairDroneSources;
        if(!target.StaticCoverageComplete||target.Defense is null||target.RemoteAssistance is null)
            throw new EngineException("EVE_REMOTE_REPAIR_CONTEXT_TARGET","Complete target defense and receiver required.");
        var receiver=target.RemoteAssistance;
        RemoteRepairMath.ValidateReceiver(receiver);
        var evaluator=new DogmaEvaluator(graph);
        foreach(var attribute in new[]{854,2116,271,272,273,274,267,268,269,270,113,111,109,110})
            evaluator.Evaluate("ship",attribute);
        var sources=new List<EveStaticRemoteRepairSource>();
        var droneSources=new List<EveStaticRemoteRepairDroneSource>();
        foreach(var input in inputs.OrderBy(s=>s.Id,StringComparer.Ordinal)){
            NEngine.Core.Fitting.FittingCompiler.CheckId(input.Id);
            NEngine.Core.Fitting.FittingCompiler.CheckId(input.ModuleId);
            var analysis=calculator.Analyze(input.Fit);
            if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")
                ||!analysis.Repairs.TryGetValue(input.ModuleId,out var repair)||repair.Payload.Targeting!="remote"||repair.RemoteRange is null)
                throw new EngineException("EVE_REMOTE_REPAIR_CONTEXT_SOURCE","Complete valid online remote repair source required: "+input.Id);
            var amount=repair.Payload.Amount;
            if(input.CompletedCycles>0){
                if(repair.Spool is null)
                    throw new EngineException("EVE_REMOTE_REPAIR_CONTEXT_SPOOL","Completed cycles require a supported static spool table.");
                amount=repair.Spool.Steps[Math.Min(input.CompletedCycles,repair.Spool.CyclesToMaximum)].Amount;
            }
            var application=receiver.Allowed?RemoteRepairMath.Apply(amount,input.DistanceMeters,
                repair.RemoteRange.OptimalMeters,repair.RemoteRange.FalloffMeters,receiver.Multiplier):null;
            var reason=receiver.Allowed?null:"REMOTE_ASSISTANCE_BLOCKED";
            double? nominal=application is null?null:RepairSystem.Rate(application.EffectiveAmount,repair.CycleSeconds);
            double? active=nominal is null?null:repair.Active?nominal:0;
            var keys=analysis.Attributes.Keys.Where(k=>k.StartsWith("module."+input.ModuleId+"/",StringComparison.Ordinal))
                .Concat(repair.Ancillary?.AttributeKeys??[]);
            var traces=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);
            var pending=new Queue<string>(keys);
            while(pending.TryDequeue(out var key)){
                if(traces.ContainsKey(key))continue;
                if(!analysis.Attributes.TryGetValue(key,out var trace))
                    throw new EngineException("EVE_REMOTE_REPAIR_CONTEXT_TRACE","Missing source dependency: "+key);
                traces.Add(key,trace);
                foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);
            }
            sources.Add(new(input.Id,analysis.FitHash,input.ModuleId,input.CompletedCycles,repair,application,
                Reading(repair.Payload.Layer,nominal,reason,[input.Id]),Reading(repair.Payload.Layer,active,reason,[input.Id]),traces,reason));
        }
        foreach(var input in (droneInputs??[]).OrderBy(s=>s.Id,StringComparer.Ordinal)){
            NEngine.Core.Fitting.FittingCompiler.CheckId(input.Id);NEngine.Core.Fitting.FittingCompiler.CheckId(input.DroneId);
            if(input.TargetRelation!="external_ship")throw new EngineException("EVE_REMOTE_REPAIR_DRONE_RELATION","Repair drone target relation must be external_ship.");
            EveCompiledFit compiled;
            try{compiled=calculator.Compile(input.Fit);}
            catch(EngineException e)when(e.Code=="EVE_COMPILE_COVERAGE"){
                throw new EngineException("EVE_REMOTE_REPAIR_DRONE_SOURCE","Complete valid repair-drone source fitting required: "+input.Id);
            }
            var analysis=compiled.Analysis;
            var authored=input.Fit.Drones.SingleOrDefault(d=>d.Id==input.DroneId);
            if(authored is null||!analysis.UtilityDrones.TryGetValue(input.DroneId,out var utility)||!NativeRepairDrone.Recognized(utility.EffectId)
                ||!analysis.DroneEntities.TryGetValue(input.DroneId,out var entity))
                throw new EngineException("EVE_REMOTE_REPAIR_DRONE_SOURCE","Selected authored repair drone is not recognized.");
            var sourceGraph=compiled.CopyGraph();var node=sourceGraph.Items.Single(i=>i.Id=="drone."+input.DroneId);
            var role=EveUtilityDrones.Validate(store,node)??throw new EngineException("EVE_REMOTE_REPAIR_DRONE_SOURCE","Selected authored drone role is unsupported.");
            var sourceEvaluator=new DogmaEvaluator(sourceGraph);
            var native=NativeRepairDrone.Compile(store,sourceEvaluator,node,role);var payload=NativeRepairDrone.Payload(native);
            // The distance is from the drone, under the existing explicit fixed-range native reference policy.
            // No carrier flight, target acquisition or runtime delivery is inferred.
            var application=receiver.Allowed?RemoteRepairMath.Apply(native.Amount,input.DistanceMeters,native.RangeMeters,0,receiver.Multiplier):null;
            var reason=receiver.Allowed?null:"REMOTE_ASSISTANCE_BLOCKED";
            double? nominal=application is null?null:RepairSystem.Rate(application.EffectiveAmount,native.CycleUs/1_000_000d);
            double? active=nominal is null?null:entity.Deployed?nominal:0;
            foreach(var attribute in utility.Attributes.Keys)sourceEvaluator.Evaluate(node.Id,attribute);
            var traces=sourceEvaluator.Traces();
            droneSources.Add(new(input.Id,analysis.FitHash,input.DroneId,input.TargetRelation,entity.Deployed,utility,payload,application,
                Reading(payload.Layer,nominal,reason,[input.Id]),Reading(payload.Layer,active,reason,[input.Id]),traces,reason));
        }
        var layers=new List<EveStaticRemoteRepairLayer>();
        foreach(var layer in new[]{"shield","armor","hull"}){
            var rows=sources.Where(s=>s.Source.Payload.Layer==layer).ToArray();var drows=droneSources.Where(s=>s.Payload.Layer==layer).ToArray();
            var ids=rows.Select(s=>s.Id).Concat(drows.Select(s=>s.Id)).ToList();
            var nominalRows=rows.Select(s=>s.Nominal).Concat(drows.Select(s=>s.Nominal));var activeRows=rows.Select(s=>s.Active).Concat(drows.Select(s=>s.Active));
            var nominalReason=nominalRows.Select(r=>r.HpPerSecond).FirstOrDefault(r=>r.State!="available")?.Reason;var activeReason=activeRows.Select(r=>r.HpPerSecond).FirstOrDefault(r=>r.State!="available")?.Reason;
            double? nominal=nominalReason is null?AttributeEvaluator.Finite(nominalRows.Sum(s=>s.HpPerSecond.Value!.Value)):null;double? active=activeReason is null?AttributeEvaluator.Finite(activeRows.Sum(s=>s.HpPerSecond.Value!.Value)):null;
            layers.Add(new(layer,Reading(layer,nominal,nominalReason,ids),Reading(layer,active,activeReason,ids),ids));
        }
        var result=new EveStaticRemoteRepairResult(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion),target.FitHash,Wire.Hash(graph),receiver,sources,layers,evaluator.Traces());
        return result with{DroneSources=droneSources.Count==0?null:droneSources,RepairDronePolicy=droneSources.Count==0?null:NativeRepairDrone.Policy};

        InspectorRepair Reading(string layer,double? hp,string? reason,List<string> ids){
            double? ehp=null;var effectiveReason=reason;
            if(hp is double amount){
                ehp=ShipMetrics.Layer(layer,amount,target.Defense.Layers.Single(l=>l.Layer==layer).Resonances,target.MetricContext.IncomingDamage).EffectiveHitpoints;
                if(ehp is null)effectiveReason="IMMUNE_TO_INCOMING_PROFILE";
            }
            return new(new(hp,"hp/s",hp is null?"unavailable":"available",reason,ids),
                new(ehp,"ehp/s",ehp is null?"unavailable":"available",effectiveReason,ids));
        }
    }
}
