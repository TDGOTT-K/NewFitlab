namespace NEngine.Core;

public sealed partial class Simulation
{
    private void StartDoomsday(ShipState ship,AbilityState ability,ShipState target,long sequence,ModeResourcePayment payment,double sampledDamage){
        var input=World.DoomsdayBindings[ship.Id].Input;var p=input.Parameters;
        var origin=World.ScriptExecutionOrigins[sequence];
        var shot=new DoomsdayShot("doomsday:"+sequence,ship.Id,target.Id,ability.Id,sequence,World.TimeUs,checked(World.TimeUs+p.DamageDelayUs),
            checked(World.TimeUs+p.ImmobilityDurationUs),checked(World.TimeUs+p.NoJumpOrCloakDurationUs),sampledDamage,p.Damage,payment,origin);
        World.DoomsdayShots.Add(shot);ability.Active=false;ability.Retry=null;
        ClearNavigation(ship,"DOOMSDAY_IMMOBILE");ship.CommandedVelocity=Vec3.Zero;MotionSystem.Stop(ship,World.TimeUs);
        var e=Emit(CombatEventKind.DoomsdayStarted,ship.Id,target.Id,shot.Id,cause:sequence.ToString(System.Globalization.CultureInfo.InvariantCulture));Events[^1]=e with{Doomsday=Wire.Clone(shot)};
    }
    private IReadOnlyList<DamageRequest> ResolveDoomsdays(bool cancellationsOnly=false){
        var hits=new List<DamageRequest>();
        foreach(var shot in World.DoomsdayShots.Where(s=>s.Status=="pending").OrderBy(s=>s.ActivationSequence)){
            var source=World.Ships.Single(s=>s.Id==shot.SourceId);var target=World.Ships.Single(s=>s.Id==shot.TargetId);
            var reason=!DroneSystem.InSpace(source)?"SOURCE_UNAVAILABLE":!DroneSystem.InSpace(target)?"TARGET_UNAVAILABLE":null;
            if(reason is null&&(cancellationsOnly||World.TimeUs<shot.DueAtUs))continue;
            if(reason is null&&(NativeCloaking.Hidden(target)||NativeJumpCloaking.Protected(target,World.TimeUs)))reason="TARGET_PROTECTED";
            shot.Status=reason is null?"delivered":"cancelled";shot.Reason=reason??"DAMAGE_SUBMITTED";shot.EndedAtUs=World.TimeUs;shot.EndSequence=World.EventSequence+1;
            var e=Emit(reason is null?CombatEventKind.DoomsdayDelivered:CombatEventKind.DoomsdayCancelled,shot.SourceId,shot.TargetId,shot.Id,cause:shot.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture));Events[^1]=e with{Doomsday=Wire.Clone(shot)};
            if(reason is null)hits.Add(new(shot.SourceId,shot.TargetId,shot.Damage,shot.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture),shot.Profile));
        }
        return hits;
    }
}
