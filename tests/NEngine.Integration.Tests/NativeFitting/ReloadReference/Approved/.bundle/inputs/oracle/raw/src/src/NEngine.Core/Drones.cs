namespace NEngine.Core;

public sealed record DroneBaySettings(double CapacityCubicMeters,double BandwidthMegabits,int MaximumActive,
    double ControlRangeMeters,double DockRangeMeters,double DockRelativeSpeedMetersPerSecond)
{
    public List<StoredDroneDefinition> UnavailableInventory { get; init; } = [];
}
public sealed record StoredDroneDefinition(string Id,string InstanceId,int TypeId,double VolumeCubicMeters,double BandwidthMegabits)
{
    public string DeploymentUnavailableReason=>"UTILITY_DRONE_NATIVE_BATTLE_UNSUPPORTED";
    public string Scope=>"reserved_bay_inventory_not_a_space_entity_destroyed_with_carrier";
}
public sealed record DroneSettings(string OwnerId,double VolumeCubicMeters,double BandwidthMegabits);
public sealed record DroneState(DroneSettings Settings,string Status="in_bay",long ChangedAtUs=0,string LastReason="INITIAL");
public sealed record DroneTransition(string DroneId,string OwnerId,string Previous,string Current,string Reason);

public static class DroneSystem
{
    public static DroneBaySettings? EffectiveBay(WorldState world,ShipState owner)=>NativeDroneRuntime.CarrierBay(world,owner)?.Bay??owner.DroneBay;
    public const string RuleVersion="reserved-bay-drone-lifecycle-v1";
    public static bool InSpace(ShipState s)=>s.SpatialPresence=="local"&&!s.Destroyed&&NativeObservatories.Present(s)&&(s.Drone is null||s.Drone.Status is "deployed" or "returning" or "abandoned")&&FighterSystem.InSpace(s);
    public static bool HiddenInBay(ShipState s)=>s.Drone?.Status=="in_bay"||s.Drone is{Status:"destroyed",LastReason:"CARRIER_LOST_IN_BAY"}||FighterSystem.HiddenInBay(s);
    public static void ValidateDefinitions(WorldState world)
    {
        bool Positive(double x)=>double.IsFinite(x)&&x>0&&x<=1e9;
        var storedIds=world.Ships.SelectMany(s=>s.DroneBay?.UnavailableInventory??[]).Where(d=>d is not null).Select(d=>d.Id).ToArray();
        if(storedIds.Distinct(StringComparer.Ordinal).Count()!=storedIds.Length)throw new EngineException("DRONE_BAY_INVENTORY","Unavailable inventory IDs must be globally unique.");
        foreach(var owner in world.Ships){
            if(owner.DroneBay is null&&world.FittingGraphs.TryGetValue(owner.Id,out var sourceWithoutBay)&&sourceWithoutBay.Snapshot.Graph.Items.Any(i=>i.CategoryId==18&&i.GroupId!=100))
                throw new EngineException("DRONE_BAY_INVENTORY","Unavailable sourced inventory cannot lose its carrier bay.");
            if(owner.DroneBay is {} bay){
                if(owner.Drone is not null||!Positive(bay.CapacityCubicMeters)||!Positive(bay.BandwidthMegabits)||bay.MaximumActive is <1 or >31
                    ||!Positive(bay.ControlRangeMeters)||!Positive(bay.DockRangeMeters)||!Positive(bay.DockRelativeSpeedMetersPerSecond))
                    throw new EngineException("DRONE_BAY","Explicit bounded bay, bandwidth and control/docking parameters required.");
                var assigned=world.Ships.Where(s=>s.Drone?.Settings.OwnerId==owner.Id);
                if(bay.UnavailableInventory is null||bay.UnavailableInventory.Any(d=>d is null)||bay.UnavailableInventory.Select(d=>d.Id).Distinct(StringComparer.Ordinal).Count()!=bay.UnavailableInventory.Count
                    ||bay.UnavailableInventory.Any(d=>d.Id!=owner.Id+".drone."+d.InstanceId||d.TypeId<=0||!Positive(d.VolumeCubicMeters)||!Positive(d.BandwidthMegabits)||world.Ships.Any(s=>s.Id==d.Id)))
                    throw new EngineException("DRONE_BAY_INVENTORY","Distinct sourced unavailable inventory required.");
                if(bay.UnavailableInventory.Count>0||world.FittingGraphs.TryGetValue(owner.Id,out var source)&&source.Snapshot.Graph.Items.Any(i=>i.CategoryId==18&&i.GroupId!=100)){
                    if(!world.FittingGraphs.TryGetValue(owner.Id,out var native))throw new EngineException("DRONE_BAY_INVENTORY","Retained carrier graph required for unavailable inventory.");
                    var items=native.Snapshot.Graph.Items.Where(i=>i.CategoryId==18&&i.GroupId!=100&&!(world.NativeDrones.TryGetValue(owner.Id+"."+i.Id,out var registered)&&(registered.Body.CollectionDrone is not null||registered.Body.RepairDrone is not null||registered.Body.EwarDrone is not null||registered.Body.EcmEnergyDrone is not null))).ToArray();
                    if(items.Length!=bay.UnavailableInventory.Count)throw new EngineException("DRONE_BAY_INVENTORY","Unavailable roster differs from the retained graph.");
                    var evaluator=new Dogma.DogmaEvaluator(native.Snapshot.Graph);
                    foreach(var stored in bay.UnavailableInventory){
                        Fitting.FittingCompiler.CheckId(stored.Id);Fitting.FittingCompiler.CheckId(stored.InstanceId);
                        var item=items.SingleOrDefault(i=>i.Id=="drone."+stored.InstanceId);
                        if(item is null||item.TypeId!=stored.TypeId||evaluator.Evaluate(item.Id,161).Value!=stored.VolumeCubicMeters||evaluator.Evaluate(item.Id,1272).Value!=stored.BandwidthMegabits)
                            throw new EngineException("DRONE_BAY_INVENTORY","Unavailable inventory identity or resources differ from source.");
                    }
                }
                if(assigned.Sum(d=>d.Drone!.Settings.VolumeCubicMeters)+bay.UnavailableInventory.Sum(d=>d.VolumeCubicMeters)>bay.CapacityCubicMeters)
                    throw new EngineException("DRONE_BAY_CAPACITY","Assigned drones exceed reserved bay capacity.");
            }
            if(owner.Drone is {} drone){
                var parent=world.Ships.FirstOrDefault(s=>s.Id==drone.Settings.OwnerId);
                if(parent?.DroneBay is null||parent.Drone is not null||parent.Id==owner.Id||parent.Team!=owner.Team
                    ||!Positive(drone.Settings.VolumeCubicMeters)||!Positive(drone.Settings.BandwidthMegabits)||owner.SignatureRadiusMeters is null)
                    throw new EngineException("DRONE_DEFINITION","Drone needs a same-team carrier, explicit volume/bandwidth and signature radius.");
            }
        }
    }
    private static void Idle(ShipState drone)
    {
        drone.DroneTask=null;drone.PointGuidance=null;drone.Navigation=null;drone.CommandedVelocity=Vec3.Zero;drone.Locks.Clear();drone.LockProgress.Clear();drone.LockTimings.Clear();drone.CompletedLocks.Clear();
        foreach(var a in drone.Abilities){a.Active=false;Spooling.Reset(a);}
    }
    private static DroneTransition Change(ShipState drone,string status,long now,string reason)
    {
        var previous=drone.Drone!;drone.Drone=previous with{Status=status,ChangedAtUs=now,LastReason=reason};
        return new(drone.Id,previous.Settings.OwnerId,previous.Status,status,reason);
    }
    internal static DroneTransition CarrierDeparted(ShipState drone,long now)
    {
        if(drone.Drone?.Status is not ("deployed" or "returning"))
            throw new EngineException("DRONE_NOT_DEPLOYED","Only deployed or returning drones can be abandoned by carrier departure.");
        var endedTask=drone.DroneTask;Idle(drone);drone.DroneTask=endedTask;
        return Change(drone,"abandoned",now,"CARRIER_DEPARTED");
    }
    public static string? ControlFailure(WorldState world,ShipState drone)
    {
        if(drone.Drone is null)return null;
        if(!InSpace(drone))return "DRONE_NOT_DEPLOYED";
        if(drone.Drone.Status=="returning")return "DRONE_RETURNING";
        var owner=world.Ships.Single(s=>s.Id==drone.Drone.Settings.OwnerId);
        if(!InSpace(owner)||drone.Drone.Status=="abandoned")return "DRONE_UNCONTROLLED";
        return (owner.Position-drone.Position).Length()>EffectiveBay(world,owner)!.ControlRangeMeters?"DRONE_CONTROL_RANGE":null;
    }
    public static string? Command(WorldState world,ShipState owner,string? droneId,bool recall,out DroneTransition? transition)
    {
        transition=null;var drone=world.Ships.FirstOrDefault(s=>s.Id==droneId);
        if(owner.DroneBay?.UnavailableInventory.Any(d=>d.Id==droneId)==true)
            return owner.Destroyed?"DRONE_DESTROYED":recall?"DRONE_NOT_DEPLOYED":"UTILITY_DRONE_NATIVE_BATTLE_UNSUPPORTED";
        if(owner.DroneBay is null||drone?.Drone?.Settings.OwnerId!=owner.Id)return "DRONE_NOT_OWNED";
        if(drone.Destroyed)return "DRONE_DESTROYED";
        if(recall){
            if(drone.Drone.Status=="returning")return null;
            if(drone.Drone.Status!="deployed")return "DRONE_NOT_DEPLOYED";
            Idle(drone);drone.Navigation=new(new("approach",owner.Id,0,1),world.TimeUs);
            transition=Change(drone,"returning",world.TimeUs,"RECALL");return null;
        }
        if(drone.Drone.Status!="in_bay")return "DRONE_ALREADY_DEPLOYED";
        var active=world.Ships.Where(s=>s.Drone?.Settings.OwnerId==owner.Id&&s.Drone.Status is "deployed" or "returning").ToArray();
        var bay=EffectiveBay(world,owner)!;
        if(active.Length>=bay.MaximumActive)return "DRONE_ACTIVE_LIMIT";
        if(active.Sum(s=>s.Drone!.Settings.BandwidthMegabits)+drone.Drone.Settings.BandwidthMegabits>bay.BandwidthMegabits)return "DRONE_BANDWIDTH";
        drone.Position=owner.Position;drone.Velocity=owner.Velocity;drone.CommandedVelocity=owner.Velocity;
        if(drone.InertiaSeconds is not null)drone.Motion=new(world.TimeUs,drone.Position,drone.Velocity,drone.CommandedVelocity,ResponseSeconds:drone.Capabilities?.InertiaSeconds??drone.InertiaSeconds);
        transition=Change(drone,"deployed",world.TimeUs,"LAUNCH");return null;
    }
    public static IReadOnlyList<DroneTransition> Reconcile(WorldState world)
    {
        var events=new List<DroneTransition>();
        foreach(var drone in world.Ships.Where(s=>s.Drone is not null).OrderBy(s=>s.Id,StringComparer.Ordinal)){
            var owner=world.Ships.Single(s=>s.Id==drone.Drone!.Settings.OwnerId);var status=drone.Drone!.Status;
            if(drone.Destroyed){if(status!="destroyed"){Idle(drone);events.Add(Change(drone,"destroyed",world.TimeUs,"DAMAGE"));}continue;}
            if(owner.Destroyed&&status is "in_bay" or "deployed" or "returning"){
                Idle(drone);
                if(status=="in_bay"){
                    var previousShield=drone.Defense?.Layers[0].Hitpoints??0;
                    drone.Destroyed=true;drone.Hitpoints=0;
                    if(drone.Defense is {} defense)drone.Defense=defense with{Layers=defense.Layers.Select(l=>l with{Hitpoints=0}).ToList()};
                    ResourceSystem.ShieldChanged(drone,previousShield,world.TimeUs);
                    MotionSystem.Stop(drone,world.TimeUs);ResourceSystem.Stop(drone,world.TimeUs);
                    events.Add(Change(drone,"destroyed",world.TimeUs,"CARRIER_LOST_IN_BAY"));
                }else events.Add(Change(drone,"abandoned",world.TimeUs,"CARRIER_DESTROYED"));
                continue;
            }
            if(status=="returning"&&InSpace(owner)&&(drone.Position-owner.Position).Length()<=owner.DroneBay!.DockRangeMeters
                &&(drone.Velocity-owner.Velocity).Length()<=owner.DroneBay.DockRelativeSpeedMetersPerSecond){
                Idle(drone);events.Add(Change(drone,"in_bay",world.TimeUs,"DOCKED"));status="in_bay";
            }
            if(status=="in_bay"){
                Idle(drone);drone.Position=owner.Position;MotionSystem.Stop(drone,world.TimeUs);
            }
        }
        return events;
    }
    public static void Validate(WorldState world,WorldState initial)
    {
        ValidateDefinitions(world);
        foreach(var ship in world.Ships){
            var original=initial.Ships.FirstOrDefault(s=>s.Id==ship.Id);
            if(original is null||Wire.Hash(ship.DroneBay)!=Wire.Hash(original.DroneBay)||ship.Drone?.Settings!=original.Drone?.Settings)
                throw new EngineException("CHECKPOINT_DRONE","Drone/carrier definition changed.");
            if(ship.Drone is not {} drone)continue;
            var owner=world.Ships.Single(s=>s.Id==drone.Settings.OwnerId);
            if(drone.Status is not ("in_bay" or "deployed" or "returning" or "abandoned" or "destroyed")||drone.ChangedAtUs<0||drone.ChangedAtUs>world.TimeUs
                ||ship.Destroyed!=(drone.Status=="destroyed")||owner.Destroyed&&drone.Status is "in_bay" or "deployed" or "returning")
                throw new EngineException("CHECKPOINT_DRONE","Invalid drone lifecycle.");
            var validReason=drone.Status switch{
                "in_bay"=>drone.LastReason is "INITIAL" or "DOCKED", "deployed"=>drone.LastReason=="LAUNCH", "returning"=>drone.LastReason=="RECALL",
                "abandoned"=>drone.LastReason=="CARRIER_DESTROYED"&&owner.Destroyed
                    ||drone.LastReason=="CARRIER_DEPARTED"&&CarriedEntities.AbandonedByDeparture(world,ship,owner,drone.ChangedAtUs),
                "destroyed"=>drone.LastReason=="DAMAGE"||drone.LastReason=="CARRIER_LOST_IN_BAY"&&owner.Destroyed,_=>false};
            if(!validReason||drone.LastReason=="INITIAL"&&drone.ChangedAtUs!=0)
                throw new EngineException("CHECKPOINT_DRONE","Drone transition reason differs from state.");
            if(drone.Status=="in_bay"&&(ship.Position!=owner.Position||ship.Velocity!=Vec3.Zero||ship.CommandedVelocity!=Vec3.Zero||ship.Navigation is not null||ship.Locks.Count>0||ship.Abilities.Any(a=>a.Active||a.Reload.DueAtUs is not null))
                ||drone.Status=="returning"&&(ship.Navigation?.Status!="active"||ship.Navigation.Request!=new NavigationRequest("approach",owner.Id,0,1)||ship.Abilities.Any(a=>a.Active))
                ||drone.Status=="abandoned"&&(ship.Navigation is not null||ship.CommandedVelocity!=Vec3.Zero||ship.Abilities.Any(a=>a.Active)))
                throw new EngineException("CHECKPOINT_DRONE","Bay/return state inconsistent with combat body.");
        }
        foreach(var owner in world.Ships.Where(s=>s.DroneBay is not null)){
            var active=world.Ships.Where(s=>s.Drone?.Settings.OwnerId==owner.Id&&s.Drone.Status is "deployed" or "returning").ToArray();
            if(active.Length>owner.DroneBay!.MaximumActive||active.Sum(s=>s.Drone!.Settings.BandwidthMegabits)>owner.DroneBay.BandwidthMegabits)
                throw new EngineException("CHECKPOINT_DRONE","Active drone budget exceeded.");
        }
    }
}
