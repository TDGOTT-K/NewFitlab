namespace NEngine.Core;

public sealed record ScriptEntityAction(string Kind,ScriptSupport Support,string ReasonCode);
public sealed record ScriptDroneTask(string Kind,string? TargetId,string? AbilityId,string CommandId,long IssuedAtUs,string Status,string? ReasonCode);
public sealed record ScriptEntityControls(string Policy,IReadOnlyList<ScriptEntityAction> Actions,ScriptAvailability Availability,
    ScriptDroneTask? DroneTask,Vec3? DestinationMeters);

public static class ScriptEntityControlViews
{
    public static ScriptEntityControls Describe(ShipState ship,Observation observation){
        var kinds=new[]{"SetVelocity","Navigate","StopNavigation","MoveFighter","EngageDrone","ReturnDrone","Collect","StopCollection","LockTarget","UnlockTarget","ActivateAbility","DeactivateAbility"};
        var actions=kinds.Select(kind=>{
            var error=EntityCommandPolicy.Failure(ship,new(){Kind=kind,EntityId=ship.Id,CommandId="describe"});
            if(error is null&&kind is "Collect" or "StopCollection"&&!observation.Collectors.Any(c=>c.DroneId==ship.Id)&&!observation.MiningModules.Any(m=>m.EntityId==ship.Id))error="COLLECTION_UNSUPPORTED";
            if(error is null&&kind=="EngageDrone"&&ship.Abilities.Count==0)error="DRONE_TASK_ABILITY_UNSUPPORTED";
            return new ScriptEntityAction(kind,error is null?ScriptSupport.supported:kind=="Navigate"&&ship.Fighter is not null?ScriptSupport.unknown:ScriptSupport.unsupported,error??"ENTITY_PERMISSION_ONLY_TARGET_AND_RUNTIME_CHECKS_REQUIRED");
        }).ToArray();
        string? unavailable=ship.Destroyed?"ENTITY_DESTROYED":ship.SpatialPresence!="local"?"SOURCE_NOT_IN_SPACE":null;
        var ownerId=ship.Drone?.Settings.OwnerId??ship.Fighter?.Settings.OwnerId;
        var owner=observation.OwnedShips.SingleOrDefault(s=>s.Id==ownerId);
        if(ship.Drone is {} drone){
            unavailable??=drone.Status!="deployed"?"DRONE_"+drone.Status.ToUpperInvariant():owner is null||!DroneSystem.InSpace(owner)?"DRONE_UNCONTROLLED":
                owner.Capabilities?.EffectiveDroneBay is {} bay&&(ship.Position-owner.Position).Length()>bay.ControlRangeMeters?"DRONE_CONTROL_RANGE":null;
        }
        if(ship.Fighter is {} fighter)unavailable??=fighter.Status!="deployed"?"FIGHTER_"+fighter.Status.ToUpperInvariant():owner is null||!DroneSystem.InSpace(owner)?"FIGHTER_UNCONTROLLED":null;
        var task=ship.DroneTask;
        return new(EntityCommandPolicy.Version,actions,new(unavailable is null?ScriptAvailabilityState.unknown:ScriptAvailabilityState.blocked,unavailable??"TARGET_AND_LIVE_CONSTRAINTS_NOT_EVALUATED"),
            task is null?null:new(task.Command.Kind,task.Command.TargetId,task.Command.AbilityId,task.Command.CommandId,task.IssuedAtUs,task.Status,task.Reason),ship.PointGuidance?.DestinationMeters);
    }
}
