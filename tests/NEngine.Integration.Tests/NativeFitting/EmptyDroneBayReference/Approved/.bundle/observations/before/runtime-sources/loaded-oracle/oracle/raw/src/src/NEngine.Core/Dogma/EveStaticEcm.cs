using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveStaticEcmSource(string Id,string SourceFitHash,EveEcmProjection Source,EcmApplication Application,
    double SuccessProbability,string State,string? Reason,IReadOnlyDictionary<string,DogmaTrace> Inputs);
public sealed record EveStaticEcmResult(EveDataBinding Data,string TargetFitHash,string TargetGraphHash,SensorStrengths Sensors,
    EcmReceiver Receiver,IReadOnlyList<EveStaticEcmSource> Sources,IReadOnlyDictionary<string,DogmaTrace> Traces)
{
    public string RuleVersion=>"static-ecm-context-v1";
    public string Scope=>"independent_single_attempt_potential_fixed_distance_and_sensor_state_no_locks_payment_randomness_or_runtime_delivery";
    public string ProbabilityPolicy=>"successProbability_masks_native_receiver_immunity_application_chance_is_conditional_no_combined_source_probability";
    public bool FullCombatSupported=>false;
}

/// <summary>Read-only static consumer of the existing native ECM probability authority.</summary>
public static class EveStaticEcm
{
    internal static EveStaticEcmResult Calculate(SdeStore store,EveFitting calculator,DogmaGraph graph,
        EveDataBinding data,string fitHash,IReadOnlyList<EveEwarEmitter> inputs)
    {
        var evaluator=new DogmaEvaluator(graph);
        var sensors=SensorStrength.Read(id=>{
            var trace=evaluator.Evaluate("ship",id);
            if(trace.UnitId!=120)throw new EngineException("EVE_SENSOR_STRENGTH_UNIT",trace.Key);
            return trace.Value;
        });
        SensorStrength.Validate(sensors);
        if(SensorStrength.Bindings.Count(b=>SensorStrength.Value(sensors,b.Channel)>0)!=1)
            throw new EngineException("TARGET_ECM_SENSOR_TYPE_REQUIRED","Exactly one positive fitted target sensor strength required; unknown or ambiguous race is not guessed.");
        var immunity=evaluator.Evaluate("ship",872);
        if(immunity.UnitId is not null||immunity.Value is not(0 or 1))
            throw new EngineException("EVE_EWAR_RECEIVER_VALUE","Binary native offensive immunity required.");
        var receiver=new EcmReceiver(immunity.Value==0,EveDisruption.Receiver(evaluator,2253));
        var sources=new List<EveStaticEcmSource>();
        foreach(var input in inputs.OrderBy(s=>s.Id,StringComparer.Ordinal)){
            FittingCompiler.CheckId(input.Id);
            var analysis=calculator.Analyze(input.Fit);
            if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")
                ||!analysis.Ecm.TryGetValue(input.ModuleId,out var source))
                throw new EngineException("EVE_ECM_CONTEXT_SOURCE","Admitted online ECM module and valid complete source fitting required: "+input.Id);
            // Native fitted graphs have no authored generic runtime ECM resistance or channel immunity.
            // Attribute872 gates eligibility separately from the mathematical chance captured by Calculate.
            var application=EcmSystem.Calculate(0,new(source.Strengths,source.FalloffMeters),sensors,receiver,0,false,
                Vec3.Zero,new(input.DistanceMeters,0,0),source.OptimalMeters);
            var traces=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);var pending=new Queue<string>(source.AttributeKeys);
            while(pending.TryDequeue(out var key)){
                if(traces.ContainsKey(key))continue;
                if(!analysis.Attributes.TryGetValue(key,out var trace))throw new EngineException("EVE_ECM_CONTEXT_TRACE","Missing source dependency: "+key);
                traces.Add(key,trace);foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);
            }
            sources.Add(new(input.Id,analysis.FitHash,source,application,receiver.Allowed?application.Chance:0,"available",
                receiver.Allowed?null:"TARGET_ECM_IMMUNE",traces));
        }
        return new(data,fitHash,Wire.Hash(graph),sensors,receiver,sources,evaluator.Traces());
    }
}
