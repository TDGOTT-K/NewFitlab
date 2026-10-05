using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveEwarEmitter
{
    public required string Id { get; init; }
    public required EveFitRequest Fit { get; init; }
    public required string ModuleId { get; init; }
    public required double DistanceMeters { get; init; }
}
public sealed record EveEwarInteractionRequest
{
    public required EveFitRequest Target { get; init; }
    public required List<EveEwarEmitter> Sources { get; init; }
}
public sealed record EveEwarSourceRange(double DistanceMeters,double OptimalMeters,double FalloffMeters,double MaximumMeters,double RangeMultiplier,double SourceStrengthPercent,double AfterRangePercent);
public sealed record EveEwarOverlay(string Id,string SourceFitHash,EveEwarProjection Source,EveEwarSourceRange Range,IReadOnlyDictionary<string,DogmaTrace> Inputs);
public sealed record EveEwarInteractionResult(EveDataBinding Data,string TargetFitHash,string TargetGraphHash,string OverlayGraphHash,
    double BaseMaximumSpeed,double MaximumSpeed,double BaseSignatureRadius,double SignatureRadius,EveEwarReceiver Receiver,
    IReadOnlyList<EveEwarOverlay> Sources,IReadOnlyDictionary<string,DogmaTrace> Traces)
{
    public string RuleVersion=>EveEwarInteraction.RuleVersion;
    public string Scope=>"fixed_fitting_graph_with_incoming_ewar_potential_before_locking_payment_cycles_and_movement";
    public bool FullCombatSupported=>false;
}

public static class EveEwarInteraction
{
    public const string RuleVersion="compiled-ewar-overlay-v2";
    public static EveEwarInteractionResult Analyze(SdeStore store,EveEwarInteractionRequest input)
    {
        if(input is null||input.Target is null||input.Sources is null||input.Sources.Count>64||input.Sources.Any(s=>s is null||s.Fit is null||!double.IsFinite(s.DistanceMeters)||s.DistanceMeters is <0 or >1e9)
            ||input.Sources.Select(s=>s.Id).Distinct().Count()!=input.Sources.Count)
            throw new EngineException("EVE_EWAR_INTERACTION_INPUT","A target and up to 64 unique, bounded source geometries required.");
        var request=Wire.Clone(input);var calculator=new EveFitting(store);var compiled=calculator.Compile(request.Target);
        return Apply(store,calculator,request.Target,compiled.CopyGraph(),compiled.Source,compiled.FitHash,request.Sources);
    }
    internal static EveEwarInteractionResult Apply(SdeStore store,EveFitting calculator,EveFitRequest fit,DogmaGraph graph,EveDataBinding data,string fitHash,IReadOnlyList<EveEwarEmitter> sourceInputs)
    {
        if(!new[]{4,70,37}.All(graph.Items.Single(i=>i.Id=="ship").Attributes.ContainsKey))
            throw new EngineException("EVE_MOTION_UNSUPPORTED","Target motion required.");
        var targetGraphHash=Wire.Hash(graph);var baselineEvaluator=new DogmaEvaluator(graph);
        var baselineSpeed=baselineEvaluator.Evaluate("ship",37).Value;var baselineSignature=baselineEvaluator.Evaluate("ship",552).Value;
        if(!double.IsFinite(baselineSpeed)||baselineSpeed<0||!double.IsFinite(baselineSignature)||baselineSignature<=0)throw new EngineException("EVE_EWAR_INTERACTION_RESULT","Target result is outside supported physical values.");
        var sources=new List<EveEwarOverlay>();
        foreach(var source in sourceInputs.OrderBy(s=>s.Id,StringComparer.Ordinal)){
            FittingCompiler.CheckId(source.Id);var analysis=calculator.Analyze(source.Fit);
            if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")||!analysis.Ewar.TryGetValue(source.ModuleId,out var ewar))
                throw new EngineException("EVE_EWAR_INTERACTION_SOURCE","Admitted online EWAR source and valid fitting required: "+source.Id);
            EveEwar.RequireStaticTargetPolicy(ewar);
            var calculation=RangedEffects.Apply(0,Vec3.Zero,new(source.DistanceMeters,0,0),ewar.OptimalMeters,ewar.FalloffMeters,ewar.StrengthPercent);
            var range=new EveEwarSourceRange(calculation.DistanceMeters,calculation.OptimalMeters,calculation.FalloffMeters,calculation.MaximumMeters,calculation.RangeMultiplier,ewar.StrengthPercent,calculation.EffectivePercent);
            var id="external."+source.Id;var attribute=ewar.Kind is "webifier" or "stasisGrappler"?20:554;
            graph.Items.Add(new(){Id=id,OwnerId=id,ShipId=id,CategoryId=7,Attributes=new(){[attribute]=new(range.AfterRangePercent,"external_ewar_after_range:"+source.Id)}});
            DogmaFormula Ref(string item,int attr)=>new(){Operation="reference",ItemId=item,AttributeId=attr};
            DogmaFormula Multiply(DogmaFormula a,DogmaFormula b)=>new(){Operation="multiply",Arguments=[a,b]};
            // Receiver attributes remain dependencies in the same graph; do not freeze or apply resistance twice.
            var allowed=new DogmaFormula{Operation="add",Arguments=[new(){Operation="constant",Constant=1},Multiply(new(){Operation="constant",Constant=-1},Ref("ship",872))]};
            var amount=Multiply(Multiply(Ref(id,attribute),Ref("ship",ewar.ResistanceAttributeId)),allowed);
            graph.Modifiers.Add(new(id+".effect",id,attribute,"ship",ewar.TargetAttributeId,6,true,ewar.EffectId,"default",amount));
            var inputs=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);var pending=new Queue<string>(ewar.AttributeKeys);
            while(pending.TryDequeue(out var key)){
                if(inputs.ContainsKey(key))continue;
                if(!analysis.Attributes.TryGetValue(key,out var trace))throw new EngineException("EVE_EWAR_INTERACTION_TRACE","Missing source dependency: "+key);
                inputs.Add(key,trace);foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);
            }
            sources.Add(new(source.Id,analysis.FitHash,ewar,range,inputs));
        }
        var evaluator=new DogmaEvaluator(graph);var receiver=EveEwar.Receiver(evaluator);
        var speed=evaluator.Evaluate("ship",37).Value;var signature=evaluator.Evaluate("ship",552).Value;
        if(!double.IsFinite(speed)||speed<0||!double.IsFinite(signature)||signature<=0)throw new EngineException("EVE_EWAR_INTERACTION_RESULT","Target result is outside supported physical values.");
        return new(data,fitHash,targetGraphHash,Wire.Hash(graph),baselineSpeed,speed,baselineSignature,signature,receiver,sources,evaluator.Traces());
    }
}
