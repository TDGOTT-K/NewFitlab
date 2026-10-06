namespace NEngine.Core;

public sealed record ScriptWarpDestination(string Id,string Kind,Vec3 PositionMeters,Vec3? DirectionUnitVector,
    ScriptNumber NominalDistanceMeters,bool AllowsPartialTravel);
public sealed record ScriptWarpPreparation(string LifecycleId,string EntityId,string DestinationId,ScriptNumber SpeedFraction,
    ScriptNumber DirectionCosine,string WaitingFor);
public sealed record ScriptWarpInterception(string Outcome,Vec3 RequestedPositionMeters,Vec3 ArrivalPositionMeters,double RequestedDistanceMeters,double TravelDistanceMeters);
public sealed record ScriptWarpTransit(string LifecycleId,string EntityId,long DepartedAtUs,long ArriveAtUs,string Phase,
    double RemainingSeconds,bool PartialDestination)
{ public ScriptWarpInterception? Interception {get;init;}
    public IReadOnlyList<string> CarriedEntityIds {get;init;}=[];
    public IReadOnlyList<string> AbandonedEntityIds {get;init;}=[];
}
public sealed record ScriptWarpView(ScriptSupport Support,string ReasonCode,IReadOnlyList<ScriptWarpDestination> Destinations,
    IReadOnlyList<ScriptWarpPreparation> Preparing,IReadOnlyList<ScriptWarpTransit> InTransit)
{ public ScriptSupport InterceptionSupport {get;init;}=ScriptSupport.unsupported; public string? InterceptionPolicy {get;init;}
    public ScriptSupport CarriedEntitySupport {get;init;}=ScriptSupport.unsupported;
    public string? CarriedEntityPolicy {get;init;}
}

/// <summary>Projection only. Retained request/trip and accepted receipts remain the simulation authority.</summary>
public static class ScriptWarp
{
    public static ScriptWarpInterception? Interception(WarpInterceptionResult? i)=>i is null?null:new(i.Outcome,i.RequestedPosition with{},i.ArrivalPosition with{},i.RequestedDistanceMeters,i.TravelDistanceMeters);
    public static ScriptWarpView Observe(Observation o)=>new(
        o.WarpDestinations.Count+o.LocalWarpDestinations.Count>0?ScriptSupport.supported:ScriptSupport.unsupported,
        o.WarpDestinations.Count+o.LocalWarpDestinations.Count>0?"EXPLICIT_WARP_ENTRY_EXPERIMENT":"WARP_ENTRY_DISABLED",
        o.WarpDestinations.Select(d=>new ScriptWarpDestination(d.Id,"fixed_route_experiment",d.ArrivalPosition with{},d.Direction with{},ScriptNumber.Known(d.DistanceMeters),false))
            .Concat(o.LocalWarpDestinations.Select(d=>new ScriptWarpDestination(d.Id,"local_endpoint_experiment",d.Position with{},null,new(ScriptValueState.unknown,null,"DISTANCE_DEPENDS_ON_DEPARTURE_POSITION"),d.AllowPartialTravel))).ToArray(),
        o.WarpPreparation.Select(p=>new ScriptWarpPreparation(p.RequestId,o.WarpRequests.Single(r=>r.Id==p.RequestId).ShipId,
            o.WarpRequests.Single(r=>r.Id==p.RequestId).Intent.DestinationId!,ScriptNumber.Known(p.SpeedFraction),ScriptNumber.Known(p.DirectionCosine),p.WaitingFor)).ToArray(),
        o.WarpTransits.Where(t=>o.WarpRequests.Any(r=>r.Id==t.TripId)).Select(t=>new ScriptWarpTransit(t.TripId,t.ShipId,t.DepartedAtUs,t.ArriveAtUs,t.Sample.Phase,t.Sample.RemainingSeconds,t.Endpoint is {Fraction:<1}){
            Interception=Interception(o.WarpRequests.Single(r=>r.Id==t.TripId).Entry?.Interception),
            CarriedEntityIds=o.WarpCarrierTransits.TryGetValue(t.TripId,out var carried)?carried.CarriedEntityIds.ToArray():[],
            AbandonedEntityIds=o.WarpCarrierTransits.TryGetValue(t.TripId,out var abandoned)?abandoned.AbandonedEntityIds.ToArray():[]}).ToArray()){
            InterceptionSupport=o.WarpInterceptionPolicy is null?ScriptSupport.unsupported:ScriptSupport.supported,InterceptionPolicy=o.WarpInterceptionPolicy,
            CarriedEntitySupport=o.CarriedEntityWarpPolicy==CarriedEntities.Policy?ScriptSupport.supported:ScriptSupport.unsupported,CarriedEntityPolicy=o.CarriedEntityWarpPolicy};

