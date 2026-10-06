namespace NEngine.Core;

public sealed record FighterServiceOrigin(string Kind,string Team,string OwnerId,long RequestedAtUs,long TransitionSequence,
    ScriptSubmission Submission,Intent Command);

/// <summary>Retains the command that actually started manual service or the first recall, not a later accepted no-op.</summary>
public static class FighterServiceOrigins
{
    public static FighterServiceOrigin Capture(WorldState world,string team,Intent intent,ScriptSubmission submission,long transitionSequence)=>
        new(intent.Kind=="ServiceFighter"?"command":"recall",team,intent.EntityId!,world.TimeUs,transitionSequence,Wire.Clone(submission),Wire.Clone(intent));
    static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_FIGHTER_SERVICE_ORIGIN","Service origin differs from its original accepted command or first actual recall.");}
    static ScriptFeedbackRecord ValidateOrigin(WorldState world,ShipState ship,FighterServiceOrigin? origin,long beforeSequence,IReadOnlyDictionary<long,long?> recallEnds){
        Need(origin is not null&&origin.Submission is not null&&origin.Command is not null);
        var o=origin!;var s=o.Submission;var command=o.Command;
        Need(o.Team==ship.Team&&o.OwnerId==ship.Fighter!.Settings.OwnerId&&o.Kind is "command" or "recall"
            &&o.RequestedAtUs>=0&&o.RequestedAtUs<=world.TimeUs&&o.TransitionSequence>0&&o.TransitionSequence<beforeSequence);
        Need(!s.FieldsOmitted&&s.Id>0&&s.CommandId is not null&&command.CommandId==s.CommandId&&command.EntityId==o.OwnerId&&command.TargetId==ship.Id
            &&command.Kind==(o.Kind=="command"?"ServiceFighter":"RecallFighter")&&s.Kind==command.Kind&&s.EntityId==command.EntityId&&s.TargetId==command.TargetId&&s.AbilityId==command.AbilityId);
        var key=CommandIdentity.Key(o.Team,s.CommandId);
        Need(world.Commands.TryGetValue(key,out var hash)&&hash==Wire.Hash(command)&&world.ScriptCommandOutcomes.TryGetValue(key,out _));
        Need(world.ScriptCommandOutcomes[key]?.Receipt is not null);var receipt=world.ScriptCommandOutcomes[key].Receipt;
        Need(world.ScriptCommandOutcomes[key].Team==o.Team&&receipt.Status==ScriptFeedbackStatus.accepted&&receipt.Submission==s
            &&receipt.TimeUs==o.RequestedAtUs&&receipt.EventSequence==o.TransitionSequence+1&&receipt.EventSequence<beforeSequence);
        if(o.Kind=="recall"){
            Need(recallEnds.TryGetValue(receipt.EventSequence,out var nextLaunch)&&(nextLaunch is null||beforeSequence<=nextLaunch));
        }
        return receipt;
    }
    public static void Validate(WorldState world){
        Need(world.FighterServices is not null&&world.ScriptCommandOutcomes is not null&&world.Commands is not null);
        if(world.FighterServices.Count==0&&!world.Ships.Any(s=>s.Fighter is {} f&&(f.ServiceRecallOrigin is not null||f.Status=="returning"&&f.Settings.Service is not null)))return;
        Need(world.ScriptCommandOutcomes.Values.All(x=>x?.Receipt is not null));
        // Index first recalls once. Repeated accepted no-ops do not start another return,
        // and a later launch bounds the preceding return's service-start interval.
        var recallEnds=new Dictionary<long,long?>();
        foreach(var group in world.ScriptCommandOutcomes.Values.Where(x=>x.Receipt.Status==ScriptFeedbackStatus.accepted&&x.Receipt.Submission?.Kind is "LaunchFighter" or "RecallFighter")
            .GroupBy(x=>(x.Team,x.Receipt.Submission!.EntityId,x.Receipt.Submission.TargetId))){
            bool launched=false;long? first=null;
            foreach(var x in group.OrderBy(x=>x.Receipt.EventSequence)){
                var r=x.Receipt;
                if(r.Submission!.Kind=="LaunchFighter"){if(first is long prior)recallEnds[prior]=r.EventSequence;launched=true;first=null;}
                else if(launched&&first is null){first=r.EventSequence;Need(recallEnds.TryAdd(first.Value,null));}
            }
        }
        var used=new HashSet<string>(StringComparer.Ordinal);
        foreach(var record in world.FighterServices){
            Need(record is not null);var ship=world.Ships.SingleOrDefault(s=>s.Id==record.SquadronId);Need(ship?.Fighter is not null&&record.StartSequence is >0);
            var receipt=ValidateOrigin(world,ship,record.Origin,record.StartSequence!.Value,recallEnds);
            Need(receipt.TimeUs<=record.StartedAtUs&&(record.Origin!.Kind!="command"||receipt.TimeUs==record.StartedAtUs));
            Need(used.Add(CommandIdentity.Key(record.Origin.Team,record.Origin.Submission.CommandId!)));
        }
        foreach(var ship in world.Ships.Where(s=>s.Fighter is not null)){
            var fighter=ship.Fighter!;
            if(fighter.Status=="returning"&&fighter.Settings.Service is not null){
                var receipt=ValidateOrigin(world,ship,fighter.ServiceRecallOrigin,world.EventSequence+1,recallEnds);
                Need(fighter.ServiceRecallOrigin!.Kind=="recall"&&receipt.TimeUs==fighter.ChangedAtUs);
            }else Need(fighter.ServiceRecallOrigin is null);
        }
    }
}
