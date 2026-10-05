namespace NEngine.Core;

public sealed record DroneTaskState(Intent Command,ScriptSubmission Submission,long IssuedAtUs,string Status="active",string? Reason=null);
public sealed record PointGuidance(Vec3 DestinationMeters,long IssuedAtUs,NavigationSample? Sample=null);

/// <summary>Player permissions, independent of internal navigation and module execution.</summary>
public static class EntityCommandPolicy
{
    public const string Version="entity-task-controls-v1";
    public static bool ActivationCommand(string? kind)=>kind is "ActivateAbility" or "EngageDrone" or "LaunchWarpProbe" or "LaunchStasisProbe";
    public static string? Failure(ShipState ship,Intent command){
        if(ship.Drone is not null)
            return command.Kind is "EngageDrone" or "ReturnDrone" or "Collect" or "StopCollection"?null:"DRONE_TASK_COMMAND_REQUIRED";
        if(ship.Fighter is not null){
            if(command.Kind is "SetVelocity" or "Navigate")return "FIGHTER_MOVEMENT_COMMAND_REQUIRED";
            return command.Kind is "MoveFighter" or "StopNavigation" or "LockTarget" or "UnlockTarget" or "ActivateAbility" or "DeactivateAbility" or "SetBombTargetPoint"?null:"FIGHTER_COMMAND_UNSUPPORTED";
        }
        return command.Kind is "EngageDrone" or "ReturnDrone"?"DRONE_REQUIRED":command.Kind=="MoveFighter"?"FIGHTER_REQUIRED":null;
    }
    public static bool ExtraMovement(Intent c)=>c.Navigation is not null||c.Velocity is not null||c.Direction is not null;
    public static void Validate(WorldState world){
        foreach(var ship in world.Ships){
            void Need(bool ok){if(!ok)throw new EngineException("CHECKPOINT_ENTITY_CONTROLS","Task or destination state has an invalid entity, command or lifecycle. Full drone/fighter histories also require decision replay.");}
            if(ship.DroneTask is {} task){
                Need(ship.Drone is not null&&task.Command is not null&&task.Submission is not null);
                Need(task.Command!.EntityId==ship.Id&&task.Command.Kind is "EngageDrone" or "ReturnDrone" or "Collect"&&task.Status is "active" or "ended"
                    &&task.IssuedAtUs>=0&&task.IssuedAtUs<=world.TimeUs);
                Need(task.Status!="active"||ship.Drone!.Status=="deployed");
            }
            if(ship.PointGuidance is {} point){
                Need(ship.Fighter is not null||ship.DroneTask is {Status:"active",Command.Kind:"Collect"});
                Need(ship.Navigation is null&&point.DestinationMeters is not null&&point.IssuedAtUs>=0&&point.IssuedAtUs<=world.TimeUs);
                try{WorldFactory.CheckVector(point.DestinationMeters!);}catch(EngineException){Need(false);}
            }
        }
    }
}
