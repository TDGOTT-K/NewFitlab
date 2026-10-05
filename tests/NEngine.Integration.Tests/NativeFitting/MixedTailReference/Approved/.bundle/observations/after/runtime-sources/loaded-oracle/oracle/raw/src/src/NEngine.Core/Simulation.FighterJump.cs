namespace NEngine.Core;

public sealed partial class Simulation
{
    private void ResolveFighterJumps(){
        var moved=false;
        foreach(var j in World.FighterJumps.Where(j=>j.Status=="preparing").OrderBy(j=>j.Id,StringComparer.Ordinal)){
            var ship=World.Ships.Single(s=>s.Id==j.SquadronId);var ability=ship.Abilities.Single(a=>a.Id==j.AbilityId);var blocker=FighterJump.Blocker(World,ship.Id);
            var reason=ship.Destroyed?"SOURCE_DESTROYED":ship.Fighter!.Status!="deployed"?"CONTROL_STATE_CHANGED":blocker is not null?"MICROJUMP_INHIBITED":null;
            if(reason is null&&World.TimeUs<j.DueAtUs)continue;
            moved=true;j.Before=ship.Position;j.SourceStatus=ship.Fighter!.Status;j.EndedAtUs=World.TimeUs;
            if(reason is not null){j.Status="cancelled";j.Reason=reason;j.BlockerEffectId=reason=="MICROJUMP_INHIBITED"?blocker!.Id:null;ability.Active=false;ability.Retry=null;}
            else{
                var destination=FighterJump.Destination(j);
                if(!FighterJump.InBounds(destination)){j.Status="failed";j.Reason="DESTINATION_OUT_OF_BOUNDS";ability.Active=false;ability.Retry=null;}
                else{
                    j.Status="completed";j.After=destination;ClearNavigation(ship,"FIGHTER_MICROJUMP");ship.Position=destination;
                    if(ship.Motion is {} anchor)ship.Motion=new(World.TimeUs,destination,ship.Velocity,anchor.DesiredVelocity,ResponseSeconds:anchor.ResponseSeconds);
                    moved=true;
                }
            }
            j.EndSequence=Emit(j.Status=="completed"?CombatEventKind.FighterJumpCompleted:j.Status=="cancelled"?CombatEventKind.FighterJumpCancelled:CombatEventKind.FighterJumpFailed,ship.Id,entity:j.Id,reason:j.Reason,cause:j.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture)).Sequence;
            Events[^1]=Events[^1] with{FighterJump=Wire.Clone(j)};
        }
        if(moved)ReconcileEffectsAndLocks();
    }
}
