namespace NEngine.Core;

public sealed record CrystalLifecycle(string Id,string EntityId,string Team,long StartedAtUs,long StartSequence,long DueAtUs,
    long ExpectedInventoryRevision,Dictionary<string,string?> OriginalMounts,Dictionary<string,string?> Destinations,
    ScriptSubmission Submission,Intent InitiatingIntent)
{
    public string Status {get;init;}="pending";
    public long? EndedAtUs {get;init;}
    public long? EndSequence {get;init;}
    public string? ReasonCode {get;init;}
    public ScriptSubmission? TriggerSubmission {get;init;}
    public Intent? TriggerIntent {get;init;}
}
public sealed record ScriptCrystalExchangeDetails(long ExpectedInventoryRevision,long DueAtUs,
    IReadOnlyDictionary<string,string?> OriginalMounts,IReadOnlyDictionary<string,string?> Destinations);

/// <summary>Command provenance is separate from the replayable physical ledger and cross-checked against it.</summary>
public static class CrystalLifecycles
{
    public static void Start(WorldState w,ShipState ship,CrystalExchangeReservation reservation,ScriptSubmission submission,Intent intent)=>
        w.CrystalLifecycles.Add(reservation.Id,new(reservation.Id,ship.Id,ship.Team,reservation.StartedAtUs,w.EventSequence+1,reservation.DueAtUs,
            intent.CrystalInventoryRevision!.Value,new(reservation.OriginalMounts,StringComparer.Ordinal),new(reservation.Destinations,StringComparer.Ordinal),submission,Wire.Clone(intent)));
    public static void End(WorldState w,string id,bool cancelled,string? reason,ScriptSubmission? trigger,Intent? intent){
        var l=w.CrystalLifecycles[id];
        w.CrystalLifecycles[id]=l with{Status=cancelled?"cancelled":"completed",EndedAtUs=w.TimeUs,EndSequence=w.EventSequence+1,
            ReasonCode=cancelled?reason:null,TriggerSubmission=trigger,TriggerIntent=intent is null?null:Wire.Clone(intent)};
    }
    public static ScriptLifecycleRecord Record(CrystalLifecycle l,long sequence,long eventSequence,long time,ScriptLifecyclePhase phase){
        var metric=phase==ScriptLifecyclePhase.started?"reservedInstances":phase==ScriptLifecyclePhase.completed?"mountedInstances":null;
        var count=phase==ScriptLifecyclePhase.started?l.OriginalMounts.Values.Concat(l.Destinations.Values).Where(i=>i is not null).Distinct(StringComparer.Ordinal).Count():l.Destinations.Values.Count(i=>i is not null);
        return new(sequence,time,eventSequence,l.Id,"crystal_exchange",phase,l.EntityId,null,null,
            new("command",l.StartedAtUs,l.StartSequence,l.Submission.Id,l.Submission.CommandId),
            phase==ScriptLifecyclePhase.ended&&l.TriggerSubmission is {} trigger?new(trigger.Id,trigger.CommandId!):null,
            phase==ScriptLifecyclePhase.ended?l.ReasonCode:null,metric,metric is null?null:"items",
            metric is null?new(ScriptValueState.notApplicable,null,"CANCELLED_MOUNTS_UNCHANGED"):ScriptNumber.Known(count)){
                CrystalExchange=new(l.ExpectedInventoryRevision,l.DueAtUs,new Dictionary<string,string?>(l.OriginalMounts,StringComparer.Ordinal),new Dictionary<string,string?>(l.Destinations,StringComparer.Ordinal))};
    }
    static bool Map(IReadOnlyDictionary<string,string?>? a,IReadOnlyDictionary<string,string?>? b)=>a is not null&&b is not null&&a.Count==b.Count&&a.All(p=>b.TryGetValue(p.Key,out var v)&&v==p.Value);
    public static bool SameRecord(ScriptLifecycleRecord a,ScriptLifecycleRecord b)=>a with{CrystalExchange=null}==b with{CrystalExchange=null}
        &&a.CrystalExchange is {} x&&b.CrystalExchange is {} y&&x.ExpectedInventoryRevision==y.ExpectedInventoryRevision&&x.DueAtUs==y.DueAtUs&&Map(x.OriginalMounts,y.OriginalMounts)&&Map(x.Destinations,y.Destinations);
    public static void Validate(WorldState w){
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_CRYSTAL_LIFECYCLE","Crystal command history differs from physical exchange or accepted command.");}
        Need(w.CrystalLifecycles is not null&&w.CrystalLifecycles.Values.All(l=>l is not null));
        var sequences=w.CrystalLifecycles.Values.SelectMany(l=>new long?[]{l.StartSequence,l.EndSequence}).Where(s=>s.HasValue).Select(s=>s!.Value).ToArray();
        Need(sequences.All(s=>s>0&&s<=w.EventSequence)&&sequences.Distinct().Count()==sequences.Length);
        var seen=new HashSet<string>(StringComparer.Ordinal);
        void Command(CrystalLifecycle l,ScriptSubmission? submission,Intent? intent,string kind,long time,long sequence){
            Need(submission is not null&&intent is not null&&!submission.FieldsOmitted&&intent.CommandId is not null);
            Need(intent!.Kind==kind&&intent.EntityId==l.EntityId&&submission!.Kind==kind&&submission.EntityId==intent.EntityId&&submission.AbilityId==intent.AbilityId&&submission.TargetId==intent.TargetId&&submission.CommandId==intent.CommandId);
            var key=CommandIdentity.Key(l.Team,intent.CommandId!);
            Need(w.Commands.TryGetValue(key,out var hash)&&hash==Wire.Hash(intent)&&w.ScriptCommandOutcomes.TryGetValue(key,out var result)
                &&result.Team==l.Team&&result.Receipt.Status==ScriptFeedbackStatus.accepted&&result.Receipt.Submission==submission&&result.Receipt.TimeUs==time&&result.Receipt.EventSequence>sequence);
            if(kind=="ChangeCrystal"&&l.EndSequence is long end)Need(w.ScriptCommandOutcomes[key].Receipt.EventSequence<end);
        }
        foreach(var ship in w.Ships.Where(s=>s.CrystalLedger is not null)){
            var source=CrystalSwitching.Source(w,ship);Need(source is not null);
            var replay=CrystalBattleLedger.Create(source!.Binding);
            foreach(var e in ship.CrystalLedger!.Entries){
                if(e.Shot is {} shot){CrystalBattleLedger.Fire(replay,e.Sequence,e.TimeUs,shot.ModuleId,shot.Activation,shot.CycleUs,w.Seed);continue;}
                var id=e.Request?.Id??e.Resolution!.Id;
                Need(w.CrystalLifecycles.TryGetValue(id,out var l)&&l is not null&&l.Id==id&&l.EntityId==ship.Id&&l.Team==ship.Team);
                if(e.Request is {} request){
                    Need(seen.Add(id)&&id=="crystal."+e.Sequence&&l.StartSequence==e.Sequence&&l.StartedAtUs==e.TimeUs&&l.ExpectedInventoryRevision==request.ExpectedRevision&&Map(l.Destinations,request.Destinations));
                    var reservation=CrystalBattleLedger.Start(source.Binding,replay,e.Sequence,e.TimeUs,request);
                    Need(l.DueAtUs==reservation.DueAtUs&&Map(l.OriginalMounts,reservation.OriginalMounts));
                    Command(l,l.Submission,l.InitiatingIntent,"ChangeCrystal",l.StartedAtUs,l.StartSequence);
                    Need(l.InitiatingIntent.CrystalInventoryRevision==l.ExpectedInventoryRevision&&Map(l.InitiatingIntent.CrystalDestinations,l.Destinations));
                }else{
                    var resolution=e.Resolution!;
                    Need(l.EndedAtUs==e.TimeUs&&l.EndSequence==e.Sequence&&l.EndSequence>l.StartSequence&&l.EndedAtUs<=l.DueAtUs&&l.Status==(resolution.Cancelled?"cancelled":"completed"));
                    if(!resolution.Cancelled)Need(l.ReasonCode is null&&l.TriggerSubmission is null&&l.TriggerIntent is null&&l.EndedAtUs==l.DueAtUs);
                    else if(l.ReasonCode=="MANUAL_CANCEL"){
                        Command(l,l.TriggerSubmission,l.TriggerIntent,"CancelCrystalChange",e.TimeUs,e.Sequence);
                        Need(l.TriggerIntent!.CrystalExchangeId==id);
                    }else{
                        Need(l.TriggerSubmission is null&&l.TriggerIntent is null);
                        var destroyed=w.ShipDestructions.Any(d=>d.ShipId==ship.Id&&d.TimeUs==e.TimeUs&&d.Sequence>l.StartSequence&&d.Sequence<e.Sequence);
                        var departed=SpatialTransit.DepartedAt(w,ship.Id,e.TimeUs,e.Sequence);
                        var burned=w.ModuleBurnouts.Any(b=>b.ShipId==ship.Id&&l.Destinations.ContainsKey(b.ModuleId)&&b.TimeUs==e.TimeUs&&b.Sequence>l.StartSequence&&b.Sequence<e.Sequence);
                        var expected=destroyed?"SOURCE_DESTROYED":departed?"SOURCE_NOT_IN_SPACE":burned?"MODULE_BURNED_OUT":null;
                        var verified=expected is not null&&l.ReasonCode==expected;
                        if(expected is null&&l.ReasonCode is "CRYSTAL_CARGO_OVERFLOW" or "CRYSTAL_MODULE_BUSY"){
                            // Retain the actual failure, and require the same physical attempt to fail on replay.
                            try{CrystalBattleLedger.Finish(source.Binding,Wire.Clone(replay),e.Sequence,e.TimeUs,resolution with{Cancelled=false});}
                            catch(EngineException failure){verified=failure.Code==l.ReasonCode;}
                        }
                        Need(verified);
                    }
                    CrystalBattleLedger.Finish(source.Binding,replay,e.Sequence,e.TimeUs,resolution);
                }
            }
            foreach(var l in w.CrystalLifecycles.Values.Where(l=>l.EntityId==ship.Id)){
                var pending=replay.Schedule.Pending.ContainsKey(l.Id);
                Need(pending?l.Status=="pending"&&l.EndedAtUs is null&&l.EndSequence is null&&l.ReasonCode is null&&l.TriggerSubmission is null&&l.TriggerIntent is null:l.Status is "completed" or "cancelled"&&l.EndSequence is not null);
            }
        }
        Need(seen.SetEquals(w.CrystalLifecycles.Keys));
    }
}
