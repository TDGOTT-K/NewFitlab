namespace NEngine.Core;

public sealed record ScriptDrone(ScriptValueState State,string? ReasonCode,string? OwnerEntityId,string? Status,
    long? ChangedAtUs,string? LastTransitionReason,double? ReservedVolumeCubicMeters,double? BandwidthMegabits);
public sealed record ScriptStoredDrone(string Id,int TypeId,double ReservedVolumeCubicMeters,double BandwidthMegabits,
    ScriptSupport DeploymentSupport,string ReasonCode);
public sealed record ScriptDroneBay(ScriptValueState State,string? ReasonCode,double? CapacityCubicMeters,
    double? RegisteredVolumeCubicMeters,double? UnassignedVolumeCubicMeters,double? BandwidthMegabits,
    double? OccupiedBandwidthMegabits,double? RemainingBandwidthMegabits,int? MaximumActive,int? OccupiedActive,int? RemainingActive,
    ScriptNumber ControlRangeMeters,double? DockRangeMeters,double? DockRelativeSpeedMetersPerSecond,
    IReadOnlyList<ScriptStoredDrone> UnavailableInventory);

/// <summary>Only already filtered team state; budgets describe reservations, never action permission.</summary>
public static class ScriptDrones
{
    public static ScriptDrone Describe(ShipState ship)=>ship.Drone is {} d
        ?new(ScriptValueState.known,null,d.Settings.OwnerId,d.Status,d.ChangedAtUs,d.LastReason,d.Settings.VolumeCubicMeters,d.Settings.BandwidthMegabits)
        :new(ScriptValueState.notApplicable,"NOT_DRONE",null,null,null,null,null,null);

    public static ScriptDroneBay Bay(ShipState owner,Observation observation){
        if(owner.DroneBay is not {} baseline)return new(ScriptValueState.notApplicable,"NO_DRONE_BAY",null,null,null,null,null,null,null,null,null,
            new(ScriptValueState.notApplicable,null,"NO_DRONE_BAY"),null,null,[]);
        // Count all registered bodies, including destroyed/abandoned: the engine reserves their bay volume.
        var drones=observation.OwnedShips.Where(s=>s.Drone?.Settings.OwnerId==owner.Id).ToArray();
        var active=drones.Where(s=>s.Drone!.Status is "deployed" or "returning").ToArray();
        var volume=drones.Sum(s=>s.Drone!.Settings.VolumeCubicMeters)+baseline.UnavailableInventory.Sum(s=>s.VolumeCubicMeters);
        var bandwidth=active.Sum(s=>s.Drone!.Settings.BandwidthMegabits);
        return new(ScriptValueState.known,null,baseline.CapacityCubicMeters,volume,baseline.CapacityCubicMeters-volume,
            baseline.BandwidthMegabits,bandwidth,baseline.BandwidthMegabits-bandwidth,baseline.MaximumActive,active.Length,baseline.MaximumActive-active.Length,
            ScriptNumber.Read(owner.Capabilities?.EffectiveDroneBay?.ControlRangeMeters,"EFFECTIVE_DRONE_BAY_NOT_OBSERVED"),
            baseline.DockRangeMeters,baseline.DockRelativeSpeedMetersPerSecond,
            baseline.UnavailableInventory.Select(s=>new ScriptStoredDrone(s.Id,s.TypeId,s.VolumeCubicMeters,s.BandwidthMegabits,
                ScriptSupport.unsupported,s.DeploymentUnavailableReason)).ToArray());
    }
}
