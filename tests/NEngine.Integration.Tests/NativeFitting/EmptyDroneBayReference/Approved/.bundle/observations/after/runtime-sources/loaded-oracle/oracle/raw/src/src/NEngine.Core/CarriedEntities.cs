namespace NEngine.Core;

public sealed record CarrierTransitSnapshot(string Policy,List<string> CarriedEntityIds,List<string> AbandonedEntityIds);

public static class CarriedEntities
{
    public const string Policy="carried_bays_deployed_abandonment_on_departure_experiment_v1";
    public static bool Carrier(ShipState ship)=>ship.DroneBay is not null||ship.FighterBay is not null;
    public static bool Carrier(ShipDefinition ship)=>ship.DroneBay is not null||ship.FighterBay is not null;
    public static void ValidateShape(WorldState world){
        if(world.SpatialTrips is null||world.SpatialTrips.Any(t=>t is null||t.Plan is null
            ||t.CarrierTransit is {} snapshot&&(snapshot.CarriedEntityIds is null||snapshot.AbandonedEntityIds is null)))
            throw new EngineException("CHECKPOINT_CARRIED_ENTITIES","Non-null trips and carrier identity lists are required.");
    }
    public static void ValidatePolicy(string? policy){
        if(policy is not null&&policy!=Policy)throw new EngineException("CARRIED_ENTITY_WARP_POLICY","The named carrier departure experiment is required.");
    }
    static string? OwnerId(ShipState ship)=>ship.Drone?.Settings.OwnerId??ship.Fighter?.Settings.OwnerId;
    public static bool Stowed(ShipState ship)=>ship.Drone?.Status=="in_bay"||ship.Fighter?.Status is "in_bay" or "servicing";
    public static CarrierTransitSnapshot Capture(WorldState world,ShipState carrier){
        if(world.CarriedEntityWarpPolicy!=Policy||!Carrier(carrier))throw new EngineException("CARRIED_ENTITY_WARP_POLICY","Explicit carrier departure policy required.");
        var units=world.Ships.Where(s=>OwnerId(s)==carrier.Id&&!s.Destroyed).OrderBy(s=>s.Id,StringComparer.Ordinal).ToArray();
        return new(Policy,units.Where(Stowed).Select(s=>s.Id).ToList(),
            units.Where(s=>s.Drone?.Status is "deployed" or "returning"||s.Fighter?.Status is "deployed" or "returning").Select(s=>s.Id).ToList());
    }
    public static SpatialTripState? InTransit(WorldState world,string entityId)=>world.SpatialTrips.SingleOrDefault(t=>t.Status=="inTransit"
        &&t.CarrierTransit?.CarriedEntityIds.Contains(entityId,StringComparer.Ordinal)==true);
    public static bool AbandonedByDeparture(WorldState world,ShipState entity,ShipState carrier,long changedAtUs,long? beforeSequence=null)=>
        world.CarriedEntityWarpPolicy==Policy&&OwnerId(entity)==carrier.Id&&world.SpatialTrips.Any(t=>t.Plan.ShipId==carrier.Id
            &&t.Plan.DepartAtUs==changedAtUs&&t.DepartureSequence is >0&&t.DepartureSequence<=world.EventSequence
            &&(beforeSequence is null||t.DepartureSequence<beforeSequence)
            &&t.Status is "inTransit" or "arrived" or "interrupted"&&t.CarrierTransit is{Policy:Policy} snapshot
            &&snapshot.AbandonedEntityIds.Contains(entity.Id,StringComparer.Ordinal));
    public static void Move(ShipState unit,ShipState carrier,long timeUs,bool inTransit){
        unit.SpatialPresence=inTransit?"inTransit":"local";unit.Position=carrier.Position;unit.CommandedVelocity=Vec3.Zero;
        MotionSystem.Stop(unit,timeUs);
    }
    public static void Validate(WorldState world,WorldState initial){
        void Need(bool ok){if(!ok)throw new EngineException("CHECKPOINT_CARRIED_ENTITIES","Carrier policy, actual departure membership or inherited presence differs.");}
        ValidateShape(world);
        ValidatePolicy(world.CarriedEntityWarpPolicy);Need(world.CarriedEntityWarpPolicy==initial.CarriedEntityWarpPolicy);
        Need(world.SpatialTrips is not null&&world.SpatialTrips.All(t=>t is not null&&t.Plan is not null));
        foreach(var trip in world.SpatialTrips!){
            var carrier=world.Ships.SingleOrDefault(s=>s.Id==trip.Plan.ShipId)
                ??throw new EngineException("CHECKPOINT_CARRIED_ENTITIES","Carrier trip requires a registered owner.");
            var expected=world.CarriedEntityWarpPolicy==Policy&&Carrier(carrier)&&trip.DepartureSequence is not null;
            Need(expected==(trip.CarrierTransit is not null));if(trip.CarrierTransit is not {} snapshot)continue;
            Need(snapshot.Policy==Policy);
            var carried=snapshot.CarriedEntityIds??throw new EngineException("CHECKPOINT_CARRIED_ENTITIES","A carried identity list is required.");
            var abandoned=snapshot.AbandonedEntityIds??throw new EngineException("CHECKPOINT_CARRIED_ENTITIES","An abandoned identity list is required.");
            var all=carried.Concat(abandoned).ToArray();
            Need(all.Distinct(StringComparer.Ordinal).Count()==all.Length&&all.All(id=>!string.IsNullOrWhiteSpace(id)&&world.Ships.Any(s=>s.Id==id&&OwnerId(s)==carrier.Id)));
            Need(carried.SequenceEqual(carried.Order(StringComparer.Ordinal))&&abandoned.SequenceEqual(abandoned.Order(StringComparer.Ordinal)));
            if(trip.Status=="inTransit")foreach(var id in carried){
                var unit=world.Ships.Single(s=>s.Id==id);
                Need(!unit.Destroyed&&Stowed(unit)&&unit.SpatialPresence=="inTransit"&&unit.Position==carrier.Position);
            }
        }
        foreach(var unit in world.Ships.Where(s=>OwnerId(s) is not null)){
            Need(!world.SpatialTrips.Any(t=>t.Plan.ShipId==unit.Id));
            Need(unit.SpatialPresence==(InTransit(world,unit.Id) is null?"local":"inTransit"));
        }
    }
}
