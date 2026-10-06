using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveWarpTravelInput(EveDataBinding Source,EveFitRequest Request,string FitHash,WarpTravelInput Parameters,
    WarpTravelTiming Timing,IReadOnlyDictionary<string,DogmaTrace> Attributes)
{
    public string RuleVersion { get; init; }=EveWarpTravel.RuleVersion;
    public string Scope=>"fitted_static_warp_and_subwarp_speed_frozen_for_community_in_warp_timing_no_entry_guarantee";
    public bool FullWarpRuntimeSupported=>false;
}
public static class EveWarpTravel
{
    public const string RuleVersion="eve-warp-time-input-v1";
    public static EveWarpTravelInput Compile(SdeStore store,EveFitRequest request,double distanceMeters){
        var fit=Wire.Clone(request);var compiled=new EveFitting(store).Compile(fit);var analysis=compiled.Analysis;
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||fit.Boosters.Count!=0)throw new EngineException("EVE_WARP_TIME_COVERAGE","Covered valid fixed fitting without timed boosters required.");
        var evaluator=new DogmaEvaluator(compiled.ExportGraph().Graph);
        var basis=evaluator.Evaluate("ship",1281);var multiplier=evaluator.Evaluate("ship",600);var subwarp=evaluator.Evaluate("ship",37);
        if(basis.UnitId!=144||multiplier.UnitId!=104||subwarp.UnitId!=11||basis.Origin=="declared_dogma_default"||multiplier.Origin=="declared_dogma_default"||subwarp.Origin=="declared_dogma_default")
            throw new EngineException("EVE_WARP_TIME_UNITS","Explicit ship base warp AU/s, warp multiplier and legacy subwarp speed unit bindings required.");
        var parameters=new WarpTravelInput(distanceMeters,basis.Value*multiplier.Value,subwarp.Value);var timing=WarpTravel.Calculate(parameters);
        // Evaluating these roots retains exactly their transitive source traces.
        return new(compiled.Source,fit,compiled.FitHash,parameters,timing,evaluator.Traces());
    }
    public static void Verify(SdeStore store,EveWarpTravelInput input){
        if(input is null||input.Parameters is null||Wire.Hash(Compile(store,input.Request,input.Parameters.DistanceMeters))!=Wire.Hash(input))
            throw new EngineException("EVE_WARP_TIME_BINDING","Warp timing input differs from its retained fit, model or pinned source.");
    }
}
