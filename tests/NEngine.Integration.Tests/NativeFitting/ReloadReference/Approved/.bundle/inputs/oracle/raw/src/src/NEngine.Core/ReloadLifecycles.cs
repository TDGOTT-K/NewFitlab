namespace NEngine.Core;

public sealed record ReloadLifecycle(string Id,string EntityId,string AbilityId,string Team,string OriginKind,long StartedAtUs,long StartSequence,
    long? SubmissionId,string? CommandId,long DueAtUs,int LoadedBefore,int Capacity,int Reserved)
{
    public string Status {get;init;}="pending";
    public long? EndedAtUs {get;init;}
    public long? EndSequence {get;init;}
    public string? ReasonCode {get;init;}
}
public static class ReloadLifecycles
{
    public static string Key(string entity,string ability)=>CommandIdentity.Key(entity,ability);
    public static ReloadLifecycle Start(WorldState w,ShipState ship,AbilityState ability,long sequence,ScriptSubmission? submission){
        var id="reload:"+sequence;
        var life=new ReloadLifecycle(id,ship.Id,ability.Id,ship.Team,submission is null?"automatic":"command",w.TimeUs,sequence,
            submission?.Id,submission?.CommandId,ability.Reload.DueAtUs!.Value,ability.Ammo,ability.ReloadSettings!.Capacity,ability.Reload.Reserved);
        w.ReloadLifecycles.Add(id,life);w.ActiveReloadLifecycles.Add(Key(ship.Id,ability.Id),id);return life;
    }
    public static ReloadLifecycle End(WorldState w,ShipState ship,AbilityState ability,long sequence,bool cancelled,string reason){
        if(!w.ActiveReloadLifecycles.Remove(Key(ship.Id,ability.Id),out var id))throw new EngineException("RELOAD_LIFECYCLE_MISSING","Reload terminal result requires its reservation origin.");
        var life=w.ReloadLifecycles[id] with{Status=cancelled?"cancelled":"completed",EndedAtUs=w.TimeUs,EndSequence=sequence,ReasonCode=cancelled?reason:null};
        w.ReloadLifecycles[id]=life;return life;
    }
    public static void Validate(WorldState w){
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_RELOAD_LIFECYCLE","Invalid reload reservation lifecycle or original command.");}
        Need(w.ReloadLifecycles is not null&&w.ActiveReloadLifecycles is not null);
        foreach(var (id,l) in w.ReloadLifecycles){
            Need(l is not null);var ship=w.Ships.SingleOrDefault(s=>s.Id==l.EntityId);var a=ship?.Abilities.SingleOrDefault(a=>a.Id==l.AbilityId);
            Need(ship is not null&&a is not null&&l.Team==ship.Team&&id==l.Id&&id=="reload:"+l.StartSequence&&l.StartSequence>0&&l.StartSequence<=w.EventSequence);
            Need(l.StartedAtUs>=0&&l.StartedAtUs<=w.TimeUs&&l.DueAtUs>l.StartedAtUs&&l.DueAtUs-l.StartedAtUs<=3600_000_000&&l.Capacity is >=1 and <=100000&&l.LoadedBefore>=0&&l.Reserved>0&&l.LoadedBefore+l.Reserved<=l.Capacity);
            if(l.OriginKind=="automatic")Need(l.SubmissionId is null&&l.CommandId is null);
            else{
                Need(l.OriginKind=="command"&&l.SubmissionId is >0&&l.CommandId is not null);
                Need(w.ScriptCommandOutcomes.TryGetValue(CommandIdentity.Key(l.Team,l.CommandId),out var outcome)&&outcome.Receipt.Status==ScriptFeedbackStatus.accepted
                    &&outcome.Receipt.TimeUs==l.StartedAtUs&&outcome.Receipt.EventSequence>l.StartSequence&&outcome.Receipt.Submission is {} s&&s.Id==l.SubmissionId&&s.Kind=="ReloadAbility"&&s.EntityId==l.EntityId&&s.AbilityId==l.AbilityId);
            }
            if(l.Status=="pending")Need(l.EndedAtUs is null&&l.EndSequence is null&&l.ReasonCode is null&&w.ActiveReloadLifecycles.GetValueOrDefault(Key(l.EntityId,l.AbilityId))==id
                &&a.Reload.StartedAtUs==l.StartedAtUs&&a.Reload.DueAtUs==l.DueAtUs&&a.Reload.Reserved==l.Reserved&&a.Ammo==l.LoadedBefore&&a.ReloadSettings!.Capacity==l.Capacity);
            else{
                Need(l.Status is "completed" or "cancelled"&&l.EndedAtUs>=l.StartedAtUs&&l.EndedAtUs<=w.TimeUs&&l.EndSequence>l.StartSequence&&l.EndSequence<=w.EventSequence&&!w.ActiveReloadLifecycles.Values.Contains(id));
                Need(l.Status=="completed"?l.EndedAtUs==l.DueAtUs&&l.ReasonCode is null:l.EndedAtUs<=l.DueAtUs&&l.ReasonCode is "SOURCE_DESTROYED" or "MODULE_BURNED_OUT" or "SOURCE_NOT_IN_SPACE");
            }
        }
        foreach(var (key,id) in w.ActiveReloadLifecycles)Need(w.ReloadLifecycles.TryGetValue(id,out var l)&&l.Status=="pending"&&key==Key(l.EntityId,l.AbilityId));
        foreach(var ship in w.Ships)foreach(var a in ship.Abilities.Where(a=>a.Reload.DueAtUs is not null))Need(w.ActiveReloadLifecycles.ContainsKey(Key(ship.Id,a.Id)));
        var sequences=w.ReloadLifecycles.Values.SelectMany(l=>new long?[]{l.StartSequence,l.EndSequence}).Where(s=>s.HasValue).Select(s=>s!.Value).ToArray();Need(sequences.Distinct().Count()==sequences.Length);
        foreach(var group in w.ReloadLifecycles.Values.GroupBy(l=>Key(l.EntityId,l.AbilityId))){ReloadLifecycle? previous=null;
            foreach(var l in group.OrderBy(l=>l.StartSequence)){if(previous is not null)Need(previous.EndSequence is not null&&l.StartSequence>previous.EndSequence&&l.StartedAtUs>=previous.EndedAtUs);previous=l;}}
    }
}
