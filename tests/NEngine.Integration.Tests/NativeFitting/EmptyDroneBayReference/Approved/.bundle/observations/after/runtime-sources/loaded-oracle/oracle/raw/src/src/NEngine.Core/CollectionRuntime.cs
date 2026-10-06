namespace NEngine.Core;

public sealed record CollectionCycle(string Id,string DroneId,string SiteId,long StartedAtUs,long DueAtUs,long StartSequence,Intent Command,
    long CycleUs,double RangeMeters,decimal? YieldCubicMeters,decimal? WasteMultiplier,double? WasteProbability)
{
    public MiningCrystalCycle? MiningCrystal {get;init;}
    public MiningCriticalCycle? MiningCritical {get;init;}
    public CollectionContinuation? SalvageContinuation {get;init;}
    public MiningContinuation? MiningContinuation {get;init;}
    public string? DestinationResourceHoldId {get;init;}
    public string? ModuleId {get;init;}
    public double? CapacitorCostGJ {get;init;}
    public Intent? StopCommand {get;init;}
    public SalvageAttempt? Salvage {get;init;}
    public IReadOnlyList<CollectionStack>? RecoveredItems {get;init;}
    public long Ordinal {get;init;}
    public string Status {get;init;}="pending";
    public string? Reason {get;init;}
    public long? EndedAtUs {get;init;}
    public long? EndSequence {get;init;}
    public int? ItemTypeId {get;init;}
    public long? CollectedUnits {get;init;}
    public long? WastedUnits {get;init;}
    public double? WasteRoll {get;init;}
}
public sealed record CollectorView(string DroneId,string Role,decimal PayloadCapacityCubicMeters,decimal UsedVolumeCubicMeters,IReadOnlyList<CollectionStack> Payload,IReadOnlyList<CollectionCycle> RecentCycles)
{
    public string? DestinationResourceHoldId {get;init;}
    public int OmittedCycles {get;init;}
    public long? InitialCycleUs {get;init;}
    public double? InitialRangeMeters {get;init;}
    public string? SalvagePolicy {get;init;}
    public string SalvageProbabilityState=>Role=="salvage"?"unknown":"not_applicable";
    public double? NativeSalvageSuccessProbability=>null;
    public string Policy=>NativeCollectionDrone.Policy;
    public string PayloadCapacityOrigin=>"authored_experiment";
    public string SourcePayloadCapacityState=>"unknown";
    public string SourceMassState=>"unknown";
    public string SourceInertiaState=>"unknown";
    public string SourceCostState=>"unknown";
    public double? SourceCostGJ=>null;
    public double ExperimentalCostGJ=>0;
    public string MotionPolicy=>"source_speed_constant_velocity_experiment_no_mass_or_inertia";
    public bool CollectCommandSupported=>true;
    public bool CarrierDeliverySupported {get;init;}
    public string DeliveryState {get;init;}="DELIVERY_UNSUPPORTED";
    public bool CheckpointRecoverySupported=>true;
}
public static class CollectionRuntime
{
    public static decimal Used(WorldState world,string id)=>world.CollectionPayloads.GetValueOrDefault(id)?.Sum(x=>CollectionSites.Volume(x.Value,world.CollectionEnvironment!.Items[x.Key].UnitVolumeCubicMeters))??0;
    public static string? Failure(WorldState world,ShipState drone,CollectionSiteState? site){
        if(!world.NativeDrones.TryGetValue(drone.Id,out var b)||b.Body.CollectionDrone is null)return "COLLECTION_UNSUPPORTED";
        if(DroneSystem.ControlFailure(world,drone) is string control)return control;
        if(!DroneSystem.InSpace(drone))return "SOURCE_NOT_IN_SPACE";
        if(site is null||!SensorSystem.Detects(world,drone.Team,site.Definition.Position))return "COLLECTION_TARGET_UNAVAILABLE";
        if(site.Definition.Kind!=(b.Body.CollectionDrone.Source.Role=="salvage"?"wreck":b.Body.CollectionDrone.Source.Role))return "COLLECTION_RESOURCE_KIND";
        if((site.Definition.Position-drone.Position).Length()>NativeCollectionDrone.Sample(world,drone).Range)return "COLLECTION_RANGE";
        return null;
    }
    public static IReadOnlyList<CollectorView> Observe(WorldState world,string team)=>world.NativeDrones.Where(b=>b.Value.Body.CollectionDrone is not null&&world.Ships.Single(s=>s.Id==b.Key).Team==team).OrderBy(b=>b.Key,StringComparer.Ordinal).Select(b=>new CollectorView(b.Key,b.Value.Body.CollectionDrone!.Source.Role,b.Value.Body.CollectionDrone.PayloadCapacityCubicMeters,Used(world,b.Key),world.CollectionPayloads.GetValueOrDefault(b.Key)?.OrderBy(x=>x.Key).Select(x=>new CollectionStack(x.Key,x.Value)).ToArray()??[],world.CollectionCycles.Where(c=>c.DroneId==b.Key).TakeLast(64).Select(c=>Wire.Clone(c) with{Salvage=null}).ToArray()){DestinationResourceHoldId=world.CollectionHolds.GetValueOrDefault(world.Ships.Single(s=>s.Id==b.Key).Drone!.Settings.OwnerId)?.DroneRoutes.GetValueOrDefault(b.Key),InitialCycleUs=b.Value.Body.CollectionDrone.Source.CycleUs,InitialRangeMeters=b.Value.Body.CollectionDrone.Source.RangeMeters,OmittedCycles=Math.Max(0,world.CollectionCycles.Count(c=>c.DroneId==b.Key)-64),SalvagePolicy=b.Value.Experiment.CollectionExperiment!.SalvagePolicy,CarrierDeliverySupported=world.CollectionHolds.ContainsKey(world.Ships.Single(s=>s.Id==b.Key).Drone!.Settings.OwnerId),DeliveryState=CollectionCargo.DeliveryState(world,world.Ships.Single(s=>s.Id==b.Key))}).ToArray();
}
