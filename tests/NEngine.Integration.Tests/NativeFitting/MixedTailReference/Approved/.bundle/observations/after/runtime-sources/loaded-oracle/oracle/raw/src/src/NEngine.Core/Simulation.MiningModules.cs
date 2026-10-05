namespace NEngine.Core;

public sealed partial class Simulation
{
    private string? CollectMiningModule(ShipState ship,Intent command,CollectionCycle? previous=null){
        if(command.AbilityId is not {} module)return "MINING_MODULE_ID_REQUIRED";
        if(EntityCommandPolicy.ExtraMovement(command)||command.AimPoint is not null)return "MINING_MODULE_PARAMETERS";
        var site=World.CollectionSites.SingleOrDefault(s=>s.Definition.Id==command.TargetId);
        if(MiningModules.Failure(World,ship,module,site) is {} failure)return failure;
        if(World.CollectionCycles.Any(c=>c.DroneId==ship.Id&&c.ModuleId==module&&(c.Status=="pending"||previous is null&&c.MiningContinuation?.RenewalState=="pending")))return "COLLECTION_BUSY";
        if(World.CollectionCycles.Count>=50000)return "COLLECTION_HISTORY_BUDGET";
        if(MiningModules.ActivationFailure(World,ship,module) is {} activationFailure)return activationFailure;
        var sample=MiningModules.Sample(World,ship,module);var stack=site!.Remaining.Single();
        if(stack.Value==0)return "COLLECTION_DEPLETED";
        var unit=World.CollectionEnvironment!.Items[stack.Key].UnitVolumeCubicMeters;
        var destination=CollectionStorage.ModuleDestination(World,ship.Id,module);
        if(!CollectionStorage.Accepts(World,ship.Id,destination,stack.Key))return "COLLECTION_STORAGE_ITEM_NOT_ALLOWED";
        if(CollectionStorage.Free(World,ship,destination)<unit)return "COLLECTION_HOLD_FULL";
        if(sample.YieldCubicMeters<unit)return "COLLECTION_YIELD_BELOW_UNIT";
        if(ship.Capacitor<sample.CapacitorCostGJ)return "CAPACITOR_INSUFFICIENT";
        var sequence=World.EventSequence+1;
        var cycle=new CollectionCycle("collection:"+sequence,ship.Id,site.Definition.Id,World.TimeUs,checked(World.TimeUs+sample.CycleUs),sequence,Wire.Clone(command),sample.CycleUs,sample.RangeMeters,sample.YieldCubicMeters,sample.WasteMultiplier,sample.WasteProbability){
            MiningContinuation=MiningContinuation.Supports(World.MiningModules[ship.Id].Single(m=>m.ModuleId==module).Policy)?
                new(World.MiningModules[ship.Id].Single(m=>m.ModuleId==module).Policy,previous?.MiningContinuation!.RootCycleId??"collection:"+sequence,previous?.Id,"not_due",null,null,null,null):null,
            MiningCritical=sample.Critical is {} critical?new(MiningCritical.Policy,critical,null):null,
            MiningCrystal=MiningCrystals.Pay(World,ship,module),
            DestinationResourceHoldId=destination,ModuleId=module,CapacitorCostGJ=sample.CapacitorCostGJ,Ordinal=World.CollectionCycles.LongCount(c=>c.DroneId==ship.Id&&c.ModuleId==module)+1};
        ResourceSystem.SpendCapacitor(ship,sample.CapacitorCostGJ,World.TimeUs);
        World.CollectionCycles.Add(cycle);CollectionEvent(CombatEventKind.CollectionStarted,cycle);return null;
    }
    private string? StopMiningModule(ShipState ship,Intent command){
        if(command.AbilityId is not {} module)return "MINING_MODULE_ID_REQUIRED";
        if(World.MiningModules.GetValueOrDefault(ship.Id)?.Any(m=>m.ModuleId==module)!=true)return "MINING_MODULE_UNSUPPORTED";
        var index=World.CollectionCycles.FindIndex(c=>c.DroneId==ship.Id&&c.ModuleId==module&&(c.Status=="pending"||c.MiningContinuation?.RenewalState=="pending"));
        if(index<0)return "COLLECTION_NOT_RUNNING";
        var cycle=World.CollectionCycles[index];
        if(cycle.MiningContinuation is not null){
            if(cycle.Status=="completed"){
                World.CollectionCycles[index]=cycle with{StopCommand=Wire.Clone(command)};
                FinishMiningRenewal(index,"stopped","MANUAL_STOP_AT_BOUNDARY",null);
            }else{
                var site=World.CollectionSites.Single(s=>s.Definition.Id==cycle.SiteId);
                var failure=MiningModules.Failure(World,ship,module,site);
                if(failure is not null&&failure!="COLLECTION_RANGE")EndCollection(index,"cancelled",failure,command);
                else SettleCollection(index,cycle,ship,site,command,failure=="COLLECTION_RANGE");
            }
            return null;
        }
        EndCollection(index,"cancelled","MANUAL_STOP_NO_PARTIAL_YIELD",command);return null;
    }
    private void FinishMiningRenewal(int index,string state,string? reason,string? next){
        var cycle=World.CollectionCycles[index];
        cycle=cycle with{MiningContinuation=cycle.MiningContinuation! with{RenewalState=state,RenewalReason=reason,NextCycleId=next,RenewalEventSequence=World.EventSequence+1}};
        World.CollectionCycles[index]=cycle;CollectionEvent(CombatEventKind.CollectionRenewalResolved,cycle);
    }
    private void ResolveMiningRenewals(){
        // After commands, heat, damage and physical terminations at the same timestamp.
        foreach(var cycle in World.CollectionCycles.Where(c=>c.MiningContinuation?.RenewalState=="pending").OrderBy(c=>c.DroneId,StringComparer.Ordinal).ThenBy(c=>c.StartSequence).ToArray()){
            var index=World.CollectionCycles.FindIndex(c=>c.Id==cycle.Id);var ship=World.Ships.Single(s=>s.Id==cycle.DroneId);
            var failure=CollectMiningModule(ship,cycle.Command,cycle);
            FinishMiningRenewal(index,failure is null?"renewed":"stopped",failure,failure is null?World.CollectionCycles[^1].Id:null);
        }
    }
}
