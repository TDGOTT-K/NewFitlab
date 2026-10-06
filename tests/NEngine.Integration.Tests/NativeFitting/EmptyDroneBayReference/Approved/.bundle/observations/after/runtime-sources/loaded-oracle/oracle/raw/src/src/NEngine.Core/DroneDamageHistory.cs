using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace NEngine.Core;

/// <summary>Validates damage receiver sampling and declared request provenance, not a second weapon/trajectory simulator.</summary>
public static class DroneDamageHistory
{
    static void Need([DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_DRONE_DAMAGE_HISTORY","Drone damage receiver sample or request provenance differs from retained history.");}
    public static void Validate(WorldState world,CombatEvent damageEvent){
        Need(world.ModeEventJournal is not null&&damageEvent.LayeredDamage is not null&&damageEvent.TargetId is not null);
        Need(damageEvent.LayeredDamage.Contributions is not null&&damageEvent.LayeredDamage.Contributions.All(c=>c is not null&&c.Damage is not null));
        var journal=world.ModeEventJournal!.Events;var damage=damageEvent.LayeredDamage!;var id=damageEvent.TargetId!;
        var history=NativeDroneRuntime.Historical(world,damageEvent.Sequence) with{TimeUs=damageEvent.TimeUs,
            Effects=world.Effects.Where(e=>e.TargetId==id&&EffectSystem.DefenseAttribute(e.Channel) is not null&&e.StartEventSequence<damageEvent.Sequence
                &&(e.EndEventSequence is null||e.EndEventSequence>=damageEvent.Sequence)).Select(e=>e with{Status="active"}).ToList()};
        var receiver=EffectSystem.Query(history,id);
        Need(damage.Defense.Layers.All(l=>receiver.DefenseResonances.TryGetValue(l.Name,out var resonance)&&l.Resonances==resonance));
        Need(Wire.Hash(damage.DefenseEffects)==Wire.Hash(receiver.Contributions.Where(c=>EffectSystem.DefenseAttribute(c.Channel) is not null).ToList()));
        Need(damageEvent.SourceId is null&&damageEvent.EntityId is null&&damageEvent.Reason is null&&damageEvent.CauseId is null);
        var at=checked((int)damageEvent.Sequence-2);Need(at>=0&&at<journal.Count);var adjusted=journal[at];
        Need(adjusted.Kind=="DamageAdjusted"&&adjusted.TargetId==id&&adjusted.TimeUs==damageEvent.TimeUs&&adjusted.Reason=="MODE_DAMAGE_TAKEN");
        var requests=new List<CombatEvent>();
        while(--at>=0){var e=journal[at];if(e.Kind!="DamageRequested"||e.TargetId!=id||e.TimeUs!=damageEvent.TimeUs)break;requests.Add(e);}
        requests.Reverse();Need(requests.Count>0&&requests.Count==damage.Contributions.Count);
        Need(requests.All(e=>e.Amount is double&&double.IsFinite(e.Amount.Value)&&e.Amount.Value>=0));
        Need(adjusted.Amount==requests.Sum(e=>e.Amount!.Value)*receiver.DamageTakenMultiplier);
        var ordered=requests.OrderBy(e=>e.SourceId,StringComparer.Ordinal).ThenBy(e=>e.CauseId,StringComparer.Ordinal).ToArray();
        for(var i=0;i<ordered.Length;i++){
            var request=ordered[i];var contribution=damage.Contributions[i];
            Need(request.SourceId==contribution.SourceId&&request.CauseId==contribution.CauseId&&request.EntityId is null&&request.Reason is null);
            Need(long.TryParse(request.CauseId,NumberStyles.None,CultureInfo.InvariantCulture,out var sequence)&&sequence>0&&sequence<=journal.Count&&sequence<request.Sequence);
            var activation=journal[checked((int)sequence-1)];
            Need(activation.Kind=="Activated"&&activation.SourceId==request.SourceId&&activation.TimeUs<=request.TimeUs&&activation.EntityId is not null);
            var origin=NativeDroneRuntime.Historical(world,sequence).Ships.SingleOrDefault(s=>s.Id==activation.SourceId);
            var ability=origin?.Abilities.SingleOrDefault(a=>a.Id==activation.EntityId);Need(ability?.DamageProfile is not null);
            DirectDamageHistory.Validate(world,request,activation,origin!,ability);
            var expected=DamageVector.From(request.Amount!.Value,ability.DamageProfile).Scale(receiver.DamageTakenMultiplier);
            Need(contribution.Damage==expected);
        }
    }
}
