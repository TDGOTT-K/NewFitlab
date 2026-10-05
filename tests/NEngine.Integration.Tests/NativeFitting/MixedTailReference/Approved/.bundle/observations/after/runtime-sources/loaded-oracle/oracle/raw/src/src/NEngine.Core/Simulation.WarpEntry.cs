namespace NEngine.Core;

public sealed partial class Simulation
{
    private void EmitWarpRequest(CombatEventKind kind,WarpRequestState request){
        Emit(kind,request.ShipId,entity:request.Id,reason:request.Reason,cause:request.Intent.CommandId);
        Events[^1]=Events[^1] with{WarpRequest=Wire.Clone(request)};
    }
    private string? StartWarpRequest(ShipState ship,Intent intent){
        if(WarpEntry.Admission(World,ship,intent) is string error)return error;
        var sequence=World.EventSequence+1;
        var request=new WarpRequestState("warp-request:"+sequence,ship.Id,Wire.Clone(intent),World.TimeUs,sequence);
        if(World.SpatialTrips.Any(t=>t.Plan.Id==request.Id))return "WARP_REQUEST_ID_CONFLICT";
        // Preflight retained roots without claiming that present geometry satisfies entry.
        try{
            _=WarpEntry.Sample(World,request,sequence);
            var route=WarpEntry.Destination(World,request);
            var plan=new SpatialTrip(request.Id,ship.Id,World.TimeUs,null,route.ArrivalPosition){NativePayment=true,NativeTravelDistanceMeters=route.DistanceMeters};
            _=NativeWarpPayment.Sample(World,ship.Id,sequence);NativeWarpTravel.ValidatePreparation(World,plan,sequence);
        }catch(EngineException e){return e.Code;}
        World.WarpRequests.Add(request);EmitWarpRequest(CombatEventKind.WarpRequested,request);ClearNavigation(ship,"WARP_REQUEST");
        return null;
    }
    private void EndWarpRequest(WarpRequestState request,string reason,Intent? intent=null){
        request.ResolutionIntent=intent is null?null:Wire.Clone(intent);request.Status="cancelled";request.Reason=reason;request.EndedAtUs=World.TimeUs;request.EndSequence=World.EventSequence+1;
        EmitWarpRequest(CombatEventKind.WarpRequestCancelled,request);
        World.Ships.Single(s=>s.Id==request.ShipId).CommandedVelocity=Vec3.Zero;
    }
    private void CancelWarpForNavigation(ShipState ship,Intent intent){if(WarpEntry.Pending(World,ship.Id) is {} request)EndWarpRequest(request,"MANUAL_NAVIGATION",intent);}
    private void UpdateWarpGuidance(){
        foreach(var request in World.WarpRequests.Where(r=>r.Status=="preparing")){
            var ship=World.Ships.Single(s=>s.Id==request.ShipId);
            if(ship.Destroyed){EndWarpRequest(request,"SOURCE_DESTROYED");continue;}
            ship.CommandedVelocity=WarpEntry.Destination(World,request).Direction*ship.Capabilities!.MaxSpeed;
            var before=ship.Motion;MotionSystem.Reconcile(ship,World.TimeUs);
            if(before!=ship.Motion)Emit(CombatEventKind.MotionAnchored,ship.Id,reason:WarpEntry.RuleVersion,motion:ship.Motion);
        }
    }
    private void PrepareWarpEntries(bool interdictionChanged=false){
        if(World.WarpEntry is null||!interdictionChanged&&World.WarpEntryCheckedAtUs==World.TimeUs)return;
        World.WarpEntryCheckedAtUs=World.TimeUs;
        foreach(var request in World.WarpRequests.Where(r=>r.Status=="preparing").OrderBy(r=>r.Id,StringComparer.Ordinal)){
            var ship=World.Ships.Single(s=>s.Id==request.ShipId);
            if(ship.Destroyed){EndWarpRequest(request,"SOURCE_DESTROYED");continue;}
            if(WarpEntry.Destination(World,request).DistanceMeters<150000){
                request.Entry=WarpEntry.Sample(World,request,World.EventSequence+1);request.Status="failed";request.Reason="WARP_LOCAL_DISTANCE_TOO_SHORT";
                request.EndedAtUs=World.TimeUs;request.EndSequence=World.EventSequence+1;EmitWarpRequest(CombatEventKind.WarpRequestFailed,request);ship.CommandedVelocity=Vec3.Zero;continue;
            }
            if(World.TimeUs<=request.IssuedAtUs||!WarpEntry.KinematicReady(World.WarpEntry!,ship.Velocity,WarpEntry.Destination(World,request).Direction,ship.Capabilities!.MaxSpeed))continue;
            var sample=WarpEntry.Sample(World,request,World.EventSequence+1);
            if(NativeCloaking.ActionFailure(ship,World.TimeUs,CloakedAction.Warp) is not null)continue;
            if(sample.MicroJumpRestriction is not null||sample.TransportRestriction is not null||sample.ReceiverRestriction is not null||sample.WarpStatus.Value>0||sample.Interdiction!.Blocked||!WarpEntry.KinematicReady(World.WarpEntry!,sample.Velocity,WarpEntry.Destination(World,request).Direction,sample.MaximumSpeed))continue;
            request.Entry=sample;
            if(sample.Interception?.UnavailableReason is {} interceptionFailure){
                request.Status="failed";request.Reason=interceptionFailure;request.EndedAtUs=World.TimeUs;request.EndSequence=World.EventSequence+1;
                EmitWarpRequest(CombatEventKind.WarpRequestFailed,request);ship.CommandedVelocity=Vec3.Zero;continue;
            }
            var plan=WarpEntry.Plan(World,request);
            ResourceSystem.Materialize(ship,World.TimeUs);
            request.EntryPayment=WarpPayment.Describe(plan,ship.Capacitor,World.EventSequence+2,NativeWarpPayment.Sample(World,ship.Id,World.EventSequence+2));
            try{if(request.EntryPayment.Paid||plan.PartialRoute is null)_=NativeWarpTravel.Sample(World,plan,World.EventSequence+2,payment:request.EntryPayment);}
            catch(EngineException e)when(e.Code=="NATIVE_WARP_TRAVEL_HORIZON"){
                request.Status="failed";request.Reason=e.Code;request.EndedAtUs=World.TimeUs;request.EndSequence=World.EventSequence+1;
                EmitWarpRequest(CombatEventKind.WarpRequestFailed,request);ship.CommandedVelocity=Vec3.Zero;continue;
            }
            request.Status="submitted";request.EndedAtUs=World.TimeUs;request.EndSequence=World.EventSequence+1;
            EmitWarpRequest(CombatEventKind.WarpEntryReady,request);World.SpatialTrips.Add(new(plan));
        }
    }
}
