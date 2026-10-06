using System.Text.Json.Serialization;
using System.Diagnostics.CodeAnalysis;

namespace NEngine.Core;

public sealed record CapacitorBoundary([property:JsonRequired] string EntityId,[property:JsonRequired] double Amount,
    [property:JsonRequired] RechargeState? Recharge,[property:JsonRequired] bool Destroyed,[property:JsonRequired] IReadOnlyList<string> AbilityIds);
public sealed record CapacitorLedgerSnapshot([property:JsonRequired] long TimeUs,[property:JsonRequired] long EventSequence,
    [property:JsonRequired] IReadOnlyList<CapacitorBoundary> Entities,[property:JsonRequired] string Version=CapacitorAccounting.Version)
{
    [JsonRequired] public string ResourceRuleVersion { get; init; }=ResourceSystem.RuleVersion;
    [JsonRequired] public string EnergyRuleVersion { get; init; }=EnergySystem.RuleVersion;
}
public sealed record CapacitorCurveSegment(string EntityId,long StartUs,long EndUs,double Before,double After,RechargeState? Curve)
{
    public double NaturalRecharge=>After-Before;
}
public sealed record CapacitorLedgerChange(long Sequence,long TimeUs,string EntityId,string Kind,double Before,double After,double? ActivationCost=null)
{
    public double Delta=>After-Before;
}
public sealed record CapacitorEntityLedger(string EntityId,double OpeningAmount,double ClosingAmount,double NaturalRecharge,
    double ActivationSpent,double ActivationDelta,double EnergyDelta,double CapacityDelta,double ReconstructedClosing,double RoundingResidual)
{
    public double WarpSpent { get; init; }
    public double WarpDelta { get; init; }
}
public sealed record CapacitorAccountingReport(string Version,long StartUs,long EndUs,long StartSequenceExclusive,long EndSequenceInclusive,
    string StartSnapshotHash,string EndSnapshotHash,string EventHash,IReadOnlyList<CapacitorCurveSegment> Curves,
    IReadOnlyList<CapacitorLedgerChange> Changes,IReadOnlyList<CapacitorEntityLedger> Entities,
    string Scope="complete_current_capacitor_write_paths_reconciled_to_boundaries_not_world_authentication_or_counterfactuals");

