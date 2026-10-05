using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record WarpPaymentDefinition([property:JsonRequired] double MassKilograms,[property:JsonRequired] double NeedGJPerKgAu)
{
    public string RuleVersion { get; init; }=WarpPayment.RuleVersion;
}
public sealed record WarpPaymentRecord(string TripId,string ShipId,long TimeUs,long Sequence,WarpCapacitorBudget Budget,double AfterGJ,bool Paid)
{
    public NativeWarpPaymentSample? NativeSample { get; init; }
    public string RuleVersion { get; init; }=WarpPayment.RuleVersion;
}
public static class WarpPayment
{
    public const string RuleVersion="funded-distance-warp-payment-experiment-v3";
    public static bool Enabled(SpatialTrip plan)=>plan.Payment is not null||plan.NativePayment;
    public static void Validate(SpatialTrip plan){
        PartialWarp.Validate(plan);
        if(plan.NativePayment){if(plan.Payment is not null||plan.WarpTravel is null&&plan.NativeTravelDistanceMeters is null)throw new EngineException("WARP_PAYMENT_PLAN","Native payment requires timing and excludes frozen payment parameters.");return;}
        if(plan.Payment is not {} p)return;
        if(p.RuleVersion!=RuleVersion||plan.WarpTravel is null)throw new EngineException("WARP_PAYMENT_PLAN","Explicit frozen payment parameters and a timed travel input required.");
        _=WarpCapacitor.Calculate(new(p.MassKilograms,p.NeedGJPerKgAu,plan.WarpTravel.DistanceMeters/WarpTravel.AstronomicalUnitMeters,0));
    }
    public static WarpPaymentRecord Describe(SpatialTrip plan,double available,long sequence,NativeWarpPaymentSample? nativeSample=null){
        Validate(plan);if(plan.NativePayment!=(nativeSample is not null))throw new EngineException("WARP_PAYMENT_PLAN","Native sampling selection differs.");
        var p=plan.NativePayment?NativeWarpPayment.Parameters(nativeSample!):plan.Payment??throw new EngineException("WARP_PAYMENT_PLAN","Payment parameters required.");
        var b=WarpCapacitor.Calculate(new(p.MassKilograms,p.NeedGJPerKgAu,(plan.NativeTravelDistanceMeters??plan.WarpTravel!.DistanceMeters)/WarpTravel.AstronomicalUnitMeters,available));
        var paid=PartialWarp.CanPay(plan,b);
        return new(plan.Id,plan.ShipId,plan.DepartAtUs,sequence,b,paid?b.ProjectedRemainingGJ:available,paid){NativeSample=nativeSample};
    }
    public static void ValidateRecord(SpatialTripState trip){
        if(trip.Payment is not {} p){
            if(Enabled(trip.Plan)&&trip.Status is "inTransit" or "arrived" or "rejected" or "interrupted")throw new EngineException("CHECKPOINT_WARP_PAYMENT","Missing payment decision.");
            return;
        }
        if(!Enabled(trip.Plan)||p.Budget?.Input is null||trip.Status is "scheduled" or "cancelled"||p.Sequence<=0||trip.Plan.NativePayment!=(p.NativeSample is not null)
            ||Wire.Hash(p)!=Wire.Hash(Describe(trip.Plan,p.Budget.Input.AvailableGJ,p.Sequence,p.NativeSample))
            ||p.Paid!=(trip.Status is "inTransit" or "arrived" or "interrupted")
            ||p.Paid&&trip.DepartureSequence!=p.Sequence+1||!p.Paid&&trip.ResolutionSequence!=p.Sequence)
            throw new EngineException("CHECKPOINT_WARP_PAYMENT","Payment decision, budget or departure link differs.");
    }
}
