namespace NEngine.Core;

public sealed record ScriptCollectionSite(string Id,string Kind,Vec3 PositionMeters,ScriptSupport CollectSupport,
    int? ResourceTypeId,ScriptNumber RemainingUnits,ScriptNumber RemainingVolumeCubicMeters,bool? Salvaged);
public sealed record ScriptCollectionCycle(string Id,string SiteId,string CommandId,string? StopCommandId,string Status,string? ReasonCode,
    long StartedAtUs,long DueAtUs,long StartEventSequence,long? EndedAtUs,long? EndEventSequence,long CycleUs,double RangeMeters,
    decimal? YieldCubicMeters,decimal? WasteMultiplier,double? WasteProbability,int? ItemTypeId,long? CollectedUnits,long? WastedUnits,
    IReadOnlyList<CollectionStack>? RecoveredItems)
{
    public CollectionContinuation? SalvageContinuation {get;init;}
}
public sealed record ScriptCollectorState(string OwnerEntityId,string Role,string Status,string Policy,string MotionPolicy,string? SalvagePolicy,
    ScriptNumber InitialCycleUs,ScriptNumber InitialRangeMeters,
    decimal PayloadCapacityCubicMeters,decimal UsedVolumeCubicMeters,IReadOnlyList<CollectionStack> Payload,
    ScriptNumber NativePayloadCapacityCubicMeters,ScriptNumber NativeMassKilograms,ScriptNumber NativeInertiaModifier,
    ScriptNumber NativeCostGJ,double ExperimentalCostGJ,ScriptNumber NativeSalvageSuccessProbability,
    bool CarrierDeliverySupported,string DeliveryState,int RetentionLimit,int OmittedCycles,IReadOnlyList<ScriptCollectionCycle> Cycles)
{
    public string? DestinationResourceHoldId {get;init;}
}
public sealed record ScriptCollector(ScriptSupport Support,string ReasonCode,ScriptCollectorState? State);
public sealed record ScriptCollectionHold(ScriptSupport Support,string ReasonCode,CollectionHoldView? Inventory);
public sealed record ScriptCollectionTransferWindow(int RetentionLimit,int OmittedRecords,IReadOnlyList<CollectionCargoTransfer> Records);

/// <summary>Projects only team-filtered collection observations; never evaluates hidden wreck contents.</summary>
public static class ScriptCollection
{
    public static ScriptCollectionCycle Cycle(CollectionCycle j)=>new(j.Id,j.SiteId,j.Command.CommandId,j.StopCommand?.CommandId,j.Status,j.Reason,j.StartedAtUs,j.DueAtUs,j.StartSequence,j.EndedAtUs,j.EndSequence,j.CycleUs,j.RangeMeters,j.YieldCubicMeters,j.WasteMultiplier,j.WasteProbability,j.ItemTypeId,j.CollectedUnits,j.WastedUnits,j.RecoveredItems?.Select(p=>p with{}).ToArray()){SalvageContinuation=j.SalvageContinuation is {} continuation?continuation with{}:null};
    public static ScriptCollector MissingCollector()=>new(ScriptSupport.unsupported,"COLLECTOR_NOT_REGISTERED",null);
    public static ScriptCollectionHold MissingHold()=>new(ScriptSupport.unsupported,"COLLECTION_HOLD_NOT_REGISTERED",null);
    public static ScriptCollector Describe(ShipState ship,Observation observation){
        var c=observation.Collectors.SingleOrDefault(c=>c.DroneId==ship.Id);
        if(c is null)return MissingCollector();
        if(ship.Drone is not {} drone)return new(ScriptSupport.unknown,"COLLECTOR_OWNER_NOT_OBSERVED",null);
        return new(ScriptSupport.supported,"EXPLICIT_COLLECTION_EXPERIMENT_NOT_ADMISSION",new(drone.Settings.OwnerId,c.Role,drone.Status,c.Policy,c.MotionPolicy,c.SalvagePolicy,
            ScriptNumber.Read(c.InitialCycleUs,"INITIAL_SOURCE_NOT_OBSERVED"),ScriptNumber.Read(c.InitialRangeMeters,"INITIAL_SOURCE_NOT_OBSERVED"),
            c.PayloadCapacityCubicMeters,c.UsedVolumeCubicMeters,c.Payload.Select(p=>p with{}).ToArray(),
            ScriptNumber.Read(null,"NATIVE_PAYLOAD_CAPACITY_UNKNOWN"),ScriptNumber.Read(null,"NATIVE_MASS_UNKNOWN"),ScriptNumber.Read(null,"NATIVE_INERTIA_UNKNOWN"),
            ScriptNumber.Read(c.SourceCostGJ,"NATIVE_ACTIVATION_COST_UNKNOWN"),c.ExperimentalCostGJ,
            c.Role=="salvage"?ScriptNumber.Read(null,"NATIVE_SALVAGE_PROBABILITY_UNKNOWN"):new(ScriptValueState.notApplicable,null,"NOT_A_SALVAGE_DRONE"),
            c.CarrierDeliverySupported,c.DeliveryState,64,c.OmittedCycles,c.RecentCycles.Select(j=>new ScriptCollectionCycle(j.Id,j.SiteId,j.Command.CommandId,j.StopCommand?.CommandId,j.Status,j.Reason,
                j.StartedAtUs,j.DueAtUs,j.StartSequence,j.EndedAtUs,j.EndSequence,j.CycleUs,j.RangeMeters,j.YieldCubicMeters,j.WasteMultiplier,j.WasteProbability,
                j.ItemTypeId,j.CollectedUnits,j.WastedUnits,j.RecoveredItems?.Select(p=>p with{}).ToArray())).ToArray()){DestinationResourceHoldId=c.DestinationResourceHoldId});
    }
    public static ScriptCollectionHold Hold(string entityId,Observation observation){
        var hold=observation.CollectionHolds.SingleOrDefault(h=>h.OwnerId==entityId);
        return hold is null?MissingHold():new(ScriptSupport.supported,"EXPLICIT_ORDINARY_HOLD_EXPERIMENT",hold with{CollectedItems=hold.CollectedItems.Select(p=>p with{}).ToArray()});
    }
    public static IReadOnlyList<ScriptCollectionSite> Sites(Observation o)=>o.CollectionSites.Select(s=>new ScriptCollectionSite(s.Id,s.Kind,s.Position with{},
        s.CollectCommandSupported?ScriptSupport.supported:ScriptSupport.unsupported,s.ResourceTypeId,
        ScriptNumber.Read(s.RemainingUnits,"SITE_INVENTORY_NOT_OBSERVED"),ScriptNumber.Read(s.RemainingVolumeCubicMeters is decimal volume?(double)volume:null,"SITE_INVENTORY_NOT_OBSERVED"),s.Salvaged)).ToArray();
    public static ScriptCollectionTransferWindow Transfers(Observation o)=>new(128,o.OmittedCollectionTransfers,o.CollectionTransfers.Select(t=>t with{Items=t.Items.Select(p=>p with{}).ToArray()}).ToArray());
}
