namespace NEngine.Core;

public sealed partial class Simulation
{
    private string? MoveFighter(ShipState ship,Intent command){
        if(command.AimPoint is null)return "FIGHTER_DESTINATION_REQUIRED";
        if(EntityCommandPolicy.ExtraMovement(command))return "FIGHTER_MOVEMENT_PARAMETERS";
        try{WorldFactory.CheckVector(command.AimPoint);}catch(EngineException){return "INVALID_VECTOR";}
        ClearNavigation(ship,"REPLACED");
        ship.PointGuidance=new(command.AimPoint,World.TimeUs);
        return null;
    }
    private string? AssignDroneTask(ShipState drone,Intent command,ScriptSubmission submission){
        if(drone.Drone is null)return "DRONE_REQUIRED";
        if(EntityCommandPolicy.ExtraMovement(command)||command.AimPoint is not null)return "DRONE_TASK_PARAMETERS";
        var owner=World.Ships.Single(s=>s.Id==drone.Drone.Settings.OwnerId);
        if(command.Kind=="EngageDrone"){
            var ability=drone.Abilities.SingleOrDefault(a=>a.Id==command.AbilityId);
            if(ability is null||Mechanisms.SelfTargeted(ability))return "DRONE_TASK_ABILITY_UNSUPPORTED";
            var target=World.Ships.FirstOrDefault(s=>s.Id==command.TargetId&&DroneSystem.InSpace(s)&&SensorSystem.Visible(World,drone.Team,s));
            if(target is null||target.Id==drone.Id)return "TARGET_UNAVAILABLE";
            if(!owner.CompletedLocks.Contains(target.Id))return "DRONE_OWNER_LOCK_REQUIRED";
            if((owner.Position-target.Position).Length()>DroneSystem.EffectiveBay(World,owner)!.ControlRangeMeters)return "DRONE_TARGET_CONTROL_RANGE";
        }else if(command.Kind=="Collect"){
            var site=World.CollectionSites.FirstOrDefault(s=>s.Definition.Id==command.TargetId);
            var failure=CollectionRuntime.Failure(World,drone,site);
            if(failure is not null&&failure!="COLLECTION_RANGE")return failure;
            if((owner.Position-site!.Definition.Position).Length()>DroneSystem.EffectiveBay(World,owner)!.ControlRangeMeters)return "DRONE_TARGET_CONTROL_RANGE";
        }
        StopDroneTask(drone,"REPLACED",command);
        drone.DroneTask=new(Wire.Clone(command),submission,World.TimeUs);
        return null;
    }
    private void StopDroneTask(ShipState drone,string reason,Intent? command=null){
        foreach(var a in drone.Abilities){a.Active=false;a.Retry=null;ResetSpool(drone,a,reason);}
        foreach(var target in drone.Locks.Keys.ToArray())ReleaseLock(drone,target,"DRONE_TASK_CHANGED");
        foreach(var c in World.CollectionCycles.Where(c=>c.DroneId==drone.Id&&c.Status=="pending").ToArray())
            EndCollection(World.CollectionCycles.IndexOf(c),"cancelled",reason,command);
        ClearNavigation(drone,reason);drone.CommandedVelocity=Vec3.Zero;
        if(drone.DroneTask is {} task)drone.DroneTask=task with{Status="ended",Reason=reason};
    }
    private string? StopDroneCollection(ShipState drone,Intent command){
        if(drone.DroneTask is not {Status:"active",Command.Kind:"Collect"})return "COLLECTION_NOT_RUNNING";
        StopDroneTask(drone,"MANUAL_STOP",command);return null;
    }
    private void TaskNavigation(ShipState drone,string target,double distance,string mode="keep_range"){
        // Engine policy, never caller-selected radius, speed fraction or heading.
        var request=new NavigationRequest(mode,target,distance,1,mode=="orbit"?new(0,0,1):null);
        if(drone.Navigation?.Request==request&&drone.Navigation.Status=="active")return;
        ClearNavigation(drone,"TASK_GUIDANCE");drone.Navigation=new(request,World.TimeUs);
        Emit(CombatEventKind.NavigationStarted,drone.Id,target,reason:EntityCommandPolicy.Version,navigation:drone.Navigation);
    }
    private void UpdateDroneTasks(){
        foreach(var drone in World.Ships.Where(s=>s.DroneTask is {Status:"active"}).OrderBy(s=>s.Id,StringComparer.Ordinal)){
            var task=drone.DroneTask!;var command=task.Command;
            if(DroneSystem.ControlFailure(World,drone) is string control){StopDroneTask(drone,control);continue;}
            var owner=World.Ships.Single(s=>s.Id==drone.Drone!.Settings.OwnerId);
            if(command.Kind=="ReturnDrone"){
                TaskNavigation(drone,owner.Id,owner.DroneBay!.DockRangeMeters,"orbit");continue;
            }
            if(command.Kind=="Collect"){
                var site=World.CollectionSites.FirstOrDefault(s=>s.Definition.Id==command.TargetId);
                var failure=CollectionRuntime.Failure(World,drone,site);
                if(failure is not null&&failure!="COLLECTION_RANGE"){StopDroneTask(drone,failure);continue;}
                if(drone.PointGuidance?.DestinationMeters!=site!.Definition.Position)drone.PointGuidance=new(site.Definition.Position,World.TimeUs);
                if(failure is null&&!World.CollectionCycles.Any(c=>c.DroneId==drone.Id&&c.Status=="pending")){
                    var error=Collect(drone,command);if(error is not null)StopDroneTask(drone,error);
                }
                continue;
            }
            var target=World.Ships.FirstOrDefault(s=>s.Id==command.TargetId&&DroneSystem.InSpace(s)&&SensorSystem.Visible(World,drone.Team,s));
            if(target is null){StopDroneTask(drone,"TARGET_UNAVAILABLE");continue;}
            var ability=drone.Abilities.Single(a=>a.Id==command.AbilityId);
            var range=drone.Capabilities!.Abilities[ability.Id].Range;
            var fly=World.NativeDrones.GetValueOrDefault(drone.Id)?.Body.EntityFlyRangeMeters;
            TaskNavigation(drone,target.Id,Math.Min(fly??range*.8,range*.8));
            if(!drone.Locks.ContainsKey(target.Id)&&EffectSystem.LockFailure(World,drone,target) is null){
                if(TargetCounts.AdmissionFailure(drone,target.Id) is not null)continue;
                if(drone.Targeting is not null){var timing=new TargetLockTiming(World.TimeUs,0,TargetLocking.Sample(drone,target));drone.LockTimings[target.Id]=timing;drone.Locks[target.Id]=TargetLocking.Deadline(timing);drone.LockProgress[target.Id]=0;EmitLockTiming(drone,target,timing);}
                else{drone.Locks[target.Id]=checked(World.TimeUs+(long)Math.Ceiling(drone.Capabilities.LockDurationSeconds!.Value*1e6));drone.LockProgress[target.Id]=0;}
                var life=LockLifecycles.Start(World,drone,target.Id,task.Submission,World.EventSequence+1,true);
                Emit(CombatEventKind.LockStarted,drone.Id,target.Id,entity:life.Id,cause:command.CommandId);Events[^1]=Events[^1] with{LockLifecycle=life};
            }
            // Out-of-range pursuit is not a failed paid module activation.
            ability.Active=drone.CompletedLocks.Contains(target.Id)&&(target.Position-drone.Position).Length()<=range;
            ability.TargetId=target.Id;
            drone.DroneTask=task with{Reason=ability.Active?"EXECUTING":!drone.CompletedLocks.Contains(target.Id)?"ACQUIRING_TARGET":"APPROACHING"};
        }
    }
    private void UpdatePointGuidance(){
        if(World.TimeUs%NavigationSystem.SampleIntervalUs!=0)return;
        foreach(var ship in World.Ships.Where(s=>s.PointGuidance is not null).OrderBy(s=>s.Id,StringComparer.Ordinal)){
            if(!DroneSystem.InSpace(ship)||ship.Fighter is {Status:not "deployed"}){ship.PointGuidance=null;ship.CommandedVelocity=Vec3.Zero;continue;}
            var state=ship.PointGuidance!;
            var sample=NavigationSystem.Compute(new("approach","point",0,1),World.TimeUs,ship.Position,state.DestinationMeters,Vec3.Zero,
                ship.Capabilities!.MaxSpeed,ship.Capabilities.InertiaSeconds??0) with{EffectSequence=World.EventSequence};
            ship.PointGuidance=state with{Sample=sample};ship.CommandedVelocity=sample.CommandedVelocity;
        }
    }
}
