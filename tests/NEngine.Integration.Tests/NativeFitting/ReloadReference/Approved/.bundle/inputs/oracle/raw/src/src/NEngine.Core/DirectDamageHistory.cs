using System.Diagnostics.CodeAnalysis;

namespace NEngine.Core;

/// <summary>Reconciles ordinary direct/spool requests to source-bound weapon sampling and recorded turret geometry.
/// Geometry consistency is not a replay of the entire motion history. Fighter member and delayed/area delivery use other paths.</summary>
public static class DirectDamageHistory
{
    static void Need([DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_DIRECT_DAMAGE_HISTORY","Direct damage differs from its activation, source sample or turret result.");}
    public static void Validate(WorldState world,CombatEvent request,CombatEvent activation,ShipState source,AbilityState ability)
    {
        if(source.Fighter is not null||ability.Mechanism is not ("direct" or "spool"))return;
        var events=world.ModeEventJournal!.Events;
        Need(request.TimeUs==activation.TimeUs&&request.TargetId==activation.TargetId);
        Need(events.Count(e=>e.Kind=="DamageRequested"&&e.SourceId==request.SourceId&&e.CauseId==request.CauseId&&e.TargetId==request.TargetId)==1);
        var output=Sample(world,activation,source,ability);
        Need(output.ProducesRequest&&request.Amount==output.Amount&&request.Sequence>output.Sequence);
    }
    // Drone receivers cannot have jump-arrival protection. Ordinary direct plans therefore produce
    // one request on a hit (including zero damage), and no request on a miss.
    public static void ValidateDroneCompleteness(WorldState world,IReadOnlySet<string> targets)
    {
        Need(targets.All(id=>world.Ships.Any(s=>s.Id==id&&s.Drone is not null&&s.JumpCloak is null)));
        var events=world.ModeEventJournal!.Events;
        var activations=events.Where(e=>e.Kind=="Activated").ToArray();
        var counts=activations.GroupBy(e=>(e.SourceId,e.EntityId)).ToDictionary(g=>g.Key,g=>g.LongCount());
        foreach(var source in world.Ships.Where(s=>s.Fighter is null))foreach(var ability in source.Abilities.Where(a=>a.Mechanism is "direct" or "spool"))
            Need(ability.Activations==counts.GetValueOrDefault((source.Id,ability.Id)));
        foreach(var activation in activations.Where(e=>e.TargetId is not null&&targets.Contains(e.TargetId))){
            var source=NativeDroneRuntime.Historical(world,activation.Sequence).Ships.SingleOrDefault(s=>s.Id==activation.SourceId);
            var ability=source?.Abilities.SingleOrDefault(a=>a.Id==activation.EntityId);Need(source is not null&&ability is not null);
            if(source.Fighter is not null||ability.Mechanism is not ("direct" or "spool"))continue;
            var output=Sample(world,activation,source,ability);var cause=activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var requests=events.Where(e=>e.Kind=="DamageRequested"&&e.SourceId==source.Id&&e.CauseId==cause).ToArray();
            Need(requests.Length==(output.ProducesRequest?1:0));
            foreach(var request in requests)Need(request.TargetId==activation.TargetId&&request.TimeUs==activation.TimeUs&&request.Sequence>output.Sequence&&request.Amount==output.Amount);
            var resolutions=events.Where(e=>e.Kind=="LayeredDamageResolved"&&e.TargetId==activation.TargetId&&e.TimeUs==activation.TimeUs
                &&e.LayeredDamage?.Contributions.Any(c=>c.SourceId==source.Id&&c.CauseId==cause) is true).ToArray();
            Need(resolutions.Length==(output.ProducesRequest?1:0));
            if(output.ProducesRequest)Need(resolutions[0].Sequence>requests[0].Sequence&&resolutions[0].LayeredDamage!.Contributions.Count(c=>c.SourceId==source.Id&&c.CauseId==cause)==1);
            Need(!events.Any(e=>e.Kind=="DamageBlocked"&&e.SourceId==source.Id&&e.CauseId==cause));
        }
    }
    static (bool ProducesRequest,double Amount,long Sequence) Sample(WorldState world,CombatEvent activation,ShipState source,AbilityState ability)
    {
        Need(activation.TargetId is not null);
        var events=world.ModeEventJournal!.Events;
        var cause=activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var samples=events.Where(e=>e.Kind=="WeaponSampled"&&e.SourceId==source.Id&&e.CauseId==cause).ToArray();
        Need(samples.Length==1);var sampled=samples[0];var sample=sampled.Weapon;
        Need(sample is not null&&sampled.Sequence>activation.Sequence&&sampled.Sequence<=world.EventSequence&&sampled.TimeUs==activation.TimeUs
            &&sampled.EntityId==ability.Id&&sampled.TargetId==activation.TargetId&&sampled.Reason is null);
        var shots=events.Where(e=>e.Kind=="TurretResolved"&&e.SourceId==source.Id&&e.CauseId==cause).ToArray();
        Need(shots.Length==(ability.Turret is null?0:1));var shot=shots.FirstOrDefault()?.Turret;
        if(ability.Turret is not null)Need(shot is not null&&shot.SourceEffects is not null&&shot.SourceEffects.All(c=>c is not null));

        var history=NativeDroneRuntime.Historical(world,activation.Sequence);
        history=history with{TimeUs=activation.TimeUs,Ships=history.Ships.Select(s=>s with{CurrentModeId=NativeModeRuntime.At(world,s,activation.Sequence)}).ToList(),
            Effects=world.Effects.Where(e=>e.TargetId==source.Id&&(EffectSystem.WeaponEligible(e.Channel,ability)||e.CommandBurst is not null)
                &&e.StartEventSequence<activation.Sequence&&(e.EndEventSequence is null||e.EndEventSequence>=activation.Sequence)).Select(e=>e with{Status="active"}).ToList()};
        // Restore the already-recorded ranged-effect geometry before querying the same authoritative capability graph.
        var positions=new Dictionary<string,Vec3>(StringComparer.Ordinal);
        void Position(string id,Vec3 position){Need(position is not null);Need(!positions.TryGetValue(id,out var previous)||previous==position);WorldFactory.CheckVector(position);positions[id]=position;}
        foreach(var effect in history.Effects.Where(e=>e.FalloffMeters is not null)){
            var contributions=shot?.SourceEffects.Where(c=>c.EffectId==effect.Id).ToArray();Need(contributions is {Length:1});
            var range=contributions[0].RangeApplication;Need(range is not null&&range.TimeUs==activation.TimeUs);
            Position(effect.SourceId,range.SourcePosition);Position(source.Id,range.TargetPosition);
        }
        history=history with{Ships=history.Ships.Select(s=>positions.TryGetValue(s.Id,out var position)?s with{Position=position}:s).ToList()};
        var current=history.Ships.Single(s=>s.Id==source.Id);var stats=EffectSystem.Query(history,source.Id);
        var output=stats.Abilities[ability.Id];
        var reset=events.LastOrDefault(e=>e.Sequence<activation.Sequence&&e.Kind=="SpoolReset"&&e.SourceId==source.Id&&e.EntityId==ability.Id)?.Sequence??0;
        var prior=ability.SpoolSettings is null?0:events.Count(e=>e.Sequence>reset&&e.Sequence<activation.Sequence&&e.Kind=="WeaponSampled"&&e.SourceId==source.Id&&e.EntityId==ability.Id);
        var multiplier=Spooling.Multiplier(ability with{Spool=new(){CompletedCycles=prior}});
        var expected=new WeaponSample(ability.Damage,output.Damage,multiplier,AttributeEvaluator.Finite(output.Damage*multiplier),output.CycleUs,current.CurrentModeId,prior);
        Need(sample==expected&&sampled.Amount==expected.FinalDamage);
        if(shot is null)return (true,expected.FinalDamage,sampled.Sequence);
        var ev=shots[0];Need(ev.Sequence>sampled.Sequence&&ev.Sequence<=world.EventSequence&&ev.TimeUs==activation.TimeUs&&ev.EntityId==ability.Id&&ev.TargetId==activation.TargetId);
        Need(Wire.Hash(shot.SourceEffects)==Wire.Hash(stats.Contributions.Where(c=>EffectSystem.WeaponEligible(c.Channel,ability)).ToArray()));
        var chance=shot.Chance;Need(chance is not null&&output.Turret is not null);
        var expectedChance=TurretMath.Chance(chance.DistanceMeters,chance.AngularRadiansPerSecond,chance.TargetSignatureMeters,output.Range,output.Turret);
        var ordinal=events.Count(e=>e.Sequence<=activation.Sequence&&e.Kind=="Activated"&&e.SourceId==source.Id&&e.EntityId==ability.Id);
        var roll=TurretMath.Roll(expectedChance,TurretMath.Sample(world.Seed,source.Id,ability.Id,ordinal,activation.TargetId!),expected.FinalDamage) with{SourceEffects=shot.SourceEffects};
        Need(Wire.Hash(roll)==Wire.Hash(shot)&&ev.Amount==shot.AppliedBeforeResistances&&ev.Reason==(shot.Hit?shot.Wrecking?"WRECKING":"HIT":"MISS"));
        return (shot.Hit,shot.AppliedBeforeResistances,ev.Sequence);
    }
}
