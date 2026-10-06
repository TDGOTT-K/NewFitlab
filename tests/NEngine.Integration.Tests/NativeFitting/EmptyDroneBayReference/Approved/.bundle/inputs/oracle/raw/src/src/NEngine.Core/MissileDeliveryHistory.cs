using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace NEngine.Core;

/// <summary>Joins retained launch bodies and sampled missile application to actual damage batches.
/// Existing checkpoint launch validation remains authoritative; this is not a trajectory/target-motion replay.</summary>
public static class MissileDeliveryHistory
{
    static void Need([DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_MISSILE_DELIVERY_HISTORY","Missile lifecycle, sampled application and damage delivery do not agree.");}
    static bool TargetChannel(EffectChannel channel)=>channel is EffectChannel.SignatureRadius or EffectChannel.MaxSpeed or EffectChannel.Mass or EffectChannel.InertiaModifier or EffectChannel.Propulsion;
    // Reconstruct fitted receiver and effect membership at impact. Ranged effect positions remain
    // recorded evidence; this does not authenticate a trajectory or derive the recorded target speed.
    static void ValidateTarget(WorldState world,CombatEvent applied,MissileApplicationResult sample)
    {
        var history=NativeDroneRuntime.Historical(world,applied.Sequence) with{TimeUs=applied.TimeUs,
            Effects=world.Effects.Where(e=>e.TargetId==applied.TargetId&&TargetChannel(e.Channel)&&e.StartEventSequence<applied.Sequence
                &&(e.EndEventSequence is null||e.EndEventSequence>=applied.Sequence)).Select(e=>e with{Status="active"}).ToList()};
        var positions=new Dictionary<string,Vec3>(StringComparer.Ordinal);
        void Position(string id,Vec3 position){Need(position is not null);Need(!positions.TryGetValue(id,out var previous)||previous==position);WorldFactory.CheckVector(position);positions[id]=position;}
        foreach(var effect in history.Effects.Where(e=>e.FalloffMeters is not null)){
            var contributions=sample.TargetEffects.Where(c=>c.EffectId==effect.Id).ToArray();Need(contributions.Length==1);
            var range=contributions[0].RangeApplication;Need(range is not null&&range.TimeUs==applied.TimeUs);
            Position(effect.SourceId,range.SourcePosition);Position(effect.TargetId,range.TargetPosition);
        }
        history=history with{Ships=history.Ships.Select(s=>positions.TryGetValue(s.Id,out var position)?s with{Position=position}:s).ToList()};
        var receiver=EffectSystem.Query(history,applied.TargetId!);
        Need(sample.TargetSignatureMeters==receiver.SignatureRadiusMeters
            &&Wire.Hash(sample.TargetEffects)==Wire.Hash(receiver.Contributions.Where(c=>TargetChannel(c.Channel)).ToArray()));
    }
    public static void Validate(WorldState world,IReadOnlySet<string> targets)
    {
        var events=world.ModeEventJournal!.Events;
        var missiles=world.Missiles.Where(m=>m.TargetKind=="ship"&&targets.Contains(m.TargetId)).ToArray();
        Need(missiles.Select(m=>m.Id).Distinct(StringComparer.Ordinal).Count()==missiles.Length);
        var causes=new HashSet<(string Source,string Cause)>();
        foreach(var activation in events.Where(e=>e.Kind=="Activated"&&e.TargetId is not null&&targets.Contains(e.TargetId))){
            var source=NativeDroneRuntime.Historical(world,activation.Sequence).Ships.SingleOrDefault(s=>s.Id==activation.SourceId);
            var ability=source?.Abilities.SingleOrDefault(a=>a.Id==activation.EntityId);Need(source is not null&&ability is not null);
            if(ability.Mechanism!="missile")continue;
            var cause=activation.Sequence.ToString(CultureInfo.InvariantCulture);causes.Add((source.Id,cause));
            var launched=missiles.Where(m=>m.SourceId==source.Id&&m.ActivationId==cause).ToArray();
            Need(source.Fighter is null?launched.Length==1:launched.Length>0);
            var samples=events.Where(e=>e.Kind=="WeaponSampled"&&e.SourceId==source.Id&&e.CauseId==cause).ToArray();Need(samples.Length==1);
            var sampled=samples[0];var sample=sampled.Weapon;
            Need(sample is not null&&sampled.Sequence>activation.Sequence&&sampled.TimeUs==activation.TimeUs&&sampled.TargetId==activation.TargetId
                &&sampled.EntityId==ability.Id&&sampled.Reason is null&&sampled.Amount==sample.FinalDamage&&sample.BaseDamage==ability.Damage
                &&sample.PriorSpoolCycles>=0&&sample.SpoolMultiplier==Spooling.Multiplier(ability with{Spool=new(){CompletedCycles=sample.PriorSpoolCycles}})
                &&sample.ModeId==NativeModeRuntime.At(world,source,activation.Sequence)&&sample.FinalDamage==AttributeEvaluator.Finite(sample.ModeDamage*sample.SpoolMultiplier));
            foreach(var missile in launched){
                Need(double.IsFinite(missile.Damage)&&missile.Damage>=0&&missile.AbilityId==ability.Id&&missile.TargetId==activation.TargetId&&missile.LaunchedAtUs==activation.TimeUs
                    &&Wire.Hash(missile.DamageProfile)==Wire.Hash(ability.DamageProfile)&&missile.LaunchCycleUs==sample.CycleUs&&missile.LaunchSpoolCycles==sample.PriorSpoolCycles);
                if(source.Fighter is null)Need(missile.EmitterId is null&&missile.Damage==sample.FinalDamage);
            }
        }
        var impacts=new List<CombatEvent>();
        foreach(var missile in missiles){
            Need(missile.LaunchEffectIds is not null&&causes.Contains((missile.SourceId,missile.ActivationId)));
            var launch=events.Where(e=>e.Kind=="MissileLaunched"&&e.EntityId==missile.Id).ToArray();Need(launch.Length==1);
            var start=launch[0];Need(start.SourceId==missile.SourceId&&start.TargetId==missile.TargetId&&start.CauseId==missile.ActivationId
                &&start.TimeUs==missile.LaunchedAtUs&&start.Amount==missile.Damage&&start.Reason is null);
            var weapon=events.Single(e=>e.Kind=="WeaponSampled"&&e.SourceId==missile.SourceId&&e.CauseId==missile.ActivationId);Need(start.Sequence>weapon.Sequence);
            var ends=events.Where(e=>e.EntityId==missile.Id&&e.Kind is "MissileImpacted" or "MissileExpired" or "MissileTargetLost" or "ProjectileDestroyed").ToArray();
            var applications=events.Where(e=>e.Kind=="MissileApplicationResolved"&&e.EntityId==missile.Id).ToArray();
            Need(missile.Status is "inFlight" or "impacted" or "expired" or "targetLost" or "destroyed");
            Need(ends.Length==(missile.Status=="inFlight"?0:1));
            if(missile.Status=="inFlight"){Need(applications.Length==0&&world.TimeUs<missile.ExpiresAtUs&&missile.Hitpoints>0&&!missile.ReadyToImpact);continue;}
            var end=ends[0];Need(!missile.ReadyToImpact&&end.Sequence>start.Sequence&&end.TimeUs>=start.TimeUs&&end.TimeUs<=world.TimeUs&&end.TargetId==missile.TargetId);
            if(missile.Status!="impacted"){
                var kind=missile.Status=="expired"?"MissileExpired":missile.Status=="targetLost"?"MissileTargetLost":"ProjectileDestroyed";
                Need(end.Kind==kind&&end.Amount is null&&applications.Length==0);
                if(missile.Status=="destroyed")Need(end.SourceId is null&&end.Reason=="AOE"&&end.CauseId==missile.ActivationId&&missile.Hitpoints==0);
                else Need(end.SourceId==missile.SourceId&&end.Reason is null&&end.CauseId is null);
                if(missile.Status=="expired")Need(end.TimeUs==missile.ExpiresAtUs);
                continue;
            }
            Need(end.Kind=="MissileImpacted"&&end.SourceId==missile.SourceId&&end.CauseId==missile.ActivationId&&end.Reason is null&&end.TimeUs<missile.ExpiresAtUs);
            var amount=missile.Damage;
            Need(applications.Length==(missile.Application is null?0:1));
            if(missile.Application is not null){
                var applied=applications[0];var sample=applied.MissileApplication;
                Need(sample is not null&&sample.TargetEffects is not null&&sample.TargetEffects.All(c=>c is not null)&&sample.SourceEffectIds is not null&&sample.SourceEffectIds.SequenceEqual(missile.LaunchEffectIds));
                ValidateTarget(world,applied,sample);
                var expected=MissileMath.Apply(missile.Application,sample.TargetSignatureMeters,sample.TargetSpeedMetersPerSecond,missile.Damage)
                    with{TargetEffects=sample.TargetEffects,SourceEffectIds=sample.SourceEffectIds};
                Need(Wire.Hash(sample)==Wire.Hash(expected)&&applied.Sequence>start.Sequence&&applied.Sequence<end.Sequence&&applied.TimeUs==end.TimeUs
                    &&applied.SourceId==missile.SourceId&&applied.TargetId==missile.TargetId&&applied.CauseId==missile.ActivationId&&applied.Amount==expected.AppliedBeforeResistances&&applied.Reason==expected.LimitingFactor);
                amount=expected.AppliedBeforeResistances;
            }
            Need(end.Amount==amount);impacts.Add(end);
        }
        foreach(var launch in events.Where(e=>e.Kind=="MissileLaunched"&&e.TargetId is not null&&targets.Contains(e.TargetId)))Need(missiles.Any(m=>m.Id==launch.EntityId));
        var requests=events.Where(e=>e.Kind=="DamageRequested"&&e.TargetId is not null&&targets.Contains(e.TargetId)&&e.SourceId is not null&&e.CauseId is not null&&causes.Contains((e.SourceId,e.CauseId))).ToArray();
        var groups=impacts.GroupBy(e=>(e.SourceId,e.CauseId,e.TargetId,e.TimeUs)).ToDictionary(g=>g.Key,g=>g.OrderBy(e=>e.Sequence).ToArray());
        Need(requests.Length==impacts.Count);
        foreach(var group in requests.GroupBy(e=>(e.SourceId,e.CauseId,e.TargetId,e.TimeUs))){
            Need(groups.TryGetValue(group.Key,out var delivered));var rows=group.OrderBy(e=>e.Sequence).ToArray();Need(delivered.Length==rows.Length);
            for(var i=0;i<rows.Length;i++)Need(rows[i].Sequence>delivered[i].Sequence&&rows[i].Amount==delivered[i].Amount);
            var resolutions=events.Where(e=>e.Kind=="LayeredDamageResolved"&&e.TargetId==group.Key.TargetId&&e.TimeUs==group.Key.TimeUs
                &&e.LayeredDamage?.Contributions.Any(c=>c.SourceId==group.Key.SourceId&&c.CauseId==group.Key.CauseId) is true).ToArray();
            Need(resolutions.Length==1&&resolutions[0].Sequence>rows[^1].Sequence
                &&resolutions[0].LayeredDamage!.Contributions.Count(c=>c.SourceId==group.Key.SourceId&&c.CauseId==group.Key.CauseId)==rows.Length);
        }
    }
}
