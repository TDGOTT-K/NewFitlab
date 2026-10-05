using System.Diagnostics.CodeAnalysis;
namespace NEngine.Core;

public sealed record BrokenLock(string TargetId,long ReadyAtUs,double Progress,bool Completed,TargetLockTiming? Timing);
public sealed record BombLockbreakAttempt(long Sequence,long DetonationSequence,string BombId,string TargetId,long LaunchOrdinal,
    EcmApplication Application,double Draw,bool Applied,string? Rejection,IReadOnlyList<BrokenLock> LocksBefore,
    string RuleVersion=BombLockbreaking.RuleVersion)
{
    public IReadOnlyList<string> ClearedTargets=>Applied?LocksBefore.Select(l=>l.TargetId).ToArray():[];
}
public static class BombLockbreaking
{
    public const string RuleVersion="bomb-lockbreak-sampled-burst-v1";
    public const string DrawRule="bomb-lockbreak-v1";
    static void Require([DoesNotReturnIf(false)] bool b){if(!b)throw new EngineException("BOMB_LOCKBREAK_HISTORY","Invalid sampled lockbreaker history.");}
    static EcmReceiver Receiver(ShipState ship,CapabilitySnapshot caps){
        var receiver=ship.EcmReceiver??throw new EngineException("BOMB_LOCKBREAK_RECEIVER","Explicit burst receiver required.");
        var traces=caps.NativeGraphTraces;
        return traces is null?receiver:new(traces["ship/872"].Value==0,traces["ship/2253"].Value);
    }
    static EcmApplication Application(WorldState world,BombState bomb,ShipState target){
        var caps=EffectSystem.Query(world,target.Id);
        return EcmSystem.Calculate(bomb.DetonateAtUs,new(bomb.Body!.LockbreakerStrengths!,0),caps.SensorStrengths??throw new EngineException("BOMB_LOCKBREAK_RECEIVER","Explicit receiver sensor strengths required."),
            Receiver(target,caps),target.EffectResistances.GetValueOrDefault(EffectChannel.Ecm),target.EffectImmunities.Contains(EffectChannel.Ecm),bomb.Position,target.Position,bomb.Radius,
            caps.Contributions.Where(e=>SensorStrength.Manages(e.Channel)).OrderBy(e=>e.EffectId,StringComparer.Ordinal).ToArray());
    }
    public static BombLockbreakAttempt Capture(WorldState world,BombState bomb,ShipState target,long detonation){
        var sample=Application(world,bomb,target);var ordinal=world.NativeBombLaunches.Single(l=>l.Sequence==long.Parse(bomb.CauseId)).Ordinal;
        var draw=DeterministicRandom.EffectSample(world.Seed,bomb.SourceId,bomb.AbilityId,ordinal,DrawRule,target.Id);
        var reason=!sample.ReceiverAllowed||sample.ChannelImmune?"IMMUNE":draw>=sample.Chance?"CHANCE_FAILED":null;
        return new(0,detonation,bomb.Id,target.Id,ordinal,sample,draw,reason is null,reason,target.Locks.OrderBy(p=>p.Key,StringComparer.Ordinal)
            .Select(p=>new BrokenLock(p.Key,p.Value,target.LockProgress.GetValueOrDefault(p.Key),target.CompletedLocks.Contains(p.Key),target.LockTimings.GetValueOrDefault(p.Key))).ToArray());
    }
    static WorldState Restore(WorldState world,BombLockbreakAttempt attempt){
        var sample=attempt.Application;var relevant=world.Effects.Where(e=>e.TargetId==attempt.TargetId&&SensorStrength.Manages(e.Channel)&&e.StartEventSequence<attempt.DetonationSequence
            &&(e.EndEventSequence is null||e.EndEventSequence>attempt.DetonationSequence)).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
        Require(sample.TargetEffects is not null&&sample.TargetEffects.Select(e=>e.EffectId).SequenceEqual(relevant.Select(e=>e.Id)));
        var restored=new List<EffectState>();var positions=new Dictionary<string,Vec3>();
        foreach(var (effect,contribution) in relevant.Zip(sample.TargetEffects)){
            var range=contribution.RangeApplication;var percent=effect.Percent;
            if(effect.FalloffMeters is double falloff){
                Require(range is not null&&range.TimeUs==sample.TimeUs&&range.TargetPosition==sample.Geometry.TargetPosition
                    &&range==RangedEffects.Apply(sample.TimeUs,range.SourcePosition,range.TargetPosition,effect.Range,falloff,effect.Percent)
                    &&(!positions.TryGetValue(effect.SourceId,out var prior)||prior==range.SourcePosition));
                positions[effect.SourceId]=range.SourcePosition;percent=range.EffectivePercent;
            }else Require(range is null);
            Require(Wire.Hash(contribution)==Wire.Hash(new EffectContribution(effect.Id,effect.SourceId,effect.AbilityId,effect.Channel,percent,effect.ExpiresAtUs){RangeApplication=range}));
            restored.Add(effect with{Status="active",Percent=percent,FalloffMeters=null});
        }
        return NativeDroneRuntime.Historical(world,attempt.DetonationSequence) with{TimeUs=sample.TimeUs,Effects=restored};
    }
    public static void ValidateHistory(WorldState world){
        var attempts=world.BombLockbreakAttempts;
        Require(attempts is not null&&attempts.Count<=100000&&attempts.All(a=>a is not null&&a.Application is not null&&a.LocksBefore is not null)
            &&attempts.Select(a=>a.Sequence).Distinct().Count()==attempts.Count&&attempts.Select(a=>(a.BombId,a.TargetId)).Distinct().Count()==attempts.Count);
        foreach(var a in attempts){
            var bomb=world.Bombs.SingleOrDefault(b=>b.Id==a.BombId);var target=world.Ships.SingleOrDefault(s=>s.Id==a.TargetId);var sample=a.Application;
            Require(a.RuleVersion==RuleVersion&&bomb?.Body?.LockbreakerStrengths is not null&&bomb.Status=="detonated"&&target is not null&&sample.Geometry is not null
                &&a.DetonationSequence==bomb.LockbreakDetonationSequence&&a.Sequence>a.DetonationSequence&&a.Sequence<=world.EventSequence
                &&sample.TimeUs==bomb.DetonateAtUs&&sample.Geometry.SourcePosition==bomb.Position&&sample.Geometry.DistanceMeters<=bomb.Radius);
            var launch=world.NativeBombLaunches.Single(l=>l.Sequence==long.Parse(bomb.CauseId));Require(a.LaunchOrdinal==launch.Ordinal);
            var historical=Restore(world,a);var ship=historical.Ships.Single(s=>s.Id==a.TargetId);var caps=EffectSystem.Query(historical,a.TargetId);
            var expected=EcmSystem.Calculate(sample.TimeUs,new(bomb.Body.LockbreakerStrengths,0),caps.SensorStrengths!,Receiver(ship,caps),ship.EffectResistances.GetValueOrDefault(EffectChannel.Ecm),ship.EffectImmunities.Contains(EffectChannel.Ecm),
                bomb.Position,sample.Geometry.TargetPosition,bomb.Radius,sample.TargetEffects);
            var draw=DeterministicRandom.EffectSample(world.Seed,bomb.SourceId,bomb.AbilityId,launch.Ordinal,DrawRule,a.TargetId);
            var reason=!expected.ReceiverAllowed||expected.ChannelImmune?"IMMUNE":draw>=expected.Chance?"CHANCE_FAILED":null;
            Require(Wire.Hash(sample)==Wire.Hash(expected)&&a.Draw==draw&&a.Rejection==reason&&a.Applied==(reason is null));
            Require(a.LocksBefore.All(l=>l is not null&&world.Ships.Any(s=>s.Id==l.TargetId)&&l.TargetId!=a.TargetId&&l.ReadyAtUs>=0&&double.IsFinite(l.Progress)&&l.Progress is >=0 and <=1
                &&l.Completed==(l.ReadyAtUs<=sample.TimeUs)&&(!l.Completed||l.Progress==1))&&a.LocksBefore.Select(l=>l.TargetId).SequenceEqual(a.LocksBefore.Select(l=>l.TargetId).Distinct().Order(StringComparer.Ordinal)));
            foreach(var l in a.LocksBefore){
                Require((l.Timing is not null)==(target.Targeting is not null));
                if(l.Timing is {} t){Require(t.RuleVersion==TargetLocking.TimingVersion&&t.Sample.RuleVersion==TargetLocking.FormulaVersion&&t.Sample.SourceId==a.TargetId&&t.Sample.TargetId==l.TargetId
                    &&t.AnchoredAtUs>=0&&t.AnchoredAtUs<=sample.TimeUs&&t.ProgressAtAnchor is >=0 and <=1&&t.Sample.DurationSeconds==TargetLocking.Duration(t.Sample.ScanResolutionMm,t.Sample.SignatureRadiusMeters,t.Sample.DurationMultiplier)
                    &&TargetLocking.Deadline(t)==l.ReadyAtUs&&Math.Abs(TargetLocking.Progress(t,sample.TimeUs)-l.Progress)<1e-12);}
            }
        }
        foreach(var bomb in world.Bombs){
            var rows=attempts.Where(a=>a.BombId==bomb.Id).ToArray();Require(bomb.LockbreakTargetIds is not null&&bomb.LockbreakTargetIds.SequenceEqual(rows.Select(a=>a.TargetId).Order(StringComparer.Ordinal)));
            if(bomb.Status=="detonated"&&bomb.Body?.LockbreakerStrengths is not null)Require(bomb.LockbreakDetonationSequence>long.Parse(bomb.CauseId)&&bomb.LockbreakDetonationSequence<=world.EventSequence);
            else Require(bomb.LockbreakDetonationSequence is null&&bomb.LockbreakTargetIds.Count==0);
        }
    }
}
