using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveSensorInteractionRequest
{
    public required EveFitRequest Target { get; init; }
    public required List<EveEwarEmitter> RemoteSensorSources { get; init; }
    public required List<EveEwarEmitter> DampeningSources { get; init; }
}

public sealed record EveRemoteSensorOverlay(string Id,string SourceFitHash,EveSensorBoostProjection Source,
    double DistanceMeters,double MaximumMeters,double RangeMultiplier,IReadOnlyDictionary<string,DogmaTrace> Inputs);

public sealed record EveSensorInteractionResult(EveDataBinding Data,string TargetFitHash,string TargetGraphHash,string OverlayGraphHash,
    bool AssistanceAllowed,double AssistanceMultiplier,bool OffensiveModifiersAllowed,double DampeningMultiplier,
    double BaseLockRangeMeters,double LockRangeMeters,double BaseScanResolution,double ScanResolution,
    double BaseRadarStrength,double RadarStrength,double BaseLadarStrength,double LadarStrength,
    double BaseMagnetometricStrength,double MagnetometricStrength,double BaseGravimetricStrength,double GravimetricStrength,
    IReadOnlyList<EveRemoteSensorOverlay> RemoteSensorSources,IReadOnlyList<EveSensorDampeningOverlay> DampeningSources,
    IReadOnlyDictionary<string,DogmaTrace> Traces)
{
    public string RuleVersion=>EveSensorInteraction.RuleVersion;
    public bool RemoteSensorModifiersAllowed=>AssistanceAllowed&&OffensiveModifiersAllowed;
    public string Scope=>"fixed_online_sensor_interaction_potential_before_locking_payment_cycles_and_movement";
    public bool FullCombatSupported=>false;
}

public static class EveSensorInteraction
{
    public const string RuleVersion="compiled-sensor-interaction-overlay-v1";
    static readonly (int Source,int Target)[] Bindings=[(309,76),(566,564),(1030,208),(1028,209),(1029,210),(1027,211)];
    static readonly (int Attribute,int Unit)[] Targets=[(76,1),(564,102),(208,120),(209,120),(210,120),(211,120)];

    public static EveSensorInteractionResult Analyze(SdeStore store,EveSensorInteractionRequest input)
    {
        if(input is null||input.Target is null||input.RemoteSensorSources is null||input.DampeningSources is null
            ||input.RemoteSensorSources.Count+input.DampeningSources.Count>64
            ||input.RemoteSensorSources.Concat(input.DampeningSources).Any(s=>s is null||s.Fit is null||string.IsNullOrEmpty(s.ModuleId)
                ||!double.IsFinite(s.DistanceMeters)||s.DistanceMeters is <0 or >1e9)
            ||input.RemoteSensorSources.Concat(input.DampeningSources).Select(s=>s.Id).Distinct(StringComparer.Ordinal).Count()
                !=input.RemoteSensorSources.Count+input.DampeningSources.Count)
            throw new EngineException("EVE_SENSOR_INTERACTION_INPUT","Complete target and up to64 unique bounded source geometries required across both families.");
        var request=Wire.Clone(input);var calculator=new EveFitting(store);var target=calculator.Compile(request.Target);var graph=target.CopyGraph();
        return Apply(store,calculator,request.Target,graph,target.Source,target.FitHash,request.RemoteSensorSources,request.DampeningSources);
    }

