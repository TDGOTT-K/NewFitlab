namespace NEngine.Core;

/// <summary>Authored experiment intervals outside this arena; not a warp command or travel formula.</summary>
public sealed record SpatialTrip(string Id,string ShipId,long DepartAtUs,long? ArriveAtUs,Vec3 ArrivalPosition)
{
    public WarpTravelInput? WarpTravel { get; init; }
    public WarpPaymentDefinition? Payment { get; init; }
    public double? NativeTravelDistanceMeters { get; init; }
    public bool NativePayment { get; init; }
    public PartialWarpRoute? PartialRoute { get; init; }
    public string RuleVersion { get; init; }=SpatialTransit.RuleVersion;
}
public sealed record SpatialTripState(SpatialTrip Plan)
{
    public NativeWarpTravelSample? Travel { get; set; }
    public long? ArrivalUs => Travel?.ArriveAtUs ?? Plan.ArriveAtUs;
    public WarpTravelInput? TravelInput => Travel?.Parameters ?? Plan.WarpTravel;
    public WarpPaymentRecord? Payment { get; set; }
    public PartialWarpEndpoint? Endpoint { get; set; }
    public Vec3 ArrivalPosition=>Endpoint?.Position??Plan.ArrivalPosition;
    public string Status { get; set; }="scheduled";
    public Vec3? DeparturePosition { get; set; }
    public long? DepartureSequence { get; set; }
    public long? ResolutionSequence { get; set; }
    public long? InterruptedAtUs { get; set; }
    public CarrierTransitSnapshot? CarrierTransit { get; set; }
}
public static class SpatialTransit
{
    public const string RuleVersion="authored-arena-transit-experiment-v8";
    public static void ValidatePlans(Scenario scenario){
        var plans=scenario.SpatialTrips;
        if(plans is null||plans.Count>1024||plans.Any(p=>p is null)||plans.Select(p=>p.Id).Distinct().Count()!=plans.Count)
            throw new EngineException("TRANSIT_PLAN","Unique bounded trip plans required.");
        foreach(var p in plans){
            var s=scenario.Ships.SingleOrDefault(s=>s.Id==p.ShipId);
            if(s?.FittingGraph?.Cloaking is not null)throw new EngineException("CLOAK_AUTHORED_TRANSIT","Cloaked ships require command-driven warp; authored arena teleports do not enforce module restrictions.");
            if(string.IsNullOrWhiteSpace(p.Id)||p.Id.Length>80||p.RuleVersion!=RuleVersion||s is null||p.DepartAtUs<0
                ||p.DepartAtUs>3600_000_000L||scenario.TimeLimitUs is long departureLimit&&p.DepartAtUs>=departureLimit
                ||p.NativeTravelDistanceMeters is null&&p.ArriveAtUs is null||p.ArriveAtUs<=p.DepartAtUs||p.ArriveAtUs>3600_000_000L||scenario.TimeLimitUs is long limit&&p.ArriveAtUs>limit||p.ArrivalPosition is null)
                throw new EngineException("TRANSIT_PLAN","Known ship, local destination and ordered integer-microsecond times within the scenario horizon required.");
            WorldFactory.CheckVector(p.ArrivalPosition);
            NativeWarpTravel.ValidatePlan(p);
            WarpPayment.Validate(p);
            PartialWarp.Validate(p);
            if(p.NativePayment&&s.FittingGraph is null)throw new EngineException("NATIVE_WARP_PAYMENT_BINDING","Native payment requires a fitted source graph.");
            if(p.WarpTravel is {} timing&&p.ArriveAtUs-p.DepartAtUs!=NEngine.Core.WarpTravel.Calculate(timing).DurationUs)
                throw new EngineException("TRANSIT_WARP_TIME","Arrival must equal departure plus the declared community warp duration; no implicit timing replacement.");
            if(s.Drone is not null||s.Fighter is not null||CarriedEntities.Carrier(s)&&scenario.CarriedEntityWarpPolicy!=CarriedEntities.Policy)
                throw new EngineException("TRANSIT_CARRIER_UNSUPPORTED","Carrier bay inheritance and deployed-unit abandonment require their own transit adapter.");
        }
        foreach(var group in plans.GroupBy(p=>p.ShipId)){
            var ordered=group.OrderBy(p=>p.DepartAtUs).ToArray();
            for(var i=1;i<ordered.Length;i++)if(ordered[i-1].NativeTravelDistanceMeters is not null||ordered[i].DepartAtUs<=ordered[i-1].ArriveAtUs)
                throw new EngineException("TRANSIT_OVERLAP","A new departure must be strictly after the previous arrival; dynamically timed trips must be last for their ship.");
        }
    }
    public static long Next(WorldState world,long proposed){
        foreach(var t in world.SpatialTrips){var due=t.Status=="scheduled"?t.Plan.DepartAtUs:t.Status=="inTransit"?t.ArrivalUs!.Value:long.MaxValue;
            if(due>world.TimeUs)proposed=Math.Min(proposed,due);}
        return proposed;
    }
    public static bool DepartedAt(WorldState world,string shipId,long? time,long? sequence)=>time is long at&&sequence is long seq&&world.SpatialTrips.Any(t=>t.Plan.ShipId==shipId
        &&t.DepartureSequence is long start&&start<seq&&t.Plan.DepartAtUs==at&&t.Status is "inTransit" or "arrived" or "interrupted"
        &&(t.ResolutionSequence is null||t.ResolutionSequence>seq)&&at<=t.ArrivalUs);
    public static void Validate(WorldState world,WorldState initial){
        void Need(bool b){if(!b)throw new EngineException("CHECKPOINT_TRANSIT","Trip schedule, presence or lifecycle differs.");}
        CarriedEntities.Validate(world,initial);
        var expected=initial.SpatialTrips.Concat(world.WarpRequests.Where(r=>r.Status=="submitted"&&r.Entry is not null).OrderBy(r=>r.EndSequence).Select(r=>new SpatialTripState(WarpEntry.Plan(world,r)))).ToArray();
        Need(world.SpatialTrips is not null&&world.SpatialTrips.Count==expected.Length);
        var sequences=new HashSet<long>();
        for(var i=0;i<world.SpatialTrips!.Count;i++){
            var t=world.SpatialTrips[i];Need(t is not null&&Wire.Hash(t.Plan)==Wire.Hash(expected[i].Plan));
            var p=t!.Plan;var ship=world.Ships.Single(s=>s.Id==p.ShipId);
            NativeWarpTravel.ValidateRecord(t,world);
            WarpPayment.ValidateRecord(t);
            Need(Wire.Hash(t.Endpoint)==Wire.Hash(t.Payment is {} paid?PartialWarp.Endpoint(p,paid):null));
            if(p.PartialRoute is {} route&&t.DeparturePosition is not null)Need(t.DeparturePosition==route.DeparturePosition);
            if(t.Payment is {} payment)Need(payment.Sequence<=world.EventSequence&&(t.Status=="rejected"||sequences.Add(payment.Sequence)));
            Need(t.Status is "scheduled" or "inTransit" or "arrived" or "cancelled" or "rejected" or "interrupted");
            if(t.Status!="interrupted")Need(t.InterruptedAtUs is null);
            if(t.Status=="scheduled")Need(p.DepartAtUs>world.TimeUs&&t.DeparturePosition is null&&t.DepartureSequence is null&&t.ResolutionSequence is null);
            else if(t.Status=="cancelled")Need((ship.Destroyed||world.DoomsdayShots.Any(s=>s.SourceId==ship.Id&&s.StartedAtUs<=p.DepartAtUs&&p.DepartAtUs<s.RestrictedUntilUs&&s.ActivationSequence<t.ResolutionSequence)||world.BeamDoomsdayShots.Any(s=>s.SourceId==ship.Id&&s.Plan.StartedAtUs<=p.DepartAtUs&&p.DepartAtUs<s.RestrictedUntilUs&&s.ActivationSequence<t.ResolutionSequence)||world.TransportDoomsdayShots.Any(s=>s.SourceId==ship.Id&&s.Plan.StartedAtUs<=p.DepartAtUs&&p.DepartAtUs<s.RestrictedUntilUs&&s.ActivationSequence<t.ResolutionSequence)||CapitalMicroJump.WarpRestriction(world,ship.Id,p.DepartAtUs,t.ResolutionSequence??0) is not null||TransportDoomsdays.WarpRestriction(world,ship.Id,p.DepartAtUs,t.ResolutionSequence??0) is not null)&&t.Payment is null&&p.DepartAtUs<=world.TimeUs&&t.DeparturePosition is null&&t.DepartureSequence is null&&t.ResolutionSequence is >0);
            else if(t.Status=="rejected")Need(p.DepartAtUs<=world.TimeUs&&t.DeparturePosition is null&&t.DepartureSequence is null&&t.Payment is {Paid:false}&&t.ResolutionSequence is >0);
            else{
                Need(t.DepartureSequence is >0&&t.DepartureSequence<=world.EventSequence&&sequences.Add(t.DepartureSequence.Value)&&p.DepartAtUs<=world.TimeUs&&t.DeparturePosition is not null);
                Need(CapitalMicroJump.WarpRestriction(world,ship.Id,p.DepartAtUs,t.DepartureSequence!.Value) is null);
                WorldFactory.CheckVector(t.DeparturePosition!);
                if(t.Status=="inTransit")Need(t.ArrivalUs>world.TimeUs&&t.ResolutionSequence is null&&!ship.Destroyed&&ship.Position==t.DeparturePosition);
                else if(t.Status=="interrupted")Need(ship.Destroyed&&t.InterruptedAtUs>=p.DepartAtUs&&t.InterruptedAtUs<t.ArrivalUs&&t.InterruptedAtUs<=world.TimeUs&&t.ResolutionSequence>t.DepartureSequence
                    &&world.ShipDestructions.Any(d=>d.ShipId==ship.Id&&d.TimeUs==t.InterruptedAtUs&&d.Sequence<t.ResolutionSequence));
                else Need(t.ArrivalUs<=world.TimeUs&&t.ResolutionSequence>t.DepartureSequence);
            }
            if(t.ResolutionSequence is long end)Need(end>0&&end<=world.EventSequence&&sequences.Add(end));
        }
        foreach(var group in world.SpatialTrips.GroupBy(t=>t.Plan.ShipId)){
            long prior=0;
            foreach(var t in group.OrderBy(t=>t.Plan.DepartAtUs)){
                if(t.DepartureSequence is long start){Need(start>prior);prior=start;}
                if(t.ResolutionSequence is long end){Need(end>prior);prior=end;}
            }
        }
        foreach(var ship in world.Ships){
            var trip=world.SpatialTrips.SingleOrDefault(t=>t.Plan.ShipId==ship.Id&&t.Status=="inTransit")??CarriedEntities.InTransit(world,ship.Id);
            Need(ship.SpatialPresence==(trip is null?"local":"inTransit"));
            if(trip is not null)Need(ship.Velocity==Vec3.Zero&&ship.CommandedVelocity==Vec3.Zero&&ship.Navigation is null&&ship.Locks.Count==0&&ship.CompletedLocks.Count==0
                &&ship.Abilities.All(a=>!a.Active&&a.Retry is null&&a.Reload.DueAtUs is null&&a.ChargeChangeId is null));
        }
        foreach(var m in world.Missiles.Where(m=>m.TargetKind=="ship"&&m.Status=="inFlight"))Need(!world.SpatialTrips.Any(t=>t.Plan.ShipId==m.TargetId&&t.DepartureSequence is long seq
            &&long.TryParse(m.ActivationId,out var launch)&&seq>launch));
    }
}
