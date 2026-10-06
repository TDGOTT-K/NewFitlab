namespace NEngine.Core;

public sealed partial class Simulation
{
    private void CollectionEvent(CombatEventKind kind,CollectionCycle cycle){
        var ev=Emit(kind,cycle.DroneId,cycle.SiteId,cycle.Id,cause:cycle.Command.CommandId,reason:kind==CombatEventKind.CollectionRenewalResolved?(cycle.MiningContinuation?.RenewalReason??cycle.SalvageContinuation?.RenewalReason):cycle.Reason);
        Events[^1]=ev with{Collection=Wire.Clone(cycle)};
    }
    private string? Collect(ShipState drone,Intent command){
        var site=World.CollectionSites.FirstOrDefault(s=>s.Definition.Id==command.TargetId);
        if(CollectionRuntime.Failure(World,drone,site) is string error)return error;
        if(World.CollectionCycles.Any(c=>c.DroneId==drone.Id&&c.Status=="pending"))return "COLLECTION_BUSY";
        if(World.CollectionCycles.Count>=50000)return "COLLECTION_HISTORY_BUDGET";
        var sample=NativeCollectionDrone.Sample(World,drone);
        if(sample.SalvageAccess is double access)return BeginSalvage(drone,site!,command,sample.CycleUs,sample.Range,access);
        var stack=site!.Remaining.Single();if(stack.Value==0)return "COLLECTION_DEPLETED";
        var unit=World.CollectionEnvironment!.Items[stack.Key].UnitVolumeCubicMeters;
        var capacity=World.NativeDrones[drone.Id].Body.CollectionDrone!.PayloadCapacityCubicMeters;
        if(capacity-CollectionRuntime.Used(World,drone.Id)<unit)return "COLLECTION_PAYLOAD_FULL";
        if(sample.Yield<unit)return "COLLECTION_YIELD_BELOW_UNIT";
        var sequence=World.EventSequence+1;
        var cycle=new CollectionCycle("collection:"+sequence,drone.Id,site.Definition.Id,World.TimeUs,checked(World.TimeUs+sample.CycleUs),sequence,Wire.Clone(command),sample.CycleUs,sample.Range,sample.Yield,sample.Waste,sample.Chance){Ordinal=World.CollectionCycles.LongCount(c=>c.DroneId==drone.Id)+1};
        World.CollectionCycles.Add(cycle);CollectionEvent(CombatEventKind.CollectionStarted,cycle);return null;
    }
    private string? StopCollection(ShipState drone,Intent command){
        if(!World.NativeDrones.TryGetValue(drone.Id,out var binding)||binding.Body.CollectionDrone is null)return "COLLECTION_UNSUPPORTED";
        var index=World.CollectionCycles.FindIndex(c=>c.DroneId==drone.Id&&c.Status=="pending");
        if(index<0)return "COLLECTION_NOT_RUNNING";
        EndCollection(index,"cancelled","MANUAL_STOP",command);return null;
    }
    private void EndCollection(int index,string status,string reason,Intent? stopCommand=null){
        var cycle=World.CollectionCycles[index] with{Status=status,Reason=reason,EndedAtUs=World.TimeUs,EndSequence=World.EventSequence+1,StopCommand=stopCommand is null?null:Wire.Clone(stopCommand)};
        if(cycle.MiningContinuation is {} continuation)cycle=cycle with{MiningContinuation=continuation with{RenewalState="stopped",RenewalReason=reason}};
        if(cycle.SalvageContinuation is {} salvage)cycle=cycle with{SalvageContinuation=salvage with{RenewalState="stopped",RenewalReason=reason}};
        World.CollectionCycles[index]=cycle;CollectionEvent(CombatEventKind.CollectionCancelled,cycle);
    }
    private void ResolveCollections(){
        // Continuous range/control checks run at simulation boundaries, independent of decisions.
        // Equal-time completions use ordinal drone ID, then original start sequence.
        foreach(var original in World.CollectionCycles.Where(c=>c.Status=="pending").OrderBy(c=>c.DroneId,StringComparer.Ordinal).ThenBy(c=>c.StartSequence).ToArray()){
            var index=World.CollectionCycles.FindIndex(c=>c.Id==original.Id);var drone=World.Ships.Single(s=>s.Id==original.DroneId);var site=World.CollectionSites.Single(s=>s.Definition.Id==original.SiteId);
            var failure=original.ModuleId is {} module?(SalvageModules.Contains(World,drone.Id,module)?SalvageModules.Failure(World,drone,module,site):MiningModules.Failure(World,drone,module,site)):CollectionRuntime.Failure(World,drone,site);
            var deferredRange=original.MiningContinuation is not null&&failure=="COLLECTION_RANGE";
            if(failure is not null&&!deferredRange){EndCollection(index,"cancelled",failure);continue;}
            if(original.DueAtUs>World.TimeUs)continue;
            if(original.Salvage is not null){ResolveSalvage(index,original,drone,site);continue;}
            SettleCollection(index,original,drone,site,null,deferredRange);
        }
    }
    private void SettleCollection(int index,CollectionCycle original,ShipState drone,CollectionSiteState site,Intent? stopCommand,bool outOfRange){
            var worked=Math.Clamp(World.TimeUs-original.StartedAtUs,0,original.CycleUs);
            var yield=original.YieldCubicMeters!.Value;
            if(stopCommand is not null)yield=yield*worked/original.CycleUs;
            var stack=site.Remaining.Single();var unit=World.CollectionEnvironment!.Items[stack.Key].UnitVolumeCubicMeters;
            var free=original.ModuleId is null?World.NativeDrones[drone.Id].Body.CollectionDrone!.PayloadCapacityCubicMeters-CollectionRuntime.Used(World,drone.Id):CollectionStorage.Free(World,drone,original.DestinationResourceHoldId);
            double? roll=outOfRange?null:DeterministicRandom.EffectSample(World.Seed,drone.Id,original.ModuleId??"collection",original.Ordinal,"waste",original.SiteId);
            var result=outOfRange?new CollectionExtractionResult(0,0):CollectionExtraction.Calculate(stack.Value,unit,free,yield,original.WasteMultiplier!.Value,original.WasteProbability!.Value,roll!.Value);
            var quantity=result.CollectedUnits;var waste=result.WastedUnits;
            var critical=original.MiningCritical;
            if(critical is not null&&!outOfRange){
                var criticalRoll=DeterministicRandom.EffectSample(World.Seed,drone.Id,original.ModuleId!,original.Ordinal,"mining-critical",original.SiteId);
                var outcome=MiningCritical.Calculate(result,unit,free,critical.Parameters,criticalRoll);
                critical=critical with{Result=outcome};quantity=checked(quantity+outcome.BonusCollectedUnits);
            }
            // Standard extraction and residue consume stock. Critical bonus does not.
            site.Remaining[stack.Key]-=result.CollectedUnits+waste;
            if(quantity>0){
                Dictionary<int,long> payload;
                if(original.ModuleId is null){if(!World.CollectionPayloads.TryGetValue(drone.Id,out payload!))World.CollectionPayloads[drone.Id]=payload=[];}
                else payload=CollectionStorage.Inventory(World,drone.Id,original.DestinationResourceHoldId,true)!;
                payload[stack.Key]=checked(payload.GetValueOrDefault(stack.Key)+quantity);
            }
            var cycle=original with{Status="completed",Reason=quantity==0?(stack.Value==0?"RESOURCE_EXHAUSTED_BY_COMPETITION":"COLLECTION_CAPACITY_EXHAUSTED"):(original.ModuleId is null?"COLLECTED_TO_PAYLOAD":original.DestinationResourceHoldId is null?"COLLECTED_TO_ORDINARY_HOLD":"COLLECTED_TO_RESOURCE_HOLD"),EndedAtUs=World.TimeUs,EndSequence=World.EventSequence+1,ItemTypeId=stack.Key,CollectedUnits=quantity,WastedUnits=waste,WasteRoll=roll};
            cycle=cycle with{MiningCritical=critical,StopCommand=stopCommand is null?null:Wire.Clone(stopCommand)};
            if(cycle.MiningContinuation is {} continuation){
                var reason=outOfRange?"COLLECTION_RANGE_NO_YIELD":stopCommand is not null?"MANUAL_SHORT_CYCLE":null;
                cycle=cycle with{MiningContinuation=continuation with{WorkedUs=worked,RenewalState=reason is null?"pending":"stopped",RenewalReason=reason},Reason=reason??cycle.Reason};
            }
            World.CollectionCycles[index]=cycle;CollectionEvent(CombatEventKind.CollectionCompleted,cycle);
    }
}