    static ScriptFeedbackRecord Receipt(WorldState w,string team,Intent intent,long time,long eventSequence){
        if(!w.ScriptCommandOutcomes.TryGetValue(CommandIdentity.Key(team,intent.CommandId),out var outcome)
            ||outcome.Receipt.Status!=ScriptFeedbackStatus.accepted||outcome.Receipt.TimeUs!=time||outcome.Receipt.EventSequence<=eventSequence
            ||outcome.Receipt.Submission is not {} s||s.CommandId!=intent.CommandId||s.Kind!=intent.Kind||s.EntityId!=intent.EntityId)
            throw new EngineException("CHECKPOINT_WARP_LIFECYCLE","Warp lifecycle requires the original accepted command receipt.");
        return outcome.Receipt;
    }
    public static IEnumerable<ScriptLifecycleRecord> Records(WorldState w,WarpRequestState r){
        var team=w.Ships.Single(s=>s.Id==r.ShipId).Team;
        var receipt=Receipt(w,team,r.Intent,r.IssuedAtUs,r.StartSequence);
        var origin=new ScriptLifecycleOrigin("command",r.IssuedAtUs,r.StartSequence,receipt.Submission!.Id,r.Intent.CommandId);
        ScriptLifecycleRecord Record(long seq,long time,ScriptLifecyclePhase phase,string? reason=null,string? metric=null,string? unit=null,double? amount=null,ScriptLifecycleTrigger? trigger=null)=>
            new(0,time,seq,r.Id,"warp",phase,r.ShipId,null,null,origin,trigger,reason,metric,unit,
                amount is double value?ScriptNumber.Known(value):new(ScriptValueState.notApplicable,null,"NO_NUMERIC_OUTCOME")){DestinationId=r.Intent.DestinationId,WarpInterception=phase is ScriptLifecyclePhase.departed or ScriptLifecyclePhase.completed?Interception(r.Entry?.Interception):null};
        yield return Record(r.StartSequence,r.IssuedAtUs,ScriptLifecyclePhase.started);
        if(r.EndSequence is not long end)yield break;
        ScriptLifecycleTrigger? trigger=null;
        if(r.ResolutionIntent is {} command){var resolution=Receipt(w,team,command,r.EndedAtUs!.Value,end);trigger=new(resolution.Submission!.Id,command.CommandId);}
        if(r.Status is "cancelled" or "failed"){
            yield return Record(end,r.EndedAtUs!.Value,r.Status=="failed"?ScriptLifecyclePhase.failed:ScriptLifecyclePhase.ended,r.Reason,trigger:trigger);yield break;
        }
        yield return Record(end,r.EndedAtUs!.Value,ScriptLifecyclePhase.prepared);
        var trip=w.SpatialTrips.Single(t=>t.Plan.Id==r.Id);
        if(trip.Payment is {} payment){
            yield return payment.Paid?Record(payment.Sequence,payment.TimeUs,ScriptLifecyclePhase.paid,metric:"spentCapacitor",unit:"GJ",amount:payment.Budget.ProjectedSpentGJ)
                :Record(payment.Sequence,payment.TimeUs,ScriptLifecyclePhase.failed,PartialWarp.Rejection(trip.Plan,payment));
        }
        if(trip.DepartureSequence is long departed)yield return Record(departed,trip.Plan.DepartAtUs,ScriptLifecyclePhase.departed);
        if(trip.Status=="arrived")yield return Record(trip.ResolutionSequence!.Value,trip.ArrivalUs!.Value,ScriptLifecyclePhase.completed,
            trip.Endpoint is {Fraction:<1}?"PARTIAL_DESTINATION_REACHED":r.Entry?.Interception?.Outcome is "caught" or "dragged"?"INTERCEPTED_DESTINATION_REACHED":"DESTINATION_REACHED","traveledRouteDistance","m",trip.TravelInput!.DistanceMeters);
        if(trip.Status=="cancelled")yield return Record(trip.ResolutionSequence!.Value,trip.Plan.DepartAtUs,ScriptLifecyclePhase.ended,"SOURCE_DESTROYED");
        if(trip.Status=="interrupted")yield return Record(trip.ResolutionSequence!.Value,trip.InterruptedAtUs!.Value,ScriptLifecyclePhase.ended,"SOURCE_DESTROYED_IN_TRANSIT");
    }
    public static ScriptLifecycleRecord? Event(WorldState w,CombatEvent e){
        if(e.Kind is not("WarpRequested" or "WarpRequestCancelled" or "WarpRequestFailed" or "WarpEntryReady" or "WarpPaid" or "WarpPaymentRejected" or "SpatialDeparture" or "SpatialArrival" or "SpatialTripCancelled" or "SpatialTripInterrupted"))return null;
        var r=w.WarpRequests.SingleOrDefault(r=>r.Id==e.EntityId);
        // Authored arena trips are not script-driven warp lifecycles.
        return r is null?null:Records(w,r).Single(record=>record.EventSequence==e.Sequence);
    }
}
