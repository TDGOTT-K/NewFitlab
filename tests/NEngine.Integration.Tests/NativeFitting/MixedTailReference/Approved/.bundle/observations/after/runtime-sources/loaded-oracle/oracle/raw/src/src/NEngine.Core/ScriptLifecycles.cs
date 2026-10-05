using System.Text.Json.Serialization;
namespace NEngine.Core;

[JsonConverter(typeof(JsonStringEnumConverter<ScriptLifecyclePhase>))]
public enum ScriptLifecyclePhase { started, prepared, paid, departed, completed, ended, failed }
public sealed record ScriptLifecycleOrigin(string Kind,long StartedAtUs,long? StartEventSequence,long? SubmissionId,string? CommandId);
public sealed record ScriptLifecycleTrigger(long SubmissionId,string CommandId);
public sealed record ScriptLifecycleRecord(long Sequence,long TimeUs,long EventSequence,string LifecycleId,string Kind,ScriptLifecyclePhase Phase,
    string EntityId,string? AbilityId,string? TargetId,ScriptLifecycleOrigin Origin,ScriptLifecycleTrigger? Trigger,string? ReasonCode,
    string? Metric,string? Unit,ScriptNumber Value)
{ public ScriptWarpInterception? WarpInterception {get;init;} public ScriptFighterServiceDetails? FighterService {get;init;} public ScriptCrystalExchangeDetails? CrystalExchange {get;init;} public string? DestinationId {get;init;} public ScriptChargeExchangeDetails? ChargeExchange {get;init;} public ScriptModuleScriptExchangeDetails? ModuleScriptExchange {get;init;} }
public sealed record ScriptLifecycleWindow(int RetentionLimit,int RetentionCharacters,long FirstAvailableSequence,long LastSequence,IReadOnlyList<ScriptLifecycleRecord> Records);
public sealed record ScriptLifecycleLane{
    public long LastSequence {get;set;}
    public int RetainedCharacters {get;set;}
    public List<ScriptLifecycleRecord> Records {get;init;}=[];
}
public static class ScriptLifecycles
{
    public const int RetentionLimit=128;
    public const int RetentionCharacters=262144;
    static ScriptLifecycleOrigin Origin(LockLifecycle l)=>new(l.OriginKind,l.StartedAtUs,l.StartSequence,l.SubmissionId,l.CommandId);
    static ScriptLifecycleOrigin Origin(ReloadLifecycle l)=>new(l.OriginKind,l.StartedAtUs,l.StartSequence,l.SubmissionId,l.CommandId);
    static ScriptLifecycleRecord ReloadRecord(ReloadLifecycle l,long sequence,long eventSequence,long time,ScriptLifecyclePhase phase){
        var metric=phase==ScriptLifecyclePhase.started?"reservedRounds":phase==ScriptLifecyclePhase.completed?"loadedRounds":null;
        return new(sequence,time,eventSequence,l.Id,"reload",phase,l.EntityId,l.AbilityId,null,Origin(l),null,
            phase==ScriptLifecyclePhase.ended?l.ReasonCode:null,metric,metric is null?null:"rounds",
            metric is null?new(ScriptValueState.notApplicable,null,"CANCELLED_NOT_LOADED"):ScriptNumber.Known(l.Reserved));
    }
    static void Append(WorldState w,string team,ScriptLifecycleRecord record){
        if(!w.ScriptLifecycles.TryGetValue(team,out var lane))w.ScriptLifecycles[team]=lane=new();
        record=record with{Sequence=++lane.LastSequence};
        lane.Records.Add(record);lane.RetainedCharacters+=Wire.Encode(record).Length;
        while(lane.Records.Count>RetentionLimit||lane.RetainedCharacters>RetentionCharacters){lane.RetainedCharacters-=Wire.Encode(lane.Records[0]).Length;lane.Records.RemoveAt(0);}
    }
    public static void Publish(WorldState w,IEnumerable<CombatEvent> events){
        foreach(var e in events){
            if(e.FighterService is {} service){
                var servicePhase=e.Kind switch{"FighterServiceStarted"=>ScriptLifecyclePhase.started,"FighterServiceCompleted"=>ScriptLifecyclePhase.completed,"FighterServiceCancelled"=>ScriptLifecyclePhase.ended,_=>(ScriptLifecyclePhase?)null};
                if(servicePhase is not null)Append(w,service.Origin!.Team,ScriptFighterServiceLifecycles.Record(service,0,e.Sequence,e.TimeUs,servicePhase.Value));
                continue;
            }
            if(e.CrystalLifecycle is {} crystal){
                var crystalPhase=e.Kind switch{"CrystalChangeStarted"=>ScriptLifecyclePhase.started,"CrystalChangeCompleted"=>ScriptLifecyclePhase.completed,"CrystalChangeCancelled"=>ScriptLifecyclePhase.ended,_=>(ScriptLifecyclePhase?)null};
                if(crystalPhase is not null)Append(w,crystal.Team,CrystalLifecycles.Record(crystal,0,e.Sequence,e.TimeUs,crystalPhase.Value));
                continue;
            }
            if(e.ScriptChange is {} script){
                var scriptPhase=e.Kind switch{"ScriptChangeStarted"=>ScriptLifecyclePhase.started,"ScriptChangeCompleted"=>ScriptLifecyclePhase.completed,"ScriptChangeCancelled"=>ScriptLifecyclePhase.ended,_=>(ScriptLifecyclePhase?)null};
                if(scriptPhase is not null)Append(w,w.Ships.Single(s=>s.Id==script.ShipId).Team,ScriptModuleScripts.Record(script,0,e.Sequence,e.TimeUs,scriptPhase.Value));
                continue;
            }
            if(e.ChargeChange is {} charge){
                var chargePhase=e.Kind switch{"ChargeChangeStarted"=>ScriptLifecyclePhase.started,"ChargeChangeCompleted"=>ScriptLifecyclePhase.completed,"ChargeChangeCancelled"=>ScriptLifecyclePhase.ended,_=>(ScriptLifecyclePhase?)null};
                if(chargePhase is not null)Append(w,w.Ships.Single(s=>s.Id==charge.ShipId).Team,ScriptCharges.Record(charge,0,e.Sequence,e.TimeUs,chargePhase.Value));
                continue;
            }
            if(ScriptWarp.Event(w,e) is {} warp){Append(w,w.Ships.Single(s=>s.Id==warp.EntityId).Team,warp);continue;}
            if(e.ReloadLifecycle is {} reload){
                var reloadPhase=e.Kind switch{"ReloadStarted"=>ScriptLifecyclePhase.started,"ReloadCompleted"=>ScriptLifecyclePhase.completed,"ReloadCancelled"=>ScriptLifecyclePhase.ended,_=>(ScriptLifecyclePhase?)null};
                if(reloadPhase is not null)Append(w,reload.Team,ReloadRecord(reload,0,e.Sequence,e.TimeUs,reloadPhase.Value));
                continue;
            }
            if(e.LockLifecycle is not {} l)continue;
            var phase=e.Kind switch{"LockStarted"=>ScriptLifecyclePhase.started,"LockCompleted"=>ScriptLifecyclePhase.completed,"LockLost"=>ScriptLifecyclePhase.ended,_=>(ScriptLifecyclePhase?)null};
            if(phase is null)continue;
            var reason=phase==ScriptLifecyclePhase.ended?l.EndReason:null;
            var target=w.Ships.Single(s=>s.Id==l.TargetId);
            // The original target ID is already known to the owning team. Never copy current hidden target state or foreign causes.
            if(reason is not null&&reason!="MANUAL_UNLOCK"&&!SensorSystem.Visible(w,l.Team,target))reason="LOCK_ENDED_DETAIL_NOT_VISIBLE";
            var trigger=phase==ScriptLifecyclePhase.ended&&l.TriggerSubmissionId is long id?new ScriptLifecycleTrigger(id,l.TriggerCommandId!):null;
            Append(w,l.Team,new(0,e.TimeUs,e.Sequence,l.Id,"lock",phase.Value,l.EntityId,null,l.TargetId,Origin(l),trigger,reason,null,null,new(ScriptValueState.notApplicable,null,"NO_NUMERIC_OUTCOME")));
        }
    }
    public static ScriptLifecycleRecord CopyRecord(ScriptLifecycleRecord r)=>r.FighterService is {} f?r with{FighterService=Wire.Clone(f)}:r.CrystalExchange is not {} c?r:r with{CrystalExchange=c with{OriginalMounts=new Dictionary<string,string?>(c.OriginalMounts,StringComparer.Ordinal),Destinations=new Dictionary<string,string?>(c.Destinations,StringComparer.Ordinal)}};
    public static ScriptLifecycleWindow Observe(WorldState w,string team)=>w.ScriptLifecycles.TryGetValue(team,out var lane)
        ?new(RetentionLimit,RetentionCharacters,lane.LastSequence-lane.Records.Count+1,lane.LastSequence,lane.Records.Select(CopyRecord).ToArray()):new(RetentionLimit,RetentionCharacters,1,0,[]);
    public static void Validate(WorldState w){
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_SCRIPT_LIFECYCLE","Invalid team lifecycle feedback or retained origin.");}
        Need(w.ScriptLifecycles is not null);
        foreach(var (team,lane) in w.ScriptLifecycles!){
            Need(w.Memory.ContainsKey(team)&&lane is not null&&lane.Records is not null);
            Need(lane!.LastSequence>=0&&lane.LastSequence<=w.EventSequence&&lane.Records!.Count<=Math.Min(lane.LastSequence,RetentionLimit)&&lane.RetainedCharacters==lane.Records.Sum(r=>Wire.Encode(r).Length)&&lane.RetainedCharacters<=RetentionCharacters);
            long previousEvent=0,previousTime=0;
            foreach(var (r,index) in lane.Records!.Select((r,i)=>(r,i))){
                Need(r is not null);Need(r!.Sequence==lane.LastSequence-lane.Records.Count+index+1&&r.EventSequence>previousEvent&&r.EventSequence<=w.EventSequence&&r.TimeUs>=previousTime&&r.TimeUs<=w.TimeUs);
                previousEvent=r.EventSequence;previousTime=r.TimeUs;
                Need(r.WarpInterception is null||r.Kind=="warp");
                if(r.Kind=="fighter_service"){
                    var service=w.FighterServices.SingleOrDefault(s=>s.Id==r.LifecycleId);
                    Need(service is not null&&service.Origin is not null&&service.Origin.Team==team);
                    var phase=r.EventSequence==service.StartSequence?ScriptLifecyclePhase.started:service.Status=="completed"?ScriptLifecyclePhase.completed:ScriptLifecyclePhase.ended;
                    Need(r.EventSequence==(phase==ScriptLifecyclePhase.started?service.StartSequence:service.EndSequence)&&r.TimeUs==(phase==ScriptLifecyclePhase.started?service.StartedAtUs:service.EndedAtUs));
                    Need(ScriptFighterServiceLifecycles.SameRecord(r,ScriptFighterServiceLifecycles.Record(service,r.Sequence,r.EventSequence,r.TimeUs,phase)));continue;
                }
                Need(r.FighterService is null);
                if(r.Kind=="crystal_exchange"){
                    Need(w.CrystalLifecycles.TryGetValue(r.LifecycleId,out var crystal)&&crystal.Team==team);
                    var phase=r.EventSequence==crystal.StartSequence?ScriptLifecyclePhase.started:crystal.Status=="completed"?ScriptLifecyclePhase.completed:ScriptLifecyclePhase.ended;
                    Need(r.EventSequence==(phase==ScriptLifecyclePhase.started?crystal.StartSequence:crystal.EndSequence)&&r.TimeUs==(phase==ScriptLifecyclePhase.started?crystal.StartedAtUs:crystal.EndedAtUs));
                    Need(CrystalLifecycles.SameRecord(r,CrystalLifecycles.Record(crystal,r.Sequence,r.EventSequence,r.TimeUs,phase)));continue;
                }
                Need(r.CrystalExchange is null);
                if(r.Kind=="module_script_exchange"){
                    var script=w.ScriptChanges.SingleOrDefault(c=>c.Id==r.LifecycleId);
                    Need(script is not null&&script.Submission is not null&&w.Ships.Single(s=>s.Id==script.ShipId).Team==team);
                    var phase=r.EventSequence==script.StartSequence?ScriptLifecyclePhase.started:script.Status=="completed"?ScriptLifecyclePhase.completed:ScriptLifecyclePhase.ended;
                    Need(r.EventSequence==(phase==ScriptLifecyclePhase.started?script.StartSequence:script.EndSequence)&&r.TimeUs==(phase==ScriptLifecyclePhase.started?script.StartedAtUs:script.ResolvedAtUs));
                    Need(r==ScriptModuleScripts.Record(script,r.Sequence,r.EventSequence,r.TimeUs,phase));continue;
                }
                if(r.Kind=="charge_exchange"){
                    var charge=w.ChargeChanges.SingleOrDefault(c=>c.Id==r.LifecycleId);
                    Need(charge is not null&&charge.Submission is not null&&w.Ships.Single(s=>s.Id==charge.ShipId).Team==team);
                    var phase=r.EventSequence==charge.StartSequence?ScriptLifecyclePhase.started:charge.Status=="completed"?ScriptLifecyclePhase.completed:ScriptLifecyclePhase.ended;
                    Need(r.EventSequence==(phase==ScriptLifecyclePhase.started?charge.StartSequence:charge.EndSequence)&&r.TimeUs==(phase==ScriptLifecyclePhase.started?charge.StartedAtUs:charge.ResolvedAtUs));
                    Need(r==ScriptCharges.Record(charge,r.Sequence,r.EventSequence,r.TimeUs,phase));continue;
                }
                if(r.Kind=="warp"){
                    var request=w.WarpRequests.SingleOrDefault(q=>q.Id==r.LifecycleId);
                    Need(request is not null&&w.Ships.Single(s=>s.Id==request.ShipId).Team==team);
                    var expected=ScriptWarp.Records(w,request).SingleOrDefault(q=>q.EventSequence==r.EventSequence);
                    Need(expected is not null&&r==expected with{Sequence=r.Sequence});continue;
                }
                if(r.Kind=="reload"){
                    Need(w.ReloadLifecycles.TryGetValue(r.LifecycleId,out var reload)&&reload.Team==team);
                    var phase=r.EventSequence==reload.StartSequence?ScriptLifecyclePhase.started:reload.Status=="completed"?ScriptLifecyclePhase.completed:ScriptLifecyclePhase.ended;
                    Need(r.EventSequence==(phase==ScriptLifecyclePhase.started?reload.StartSequence:reload.EndSequence)&&r.TimeUs==(phase==ScriptLifecyclePhase.started?reload.StartedAtUs:reload.EndedAtUs));
                    Need(r==ReloadRecord(reload,r.Sequence,r.EventSequence,r.TimeUs,phase));continue;
                }
                Need(w.LockLifecycles.TryGetValue(r.LifecycleId,out var l));
                Need(l!.Team==team&&r.Kind=="lock"&&r.EntityId==l.EntityId&&r.TargetId==l.TargetId&&r.AbilityId is null&&r.Origin==Origin(l));
                Need(r.DestinationId is null&&r.ChargeExchange is null&&r.ModuleScriptExchange is null);
                Need(r.Metric is null&&r.Unit is null&&r.Value==new ScriptNumber(ScriptValueState.notApplicable,null,"NO_NUMERIC_OUTCOME"));
                var sequence=r.Phase switch{ScriptLifecyclePhase.started=>l.StartSequence,ScriptLifecyclePhase.completed=>l.CompletionSequence,ScriptLifecyclePhase.ended=>l.EndSequence,_=>null};
                var time=r.Phase switch{ScriptLifecyclePhase.started=>l.StartedAtUs,ScriptLifecyclePhase.completed=>l.CompletedAtUs,ScriptLifecyclePhase.ended=>l.EndedAtUs,_=>null};
                Need(sequence==r.EventSequence&&time==r.TimeUs);
                if(r.Phase==ScriptLifecyclePhase.ended){
                    Need(r.ReasonCode==l.EndReason||r.ReasonCode=="LOCK_ENDED_DETAIL_NOT_VISIBLE"&&l.EndReason!="MANUAL_UNLOCK");
                    Need(r.Trigger==(l.TriggerSubmissionId is long id?new ScriptLifecycleTrigger(id,l.TriggerCommandId!):null));
                }else Need(r.ReasonCode is null&&r.Trigger is null);
            }
        }
    }
}
