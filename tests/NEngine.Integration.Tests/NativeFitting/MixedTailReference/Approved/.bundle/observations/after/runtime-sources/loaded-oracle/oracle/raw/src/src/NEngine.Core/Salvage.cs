namespace NEngine.Core;

/// <summary>Operator-only experimental probability sample. Not a native probability or player observation.</summary>
public sealed record SalvageAttempt(double SourceAccessBonusPercent,double AuthoredDifficulty,double ExperimentalProbability)
{
    public string Policy {get;init;}=NativeCollectionDrone.SalvagePolicy;
    public double? Roll {get;init;}
    public bool? Succeeded {get;init;}
}

public sealed partial class Simulation
{
    private string? BeginSalvage(ShipState drone,CollectionSiteState site,Intent command,long cycleUs,double range,double access,string? module=null,double? capacitorCost=null,CollectionCycle? previous=null){
        if(site.Salvaged)return "COLLECTION_WRECK_SALVAGED";
        var difficulty=site.Definition.SalvageAccessDifficulty!.Value;
        var policy=module is null?NativeCollectionDrone.SalvagePolicy:World.SalvageModules[drone.Id].Single(m=>m.ModuleId==module).Policy;
        var sample=new SalvageAttempt(access,difficulty,Math.Clamp((access-difficulty)/100,0,1)){Policy=policy};
        var sequence=World.EventSequence+1;
        var cycle=new CollectionCycle("collection:"+sequence,drone.Id,site.Definition.Id,World.TimeUs,checked(World.TimeUs+cycleUs),sequence,Wire.Clone(command),cycleUs,range,null,null,null){SalvageContinuation=policy==SalvageModules.RepeatPolicy?new(policy,previous?.SalvageContinuation!.RootCycleId??"collection:"+sequence,previous?.Id,"not_due",null,null,null):null,ModuleId=module,CapacitorCostGJ=capacitorCost,Ordinal=World.CollectionCycles.LongCount(c=>c.DroneId==drone.Id&&c.ModuleId==module)+1,Salvage=sample};
        if(capacitorCost is double cost)ResourceSystem.SpendCapacitor(drone,cost,World.TimeUs);
        World.CollectionCycles.Add(cycle);CollectionEvent(CombatEventKind.CollectionStarted,cycle);return null;
    }
    private void ResolveSalvage(int index,CollectionCycle original,ShipState drone,CollectionSiteState site){
        var sample=original.Salvage!;var items=Array.Empty<CollectionStack>();string reason;
        if(site.Salvaged)reason="WRECK_ALREADY_SALVAGED";
        else{
            var roll=DeterministicRandom.EffectSample(World.Seed,drone.Id,"collection",original.Ordinal,original.ModuleId is {} module?"salvage:"+module:"salvage",original.SiteId);
            sample=sample with{Roll=roll,Succeeded=roll<sample.ExperimentalProbability};
            if(sample.Succeeded!=true)reason="SALVAGE_ATTEMPT_FAILED";
            else{
                var candidate=site.Remaining.Where(x=>x.Value>0).OrderBy(x=>x.Key).Select(x=>new CollectionStack(x.Key,x.Value)).ToArray();
                var volume=candidate.Sum(x=>CollectionSites.Volume(x.Units,World.CollectionEnvironment!.Items[x.TypeId].UnitVolumeCubicMeters));
                var free=original.ModuleId is not null?CollectionCargo.Inspect(World,drone).FreeVolumeCubicMeters:World.NativeDrones[drone.Id].Body.CollectionDrone!.PayloadCapacityCubicMeters-CollectionRuntime.Used(World,drone.Id);
                // Experimental whole-wreck transfer: capacity failure preserves every hidden item for retry.
                if(volume>free)reason=original.ModuleId is null?"SALVAGE_PAYLOAD_FULL":"SALVAGE_HOLD_FULL";
                else{
                    if(candidate.Length>0){
                        var inventories=original.ModuleId is null?World.CollectionPayloads:World.CollectedCargo;
                        if(!inventories.TryGetValue(drone.Id,out var payload))inventories[drone.Id]=payload=[];
                        foreach(var item in candidate)payload[item.TypeId]=checked(payload.GetValueOrDefault(item.TypeId)+item.Units);
                    }
                    foreach(var type in site.Remaining.Keys.ToArray())site.Remaining[type]=0;
                    site.Salvaged=true;items=candidate;reason=items.Length==0?"SALVAGED_EMPTY_WRECK":original.ModuleId is null?"SALVAGED_TO_PAYLOAD":"SALVAGED_TO_ORDINARY_HOLD";
                }
            }
        }
        if(original.ModuleId is not null&&items.Length>0)RecordCollectionCargoTransfer("delivered",drone.Id,drone.Id,items.ToList(),"SALVAGED_TO_ORDINARY_HOLD");
        var cycle=original with{Status="completed",Reason=reason,EndedAtUs=World.TimeUs,EndSequence=World.EventSequence+1,Salvage=sample,RecoveredItems=items,CollectedUnits=items.Sum(x=>x.Units)};
        if(cycle.SalvageContinuation is {} continuation)cycle=cycle with{SalvageContinuation=continuation with{RenewalState=reason=="SALVAGE_ATTEMPT_FAILED"?"pending":"stopped",RenewalReason=reason=="SALVAGE_ATTEMPT_FAILED"?null:reason}};
        World.CollectionCycles[index]=cycle;CollectionEvent(CombatEventKind.CollectionCompleted,cycle);
    }
}
