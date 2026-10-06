using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveWarpCapacitorInput(EveDataBinding Source,EveFitRequest Request,string FitHash,double CapacitorCapacityGJ,
    WarpCapacitorBudget Budget,IReadOnlyDictionary<string,DogmaTrace> Attributes)
{
    public string RuleVersion { get; init; }=EveWarpCapacitor.RuleVersion;
    public string CoefficientUnitBinding=>"sde_153_description_GJ_per_kg_per_AU_raw_unit_null";
    public string Scope=>"covered_fixed_fitting_and_author_supplied_available_amount_no_live_departure_sample_or_entry_guarantee";
    public bool RuntimePaymentSupported=>false;
}
public static class EveWarpCapacitor
{
    public const string RuleVersion="eve-warp-capacitor-input-v1";
    public static EveWarpCapacitorInput Compile(SdeStore store,EveFitRequest request,double distanceAu,double availableGJ){
        var fit=Wire.Clone(request);var compiled=new EveFitting(store).Compile(fit);var analysis=compiled.Analysis;
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||fit.Boosters.Count!=0)throw new EngineException("EVE_WARP_CAPACITOR_COVERAGE","Covered valid fixed fitting without timed boosters required.");
        var evaluator=new DogmaEvaluator(compiled.ExportGraph().Graph);var mass=evaluator.Evaluate("ship",4);var need=evaluator.Evaluate("ship",153);var capacity=evaluator.Evaluate("ship",482);
        if(mass.UnitId!=2||need.UnitId is not null||need.Name!="warpCapacitorNeed"||capacity.UnitId!=114
            ||new[]{mass,need,capacity}.Any(t=>t.Origin=="declared_dogma_default"))
            throw new EngineException("EVE_WARP_CAPACITOR_UNITS","Explicit mass kg, warp coefficient and capacitor GJ bindings required.");
        if(!double.IsFinite(availableGJ)||availableGJ<0||availableGJ>capacity.Value)throw new EngineException("EVE_WARP_CAPACITOR_AMOUNT","Declared available energy must fit the calculated capacity; capacity changes do not proportionally rescale it.");
        var budget=WarpCapacitor.Calculate(new(mass.Value,need.Value,distanceAu,availableGJ));
        return new(compiled.Source,fit,compiled.FitHash,capacity.Value,budget,evaluator.Traces());
    }
    public static void Verify(SdeStore store,EveWarpCapacitorInput input){
        if(input is null||input.Budget?.Input is null||Wire.Hash(Compile(store,input.Request,input.Budget.Input.RequestedDistanceAu,input.Budget.Input.AvailableGJ))!=Wire.Hash(input))
            throw new EngineException("EVE_WARP_CAPACITOR_BINDING","Warp budget differs from retained fitting, available amount or source/model binding.");
    }
}
