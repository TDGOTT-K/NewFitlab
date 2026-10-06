using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record WarpDestination(string Id,Vec3 Direction,double DistanceMeters,Vec3 ArrivalPosition);
public sealed record LocalWarpDestination(string Id,Vec3 Position,bool AllowPartialTravel);
public sealed record WarpEntryPolicy(double SpeedFraction,double MaximumAngleDegrees,List<WarpDestination> Destinations)
{
    public List<LocalWarpDestination> LocalDestinations { get; init; }=[];
    public string RuleVersion { get; init; }=WarpEntry.RuleVersion;
    public string? InterceptionPolicy {get;init;}
}
public sealed record WarpEntrySample(long TimeUs,long EffectSequence,MotionAnchor Motion,Vec3 Position,Vec3 Velocity,
    double MaximumSpeed,double DirectionCosine,DogmaTrace WarpStatus,string GraphHash)
{ public InterdictionEntrySample? Interdiction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CapitalMicroJumpWarpRestriction? MicroJumpRestriction {get;init;}
    public WarpInterceptionResult? Interception {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PulsedWarpRestriction? ReceiverRestriction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TransportWarpRestriction? TransportRestriction {get;init;}
}
public sealed record WarpPreparationView(string RequestId,double SpeedFraction,double DirectionCosine,double WarpStatus,string WaitingFor)
{ public InterdictionEntrySample? Interdiction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CapitalMicroJumpWarpRestriction? MicroJumpRestriction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PulsedWarpRestriction? ReceiverRestriction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TransportWarpRestriction? TransportRestriction {get;init;}
}
public sealed record WarpRequestState(string Id,string ShipId,Intent Intent,long IssuedAtUs,long StartSequence)
{
    public string Status { get; set; }="preparing";
    public string? Reason { get; set; }
    public long? EndedAtUs { get; set; }
    public long? EndSequence { get; set; }
    public Intent? ResolutionIntent { get; set; }
    public WarpEntrySample? Entry { get; set; }
    public WarpPaymentRecord? EntryPayment { get; set; }
}
public static class WarpEntry
{
    public const string RuleVersion="scripted-native-warp-entry-experiment-v4";
    public static void ValidatePolicy(WarpEntryPolicy? p){
        if(p is null)return;
        if(p.RuleVersion!=RuleVersion||!double.IsFinite(p.SpeedFraction)||p.SpeedFraction<=0||p.SpeedFraction>1
            ||!double.IsFinite(p.MaximumAngleDegrees)||p.MaximumAngleDegrees<=0||p.MaximumAngleDegrees>=90
            ||p.Destinations is null||p.LocalDestinations is null||p.Destinations.Count+p.LocalDestinations.Count is <1 or >128||p.Destinations.Any(d=>d is null)||p.LocalDestinations.Any(d=>d is null)
            ||p.Destinations.Select(d=>d.Id).Concat(p.LocalDestinations.Select(d=>d.Id)).Distinct().Count()!=p.Destinations.Count+p.LocalDestinations.Count)
            throw new EngineException("WARP_ENTRY_POLICY","Explicit bounded speed fraction, angle tolerance and unique route experiments required.");
        if(p.InterceptionPolicy is not null&&(p.InterceptionPolicy!=WarpInterception.Policy||p.Destinations.Count!=0||p.LocalDestinations.Any(d=>d.AllowPartialTravel)))
            throw new EngineException("WARP_INTERCEPTION_POLICY","Explicit local full-funding routes required; remote arena mapping and partial funding interception remain unsupported.");
        foreach(var d in p.Destinations){
            if(string.IsNullOrWhiteSpace(d.Id)||d.Id.Length>80||d.Direction is null||d.ArrivalPosition is null||!double.IsFinite(d.DistanceMeters)
                ||d.DistanceMeters<150000||d.DistanceMeters>1000*WarpTravel.AstronomicalUnitMeters)throw new EngineException("WARP_DESTINATION","Known bounded route required.");
            WorldFactory.CheckVector(d.Direction);WorldFactory.CheckVector(d.ArrivalPosition);
            if(Math.Abs(d.Direction.Length()-1)>1e-12)throw new EngineException("WARP_DIRECTION","Explicit unit direction required.");
        }
        foreach(var d in p.LocalDestinations){Fitting.FittingCompiler.CheckId(d.Id);if(d.Position is null)throw new EngineException("WARP_DESTINATION","Explicit local endpoint required.");WorldFactory.CheckVector(d.Position);}
    }
    public static WarpDestination Destination(WorldState w,WarpRequestState r,Vec3? position=null){
        if(w.WarpEntry!.Destinations.SingleOrDefault(d=>d.Id==r.Intent.DestinationId) is {} fixedRoute)return fixedRoute;
        var d=w.WarpEntry.LocalDestinations.Single(d=>d.Id==r.Intent.DestinationId);var delta=d.Position-(position??w.Ships.Single(s=>s.Id==r.ShipId).Position);var distance=delta.Length();
        return new(d.Id,distance==0?Vec3.Zero:delta*(1/distance),distance,d.Position);
    }
    public static WarpRequestState? Pending(WorldState w,string id)=>w.WarpRequests.SingleOrDefault(r=>r.ShipId==id&&r.Status=="preparing");
    public static string? Admission(WorldState w,ShipState ship,Intent intent){
        if(NativeCloaking.ActionFailure(ship,w.TimeUs,CloakedAction.Warp) is string failure)return failure;
        if(w.WarpEntry is null)return "WARP_ENTRY_DISABLED";
        if(!w.WarpEntry.Destinations.Any(d=>d.Id==intent.DestinationId)&&!w.WarpEntry.LocalDestinations.Any(d=>d.Id==intent.DestinationId))return "WARP_DESTINATION";
        if(w.WarpEntry.LocalDestinations.SingleOrDefault(d=>d.Id==intent.DestinationId) is {} local&&(local.Position-ship.Position).Length()<150000)return "WARP_LOCAL_DISTANCE_TOO_SHORT";
        if(!w.FittingGraphs.ContainsKey(ship.Id)||ship.Motion is null)return "WARP_NATIVE_MOTION_REQUIRED";
        if(ship.Drone is not null||ship.Fighter is not null||CarriedEntities.Carrier(ship)&&w.CarriedEntityWarpPolicy!=CarriedEntities.Policy)return "TRANSIT_CARRIER_UNSUPPORTED";
        if(Pending(w,ship.Id) is not null||w.SpatialTrips.Any(t=>t.Plan.ShipId==ship.Id&&t.Status is "scheduled" or "inTransit"))return "WARP_ALREADY_PENDING";
        if(w.WarpRequests.Count>=1024||w.SpatialTrips.Count>=1024)return "WARP_REQUEST_BUDGET";
        return null;
    }
    public static SpatialTrip Plan(WorldState w,WarpRequestState r){
        var route=Destination(w,r,r.Entry!.Position);
        if(r.Entry.Interception is {} interception){
            if(interception.UnavailableReason is {} reason)throw new EngineException(reason,"Interception endpoint cannot be executed in the current timing/coordinate domain.");
            route=route with{ArrivalPosition=interception.ArrivalPosition,DistanceMeters=interception.TravelDistanceMeters};
        }
        return new(r.Id,r.ShipId,r.Entry.TimeUs,null,route.ArrivalPosition){NativePayment=true,NativeTravelDistanceMeters=route.DistanceMeters,
            PartialRoute=w.WarpEntry!.LocalDestinations.Any(d=>d.Id==r.Intent.DestinationId&&d.AllowPartialTravel)?new(r.Entry.Position):null};
    }
    public static double Cosine(Vec3 velocity,Vec3 direction)=>velocity.Length()==0?0:Math.Clamp((velocity.X*direction.X+velocity.Y*direction.Y+velocity.Z*direction.Z)/velocity.Length(),-1,1);
    public static IReadOnlyList<WarpPreparationView> Observe(WorldState w,string team)=>w.WarpRequests.Where(r=>r.Status=="preparing"&&w.Ships.Single(s=>s.Id==r.ShipId).Team==team).Select(r=>{
        var s=Sample(w,r,w.EventSequence+1);var fraction=s.MaximumSpeed>0?s.Velocity.Length()/s.MaximumSpeed:0;
        var reason=NativeCloaking.ActionFailure(w.Ships.Single(ship=>ship.Id==r.ShipId),w.TimeUs,CloakedAction.Warp)??(Destination(w,r,s.Position).DistanceMeters<150000?"WARP_LOCAL_DISTANCE_TOO_SHORT":s.MicroJumpRestriction is not null?"CAPITAL_POSTJUMP_WARP_BLOCKED":s.TransportRestriction is not null?"TRANSPORT_RECEIVER_WARP_BLOCKED":s.ReceiverRestriction is not null?"PULSED_RECEIVER_WARP_BLOCKED":s.WarpStatus.Value>0?"NATIVE_WARP_STATUS":s.Interdiction!.Blocked?"INTERDICTION_FIELD":fraction<w.WarpEntry!.SpeedFraction?"SPEED_TOO_LOW":s.DirectionCosine<Math.Cos(w.WarpEntry.MaximumAngleDegrees*Math.PI/180)?"NOT_ALIGNED":"NEXT_ENTRY_BOUNDARY");
        return new WarpPreparationView(r.Id,fraction,s.DirectionCosine,s.WarpStatus.Value,reason){MicroJumpRestriction=s.MicroJumpRestriction,TransportRestriction=s.TransportRestriction,ReceiverRestriction=s.ReceiverRestriction,Interdiction=s.Interdiction};
    }).ToArray();
    public static bool KinematicReady(WarpEntryPolicy p,Vec3 velocity,Vec3 direction,double maximum)=>maximum>0&&velocity.Length()>=maximum*p.SpeedFraction
        &&Cosine(velocity,direction)>=Math.Cos(p.MaximumAngleDegrees*Math.PI/180);
    public static WarpEntrySample Sample(WorldState w,WarpRequestState r,long sequence,MotionAnchor? retained=null){
        var historical=w with{Ships=w.Ships.Select(s=>ChargeSwitching.Historical(w,s,sequence)).ToList()};historical=ScriptSwitching.Historical(historical,sequence);
        var ship=historical.Ships.Single(s=>s.Id==r.ShipId);var anchor=retained??ship.Motion!;var time=retained is null?w.TimeUs:r.Entry!.TimeUs;
        var effects=w.Effects.Where(e=>e.TargetId==ship.Id&&e.Channel is EffectChannel.Mass or EffectChannel.Propulsion or EffectChannel.MaxSpeed or EffectChannel.InertiaModifier or EffectChannel.WarpScrambleStatus or EffectChannel.WarpStabilization or EffectChannel.InterdictionNullification
            &&(e.Channel!=EffectChannel.InterdictionNullification||e.StartedAtUs<=time&&time<e.ExpiresAtUs)&&e.StartEventSequence<sequence&&(e.EndEventSequence is null||e.EndEventSequence>=sequence)).OrderBy(e=>e.Id,StringComparer.Ordinal).Select(e=>e with{Status="active"}).ToArray();
        if(effects.Any(e=>e.FalloffMeters is not null))throw new EngineException("WARP_ENTRY_GEOMETRY","Historical ranged motion needs an explicit geometry adapter.");
        var ranges=effects.ToDictionary(e=>e.Id,_=>(RangedEffectApplication?)null,StringComparer.Ordinal);
        var traces=NativeMotionGraph.Query(historical,ship,effects,ranges,[104])!;
        var response=EveMotion.ResponseTime(traces["ship/4"].Value,traces["ship/70"].Value);
        if(anchor.ResponseSeconds!=response)throw new EngineException("WARP_ENTRY_MOTION","Entry anchor response differs from native historical mass and inertia.");
        var motion=MotionSystem.Sample(anchor,response,time);
        var status=traces["ship/104"];
        if(status.Name!="warpScrambleStatus"||status.UnitId is not null||!double.IsFinite(status.Value)||status.Value!=Math.Truncate(status.Value))throw new EngineException("WARP_STATUS","Signed integer native warp status required.");
        return new(time,sequence-1,anchor,motion.Position,motion.Velocity,traces["ship/37"].Value,Cosine(motion.Velocity,Destination(w,r,motion.Position).Direction),status,w.FittingGraphs[ship.Id].Snapshot.GraphHash){MicroJumpRestriction=CapitalMicroJump.WarpRestriction(w,ship.Id,time,sequence),Interception=w.WarpEntry!.InterceptionPolicy is null?null:WarpInterception.Sample(w,Destination(w,r,motion.Position),motion.Position,time,sequence,NEngine.Core.Interdiction.Immune(traces["ship/1538"])),TransportRestriction=TransportDoomsdays.WarpRestriction(w,ship.Id,time,sequence),ReceiverRestriction=PulsedReceiverEffects.WarpRestriction(w,ship.Id,time,sequence),Interdiction=NEngine.Core.Interdiction.Sample(w,motion.Position,time,sequence,traces)};
    }
    public static void Validate(WorldState w,WorldState initial){
        void Need(bool ok){if(!ok)throw new EngineException("CHECKPOINT_WARP_ENTRY","Warp request, command, lifecycle or entry evidence differs.");}
        Need(w.WarpEntry is null?w.WarpEntryCheckedAtUs is null:w.WarpEntryCheckedAtUs==w.TimeUs);
        Need(Wire.Hash(w.WarpEntry)==Wire.Hash(initial.WarpEntry)&&w.WarpRequests is not null&&w.WarpRequests.Count<=1024);
        Need(w.WarpRequests!.Select(r=>r.Id).Distinct().Count()==w.WarpRequests!.Count);
        var sequences=new HashSet<long>();
        foreach(var r in w.WarpRequests!){
            var ship=w.Ships.SingleOrDefault(s=>s.Id==r.ShipId);
            Need(w.WarpEntry is not null&&ship is not null&&r.Intent is not null&&r.Intent.Kind=="RequestWarp"&&r.Intent.EntityId==r.ShipId
                &&(w.WarpEntry.Destinations.Any(d=>d.Id==r.Intent.DestinationId)||w.WarpEntry.LocalDestinations.Any(d=>d.Id==r.Intent.DestinationId))&&r.Id=="warp-request:"+r.StartSequence&&r.StartSequence>0&&r.StartSequence<=w.EventSequence&&sequences.Add(r.StartSequence)
                &&r.IssuedAtUs>=0&&r.IssuedAtUs<=w.TimeUs&&r.IssuedAtUs%Simulation.DecisionIntervalUs==0
                &&w.Commands.TryGetValue(CommandIdentity.Key(ship!.Team,r.Intent.CommandId),out var hash)&&hash==Wire.Hash(r.Intent));
            Need(r.Status is "preparing" or "cancelled" or "submitted" or "failed");
            if(r.Status!="cancelled")Need(r.ResolutionIntent is null);
            if(r.Status is "preparing" or "cancelled")Need(r.EntryPayment is null);
            if(r.Status=="preparing"){
                Need(!ship!.Destroyed&&ship.SpatialPresence=="local"&&ship.Navigation is null&&r.Entry is null&&r.EndSequence is null&&r.EndedAtUs is null&&r.Reason is null);
                Need(ship.CommandedVelocity==Destination(w,r).Direction*ship.Capabilities!.MaxSpeed);
            }else{
                Need(r.EndSequence>r.StartSequence&&r.EndSequence<=w.EventSequence&&sequences.Add(r.EndSequence!.Value)&&r.EndedAtUs>=r.IssuedAtUs&&r.EndedAtUs<=w.TimeUs);
                if(r.Status=="cancelled"){
                    Need(r.Entry is null&&r.Reason is "MANUAL_CANCEL" or "MANUAL_NAVIGATION" or "SOURCE_DESTROYED"&&(!(r.Reason=="SOURCE_DESTROYED")||ship!.Destroyed));
                    if(r.Reason=="SOURCE_DESTROYED")Need(r.ResolutionIntent is null);
                    else Need(r.ResolutionIntent is {} command&&command.EntityId==r.ShipId
                        &&(r.Reason=="MANUAL_CANCEL"?command.Kind=="CancelWarp":command.Kind is "SetVelocity" or "Navigate" or "StopNavigation")
                        &&w.Commands.TryGetValue(CommandIdentity.Key(ship!.Team,command.CommandId),out var endHash)&&endHash==Wire.Hash(command));
                }
                else{
                    Need(r.Entry is not null&&(r.Status=="submitted"?r.Reason is null:r.Reason is "NATIVE_WARP_TRAVEL_HORIZON" or "WARP_LOCAL_DISTANCE_TOO_SHORT" or "WARP_INTERCEPTION_BELOW_TIMING_DOMAIN" or "WARP_INTERCEPTION_OUT_OF_BOUNDS")&&r.Entry!.TimeUs==r.EndedAtUs&&r.Entry.EffectSequence==r.EndSequence-1);
                    var e=r.Entry!;var command=Destination(w,r,e.Motion.Position).Direction*e.MaximumSpeed;var commandedSpeed=command.Length();
                    var expectedDesired=commandedSpeed>e.MaximumSpeed&&commandedSpeed>0?command*(e.MaximumSpeed/commandedSpeed):command;
                    Need(e.Motion.TimeUs>=0&&e.Motion.TimeUs<=e.TimeUs&&e.Motion.DesiredVelocity==expectedDesired);
                    Need(Wire.Hash(e)==Wire.Hash(Sample(w,r,r.EndSequence!.Value,e.Motion)));
                    var trip=w.SpatialTrips.SingleOrDefault(t=>t.Plan.Id==r.Id);
                    if(r.Reason=="WARP_LOCAL_DISTANCE_TOO_SHORT"){Need(trip is null&&r.EntryPayment is null&&Destination(w,r,e.Position).DistanceMeters<150000);continue;}
                    Need(e.MicroJumpRestriction is null&&e.TransportRestriction is null&&e.ReceiverRestriction is null&&e.WarpStatus.Value<=0&&e.Interdiction is {Blocked:false}&&KinematicReady(w.WarpEntry!,e.Velocity,Destination(w,r,e.Position).Direction,e.MaximumSpeed));
                    if(e.Interception?.UnavailableReason is {} interceptionFailure){Need(r.Status=="failed"&&r.Reason==interceptionFailure&&trip is null&&r.EntryPayment is null);continue;}
                    var plan=Plan(w,r);var preview=r.EntryPayment;
                    Need(preview?.Budget?.Input is not null&&preview.Sequence==r.EndSequence+1&&Wire.Hash(preview)==Wire.Hash(WarpPayment.Describe(plan,preview.Budget.Input.AvailableGJ,preview.Sequence,NativeWarpPayment.Sample(w,r.ShipId,preview.Sequence))));
                    if(r.Status=="submitted")Need(trip is not null&&Wire.Hash(trip.Plan)==Wire.Hash(plan)&&trip.Payment?.Sequence>r.EndSequence
                        &&Wire.Hash(trip.Payment)==Wire.Hash(preview! with{Sequence=trip.Payment.Sequence,NativeSample=preview!.NativeSample! with{EffectSequence=trip.Payment.Sequence-1}}));
                    else{
                        Need(trip is null);var rejected=false;
                        try{_=NativeWarpTravel.Sample(w,plan,r.EndSequence!.Value+1,payment:preview);}catch(EngineException ex)when(ex.Code=="NATIVE_WARP_TRAVEL_HORIZON"){rejected=true;}
                        Need(rejected);
                    }
                }
            }
        }
        foreach(var group in w.WarpRequests.GroupBy(r=>r.ShipId)){
            Need(group.Count(r=>r.Status=="preparing")<=1);WarpRequestState? previous=null;
            foreach(var r in group.OrderBy(r=>r.StartSequence)){
                if(previous is not null){Need(previous.EndSequence<r.StartSequence);
                    if(previous.Status=="submitted"){var t=w.SpatialTrips.Single(t=>t.Plan.Id==previous.Id);Need(t.Status is "arrived" or "rejected"&&t.ResolutionSequence<r.StartSequence);}}
                previous=r;
            }
        }
    }
}
