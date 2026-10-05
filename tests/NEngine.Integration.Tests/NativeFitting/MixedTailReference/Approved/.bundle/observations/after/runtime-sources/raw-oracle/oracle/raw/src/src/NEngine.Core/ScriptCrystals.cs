namespace NEngine.Core;

public sealed record ScriptCrystalItem(string Id,int TypeId,string Location,string? MountedAbilityId,
    string? ReservedByExchangeId,double VolumeCubicMeters,bool TakesWear,double WearProbability,
    double DamageHP,double MaximumHitpointsHP,long PaidCycles);
public sealed record ScriptCrystalTiming(ScriptSupport Support,string ReasonCode,string? RuleVersion,
    long? ExchangeDurationUs,long? PaidCycleReadyAtUs,long? CompletionFloorAtUs);
public sealed record ScriptCrystalSlot(string AbilityId,string? MountedCrystalId,IReadOnlyList<int> CompatibleTypeIds)
{ public ScriptCrystalTiming Timing {get;init;}=new(ScriptSupport.unknown,"SOURCE_TIMING_NOT_OBSERVED",null,null,null,null); }
public sealed record ScriptCrystalReservation(string Id,long StartedAtUs,long DueAtUs,
    IReadOnlyDictionary<string,string?> OriginalMounts,IReadOnlyDictionary<string,string?> Destinations,
    IReadOnlyList<string> ReservedCrystalIds);
public sealed record ScriptCrystalInventory(ScriptSupport Support,string ReasonCode,long? InventoryRevision,
    IReadOnlyList<ScriptCrystalItem> Items,IReadOnlyList<ScriptCrystalSlot> Slots,IReadOnlyList<ScriptCrystalReservation> Pending);

/// <summary>Projects only team-filtered physical stock. An analyzed charge type is never a physical mount.</summary>
public static class ScriptCrystals
{
    public static ScriptCrystalInventory Describe(string entityId,Observation observation){
        var view=observation.CrystalInventories.SingleOrDefault(v=>v.ShipId==entityId);
        if(view is null)return new(ScriptSupport.unsupported,"NO_REGISTERED_PHYSICAL_CRYSTAL_INVENTORY",null,[],[],[]);
        var reservations=view.Pending.SelectMany(p=>p.ReservedItems.Keys.Select(id=>(id,p.Id)))
            .ToDictionary(p=>p.id,p=>p.Id,StringComparer.Ordinal);
        return new(ScriptSupport.supported,"REGISTERED_PHYSICAL_CRYSTAL_INVENTORY",view.Inventory.Revision,
            view.Inventory.Items.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>{
                var i=p.Value;var settings=i.Crystal.Settings;
                return new ScriptCrystalItem(p.Key,i.Crystal.TypeId,i.Location,i.ModuleId,reservations.GetValueOrDefault(p.Key),
                    (double)i.Volume,settings.TakesDamage,settings.Probability,(double)CrystalWear.Damage(settings,i.Wear),
                    (double)settings.Hitpoints,i.Wear.Cycles);
            }).ToArray(),
            view.CompatibleTypes.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new ScriptCrystalSlot(p.Key,
                view.Inventory.Items.Values.SingleOrDefault(i=>i.ModuleId==p.Key)?.Crystal.Id,p.Value.Order().ToArray()){
                    Timing=view.SlotTiming.TryGetValue(p.Key,out var timing)?new(ScriptSupport.supported,"SOURCED_TIMING_FLOOR_NOT_ADMISSION",timing.RuleVersion,
                        timing.ExchangeDurationUs,timing.PaidCycleReadyAtUs,timing.CompletionFloorAtUs):new(ScriptSupport.unknown,"SOURCE_TIMING_NOT_OBSERVED",null,null,null,null)}).ToArray(),
            view.Pending.OrderBy(p=>p.Id,StringComparer.Ordinal).Select(p=>new ScriptCrystalReservation(p.Id,p.StartedAtUs,p.DueAtUs,
                new Dictionary<string,string?>(p.OriginalMounts,StringComparer.Ordinal),new Dictionary<string,string?>(p.Destinations,StringComparer.Ordinal),
                p.ReservedItems.Keys.Order(StringComparer.Ordinal).ToArray())).ToArray());
    }
}
