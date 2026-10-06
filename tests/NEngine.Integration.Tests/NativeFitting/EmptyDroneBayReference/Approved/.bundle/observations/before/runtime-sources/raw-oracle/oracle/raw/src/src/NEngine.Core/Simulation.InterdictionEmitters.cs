namespace NEngine.Core;

public sealed partial class Simulation
{
    private void StartHeatCycle(ShipState ship,AbilityState ability,long activation){
        if(WeaponOverload.Start(World,ship,ability,activation) is not {} cycle)return;
        var ev=Emit(CombatEventKind.WeaponHeatCycleStarted,ship.Id,entity:ability.Id,cause:activation.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Events[^1]=ev with{WeaponHeatCycle=Wire.Clone(cycle)};
    }
    private void RenewInterdictionEmitters(){
        // Settle departure, paid heat/burnout and next overload selection before renewing; still before entry checks.
        // Failed payment grants no field and normal activation retry scheduling remains in force.
        var due=World.Effects.Where(e=>e.Emitter is not null&&e.Status=="active"&&e.ExpiresAtUs==World.TimeUs)
            .Select(e=>(e.SourceId,e.AbilityId)).Distinct().OrderBy(x=>x.SourceId,StringComparer.Ordinal).ThenBy(x=>x.AbilityId,StringComparer.Ordinal).ToArray();
        foreach(var (id,abilityId) in due){
            var ship=World.Ships.Single(s=>s.Id==id);var a=ship.Abilities.Single(a=>a.Id==abilityId);
            if(!DroneSystem.InSpace(ship)||!a.Active||ActivationScheduling.Due(a)>World.TimeUs||ModuleThermal.IsBurned(ship,a.Id))continue;
            var stats=EffectSystem.Query(World,ship.Id).Abilities[a.Id];ResourceSystem.Materialize(ship,World.TimeUs);
            var failure=ActionConstraintSystem.ActivationFailure(World,ship,a)??(ship.Capacitor<stats.CapacitorCost?"INSUFFICIENT_CAPACITOR":null);
            if(failure is not null){EmitActivationFailure(ship,a,stats.CycleUs,failure);continue;}
            ResourceSystem.SpendCapacitor(ship,stats.CapacitorCost,World.TimeUs);a.Activations++;a.ReadyAtUs=checked(World.TimeUs+stats.CycleUs);a.Retry=null;
            var activation=Emit(CombatEventKind.Activated,ship.Id,ship.Id,a.Id,stats.CapacitorCost);
            StartHeatCycle(ship,a,activation.Sequence);
            var payload=stats.NativeEffects!.Single() with{DurationUs=stats.CycleUs};
            ApplyEffectRequests([new(ship.Id,a.Id,ship.Id,activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),a.Activations,0,payload)]);
        }
        // Complete old effect event links before any receiver samples the renewed spatial source.
        foreach(var e in World.Effects.Where(e=>e.Emitter is not null&&e.Status=="ended"&&e.EndEventSequence is null))
            e.EndEventSequence=Emit(CombatEventKind.EffectEnded,e.SourceId,e.TargetId,e.Id,reason:e.EndReason,cause:e.CauseId).Sequence;
    }
}
