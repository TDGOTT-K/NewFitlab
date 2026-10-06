using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveSensorDampeningOverlay(string Id,string SourceFitHash,EveDisruptionProjection Source,
    double DistanceMeters,double MaximumMeters,double RangeMultiplier,IReadOnlyDictionary<string,DogmaTrace> Inputs);
public sealed record EveSensorDampeningInteractionResult(EveDataBinding Data,string TargetFitHash,string TargetGraphHash,string OverlayGraphHash,
    double BaseLockRangeMeters,double LockRangeMeters,double BaseScanResolution,double ScanResolution,
    SensorDampeningReceiver Receiver,IReadOnlyList<EveSensorDampeningOverlay> Sources,IReadOnlyDictionary<string,DogmaTrace> Traces)
{
    public string RuleVersion=>EveSensorDampeningInteraction.RuleVersion;
    public string Scope=>"fixed_online_sensor_dampening_potential_before_locking_payment_cycles_and_movement";
    public bool FullCombatSupported=>false;
}
public static class EveSensorDampeningInteraction
{
    public const string RuleVersion="compiled-sensor-dampening-overlay-v1";
    public static EveSensorDampeningInteractionResult Analyze(SdeStore store,EveEwarInteractionRequest input)
    {
        if(input is null||input.Target is null||input.Sources is null||input.Sources.Count>64
            ||input.Sources.Any(s=>s is null||s.Fit is null||string.IsNullOrEmpty(s.ModuleId)||!double.IsFinite(s.DistanceMeters)||s.DistanceMeters is <0 or >1e9)
            ||input.Sources.Select(s=>s.Id).Distinct(StringComparer.Ordinal).Count()!=input.Sources.Count)
            throw new EngineException("EVE_SENSOR_DAMPENING_INPUT","Complete target and up to64 unique bounded source geometries required.");
        var request=Wire.Clone(input);var calculator=new EveFitting(store);var target=calculator.Compile(request.Target);var graph=target.CopyGraph();
        var baseline=new DogmaEvaluator(graph);
        double Read(DogmaEvaluator e,int attr,int unit){var t=e.Evaluate("ship",attr);if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("EVE_SENSOR_DAMPENING_TARGET",t.Key);return t.Value;}
        var baseRange=Read(baseline,76,1);var baseScan=Read(baseline,564,102);
        var sources=new List<EveSensorDampeningOverlay>();
        foreach(var source in request.Sources.OrderBy(s=>s.Id,StringComparer.Ordinal)){
            sources.Add(Bind(calculator,graph,source));
        }
        var evaluator=new DogmaEvaluator(graph);var immunity=evaluator.Evaluate("ship",872);
        if(immunity.UnitId is not null||immunity.Value is not(0 or 1))throw new EngineException("EVE_SENSOR_DAMPENING_RECEIVER","Binary offensive modifier immunity required.");
        var receiver=new SensorDampeningReceiver(immunity.Value==0,EveDisruption.Receiver(evaluator,2112));
        SensorDampening.Validate(receiver);
        return new(target.Source,target.FitHash,target.GraphHash,Wire.Hash(graph),baseRange,Read(evaluator,76,1),baseScan,Read(evaluator,564,102),receiver,sources,evaluator.Traces());
    }
    internal static EveSensorDampeningOverlay Bind(EveFitting calculator,DogmaGraph graph,EveEwarEmitter source)
    {
            FittingCompiler.CheckId(source.Id);var compiled=calculator.Compile(source.Fit);var a=compiled.Analysis;
            if(!a.Disruption.TryGetValue(source.ModuleId,out var projection)||projection.EffectId!=6422)
                throw new EngineException("EVE_SENSOR_DAMPENING_SOURCE","An online sensor dampener in a complete admitted fit is required: "+source.Id);
            var sourceGraph=compiled.CopyGraph();var range=RangedEffects.Apply(0,Vec3.Zero,new(source.DistanceMeters,0,0),projection.OptimalMeters,projection.FalloffMeters,0);
            var id="external."+source.Id;
            graph.Items.Add(new(){Id=id,OwnerId=id,ShipId=id,CategoryId=7,Attributes=new(){
                [309]=new(projection.Strengths[EffectChannel.LockRange]*range.RangeMultiplier,"sensor_dampening_after_range:"+source.Id),
                [566]=new(projection.Strengths[EffectChannel.ScanResolution]*range.RangeMultiplier,"sensor_dampening_after_range:"+source.Id)}});
            DogmaFormula Ref(string item,int attr)=>new(){Operation="reference",ItemId=item,AttributeId=attr};
            DogmaFormula Mul(DogmaFormula a,DogmaFormula b)=>new(){Operation="multiply",Arguments=[a,b]};
            var allowed=new DogmaFormula{Operation="add",Arguments=[new(){Operation="constant",Constant=1},Mul(new(){Operation="constant",Constant=-1},Ref("ship",872))]};
            void Import(int attr){if(!graph.Definitions.TryAdd(attr,sourceGraph.Definitions[attr]))return;foreach(var bound in new[]{sourceGraph.Definitions[attr].MinAttributeId,sourceGraph.Definitions[attr].MaxAttributeId})if(bound is int dependency)Import(dependency);}
            foreach(var (attr,recipient) in new[]{(309,76),(566,564)}){
                Import(attr);var amount=Mul(Mul(Ref(id,attr),Ref("ship",2112)),allowed);
                graph.Modifiers.Add(new(id+"."+recipient,id,attr,"ship",recipient,6,true,6422,"default",amount));
            }
            var traces=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);var pending=new Queue<string>(projection.AttributeKeys);
            while(pending.TryDequeue(out var key)){if(traces.ContainsKey(key))continue;var trace=a.Attributes[key];traces.Add(key,trace);foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);}
            return new(source.Id,compiled.FitHash,projection,range.DistanceMeters,range.MaximumMeters,range.RangeMultiplier,traces);
    }
}