/// <summary>Reconstructs existing capacitor writes; never infers recharge from a net unexplained difference.</summary>
public static class CapacitorAccounting
{
    public const string Version="capacitor-ledger-v5";
    static void Require([DoesNotReturnIf(false)] bool value){if(!value)throw new EngineException("CAPACITOR_ACCOUNTING","Incomplete or inconsistent capacitor history.");}
    static void Same(double actual,double expected)=>Require(double.IsFinite(actual)&&actual==expected);
    public static CapacitorLedgerSnapshot Capture(WorldState world){
        var snapshot=new CapacitorLedgerSnapshot(world.TimeUs,world.EventSequence,world.Ships.OrderBy(s=>s.Id,StringComparer.Ordinal)
            .Select(s=>new CapacitorBoundary(s.Id,s.Capacitor,s.CapacitorRecharge is null?null:Wire.Clone(s.CapacitorRecharge),s.Destroyed,s.Abilities.Select(a=>a.Id).Order(StringComparer.Ordinal).ToArray())).ToArray());
        Validate(snapshot);return snapshot;
    }
    static void Validate(CapacitorLedgerSnapshot snapshot){
        Require(snapshot.Version==Version&&snapshot.ResourceRuleVersion==ResourceSystem.RuleVersion&&snapshot.EnergyRuleVersion==EnergySystem.RuleVersion
            &&snapshot.TimeUs>=0&&snapshot.EventSequence>=0&&snapshot.Entities is not null);
        Require(snapshot.Entities.All(e=>e is not null));
        Require(snapshot.Entities.Select(e=>e.EntityId).Distinct().Count()==snapshot.Entities.Count);
        foreach(var entity in snapshot.Entities){
            Require(!string.IsNullOrWhiteSpace(entity.EntityId)&&double.IsFinite(entity.Amount)&&entity.Amount>=0&&entity.AbilityIds is not null
                &&entity.AbilityIds.All(id=>!string.IsNullOrWhiteSpace(id))&&entity.AbilityIds.Distinct().Count()==entity.AbilityIds.Count);
            if(entity.Recharge is {} r){
                Require(r.Definition is not null&&double.IsFinite(r.AnchorAmount)&&r.AnchorAmount>=0&&r.AnchorAmount<=r.Capacity&&r.AnchorUs>=0&&r.AnchorUs<=snapshot.TimeUs
                    &&entity.Destroyed==(r.StoppedAtUs is not null)&&!(r.StoppedAtUs is long stopped&&(stopped<r.AnchorUs||stopped>snapshot.TimeUs)));
                _=Dogma.RechargeMath.Rate(r.Definition.Capacity,r.Definition.RechargeSeconds,0);
                _=Dogma.RechargeMath.Rate(r.Capacity,r.RechargeSeconds,0);
                if(r.Timing is {} t){Require(r.Definition.Capacity>0);RechargeTimingSystem.ValidateSample(t,r.AnchorUs,snapshot.TimeUs,snapshot.EventSequence);}
                Same(r.At(snapshot.TimeUs),entity.Amount);
            }
        }
    }
    sealed class Cursor(CapacitorBoundary boundary,long time){
        public CapacitorBoundary State=boundary;
        public long Time=time;
    }
    public static CapacitorAccountingReport Analyze(CapacitorLedgerSnapshot opening,CapacitorLedgerSnapshot closing,IReadOnlyList<CombatEvent> events){
        Validate(opening);Validate(closing);Require(closing.TimeUs>=opening.TimeUs&&closing.EventSequence>=opening.EventSequence);
        var start=Wire.Clone(opening);var end=Wire.Clone(closing);
        Require(start.Entities.Select(e=>e.EntityId).Order(StringComparer.Ordinal).SequenceEqual(end.Entities.Select(e=>e.EntityId).Order(StringComparer.Ordinal)));
        // Also checks contiguous event sequence, timestamps, energy inputs and same-segment payment links.
        var energyReport=EnergyAccounting.Analyze(events,start.EventSequence,end.EventSequence,start.TimeUs,end.TimeUs);
        var cursors=start.Entities.ToDictionary(e=>e.EntityId,e=>new Cursor(e,start.TimeUs),StringComparer.Ordinal);
        var curves=new List<CapacitorCurveSegment>();var changes=new List<CapacitorLedgerChange>();
        Cursor Get(string? id){Require(id is not null&&cursors.ContainsKey(id));return cursors[id!];}
        void Advance(Cursor cursor,long time){
            Require(time>=cursor.Time);if(time==cursor.Time)return;
            var before=cursor.State.Amount;var after=cursor.State.Recharge?.At(time)??before;Require(double.IsFinite(after)&&after>=before);
            curves.Add(new(cursor.State.EntityId,cursor.Time,time,before,after,cursor.State.Recharge));
            cursor.State=cursor.State with{Amount=after};cursor.Time=time;
        }
        void Set(Cursor cursor,double amount,long time,bool reanchor){
            Require(double.IsFinite(amount)&&amount>=0&&(cursor.State.Recharge is null||amount<=cursor.State.Recharge.Capacity));
            cursor.State=cursor.State with{Amount=amount,Recharge=reanchor&&cursor.State.Recharge is {} r?r with{AnchorAmount=amount,AnchorUs=time}:cursor.State.Recharge};
        }
        foreach(var e in events){
            Require((e.Kind=="RechargeTimingChanged")== (e.RechargeTiming is not null));
            Require((e.Kind is "WarpPaid" or "WarpPaymentRejected")== (e.WarpPayment is not null));
            if(e.Kind=="SpatialDeparture"&&e.SpatialTrip is {} trip&&WarpPayment.Enabled(trip.Plan)){
                var paid=events.FirstOrDefault(x=>x.Sequence==e.Sequence-1);Require(paid is not null&&paid.Kind=="WarpPaid"&&paid.SourceId==e.SourceId&&paid.EntityId==e.EntityId&&Wire.Hash(paid.WarpPayment)==Wire.Hash(e.SpatialTrip.Payment));
            }
            if(e.WarpPayment is {} payment){
                var cursor=Get(e.SourceId);Advance(cursor,e.TimeUs);
                Require(!cursor.State.Destroyed&&payment.Budget?.Input is not null&&payment.RuleVersion==WarpPayment.RuleVersion&&payment.ShipId==e.SourceId&&payment.TripId==e.EntityId&&payment.TimeUs==e.TimeUs&&payment.Sequence==e.Sequence);
                Require(Wire.Hash(WarpCapacitor.Calculate(payment.Budget.Input))==Wire.Hash(payment.Budget));Same(payment.Budget.Input.AvailableGJ,cursor.State.Amount);
                Require(payment.Paid==(e.Kind=="WarpPaid"));
                var before=cursor.State.Amount;Same(payment.AfterGJ,payment.Paid?payment.Budget.ProjectedRemainingGJ:before);
                if(payment.Paid){
                    var departure=events.FirstOrDefault(x=>x.Sequence==e.Sequence+1);Require(departure is not null&&departure.Kind=="SpatialDeparture"&&departure.SourceId==e.SourceId&&departure.EntityId==e.EntityId&&departure.TimeUs==e.TimeUs&&departure.SpatialTrip is not null);
                    WarpPayment.ValidateRecord(departure!.SpatialTrip!);Require(Wire.Hash(departure.SpatialTrip!.Payment)==Wire.Hash(payment));
                    Require(e.Amount==payment.Budget.ProjectedSpentGJ&&e.Reason==WarpPayment.RuleVersion);Set(cursor,payment.AfterGJ,e.TimeUs,before!=payment.AfterGJ);changes.Add(new(e.Sequence,e.TimeUs,cursor.State.EntityId,"warp",before,payment.AfterGJ));}
                else{
                    Require(e.Amount is null&&e.SpatialTrip is not null&&e.Reason==PartialWarp.Rejection(e.SpatialTrip.Plan,payment));
                    WarpPayment.ValidateRecord(e.SpatialTrip!);Require(Wire.Hash(e.SpatialTrip!.Payment)==Wire.Hash(payment));
                }
            }
            if(e.Kind=="HackingStarted"){
                var hack=e.Hacking;var cursor=Get(e.SourceId);Advance(cursor,e.TimeUs);
                Require(hack is not null&&!cursor.State.Destroyed&&hack.EntityId==e.SourceId&&hack.Id==e.EntityId&&hack.CommandId==e.CauseId
                    &&hack.StartSequence==e.Sequence&&hack.StartedAtUs==e.TimeUs&&hack.Status=="active"
                    &&e.Amount==hack.Sample.CapacitorCostGJ&&double.IsFinite(hack.Sample.CapacitorCostGJ)&&hack.Sample.CapacitorCostGJ>=0&&hack.Sample.CapacitorCostGJ<=cursor.State.Amount);
                var spent=hack!.Sample.CapacitorCostGJ;var before=cursor.State.Amount;
                Set(cursor,before-spent,e.TimeUs,spent!=0);changes.Add(new(e.Sequence,e.TimeUs,cursor.State.EntityId,"activation",before,cursor.State.Amount,spent));
            }else if(e.Kind=="CollectionStarted"&&e.Collection is {ModuleId:not null} mining){
                var cursor=Get(e.SourceId);Advance(cursor,e.TimeUs);
                Require(!cursor.State.Destroyed&&mining.DroneId==e.SourceId&&mining.SiteId==e.TargetId&&mining.Id==e.EntityId
                    &&mining.StartSequence==e.Sequence&&mining.StartedAtUs==e.TimeUs&&mining.Status=="pending"
                    &&mining.Command.Kind=="Collect"&&mining.Command.EntityId==e.SourceId&&mining.Command.AbilityId==mining.ModuleId
                    &&mining.Command.TargetId==e.TargetId&&mining.Command.CommandId==e.CauseId
                    &&mining.CapacitorCostGJ is double cost&&double.IsFinite(cost)&&cost>=0&&cost<=cursor.State.Amount);
                var spent=mining.CapacitorCostGJ!.Value;var before=cursor.State.Amount;
                Set(cursor,before-spent,e.TimeUs,spent!=0);changes.Add(new(e.Sequence,e.TimeUs,cursor.State.EntityId,"activation",before,cursor.State.Amount,spent));
            }else if(e.Kind=="Activated"){
                var cursor=Get(e.SourceId);Advance(cursor,e.TimeUs);Require(!cursor.State.Destroyed&&e.EntityId is not null&&cursor.State.AbilityIds.Contains(e.EntityId));
                Require(e.Amount is double cost&&double.IsFinite(cost)&&cost>=0&&cost<=cursor.State.Amount);var spent=e.Amount!.Value;var before=cursor.State.Amount;
                Set(cursor,before-spent,e.TimeUs,spent!=0);changes.Add(new(e.Sequence,e.TimeUs,cursor.State.EntityId,"activation",before,cursor.State.Amount,spent));
            }else if(e.Kind=="EnergyResolved"){
                var energy=e.Energy!;var source=Get(energy.SourceId);var target=Get(energy.TargetId);Advance(source,e.TimeUs);Advance(target,e.TimeUs);
                var unused=energy.Inputs!.SourceResourcePolicy=="unused_native_fighter_neutralizer";
                Require(!source.State.Destroyed&&!target.State.Destroyed&&target.State.Recharge is not null
                    &&(unused?source.State.Recharge is null&&source.State.Amount==0:source.State.Recharge is not null));
                Same(source.State.Amount,energy.SourceBefore);Same(target.State.Amount,energy.TargetBefore);
                Same(source.State.Recharge?.Capacity??0,energy.Inputs.SourceCapacity);Same(target.State.Recharge!.Capacity,energy.Inputs.TargetCapacity);
                foreach(var delta in energy.Deltas){var cursor=Get(delta.EntityId);var before=cursor.State.Amount;
                    Set(cursor,delta.After,e.TimeUs,delta.After!=before);changes.Add(new(e.Sequence,e.TimeUs,delta.EntityId,"energy:"+energy.Operation,before,delta.After));}
            }else if(e.Kind=="DetachedEnergyResolved"){
                var result=e.DetachedEnergy!.Outcome;var target=Get(result.TargetId);Advance(target,e.TimeUs);
                Require(!target.State.Destroyed&&target.State.Recharge is not null);Same(target.State.Amount,result.BeforeGj);Same(target.State.Recharge!.Capacity,result.CapacityGj);
                Set(target,result.AfterGj,e.TimeUs,result.AfterGj!=result.BeforeGj);changes.Add(new(e.Sequence,e.TimeUs,result.TargetId,"energy:detached-neutralize",result.BeforeGj,result.AfterGj));
            }else if(e.Kind=="RechargeTimingChanged"){
                var change=e.RechargeTiming!;Require(change.Resource is "capacitor" or "shield");if(change.Resource=="shield")continue;
                var cursor=Get(e.SourceId);Advance(cursor,e.TimeUs);var r=cursor.State.Recharge;
                Require(!cursor.State.Destroyed&&r is not null&&r.Definition.Capacity>0&&e.TargetId==e.SourceId&&e.EntityId=="capacitor"&&e.Reason==ResourceSystem.RuleVersion
                    &&change.Timing.TimeUs==e.TimeUs&&change.Timing.EventSequence==e.Sequence&&change.Timing.RuleVersion==ResourceSystem.RuleVersion&&change.Timing.CapacityPolicy==RechargeTimingSystem.CapacityPolicy);
                Same(change.BeforeAmount,cursor.State.Amount);Same(change.BeforeCapacity,r!.Capacity);Same(change.BeforeSeconds,r.RechargeSeconds);
                RechargeTimingSystem.ValidateSample(change.Timing,e.TimeUs,e.TimeUs,e.Sequence);
                RechargeTimingSystem.ValidateSeconds(change.Timing.Seconds);var after=RechargeTimingSystem.TransitionAmount(cursor.State.Amount,r.Capacity,change.Timing.Capacity);
                Same(change.Amount,after);Require(e.Amount is not null);Same(e.Amount!.Value,after);
                changes.Add(new(e.Sequence,e.TimeUs,cursor.State.EntityId,"capacity",cursor.State.Amount,after));
                cursor.State=cursor.State with{Amount=after,Recharge=r with{AnchorAmount=after,AnchorUs=e.TimeUs,Timing=Wire.Clone(change.Timing)}};
            }else if(e.Kind=="ShipDestroyed"||e.Kind=="DroneStateChanged"&&e.Drone is {Current:"destroyed",Reason:"CARRIER_LOST_IN_BAY"}
                ||e.Kind=="FighterStateChanged"&&e.Fighter is {Current:"destroyed",Reason:"CARRIER_LOST_IN_BAY"}){
                var cursor=Get(e.TargetId);Advance(cursor,e.TimeUs);Require(!cursor.State.Destroyed);
                if(e.Kind!="ShipDestroyed"){
                    var owner=e.Drone?.OwnerId??e.Fighter!.OwnerId;var entity=e.Drone?.DroneId??e.Fighter!.SquadronId;
                    Require(e.TargetId==entity&&e.SourceId==owner&&Get(owner).State.Destroyed&&e.Reason=="CARRIER_LOST_IN_BAY");
                }
                cursor.State=cursor.State with{Destroyed=true,Recharge=cursor.State.Recharge is {} r?r with{StoppedAtUs=e.TimeUs}:null};
                changes.Add(new(e.Sequence,e.TimeUs,cursor.State.EntityId,"stopped",cursor.State.Amount,cursor.State.Amount));
            }
        }
        var totals=new List<CapacitorEntityLedger>();
        foreach(var close in end.Entities){
            var cursor=Get(close.EntityId);Advance(cursor,end.TimeUs);Same(cursor.State.Amount,close.Amount);
            Require(cursor.State.Destroyed==close.Destroyed&&Wire.Hash(cursor.State.Recharge)==Wire.Hash(close.Recharge)
                &&cursor.State.AbilityIds.Order(StringComparer.Ordinal).SequenceEqual(close.AbilityIds.Order(StringComparer.Ordinal)));
            var initial=start.Entities.Single(e=>e.EntityId==close.EntityId).Amount;var rows=changes.Where(c=>c.EntityId==close.EntityId).ToArray();
            var natural=curves.Where(c=>c.EntityId==close.EntityId).Sum(c=>c.NaturalRecharge);var cost=rows.Sum(c=>c.ActivationCost??0);
            var paidDelta=rows.Where(c=>c.Kind=="activation").Sum(c=>c.Delta);var energy=rows.Where(c=>c.Kind.StartsWith("energy:",StringComparison.Ordinal)).Sum(c=>c.Delta);
            var warp=rows.Where(c=>c.Kind=="warp").Sum(c=>c.Delta);
            var capacity=rows.Where(c=>c.Kind=="capacity").Sum(c=>c.Delta);var reconstructed=initial+natural+paidDelta+energy+capacity+warp;var residual=close.Amount-reconstructed;
            Require(new[]{natural,cost,paidDelta,energy,capacity,reconstructed,residual}.All(double.IsFinite)&&Math.Abs(residual)<=1e-8*Math.Max(1,Math.Abs(close.Amount)));
            totals.Add(new(close.EntityId,initial,close.Amount,natural,cost,paidDelta,energy,capacity,reconstructed,residual){WarpSpent=-warp,WarpDelta=warp});
        }
        return new(Version,start.TimeUs,end.TimeUs,start.EventSequence,end.EventSequence,Wire.Hash(start),Wire.Hash(end),energyReport.EventHash,curves,changes,totals);
    }
}
