namespace NEngine.Core;

// Development provenance model. Not yet a stable script observation contract.
public sealed record LockLifecycle(string Id,string EntityId,string TargetId,string Team,string OriginKind,
    long StartedAtUs,long? StartSequence,long? SubmissionId,string? CommandId)
{
    public bool CompletedAtStart {get;init;}
    public long? CompletedAtUs {get;init;}
    public long? CompletionSequence {get;init;}
    public long? EndedAtUs {get;init;}
    public long? EndSequence {get;init;}
    public string? EndReason {get;init;}
    public string? EndCauseId {get;init;}
    public long? TriggerSubmissionId {get;init;}
    public string? TriggerCommandId {get;init;}
}

public static class LockLifecycles
{
    public static string Key(string entity,string target)=>CommandIdentity.Key(entity,target);
    public static LockLifecycle? Current(WorldState w,string entity,string target)=>w.ActiveLockLifecycles.TryGetValue(Key(entity,target),out var id)?w.LockLifecycles[id]:null;
    public static void Seed(WorldState w){
        if(w.TimeUs!=0)return;
        foreach(var ship in w.Ships)foreach(var target in ship.Locks.Keys){
            if(Current(w,ship.Id,target) is not null)continue;
            var id="lock:scenario:"+Key(ship.Id,target);
            w.LockLifecycles.Add(id,new(id,ship.Id,target,ship.Team,"scenario",0,null,null,null){CompletedAtStart=ship.CompletedLocks.Contains(target)});
            w.ActiveLockLifecycles.Add(Key(ship.Id,target),id);
        }
    }
    public static LockLifecycle Start(WorldState w,ShipState ship,string target,ScriptSubmission submission,long sequence,bool droneTask=false){
        var id="lock:"+sequence;
        var value=new LockLifecycle(id,ship.Id,target,ship.Team,droneTask?"droneTask":"command",w.TimeUs,sequence,submission.Id,submission.CommandId);
        w.LockLifecycles.Add(id,value);w.ActiveLockLifecycles.Add(Key(ship.Id,target),id);return value;
    }
    public static LockLifecycle Complete(WorldState w,ShipState ship,string target,long sequence){
        var prior=Current(w,ship.Id,target)??throw new EngineException("LOCK_LIFECYCLE_MISSING","Lock completion requires its actual start origin.");
        var value=prior with{CompletedAtUs=w.TimeUs,CompletionSequence=sequence};w.LockLifecycles[value.Id]=value;return value;
    }
    public static LockLifecycle End(WorldState w,ShipState ship,string target,long sequence,string reason,string? cause,ScriptSubmission? trigger){
        var prior=Current(w,ship.Id,target)??throw new EngineException("LOCK_LIFECYCLE_MISSING","Lock termination requires its actual start origin.");
        var value=prior with{EndedAtUs=w.TimeUs,EndSequence=sequence,EndReason=reason,EndCauseId=cause,TriggerSubmissionId=trigger?.Id,TriggerCommandId=trigger?.CommandId};
        w.LockLifecycles[value.Id]=value;w.ActiveLockLifecycles.Remove(Key(ship.Id,target));return value;
    }
    public static void Validate(WorldState w){
        void Need(bool ok){if(!ok)throw new EngineException("CHECKPOINT_LOCK_LIFECYCLE","Invalid lock lifecycle identity, command origin or ordering.");}
        Need(w.LockLifecycles is not null&&w.ActiveLockLifecycles is not null);
        foreach(var (id,l) in w.LockLifecycles!){
            Need(l is not null);var ship=w.Ships.SingleOrDefault(s=>s.Id==l!.EntityId);
            Need(l!.Id==id&&ship is not null&&l.Team==ship.Team&&l.TargetId!=l.EntityId&&w.Ships.Any(s=>s.Id==l.TargetId)&&l.StartedAtUs>=0&&l.StartedAtUs<=w.TimeUs);
            if(l.OriginKind=="scenario")Need(l.StartedAtUs==0&&l.StartSequence is null&&l.SubmissionId is null&&l.CommandId is null&&id=="lock:scenario:"+Key(l.EntityId,l.TargetId));
            else{
                Need(!l.CompletedAtStart);
                Need(l.OriginKind is "command" or "droneTask"&&l.StartSequence is >0&&l.StartSequence<=w.EventSequence&&id=="lock:"+l.StartSequence&&l.SubmissionId is >0&&l.CommandId is not null);
                Need(Command(l.SubmissionId,l.CommandId,l.OriginKind=="droneTask"?"EngageDrone":"LockTarget",l.StartedAtUs,l.StartSequence!.Value,l));
            }
            Need((l.CompletedAtUs is null)==(l.CompletionSequence is null));
            Need(!l.CompletedAtStart||l.OriginKind=="scenario"&&l.CompletedAtUs is null);
            if(l.CompletedAtUs is long completed)Need(completed>=l.StartedAtUs&&completed<=w.TimeUs&&l.CompletionSequence> (l.StartSequence??0)&&l.CompletionSequence<=w.EventSequence);
            Need((l.EndedAtUs is null)==(l.EndSequence is null)&&(l.EndedAtUs is null)==(l.EndReason is null));
            Need((l.TriggerSubmissionId is null)==(l.TriggerCommandId is null));
            if(l.EndedAtUs is long ended){
                Need(ended>=l.StartedAtUs&&ended<=w.TimeUs&&l.EndSequence>(l.CompletionSequence??l.StartSequence??0)&&l.EndSequence<=w.EventSequence&&(!l.CompletedAtUs.HasValue||ended>=l.CompletedAtUs));
                Need(!w.ActiveLockLifecycles!.Values.Contains(id));
                Need((l.EndReason=="MANUAL_UNLOCK")==l.TriggerSubmissionId.HasValue);
                Need(l.EndReason=="BOMB_LOCKBREAK"?l.EndCauseId is not null&&w.Bombs.Any(b=>b.Id==l.EndCauseId):l.EndReason=="BURST_JAMMER"?
                    long.TryParse(l.EndCauseId,out var burst)&&w.BurstJammerAttempts.Any(a=>a.Request.ActivationSequence==burst&&a.Request.TargetId==l.EntityId&&a.ClearedTargets.Contains(l.TargetId)):l.EndCauseId is null);
                if(l.TriggerSubmissionId is not null)Need(l.EndReason=="MANUAL_UNLOCK"&&Command(l.TriggerSubmissionId,l.TriggerCommandId,"UnlockTarget",ended,l.EndSequence!.Value,l));
            }else{
                Need(l.EndCauseId is null&&l.TriggerSubmissionId is null&&w.ActiveLockLifecycles!.GetValueOrDefault(Key(l.EntityId,l.TargetId))==id&&ship!.Locks.ContainsKey(l.TargetId));
                Need(ship!.CompletedLocks.Contains(l.TargetId)==(l.CompletedAtUs.HasValue||l.CompletedAtStart));
            }
        }
        foreach(var (key,id) in w.ActiveLockLifecycles!)Need(w.LockLifecycles.TryGetValue(id,out var l)&&l.EndedAtUs is null&&key==Key(l.EntityId,l.TargetId));
        foreach(var ship in w.Ships)foreach(var target in ship.Locks.Keys)Need(Current(w,ship.Id,target) is not null);
        var sequences=w.LockLifecycles.Values.SelectMany(l=>new[]{l.StartSequence,l.CompletionSequence,l.EndSequence}).Where(s=>s.HasValue).Select(s=>s!.Value).ToArray();
        Need(sequences.Distinct().Count()==sequences.Length);
        foreach(var group in w.LockLifecycles.Values.GroupBy(l=>Key(l.EntityId,l.TargetId))){
            LockLifecycle? prior=null;
            foreach(var l in group.OrderBy(l=>l.StartSequence??0)){
                if(prior is not null)Need(prior.EndSequence is not null&&l.StartSequence>prior.EndSequence&&l.StartedAtUs>=prior.EndedAtUs);
                prior=l;
            }
        }
        bool Command(long? submission,string? command,string kind,long at,long beforeReceipt,LockLifecycle l){
            return command is not null&&w.ScriptCommandOutcomes.TryGetValue(CommandIdentity.Key(l.Team,command),out var outcome)&&outcome.Receipt.Status==ScriptFeedbackStatus.accepted
                &&(kind=="EngageDrone"?outcome.Receipt.TimeUs<=at&&outcome.Receipt.EventSequence<beforeReceipt:outcome.Receipt.TimeUs==at&&outcome.Receipt.EventSequence>beforeReceipt)&&outcome.Receipt.Submission is {} s&&s.Id==submission&&s.Kind==kind&&s.EntityId==l.EntityId&&s.TargetId==l.TargetId;
        }
    }
}
