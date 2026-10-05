namespace NEngine.Core;

/// <summary>A straight segment in one bounded local coordinate frame; never an AU-to-arena projection.</summary>
public sealed record PartialWarpRoute(Vec3 DeparturePosition)
{
    public string RuleVersion { get; init; }=PartialWarp.RuleVersion;
}
public sealed record PartialWarpEndpoint(double RequestedDistanceMeters,double FundedDistanceMeters,double Fraction,Vec3 Position)
{
    public string RuleVersion=>PartialWarp.RuleVersion;
}
public static class PartialWarp
{
    public const string RuleVersion="local-straight-partial-warp-experiment-v1";
    public static void Validate(SpatialTrip plan){
        if(plan.PartialRoute is not {} route)return;
        if(route.RuleVersion!=RuleVersion||route.DeparturePosition is null||!plan.NativePayment||plan.NativeTravelDistanceMeters is not double distance||plan.WarpTravel is not null)
            throw new EngineException("PARTIAL_WARP_ROUTE","Partial travel requires native timing/payment and an explicit local departure position.");
        WorldFactory.CheckVector(route.DeparturePosition);WorldFactory.CheckVector(plan.ArrivalPosition);
        if((plan.ArrivalPosition-route.DeparturePosition).Length()!=distance)
            throw new EngineException("PARTIAL_WARP_ROUTE","Native distance must equal the actual local endpoint separation; remote arena mapping cannot be interpolated.");
    }
    public static bool CanPay(SpatialTrip plan,WarpCapacitorBudget budget)=>budget.BudgetStatus=="full_distance_budget"
        ||plan.PartialRoute is not null&&budget.BudgetStatus=="partial_distance_budget"&&budget.ProjectedDistanceWithinTimingDomain;
    public static string Rejection(SpatialTrip plan,WarpPaymentRecord payment)=>payment.Budget.BudgetStatus=="no_energy_budget"?"NO_WARP_ENERGY":
        plan.PartialRoute is null?"PARTIAL_DESTINATION_UNSUPPORTED":"FUNDED_WARP_BELOW_TIMING_DOMAIN";
    public static PartialWarpEndpoint? Endpoint(SpatialTrip plan,WarpPaymentRecord payment){
        if(plan.PartialRoute is not {} route||!payment.Paid)return null;
        Validate(plan);var b=payment.Budget;
        var distance=b.BudgetStatus=="full_distance_budget"?plan.NativeTravelDistanceMeters!.Value:b.ProjectedDistanceAu*WarpTravel.AstronomicalUnitMeters;
        // Preserve the exact authored endpoint on full funding; do not introduce interpolation rounding.
        var position=b.BudgetStatus=="full_distance_budget"?plan.ArrivalPosition:route.DeparturePosition+(plan.ArrivalPosition-route.DeparturePosition)*b.DistanceFraction;
        WorldFactory.CheckVector(position);
        return new(plan.NativeTravelDistanceMeters!.Value,distance,b.DistanceFraction,position);
    }
}
