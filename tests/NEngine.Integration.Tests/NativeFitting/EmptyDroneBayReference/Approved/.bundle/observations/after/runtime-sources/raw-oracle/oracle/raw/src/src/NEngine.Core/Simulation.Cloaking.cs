namespace NEngine.Core;

public sealed partial class Simulation
{
    private string? ChangeCloak(ShipState ship,string id,bool activate,Intent? intent=null,string cause="manual",CloakContact? contact=null){
        if(!ship.Cloaks.TryGetValue(id,out var cloak))return "UNKNOWN_CLOAK";
        if(intent?.TargetId is string requestedTarget&&requestedTarget!=ship.Id)return "SELF_TARGET_REQUIRED";
        if(activate&&NativeCloaking.FittedProhibition(World,ship.Id))return "CLOAK_FITTED_PROHIBITION";
        CloakingActivationFacts? facts=null;
        if(activate){contact=DroneSystem.InSpace(ship)?NativeCloaking.Nearby(World,ship):null;facts=NativeCloaking.Facts(World,ship,id,contact);cause="activation";}
        var change=activate?Cloaking.Activate(cloak.Settings,cloak.State,World.TimeUs,facts!):Cloaking.Deactivate(cloak.Settings,cloak.State,World.TimeUs,cause);
        if(change.Rejection is not null)return change.Rejection;
        if(!change.Changed)return null;
        if(World.CloakHistory.Count>=10000)throw new EngineException("CLOAK_HISTORY_BUDGET","Cloak transition history budget exceeded.");
        var ev=Emit(activate?CombatEventKind.Cloaked:CombatEventKind.Decloaked,ship.Id,entity:id,reason:cause,cause:intent?.CommandId);
        World.CloakHistory.Add(new(ev.Sequence,World.TimeUs,ship.Id,id,cause,intent is null?null:Wire.Clone(intent),facts,cloak.State,change.State,ship.Position,contact));
        ship.Cloaks[id]=cloak with{State=change.State};
        if(activate){
            foreach(var target in ship.Locks.Keys.ToArray())ReleaseLock(ship,target,"SOURCE_CLOAKED");
            foreach(var other in World.Ships){
                if(other.Locks.ContainsKey(ship.Id))ReleaseLock(other,ship.Id,"TARGET_CLOAKED");
                foreach(var ability in other.Abilities.Where(a=>a.TargetId==ship.Id&&!Mechanisms.SelfTargeted(a))){ability.Active=false;ability.Retry=null;}
            }
            // Stop future repeats, preserving already paid deliveries and heat/effect durations.
            foreach(var ability in ship.Abilities){ability.Active=false;ability.Retry=null;ResetSpool(ship,ability,"SOURCE_CLOAKED");}
        }
        return null;
    }
    private void ReconcileCloaks(){
        // Revealing one ship can reveal neighbours. Iterate to a stable result in deterministic ID order.
        bool changed;
        do{
            changed=false;
            foreach(var ship in World.Ships.OrderBy(s=>s.Id,StringComparer.Ordinal))
            foreach(var (id,c) in ship.Cloaks.Where(p=>p.Value.State.Cloaked).ToArray()){
                var contact=DroneSystem.InSpace(ship)?NativeCloaking.Nearby(World,ship):null;
                var cause=ship.Destroyed?"source_destroyed":ModuleThermal.IsBurned(ship,id)?"module_offline":CycleModeActions.CloakBlocker(World,ship.Id) is not null?"environment":contact is not null?"proximity":null;
                if(cause is null)continue;
                ChangeCloak(ship,id,false,cause:cause,contact:contact);changed=true;
            }
        }while(changed);
    }
}
