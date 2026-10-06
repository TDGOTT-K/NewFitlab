using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record WarpCapacitorInput([property:JsonRequired] double MassKilograms,[property:JsonRequired] double NeedGJPerKgAu,
    [property:JsonRequired] double RequestedDistanceAu,[property:JsonRequired] double AvailableGJ)
{
    public string RuleVersion { get; init; }=WarpCapacitor.RuleVersion;
}
public sealed record WarpCapacitorBudget(WarpCapacitorInput Input,double CostGJPerAu,double RequiredGJ,double ProjectedSpentGJ,
    double ProjectedRemainingGJ,double ProjectedDistanceAu,double DistanceFraction,string BudgetStatus)
{
    public string RuleVersion=>WarpCapacitor.RuleVersion;
    public string Formula=>"requiredGJ = massKilograms * needGJPerKgAu * requestedDistanceAu";
    public string Scope=>"frozen_linear_budget_only_no_payment_entry_minimum_partial_endpoint_or_runtime_resource_mutation";
    public bool RuntimePaymentSupported=>false;
    public bool ProjectedDistanceWithinTimingDomain=>ProjectedDistanceAu*WarpTravel.AstronomicalUnitMeters>=150000;
}
public static class WarpCapacitor
{
    public const string RuleVersion="sourced-linear-warp-capacitor-budget-v1";
    public static WarpCapacitorBudget Calculate(WarpCapacitorInput input){
        if(input is null||input.RuleVersion!=RuleVersion||!double.IsFinite(input.MassKilograms)||input.MassKilograms is <=0 or >1e15
            ||!double.IsFinite(input.NeedGJPerKgAu)||input.NeedGJPerKgAu is <0 or >1e9
            ||!double.IsFinite(input.RequestedDistanceAu)||input.RequestedDistanceAu is <=0 or >1000
            ||!double.IsFinite(input.AvailableGJ)||input.AvailableGJ is <0 or >1e9)
            throw new EngineException("WARP_CAPACITOR_INPUT","Explicit finite positive mass/distance and nonnegative coefficient/available capacitor within calculation limits required.");
        var perAu=input.MassKilograms*input.NeedGJPerKgAu;var required=perAu*input.RequestedDistanceAu;
        if(!double.IsFinite(required)||input.NeedGJPerKgAu>0&&(perAu==0||required==0))
            throw new EngineException("WARP_CAPACITOR_NUMERIC_RANGE","Positive cost must remain representable.");
        var full=input.AvailableGJ>=required;var spent=full?required:input.AvailableGJ;
        var fraction=full?1:input.AvailableGJ/required;var distance=full?input.RequestedDistanceAu:input.RequestedDistanceAu*fraction;
        if(input.AvailableGJ>0&&!full&&distance==0)throw new EngineException("WARP_CAPACITOR_NUMERIC_RANGE","Positive funded distance must remain representable.");
        return new(input with{},perAu,required,spent,input.AvailableGJ-spent,distance,fraction,
            full?"full_distance_budget":input.AvailableGJ==0?"no_energy_budget":"partial_distance_budget");
    }
}
