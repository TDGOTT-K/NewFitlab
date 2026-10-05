namespace NEngine.Core;

public sealed partial class Simulation
{
    private void RecordJumpCloak(ShipState ship,JumpCloakingTransition change,Intent? intent){
        if(!change.Changed)return;
        if(World.JumpCloakHistory.Count>=10000)throw new EngineException("JUMP_CLOAK_HISTORY_BUDGET","Jump protection history budget exceeded.");
        var ev=Emit(CombatEventKind.JumpCloakEnded,ship.Id,entity:ship.JumpCloak!.TransitId,reason:change.State.EndReason,cause:intent?.CommandId);
        var record=new JumpCloakRecord(ev.Sequence,World.TimeUs,ship.Id,intent is null?null:Wire.Clone(intent),ship.JumpCloak,change.State);
        World.JumpCloakHistory.Add(record);Events[^1]=ev with{JumpCloak=record};ship.JumpCloak=change.State;
    }
    private void ReconcileJumpCloaks(){
        foreach(var ship in World.Ships.Where(s=>s.JumpCloak is {EndedAtUs:null}).OrderBy(s=>s.Id,StringComparer.Ordinal))
            RecordJumpCloak(ship,JumpCloaking.Advance(ship.JumpCloak!,World.TimeUs),null);
    }
    private string? JumpCloakCommand(ShipState ship,Intent intent){
        if(!NativeJumpCloaking.Protected(ship,World.TimeUs))return null;
        // Malformed/unaddressable commands are not movement attempts.
        if(intent.Kind=="SetVelocity"){
            if(intent.Velocity is null)return "INVALID_VECTOR";
            try{WorldFactory.CheckVector(intent.Velocity);}catch(EngineException){return "INVALID_VECTOR";}
            if(intent.Velocity.Length()>Math.Max(EffectSystem.Query(World,ship.Id,false).MaxSpeed,ship.Capabilities!.MaxSpeed))return "SPEED_LIMIT";
        }
        if(intent.Kind=="Navigate"){
            if(intent.Navigation is null)return "NAVIGATION_REQUEST";
            try{NavigationSystem.ValidateRequest(intent.Navigation);}catch(EngineException e){return e.Code;}
            if(!World.Ships.Any(s=>s.Id==intent.Navigation.TargetId&&s.Id!=ship.Id&&DroneSystem.InSpace(s)&&SensorSystem.Visible(World,ship.Team,s)))return "TARGET_NOT_VISIBLE";
        }
        if(intent.Kind=="RequestWarp"){
            if(World.WarpEntry is null)return "WARP_ENTRY_DISABLED";
            if(!World.WarpEntry.Destinations.Any(d=>d.Id==intent.DestinationId)&&!World.WarpEntry.LocalDestinations.Any(d=>d.Id==intent.DestinationId))return "WARP_DESTINATION";
        }
        if(NativeJumpCloaking.Action(intent) is {} action){
            RecordJumpCloak(ship,JumpCloaking.Apply(ship.JumpCloak!,World.TimeUs,action),intent);return null;
        }
        if(intent.Kind=="ActivateAbility"&&intent.AbilityId is string id&&ship.Cloaks.ContainsKey(id))return "OTHER_CLOAK_ACTIVE";
        return "JUMP_CLOAK_ACTION_UNVERIFIED";
    }
}
