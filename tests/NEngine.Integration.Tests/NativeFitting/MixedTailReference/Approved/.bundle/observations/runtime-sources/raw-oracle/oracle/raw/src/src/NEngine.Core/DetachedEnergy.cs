using System.Diagnostics.CodeAnalysis;

namespace NEngine.Core;

// Attribution is independent of a living source or a source capacitor account.
public sealed record DetachedEnergyOrigin(string EntityId,string SourceId,string AbilityId,long LaunchSequence,long LaunchedAtUs,
    long TimeUs,Vec3 Position,double RadiusMeters,double RequestedGj,string Policy);
public sealed record DetachedEnergyOutcome(DetachedEnergyOrigin Origin,string TargetId,Vec3 TargetPosition,double CapacityGj,
    double BeforeGj,double AfterGj,EnergyWarfareApplication Warfare,string? Reason,string RuleVersion=DetachedEnergy.RuleVersion)
{
    public double AppliedGj=>BeforeGj-AfterGj;
}
public sealed record DetachedEnergyReceipt(long Sequence,long DetonationSequence,DetachedEnergyOutcome Outcome);

public static class DetachedEnergy
{
    public const string RuleVersion="detached-neutralization-v1";
    public const string Policy="void-point-full-neutralization-experiment-v1";
    static void Require([DoesNotReturnIf(false)] bool condition){if(!condition)throw new EngineException("DETACHED_ENERGY","Invalid detached neutralization evidence.");}
    static void Near(double a,double b)=>Require(double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-9*Math.Max(1,Math.Abs(b)));
    public static DetachedEnergyOrigin Origin(BombState bomb)=>new(bomb.Id,bomb.SourceId,bomb.AbilityId,long.Parse(bomb.CauseId,System.Globalization.CultureInfo.InvariantCulture),
        bomb.LaunchedAtUs,bomb.DetonateAtUs,bomb.Position,bomb.Radius,bomb.Body!.NeutralizationGj!.Value,Policy);
    public static void ValidateOrigin(DetachedEnergyOrigin p){
        Require(p is not null&&p.Policy==Policy&&!string.IsNullOrWhiteSpace(p.EntityId)&&!string.IsNullOrWhiteSpace(p.SourceId)&&!string.IsNullOrWhiteSpace(p.AbilityId));
        Require(p!.LaunchSequence>0&&p.EntityId=="bomb-"+p.LaunchSequence&&p.LaunchedAtUs>=0&&p.TimeUs>p.LaunchedAtUs);
        Require(double.IsFinite(p.RequestedGj)&&p.RequestedGj is >0 and <=1e9&&double.IsFinite(p.RadiusMeters)&&p.RadiusMeters is >0 and <=1e9);
        WorldFactory.CheckVector(p.Position);
    }
    public static void Verify(DetachedEnergyOutcome r){
        Require(r is not null&&r.RuleVersion==RuleVersion&&r.Warfare is not null);ValidateOrigin(r!.Origin);WorldFactory.CheckVector(r.TargetPosition);
        Require(!string.IsNullOrWhiteSpace(r.TargetId)&&double.IsFinite(r.CapacityGj)&&r.CapacityGj>=0&&double.IsFinite(r.BeforeGj)&&r.BeforeGj>=0&&r.BeforeGj<=r.CapacityGj);
        Require(double.IsFinite(r.AfterGj)&&r.AfterGj>=0&&r.AfterGj<=r.BeforeGj&&(r.TargetPosition-r.Origin.Position).Length()<=r.Origin.RadiusMeters);
        var w=r.Warfare;EnergyWarfare.Validate(w.Multiplier);
        var effective=r.Origin.RequestedGj*w.Multiplier;var applied=Math.Min(r.BeforeGj,effective);
        Near(r.AfterGj,r.BeforeGj-applied);Near(w.AfterResistance,effective);Near(w.Resisted,r.Origin.RequestedGj-effective);
        Near(w.ResourceLimited,effective-applied);Near(w.RangeRejected,0);Near(w.ConditionRejected,0);
        Require(r.Reason==(w.Multiplier==0?"ENERGY_WARFARE_BLOCKED":r.BeforeGj==0?"TARGET_EMPTY":null));
        Require(w.RuleVersion==EnergySystem.RuleVersion&&w.Trace is not null&&w.Trace.Key=="target/energyWarfareReceived"&&w.Trace.Final.Unit=="scalar");Near(w.Trace!.Final.Value,w.Multiplier);
        Require(w.EffectIds is not null&&w.EffectIds.All(id=>!string.IsNullOrWhiteSpace(id))&&w.EffectIds.Distinct().Count()==w.EffectIds.Count);
        if(w.NativeTrace is {} n){Require(n.Key=="ship/2045"&&n.AttributeId==2045&&n.UnitId==108);Near(n.Value,w.Multiplier);}
    }
    public static DetachedEnergyOutcome Resolve(WorldState world,DetachedEnergyOrigin origin,ShipState target){
        ValidateOrigin(origin);
        if(origin.TimeUs!=world.TimeUs||!DroneSystem.InSpace(target)||target.CapacitorRecharge is null)
            throw new EngineException("DETACHED_ENERGY_TARGET","A present receiver with an explicit capacitor definition is required.");
        var receiver=EffectSystem.Query(world,target.Id);var multiplier=receiver.EnergyWarfareMultiplier;EnergyWarfare.Validate(multiplier);
        var before=target.Capacitor;var effective=origin.RequestedGj*multiplier;var applied=Math.Min(before,effective);
        var warfare=new EnergyWarfareApplication(multiplier,effective,origin.RequestedGj-effective,0,effective-applied,
            receiver.Attributes["target/energyWarfareReceived"],receiver.NativeGraphTraces?.GetValueOrDefault("ship/2045"),
            receiver.Contributions.Where(e=>e.Channel==EffectChannel.EnergyWarfareReceived).Select(e=>e.EffectId).ToArray());
        var result=new DetachedEnergyOutcome(origin,target.Id,target.Position,target.CapacitorRecharge.Capacity,before,before-applied,warfare,
            multiplier==0?"ENERGY_WARFARE_BLOCKED":before==0?"TARGET_EMPTY":null);
        Verify(result);ResourceSystem.SetCapacitor(target,result.AfterGj,world.TimeUs);return result;
    }
    public static void ValidateHistory(WorldState world){
        var receipts=world.DetachedEnergyDeliveries;
        Require(receipts is not null&&receipts.Count<=100000&&receipts.All(r=>r is not null&&r.Outcome is not null&&r.Outcome.Origin is not null)&&receipts.Select(r=>r.Sequence).Distinct().Count()==receipts.Count);
        Require(receipts!.Select(r=>(r.Outcome.Origin.EntityId,r.Outcome.TargetId)).Distinct().Count()==receipts.Count);
        foreach(var r in receipts){
            Verify(r.Outcome);var o=r.Outcome;var bomb=world.Bombs.SingleOrDefault(b=>b.Id==o.Origin.EntityId);
            Require(bomb?.Body?.NeutralizationGj is not null&&bomb.Status=="detonated"&&bomb.EnergyDetonationSequence==r.DetonationSequence
                &&r.DetonationSequence>o.Origin.LaunchSequence&&r.Sequence>r.DetonationSequence&&r.Sequence<=world.EventSequence);
            Require(Wire.Hash(Origin(bomb!))==Wire.Hash(o.Origin)&&world.Ships.Any(s=>s.Id==o.TargetId));
            var effects=world.Effects.Where(e=>e.TargetId==o.TargetId&&e.StartEventSequence<r.Sequence&&(e.EndEventSequence is null||e.EndEventSequence>=r.Sequence)).Select(e=>e with{Status="active"}).ToList();
            var historical=NativeDroneRuntime.Historical(world,r.Sequence) with{TimeUs=o.Origin.TimeUs,Effects=effects};
            var receiver=EffectSystem.Query(historical,o.TargetId);
            Require(Wire.Hash(receiver.Attributes["target/energyWarfareReceived"])==Wire.Hash(o.Warfare.Trace)
                &&Wire.Hash(receiver.NativeGraphTraces?.GetValueOrDefault("ship/2045"))==Wire.Hash(o.Warfare.NativeTrace));
            Require(receiver.Contributions.Where(e=>e.Channel==EffectChannel.EnergyWarfareReceived).Select(e=>e.EffectId).SequenceEqual(o.Warfare.EffectIds));
        }
        foreach(var bomb in world.Bombs){
            var rows=receipts.Where(r=>r.Outcome.Origin.EntityId==bomb.Id).ToArray();
            Require(bomb.EnergyTargetIds is not null&&bomb.EnergyTargetIds.SequenceEqual(rows.Select(r=>r.Outcome.TargetId).Order(StringComparer.Ordinal)));
            if(bomb.Status=="detonated"&&bomb.Body?.NeutralizationGj is not null)
                Require(bomb.EnergyDetonationSequence>long.Parse(bomb.CauseId)&&bomb.EnergyDetonationSequence<=world.EventSequence);
            else Require(bomb.EnergyDetonationSequence is null&&bomb.EnergyTargetIds.Count==0);
        }
    }
}
