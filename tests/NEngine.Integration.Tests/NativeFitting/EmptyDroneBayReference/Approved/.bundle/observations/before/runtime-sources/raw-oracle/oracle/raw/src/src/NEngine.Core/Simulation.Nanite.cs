namespace NEngine.Core;

public sealed partial class Simulation
{
    private void NaniteEvent(CombatEventKind kind,NaniteRepairJob job){
        var ev=Emit(kind,job.ShipId,entity:job.ModuleId,cause:job.Command.CommandId,reason:job.Reason);
        Events[^1]=ev with{NaniteRepair=Wire.Clone(job)};
    }
    private string? StartNanite(ShipState ship,Intent command){
        if(!World.NaniteBindings.TryGetValue(ship.Id,out var binding))return "NANITE_UNSUPPORTED";
        if(command.AbilityId is not string id||!binding.Experiment.BasePasteUnitsPerHitpoint.TryGetValue(id,out var baseUnits))return "NANITE_MODULE_UNSUPPORTED";
        if(NaniteRepairSystem.Pending(World,ship.Id,id))return "NANITE_BUSY";
        if(World.CollectionCycles.Any(c=>c.DroneId==ship.Id&&c.ModuleId==id&&c.Status=="pending"))return "NANITE_MODULE_ACTIVE";
        var module=ship.ModuleThermal[id];if(module.Hitpoints<=0||module.BurnSequence is not null)return "MODULE_BURNED_OUT";
        var a=ship.Abilities.SingleOrDefault(a=>a.Id==id);
        if(a is not null&&(a.Active||a.ReadyAtUs>World.TimeUs)||CycleModeRuntime.All(World).Any(c=>c.SourceId==ship.Id&&c.AbilityId==id&&c.Status=="active"))return "NANITE_MODULE_ACTIVE";
        if(ship.WeaponOverload.Values.Any(x=>x.Requested||x.Applied)||World.WeaponHeatCycles.Any(c=>c.ShipId==ship.Id&&c.Overheated&&c.Status=="pending"))return "NANITE_SHIP_OVERHEATING";
        var target=command.ModuleTargetHitpoints??module.Capacity;
        if(!double.IsFinite(target)||target<module.Hitpoints||target>module.Capacity)return "NANITE_TARGET_HITPOINTS";
        if(target==module.Hitpoints)return "NANITE_NOT_DAMAGED";
        if(World.NaniteRepairs.Count>=10000)return "NANITE_HISTORY_BUDGET";
        var rate=binding.Input.Parameters.RatePerMinute.Value;
        var units=baseUnits*(decimal)binding.Input.Parameters.CostMultiplier.Value;
        long duration;int quantity;
        try{duration=NaniteRepairMath.Timing(module.Hitpoints,target,rate).DurationUs;quantity=NaniteRepairMath.Paste(module.Hitpoints,target,rate,0,true,units);}
        catch(EngineException e)when(e.Code is "NANITE_REPAIR_BUDGET" or "NANITE_PASTE_PRECISION_UNSUPPORTED"){return e.Code;}
        if(ship.AmmoCargo[NaniteRepairSystem.PasteKey]<quantity)return "NANITE_PASTE_INSUFFICIENT";
        var sequence=World.EventSequence+1;
        var job=new NaniteRepairJob("nanite:"+sequence,ship.Id,id,World.TimeUs,checked(World.TimeUs+Math.Max(1,(long)duration)),sequence,module.Hitpoints,target,rate,units,(int)quantity,Wire.Clone(command));
        ship.AmmoCargo[NaniteRepairSystem.PasteKey]-=(int)quantity;
        World.NaniteRepairs.Add(job);NaniteEvent(CombatEventKind.NaniteRepairStarted,job);return null;
    }
    private string? StopNanite(ShipState ship,Intent command){
        if(!World.NaniteBindings.ContainsKey(ship.Id))return "NANITE_UNSUPPORTED";
        var index=World.NaniteRepairs.FindIndex(j=>j.ShipId==ship.Id&&j.ModuleId==command.AbilityId&&j.Status=="pending");
        if(index<0)return "NANITE_NOT_RUNNING";
        SettleNanite(index,"MANUAL_STOP",command);return null;
    }
    private void SettleNanite(int index,string reason,Intent? stop=null){
        var job=World.NaniteRepairs[index];var ship=World.Ships.Single(s=>s.Id==job.ShipId);var restored=NaniteRepairSystem.Restored(job,World.TimeUs);
        ship.ModuleThermal[job.ModuleId]=ship.ModuleThermal[job.ModuleId] with{Hitpoints=World.TimeUs>=job.DueAtUs?job.TargetHitpoints:job.InitialHitpoints+restored};
        var consumed=NaniteRepairSystem.ConsumedPaste(job,World.TimeUs);
        var returned=ship.Destroyed?0:job.ReservedPaste-consumed;var lost=job.ReservedPaste-consumed-returned;
        ship.AmmoCargo[NaniteRepairSystem.PasteKey]=checked(ship.AmmoCargo[NaniteRepairSystem.PasteKey]+returned);
        job=job with{Status=reason=="TARGET_REPAIRED"?"completed":"cancelled",EndedAtUs=World.TimeUs,EndSequence=World.EventSequence+1,Reason=reason,RestoredHitpoints=restored,ConsumedPaste=consumed,ReturnedPaste=returned,LostPaste=lost,StopCommand=stop is null?null:Wire.Clone(stop)};
        World.NaniteRepairs[index]=job;NaniteEvent(job.Status=="completed"?CombatEventKind.NaniteRepairCompleted:CombatEventKind.NaniteRepairCancelled,job);
    }
    private void ResolveNanite(){
        foreach(var pending in World.NaniteRepairs.Where(j=>j.Status=="pending").OrderBy(j=>j.ShipId,StringComparer.Ordinal).ThenBy(j=>j.ModuleId,StringComparer.Ordinal).ToArray()){
            var index=World.NaniteRepairs.FindIndex(j=>j.Id==pending.Id);var ship=World.Ships.Single(s=>s.Id==pending.ShipId);
            var reason=ship.Destroyed?"SOURCE_DESTROYED":!DroneSystem.InSpace(ship)?"SOURCE_NOT_IN_SPACE":pending.DueAtUs<=World.TimeUs?"TARGET_REPAIRED":null;
            if(reason is not null){SettleNanite(index,reason);continue;}
            var restored=NaniteRepairSystem.Restored(pending,World.TimeUs);
            ship.ModuleThermal[pending.ModuleId]=ship.ModuleThermal[pending.ModuleId] with{Hitpoints=pending.InitialHitpoints+restored};
            World.NaniteRepairs[index]=pending with{RestoredHitpoints=restored};
        }
    }
}
