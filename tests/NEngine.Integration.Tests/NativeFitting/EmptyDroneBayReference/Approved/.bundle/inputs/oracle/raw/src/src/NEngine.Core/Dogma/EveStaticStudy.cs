using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveStudyTarget
{
    public required string Id { get; init; }
    public required EveFitRequest Fit { get; init; }
    public required string Layer { get; init; }
    public double? DistanceMeters { get; init; }
    public double? SpeedMetersPerSecond { get; init; }
    public double? AngularRadiansPerSecond { get; init; }
    public double? BombDetonationDistanceMeters { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveMetricContext? Context { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? SpeedMode { get; init; }
}
public sealed record EveStudyCurve(string Id,EveOutputCurveQuery Query,string? TargetId=null);
public sealed record EveStudyRequest
{
    public required EveFitRequest Fit { get; init; }
    public EveMetricContext Context { get; init; } = new();
    public List<EveStudyTarget> Targets { get; init; } = [];
    public EveCapacitorScenarioQuery? Capacitor { get; init; }
    public EveMarketSnapshot? Valuation { get; init; }
    public List<EveStudyCurve> Curves { get; init; } = [];
    public List<EveStudyPilotSource> PilotSources { get; init; } = [];
}
public sealed record EveStudyTargetProjection(string Id,string FitHash,string State,string? Reason,OutputTarget Snapshot,
    IReadOnlyList<EveAttributeReadout> ReceiverAttributes,string ValidationState,bool StaticCoverageComplete,
    IReadOnlyList<EveEffectStatus> Coverage,IReadOnlyList<EveStaticDependencyIssue> DependencyIssues,IReadOnlyList<FitIssue> Errors,IReadOnlyList<FitIssue> Warnings)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveStaticEcmResult? EcmInteraction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveStaticRemoteRepairResult? RemoteRepairInteraction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveAttributeInspection? EnvironmentAttributes { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? SpeedMode { get; init; }
}
public sealed record EveStudyResult(EveFitAnalysis Analysis,List<EveStudyTargetProjection> Targets,
    EveCapacitorScenarioResult? Capacitor,EveFitValuationResult? Valuation,Dictionary<string,EveOutputCurveResult> Curves,
    Dictionary<string,string> Sections);
public sealed record EveStudyDocument
{
    public required int SchemaVersion { get; init; }
    public required string Policy { get; init; }
    public required string EngineVersion { get; init; }
    public required EveDataBinding Source { get; init; }
    public required EveStudyRequest Request { get; init; }
    public required string RequestHash { get; init; }
    public required string ResultHash { get; init; }
    public required string DocumentHash { get; init; }
}
public sealed record EveStudyReplayResult(string DocumentHash,string ResultHash,bool MatchesExpected,EveStudyResult Result);

/// <summary>Orchestrates existing static authorities; does not implement damage, capacitor or market arithmetic.</summary>
public static class EveStaticStudy
{
    public const string Policy="eve-static-study-replay-v1";
    private static EveDataBinding Binding(SdeStore store)=>new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion);
    private static string Identity(EveStudyDocument d)=>Wire.Hash(new{d.SchemaVersion,d.Policy,d.EngineVersion,d.Source,d.RequestHash,d.ResultHash});
    public static EveStudyDocument Export(SdeStore store,EveStudyRequest request){
        Validate(request);var copy=Wire.Clone(request);var result=Evaluate(store,copy);
        var d=new EveStudyDocument{SchemaVersion=1,Policy=Policy,EngineVersion=Simulation.EngineVersion,Source=Binding(store),Request=copy,
            RequestHash=Wire.Hash(copy),ResultHash=Wire.Hash(result),DocumentHash=""};return d with{DocumentHash=Identity(d)};
    }
    public static EveStudyReplayResult Replay(SdeStore store,EveStudyDocument document){
        if(document is null||document.SchemaVersion!=1||document.Policy!=Policy||document.Request is null||document.Source is null)
            throw new EngineException("STUDY_DOCUMENT","A complete supported static study document is required.");
        if(document.EngineVersion!=Simulation.EngineVersion)throw new EngineException("STUDY_VERSION","Recorded engine version required; no automatic migration.");
        if(document.Source!=Binding(store))throw new EngineException("STUDY_SOURCE","Recorded dataset, index and static rule required.");
        var d=Wire.Clone(document);
        if(d.RequestHash!=Wire.Hash(d.Request)||d.DocumentHash!=Identity(d))throw new EngineException("STUDY_INTEGRITY","Study input or identity changed.");
        var result=Evaluate(store,d.Request);var hash=Wire.Hash(result);
        if(hash!=d.ResultHash)throw new EngineException("STUDY_RESULT","Recomputed study differs from the recorded result.");
        return new(d.DocumentHash,hash,true,result);
    }
    private static void Validate(EveStudyRequest r){
        if(r is null||r.Fit is null||r.Context?.IncomingDamage is null||r.Targets is null||r.Curves is null||r.Targets.Count>16||r.Curves.Count>16
            ||r.Targets.Any(t=>t is null||t.Fit is null||string.IsNullOrWhiteSpace(t.Id)||t.Id.Length>120||t.Layer is not("shield" or "armor" or "hull"))
            ||r.Curves.Any(c=>c is null||c.Query is null||string.IsNullOrWhiteSpace(c.Id)||c.Id.Length>120)
            ||r.Targets.Select(t=>t.Id).Distinct(StringComparer.Ordinal).Count()!=r.Targets.Count||r.Curves.Select(c=>c.Id).Distinct(StringComparer.Ordinal).Count()!=r.Curves.Count)
            throw new EngineException("STUDY_INPUT","Bounded distinct targets/curves and explicit fitting/context required.");
        r.Context.Normalize();
        for(var index=0;index<r.Targets.Count;index++){
            var t=r.Targets[index];t.Context?.Normalize();
            if(t.Context?.Output is not null)
                throw new EngineException("STUDY_TARGET_CONTEXT","Target context cannot declare Output; study target geometry and layer remain authoritative.",new(FieldPath:$"/targets/{index}/context/output"));
            if(t.SpeedMode is not(null or "maximum_static")||t.SpeedMode is not null&&t.SpeedMetersPerSecond is not null)
                throw new EngineException("STUDY_TARGET_SPEED","Use authored speed or explicit maximum_static, not both; no other speed policy is inferred.",new(FieldPath:$"/targets/{index}/speedMode"));
        }
        if(r.Targets.Count>0&&(r.Context.Output?.Target is not null||r.Context.Output?.Targets.Count>0))
            throw new EngineException("STUDY_TARGET_CONFLICT","Choose fitted targets or authored numeric context targets, not both.");
        foreach(var c in r.Curves)if(c.TargetId is not null&&(c.Query.Target is not null||!r.Targets.Any(t=>t.Id==c.TargetId)))
            throw new EngineException("STUDY_CURVE_TARGET","Curve target reference must exist and cannot override a numeric target.");
    }
    static EveMetricContext? NestedContext(EveMetricContext root,EveMetricContext? nested,bool curve){
        static OutputQuery? Policies(OutputQuery? output)=>output is {CrystalReferencePolicy:not null} or {FighterBombReferencePolicy:not null}
            ?new(){CrystalReferencePolicy=output.CrystalReferencePolicy,FighterBombReferencePolicy=output.FighterBombReferencePolicy}:null;
        var normalized=root.Normalize() with{Output=curve?Policies(root.Output):null};
        if(nested is not null){
            var n=nested.Normalize();
            if(n.Output is {} output&&(!curve||output.Selection is not null||output.Target is not null||output.Targets.Count>0))
                throw new EngineException("STUDY_CONTEXT_CONFLICT","Nested context cannot override section selection or targets; capacitor context cannot declare Output.");
            n=n with{Output=curve?Policies(n.Output):null};
            if(Wire.Hash(n)!=Wire.Hash(normalized))throw new EngineException("STUDY_CONTEXT_CONFLICT","Nested static analysis context must match the study context.");
        }
        return Wire.Hash(normalized)==Wire.Hash(new EveMetricContext().Normalize())?null:normalized;
    }
    private static EveStudyResult Evaluate(SdeStore store,EveStudyRequest r){
        Validate(r);EveStudyPilotSources.Validate(store,r);var calculator=new EveFitting(store);var targets=new List<EveStudyTargetProjection>();
        foreach(var t in r.Targets){
            var analysis=calculator.Analyze(t.Fit,t.Context);var layer=analysis.Defense?.Layers.SingleOrDefault(l=>l.Layer==t.Layer);
            var environment=t.Context is not null||t.SpeedMode is not null;
            var queries=new List<EveAttributeQuery>{new("ship",VortonReceiver.AttributeId,true),new("ship",FighterMissileReceiver.AttributeId,true)};
            if(environment){
                queries.Add(new("ship",552));queries.Add(new("ship",37));
                foreach(var attribute in t.Layer switch{"shield"=>new[]{271,272,273,274},"armor"=>new[]{267,268,269,270},_=>new[]{113,111,109,110}})
                    queries.Add(new("ship",attribute));
            }
            var inspected=calculator.InspectAttributes(t.Fit,queries,t.Context);
            var receiverItems=inspected.Items.Where(x=>x.Query.AttributeId==VortonReceiver.AttributeId||x.Query.AttributeId==FighterMissileReceiver.AttributeId).ToList();
            double? Receiver(int id){
                var readout=receiverItems.Single(x=>x.Query.AttributeId==id);if(readout.State is not("available" or "available_declared_default")||readout.Trace is null)return null;
                if(id==VortonReceiver.AttributeId)VortonReceiver.Validate(readout.Trace);else FighterMissileReceiver.Validate(readout.Trace.Value);
                return readout.Trace.Value;
            }
            var snapshot=new OutputTarget(t.Id,t.DistanceMeters,analysis.SignatureRadiusMeters,t.SpeedMode=="maximum_static"?analysis.Motion?.MaximumSpeedMetersPerSecond:t.SpeedMetersPerSecond,t.AngularRadiansPerSecond,t.BombDetonationDistanceMeters){
                Layer=layer is null?null:new(t.Layer,new(layer.Resonances["em"],layer.Resonances["explosive"],layer.Resonances["kinetic"],layer.Resonances["thermal"]),Receiver(VortonReceiver.AttributeId)){
                    FighterMissileReceiverMultiplier=Receiver(FighterMissileReceiver.AttributeId)}};
            new OutputQuery{Target=snapshot}.Validate();
            var reason=layer is null||analysis.SignatureRadiusMeters is null?"TARGET_STATIC_DEPENDENCIES"
                :t.SpeedMode=="maximum_static"&&snapshot.SpeedMetersPerSecond is null?"TARGET_STATIC_SPEED_UNAVAILABLE":null;
            targets.Add(new(t.Id,analysis.FitHash,reason is null?"bound_static_target":"unavailable_target_projection",reason,snapshot,receiverItems,
                analysis.ValidationState,analysis.StaticCoverageComplete,analysis.Coverage,analysis.StaticDependencyIssues,analysis.Errors,analysis.Warnings){EnvironmentAttributes=environment?inspected:null,SpeedMode=t.SpeedMode,EcmInteraction=analysis.EcmInteraction,RemoteRepairInteraction=analysis.RemoteRepairInteraction});
        }
        var context=r.Context;
        if(targets.Count>0){var output=context.Output??new OutputQuery();context=context with{Output=output with{Target=targets.Count==1?targets[0].Snapshot:null,Targets=targets.Count==1?[]:targets.Select(t=>t.Snapshot).ToList()}};}
        var main=calculator.Analyze(r.Fit,context);
        var curves=new Dictionary<string,EveOutputCurveResult>(StringComparer.Ordinal);
        foreach(var c in r.Curves){var q=c.TargetId is null?c.Query:c.Query with{Target=targets.Single(t=>t.Id==c.TargetId).Snapshot};q=q with{Context=NestedContext(r.Context,q.Context,true)};curves.Add(c.Id,new EveOutputCurves(store).Analyze(r.Fit,q));}
        var capacitor=r.Capacitor is null?null:new EveCapacitorScenario(store).Analyze(r.Fit,r.Capacitor with{Context=NestedContext(r.Context,r.Capacitor.Context,false)});
        return new(main,targets,capacitor,
            r.Valuation is null?null:new EveFitValuation(store).Analyze(r.Fit,r.Valuation),curves,
            new(){{"pilotSources",r.PilotSources.Count==0?"not_requested":"validated"},{"analysis","computed"},{"targets",targets.Count==0?"not_requested":"computed"},{"capacitor",r.Capacitor is null?"not_requested":"computed"},
                {"valuation",r.Valuation is null?"not_requested":"computed"},{"curves",r.Curves.Count==0?"not_requested":"computed"}});
    }
}