    internal static EveSensorInteractionResult Apply(SdeStore store,EveFitting calculator,EveFitRequest fit,DogmaGraph graph,EveDataBinding data,string fitHash,IReadOnlyList<EveEwarEmitter> remoteSources,IReadOnlyList<EveEwarEmitter> dampeningSources)
    {
        var targetGraphHash=Wire.Hash(graph);
        double[] Read(DogmaEvaluator evaluator)=>Targets.Select(pair=>{
            var trace=evaluator.Evaluate("ship",pair.Attribute);
            if(trace.UnitId!=pair.Unit||!double.IsFinite(trace.Value)||trace.Value<0)
                throw new EngineException("EVE_SENSOR_INTERACTION_TARGET",trace.Key);
            return trace.Value;
        }).ToArray();
        var baseline=Read(new DogmaEvaluator(graph));
        var remote=new List<EveRemoteSensorOverlay>();var dampening=new List<EveSensorDampeningOverlay>();
        foreach(var source in remoteSources.OrderBy(s=>s.Id,StringComparer.Ordinal)){
            FittingCompiler.CheckId(source.Id);
            remote.Add(Bind(calculator,graph,source));
        }
        foreach(var source in dampeningSources.OrderBy(s=>s.Id,StringComparer.Ordinal)){
            FittingCompiler.CheckId(source.Id);
            dampening.Add(EveSensorDampeningInteraction.Bind(calculator,graph,source));
        }
        var evaluator=new DogmaEvaluator(graph);
        var blocked=evaluator.Evaluate("ship",854);var strength=evaluator.Evaluate("ship",2135);var immunity=evaluator.Evaluate("ship",872);
        if(blocked.UnitId!=137||blocked.Value is not(0 or 1)||strength.UnitId!=108||!double.IsFinite(strength.Value)||strength.Value is <0 or >1
            ||immunity.UnitId is not null||immunity.Value is not(0 or 1))
            throw new EngineException("EVE_SENSOR_INTERACTION_RECEIVER","Binary assistance/EW permissions and sourced assistance multiplier in[0,1] required.");
        var hostile=EveDisruption.Receiver(evaluator,2112);
        var final=Read(evaluator);
        return new(data,fitHash,targetGraphHash,Wire.Hash(graph),blocked.Value==0,strength.Value,immunity.Value==0,hostile,
            baseline[0],final[0],baseline[1],final[1],baseline[2],final[2],baseline[3],final[3],baseline[4],final[4],baseline[5],final[5],
            remote,dampening,evaluator.Traces());
    }

    static EveRemoteSensorOverlay Bind(EveFitting calculator,DogmaGraph graph,EveEwarEmitter source)
    {
        var compiled=calculator.Compile(source.Fit);var analysis=compiled.Analysis;
        if(!analysis.SensorBoosts.TryGetValue(source.ModuleId,out var projection))
            throw new EngineException("EVE_SENSOR_INTERACTION_SOURCE","An online remote sensor booster in a complete admitted fit is required: "+source.Id);
        var sourceGraph=compiled.CopyGraph();var range=RangedEffects.Apply(0,Vec3.Zero,new(source.DistanceMeters,0,0),projection.OptimalMeters,projection.FalloffMeters,0);
        var id="external."+source.Id;
        graph.Items.Add(new(){Id=id,OwnerId=id,ShipId=id,CategoryId=7,Attributes=EveSensorBoost.Channels.ToDictionary(c=>c.Attribute,
            c=>new DogmaValue(projection.Strengths[c.Channel]*range.RangeMultiplier,"remote_sensor_after_range:"+source.Id))});
        DogmaFormula Ref(string item,int attr)=>new(){Operation="reference",ItemId=item,AttributeId=attr};
        DogmaFormula Mul(DogmaFormula a,DogmaFormula b)=>new(){Operation="multiply",Arguments=[a,b]};
        var permission=new DogmaFormula{Operation="add",Arguments=[new(){Operation="constant",Constant=1},Mul(new(){Operation="constant",Constant=-1},Ref("ship",854))]};
        var ewPermission=new DogmaFormula{Operation="add",Arguments=[new(){Operation="constant",Constant=1},Mul(new(){Operation="constant",Constant=-1},Ref("ship",872))]};
        void Import(int attr){if(!graph.Definitions.TryAdd(attr,sourceGraph.Definitions[attr]))return;
            foreach(var bound in new[]{sourceGraph.Definitions[attr].MinAttributeId,sourceGraph.Definitions[attr].MaxAttributeId})if(bound is int dependency)Import(dependency);}
        foreach(var (attr,recipient) in Bindings){
            Import(attr);
            // Source 1798=1: remote sensor assistance also refuses EW-immune targets.
            var amount=Mul(Mul(Mul(Ref(id,attr),Ref("ship",2135)),permission),ewPermission);
            graph.Modifiers.Add(new(id+"."+recipient,id,attr,"ship",recipient,6,true,6427,"default",amount));
        }
        var traces=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);var pending=new Queue<string>(projection.AttributeKeys);
        while(pending.TryDequeue(out var key)){if(!traces.ContainsKey(key)){
            var trace=analysis.Attributes[key];traces.Add(key,trace);foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);
        }}
        return new(source.Id,compiled.FitHash,projection,range.DistanceMeters,range.MaximumMeters,range.RangeMultiplier,traces);
    }
}
