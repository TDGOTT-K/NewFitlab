using System.Globalization;
using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record EnergyReceipt(long Sequence,long TimeUs,long ActivationSequence,double ActivationCost,EnergyOutcome Outcome,
    [property:JsonRequired] EnergyLimits Limits);
public sealed record EnergyEntityTotal(string EntityId,double ActivationSpent,double OperationDelta,double RecordedDelta);
public sealed record EnergyAccountingReport(string Version,long StartSequenceExclusive,long EndSequenceInclusive,long StartUs,long EndUs,
    string EventHash,IReadOnlyList<EnergyReceipt> Operations,IReadOnlyList<EnergyEntityTotal> Entities,
    string Scope="resolved_energy_operations_and_declared_activation_waves_costs_counted_once_per_activation_detached_deliveries_exclude_launch_costs_excludes_recharge_capacity_changes_and_counterfactuals")
{ public IReadOnlyList<DetachedEnergyReceipt> DetachedOperations { get; init; } = []; }

/// <summary>Rechecks recorded inputs with the same pure limit calculation used at delivery.</summary>
public static class EnergyAccounting
{
    public const string Version="energy-ledger-v9";
    static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool value){if(!value)throw new EngineException("ENERGY_ACCOUNTING","Incomplete or inconsistent energy evidence.");}
    static void Near(double actual,double expected)=>Require(double.IsFinite(actual)&&double.IsFinite(expected)&&Math.Abs(actual-expected)<=1e-9*Math.Max(1,Math.Abs(expected)));
    public static EnergyLimits Verify(EnergyOutcome outcome)
    {
        var r=outcome;Require(r.Inputs is not null&&r.Scope is "post_activation_payment_energy_phase" or NativeBurstProjector.EnergyScope);var input=r.Inputs!;
        try{input.Validate();}catch(EngineException){throw new EngineException("ENERGY_ACCOUNTING","Invalid captured energy inputs.");}
        Require(new[]{r.Requested,r.ReceiverBonus,r.Applied,r.Unapplied,r.SourceBefore,r.SourceAfter,r.TargetBefore,r.TargetAfter,r.Generated,r.Destroyed}.All(x=>double.IsFinite(x)&&x>=0));
        Require(r.Generated<=r.Applied&&r.Destroyed<=r.Applied
            &&r.SourceBefore<=input.SourceCapacity&&r.SourceAfter<=input.SourceCapacity&&r.TargetBefore<=input.TargetCapacity&&r.TargetAfter<=input.TargetCapacity);
        Require(!string.IsNullOrWhiteSpace(r.SourceId)&&!string.IsNullOrWhiteSpace(r.TargetId)&&!string.IsNullOrWhiteSpace(r.AbilityId)&&!string.IsNullOrWhiteSpace(r.CauseId));
        Near(input.SourceAmount,r.SourceBefore);Near(input.TargetAmount,r.TargetBefore);
        Require((r.Operation=="inject")== (r.SourceId==r.TargetId));
        if(r.SourceId==r.TargetId){Near(input.SourceCapacity,input.TargetCapacity);Near(r.SourceBefore,r.TargetBefore);}
        var hostile=r.Operation is "neutralize" or "nosferatu";Require(hostile==(r.Warfare is not null));
        Require((r.Operation=="transmit")== (r.Assistance is not null));
        EnergyLimits limits;
        try{limits=EnergySystem.EvaluateLimits(new(r.Operation,r.Condition,r.Requested,r.FalloffMeters),input,r.Warfare?.Multiplier??1,r.Assistance?.Settings);}
        catch(EngineException){throw new EngineException("ENERGY_ACCOUNTING","Invalid energy operation or receiver.");}
        Require(r.Applied<=limits.ResourceCeiling&&r.Applied<=limits.EffectiveRequest&&r.Unapplied<=limits.AvailableRequest&&(limits.ConditionSatisfied||r.Applied==0));
        Near(r.ReceiverBonus,limits.ReceiverBonus);if(r.Operation!="transmit")Require(r.ReceiverBonus==0);
        Near(r.Applied,limits.Applied);Near(r.Unapplied,limits.AvailableRequest-r.Applied);Require(r.Reason==limits.Reason);
        Near(r.Generated,r.Operation is "inject" or "transmit"?r.Applied:0);Near(r.Destroyed,r.Operation=="neutralize"?r.Applied:0);
        Near(r.TargetAfter,r.TargetBefore+(hostile?-r.Applied:r.Applied));
        Near(r.SourceAfter,r.SourceBefore+(r.Operation is "nosferatu" or "inject"?r.Applied:0));
        Near(r.Deltas.Sum(d=>d.After-d.Before),r.Generated-r.Destroyed);
        if(r.Warfare is {} warfare){
            Require(new[]{warfare.AfterResistance,warfare.Resisted,warfare.RangeRejected,warfare.ConditionRejected,warfare.ResourceLimited}.All(x=>double.IsFinite(x)&&x>=0&&x<=r.Requested));
            Require(warfare.RuleVersion==EnergySystem.RuleVersion&&warfare.Trace is not null);
            Near(warfare.AfterResistance,limits.AfterResistance);Near(warfare.Resisted,limits.Resisted);Near(warfare.RangeRejected,limits.RangeRejected);
            Near(warfare.ConditionRejected,limits.ConditionRejected);Near(warfare.ResourceLimited,limits.ResourceLimited);
            Near(warfare.Trace!.Final.Value,warfare.Multiplier);Require(warfare.Trace.Final.Unit=="scalar"&&warfare.Trace.Key=="target/energyWarfareReceived");
            Require(warfare.EffectIds is not null&&warfare.EffectIds.All(id=>!string.IsNullOrWhiteSpace(id))&&warfare.EffectIds.Count==warfare.EffectIds.Distinct().Count());
            if(warfare.NativeTrace is {} native){Near(native.Value,warfare.Multiplier);Require(native.Key=="ship/2045"&&native.AttributeId==2045&&native.UnitId==108);}
        }
        if(r.Assistance is {} assistance){
            Require(assistance.RuleVersion==EnergySystem.RuleVersion&&assistance.Trace is not null&&assistance.Settings is not null);
            Near(assistance.Trace!.Final.Value,assistance.Settings!.Multiplier);Require(assistance.Trace.Key=="target/remoteRepairReceived"&&assistance.Trace.Final.Unit=="scalar");
            Require(assistance.EffectIds is not null&&assistance.EffectIds.All(id=>!string.IsNullOrWhiteSpace(id))&&assistance.EffectIds.Count==assistance.EffectIds.Distinct().Count());
            if(assistance.NativeTrace is {} native){Near(native.Value,assistance.Settings.Multiplier);Require(native.Key=="ship/2116"&&native.AttributeId==2116&&native.UnitId==108);}
        }
        return limits;
    }
    public static EnergyAccountingReport Analyze(IReadOnlyList<CombatEvent> events,long startSequence,long endSequence,long startUs,long endUs)
    {
        Require(startSequence>=0&&endSequence>=startSequence&&startUs>=0&&endUs>=startUs);
        var sequence=startSequence;var time=startUs;var activations=new Dictionary<long,CombatEvent>();var used=new HashSet<long>();var receipts=new List<EnergyReceipt>();var detached=new List<DetachedEnergyReceipt>();var detonations=new Dictionary<long,CombatEvent>();var delivered=new HashSet<(string,string)>();
        var beamStarts=new Dictionary<long,(string Family,string Hash)>();
        var beamCauses=new HashSet<long>();var beamReceivers=new Dictionary<(long,string),BeamReceiverSample>();var beamUsed=new HashSet<(long,string)>();
        var projectorStarts=new Dictionary<long,NativeBurstProjectorShot>();var projectorCauses=new HashSet<long>();
        var projectorReceivers=new Dictionary<(long,string),NativeBurstProjectorReceiverOutcome>();var projectorUsed=new HashSet<(long,string)>();
        foreach(var e in events){
            Require(e.Sequence==sequence+1&&e.TimeUs>=time&&e.TimeUs<=endUs);sequence=e.Sequence;time=e.TimeUs;
            Require((e.Kind=="EnergyResolved")== (e.Energy is not null));
            if(e.DetachedEnergyOrigin is {} origin){
                DetachedEnergy.ValidateOrigin(origin);Require(e.Kind=="BombDetonated"&&origin.TimeUs==e.TimeUs&&origin.SourceId==e.SourceId&&origin.EntityId==e.EntityId&&origin.LaunchSequence.ToString(CultureInfo.InvariantCulture)==e.CauseId&&origin.LaunchSequence<e.Sequence);detonations.Add(e.Sequence,e);
            }
            Require((e.Kind=="DetachedEnergyResolved")== (e.DetachedEnergy is not null));
            if(e.DetachedEnergy is {} d){
                DetachedEnergy.Verify(d.Outcome);var o=d.Outcome;
                Require(d.Sequence==e.Sequence&&detonations.TryGetValue(d.DetonationSequence,out _)&&d.DetonationSequence<d.Sequence);
                Require(Wire.Hash(detonations[d.DetonationSequence].DetachedEnergyOrigin)==Wire.Hash(o.Origin)&&o.Origin.TimeUs==e.TimeUs
                    &&o.Origin.SourceId==e.SourceId&&o.TargetId==e.TargetId&&o.Origin.EntityId==e.EntityId&&o.Origin.LaunchSequence.ToString(CultureInfo.InvariantCulture)==e.CauseId);
                Require(delivered.Add((o.Origin.EntityId,o.TargetId))&&e.Amount is not null);Near(e.Amount!.Value,o.AppliedGj);detached.Add(d);
            }
            if(e.Kind=="Activated")activations.Add(e.Sequence,e);
            if(e.Kind is "BurstProjectorStarted" or "BurstProjectorResolved"){
                Require(e.BurstProjector is not null&&e.BurstProjector.Parameters is not null);var shot=e.BurstProjector!;
                Require(e.SourceId==shot.SourceId&&e.EntityId==shot.Id&&e.CauseId==shot.ActivationSequence.ToString(CultureInfo.InvariantCulture));
                if(shot.Parameters.NeutralizationGJ is not null){
                    if(e.Kind=="BurstProjectorStarted"){
                        Require(e.TimeUs==shot.StartedAtUs&&shot.Status=="pending"&&shot.StartSequence==e.Sequence
                            &&activations.TryGetValue(shot.ActivationSequence,out var paid)&&paid.SourceId==shot.SourceId&&paid.EntityId==shot.AbilityId
                            &&paid.TargetId==shot.SourceId&&paid.TimeUs==shot.StartedAtUs&&paid.Amount==shot.Parameters.CapacitorCostGJ);
                        Require(projectorStarts.TryAdd(shot.ActivationSequence,Wire.Clone(shot)));
                    }else{
                        Require(projectorStarts.TryGetValue(shot.ActivationSequence,out var pending)&&e.TimeUs==shot.ResolveAtUs&&shot.ResolveSequence==e.Sequence
                            &&shot.Status=="resolved"&&pending!.StartedAtUs==shot.StartedAtUs&&pending.ResolveAtUs==shot.ResolveAtUs
                            &&Wire.Hash(pending.Parameters)==Wire.Hash(shot.Parameters)&&pending.Center==shot.Center&&pending.Payment==shot.Payment
                            &&projectorCauses.Add(shot.ActivationSequence)&&shot.Outcomes is not null);
                        foreach(var receiver in shot.Outcomes!){
                            Require(receiver is not null&&receiver.EntityId!=shot.SourceId&&receiver.PositionMeters is not null);
                            if(receiver.Reason is null){Require(receiver.RequestedEnergyGJ is >0&&double.IsFinite(receiver.RequestedEnergyGJ.Value));Require(projectorReceivers.TryAdd((shot.ActivationSequence,receiver.EntityId),receiver));}
                        }
                    }
                }
            }
            if(e.Kind is "BeamDoomsdayStarted" or "BeamDoomsdayEnergyWave" or "TransportDoomsdayStarted" or "TransportDoomsdayEnergyWave"){
                var transport=e.Kind.StartsWith("Transport",StringComparison.Ordinal);
                Require(transport?e.TransportDoomsday is not null&&e.BeamDoomsday is null:e.BeamDoomsday is not null&&e.TransportDoomsday is null);
                var id=transport?e.TransportDoomsday!.Id:e.BeamDoomsday!.Id;
                var source=transport?e.TransportDoomsday!.SourceId:e.BeamDoomsday!.SourceId;
                var module=transport?e.TransportDoomsday!.ModuleId:e.BeamDoomsday!.ModuleId;
                var activationSequence=transport?e.TransportDoomsday!.ActivationSequence:e.BeamDoomsday!.ActivationSequence;
                var startedAt=transport?e.TransportDoomsday!.Plan.StartedAtUs:e.BeamDoomsday!.Plan.StartedAtUs;
                var hash=transport?Wire.Hash(e.TransportDoomsday):Wire.Hash(e.BeamDoomsday);
                var family=transport?"transport":"beam";
                Require(e.SourceId==source&&e.EntityId==id&&e.TimeUs==startedAt&&e.CauseId==activationSequence.ToString(CultureInfo.InvariantCulture));
                if(e.Kind.EndsWith("Started",StringComparison.Ordinal)){
                    Require(activations.TryGetValue(activationSequence,out var waveActivation)&&waveActivation.TimeUs==e.TimeUs&&waveActivation.SourceId==source&&waveActivation.EntityId==module
                        &&waveActivation.Amount is >=0&&double.IsFinite(waveActivation.Amount.Value)&&waveActivation.TargetId==source&&!beamStarts.ContainsKey(activationSequence));
                    beamStarts.Add(activationSequence,(family,hash));
                }else{
                    var wave=transport?e.TransportEnergyWave:e.BeamDelivery;
                    Require(wave is not null&&beamStarts.TryGetValue(activationSequence,out var started)&&started==(family,hash)&&beamCauses.Add(activationSequence));
                    Require(wave!.ShotId==id&&wave.PulseOrdinal is null&&wave.Kind=="activation_energy_wave"&&wave.Receivers is not null
                        &&wave.Receivers.Select(r=>r.EntityId).Distinct(StringComparer.Ordinal).Count()==wave.Receivers.Count);
                    foreach(var receiver in wave.Receivers!){
                        Require(!string.IsNullOrWhiteSpace(receiver.EntityId)&&receiver.EntityId!=source);
                        if(receiver.Reason is null){Require(receiver.Inside&&receiver.SignatureMeters is >0&&double.IsFinite(receiver.SignatureMeters.Value)&&receiver.RequestedAmount is >=0&&double.IsFinite(receiver.RequestedAmount.Value));beamReceivers.Add((activationSequence,receiver.EntityId),receiver);}
                        else Require(receiver.RequestedAmount is null);
                    }
                }
            }
            if(e.Kind!="EnergyResolved")continue;
            Require(e.Energy is not null);var r=e.Energy!;var limits=Verify(r);
            Require(e.SourceId==r.SourceId&&e.TargetId==r.TargetId&&e.EntityId==r.AbilityId&&e.CauseId==r.CauseId&&r.Inputs!.TimeUs==e.TimeUs);
            Require(e.Amount is double amount&&double.IsFinite(amount)&&amount>=0);Near(e.Amount!.Value,r.Applied);
            Require(long.TryParse(r.CauseId,NumberStyles.None,CultureInfo.InvariantCulture,out var cause)&&cause>0
                &&r.CauseId==cause.ToString(CultureInfo.InvariantCulture)&&activations.ContainsKey(cause));var activation=activations[cause];
            var isBeam=beamCauses.Contains(cause);
            var isProjector=projectorCauses.Contains(cause);
            if(isProjector){Require(!isBeam&&projectorReceivers.TryGetValue((cause,r.TargetId),out var row)&&projectorUsed.Add((cause,r.TargetId))
                &&r.Operation=="neutralize"&&r.Condition=="always"&&r.Scope==NativeBurstProjector.EnergyScope&&e.TimeUs==projectorStarts[cause].ResolveAtUs);Near(r.Requested,projectorReceivers[(cause,r.TargetId)].RequestedEnergyGJ!.Value);}
            else if(isBeam){Require(beamReceivers.TryGetValue((cause,r.TargetId),out var row)&&beamUsed.Add((cause,r.TargetId))&&r.Operation=="neutralize"&&r.Condition=="always");Near(r.Requested,row!.RequestedAmount!.Value);}
            else Require(used.Add(cause));
            Require(isProjector||r.Scope=="post_activation_payment_energy_phase");
            Require(activation.SourceId==r.SourceId&&(isBeam||isProjector?activation.TargetId==r.SourceId:activation.TargetId==r.TargetId)&&activation.EntityId==r.AbilityId&&(isProjector?activation.TimeUs==projectorStarts[cause].StartedAtUs:activation.TimeUs==e.TimeUs)
                &&activation.Amount is double cost&&double.IsFinite(cost)&&cost>=0);
            receipts.Add(new(e.Sequence,e.TimeUs,cause,activation.Amount!.Value,Wire.Clone(r),limits));
        }
        Require(sequence==endSequence&&beamCauses.SetEquals(beamStarts.Keys)&&beamUsed.SetEquals(beamReceivers.Keys)&&projectorUsed.SetEquals(projectorReceivers.Keys));
        var totals=receipts.SelectMany(r=>new[]{r.Outcome.SourceId,r.Outcome.TargetId}).Concat(detached.Select(r=>r.Outcome.TargetId)).Concat(beamCauses.Select(c=>activations[c].SourceId!)).Concat(projectorStarts.Keys.Select(c=>activations[c].SourceId!)).Distinct().Order(StringComparer.Ordinal).Select(id=>{
            var paid=receipts.Where(r=>r.Outcome.SourceId==id).Select(r=>r.ActivationSequence).Concat(beamCauses.Where(c=>activations[c].SourceId==id)).Concat(projectorStarts.Keys.Where(c=>activations[c].SourceId==id)).Distinct().Sum(c=>activations[c].Amount!.Value);
            var delta=receipts.SelectMany(r=>r.Outcome.Deltas).Where(d=>d.EntityId==id).Sum(d=>d.After-d.Before)-detached.Where(r=>r.Outcome.TargetId==id).Sum(r=>r.Outcome.AppliedGj);
            Require(double.IsFinite(paid)&&double.IsFinite(delta)&&double.IsFinite(delta-paid));return new EnergyEntityTotal(id,paid,delta,delta-paid);
        }).ToArray();
        return new(Version,startSequence,endSequence,startUs,endUs,Wire.Hash(events),receipts,totals){DetachedOperations=detached};
    }
}
