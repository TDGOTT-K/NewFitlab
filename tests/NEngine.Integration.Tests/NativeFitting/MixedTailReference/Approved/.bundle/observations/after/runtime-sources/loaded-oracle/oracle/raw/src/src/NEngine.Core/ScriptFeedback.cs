using System.Text.Json.Serialization;

namespace NEngine.Core;

[JsonConverter(typeof(JsonStringEnumConverter<ScriptFeedbackKind>))]
public enum ScriptFeedbackKind { command, activation }
[JsonConverter(typeof(JsonStringEnumConverter<ScriptFeedbackStatus>))]
public enum ScriptFeedbackStatus { accepted, rejected, duplicate, paid, failed }
public sealed record ScriptSubmission(long Id,string? CommandId,string? Kind,string? EntityId,string? AbilityId,string? TargetId,bool FieldsOmitted);
public sealed record ScriptOriginalOutcome(long SubmissionId,ScriptFeedbackStatus Status,string? ReasonCode);
public sealed record ScriptFeedbackRecord(long Sequence,long TimeUs,long EventSequence,ScriptFeedbackKind Kind,ScriptFeedbackStatus Status,
    ScriptSubmission? Submission,string? EntityId,string? AbilityId,string? TargetId,string? ReasonCode,
    ScriptOriginalOutcome? OriginalOutcome,long? OriginSubmissionId,string? OriginCommandId,double? PaidCapacitorGJ);
public sealed record ScriptFeedbackWindow(int RetentionLimit,int RetentionCharacters,long FirstAvailableSequence,long LastSequence,IReadOnlyList<ScriptFeedbackRecord> Records);
public sealed record ScriptFeedbackLane
{
    public long LastSubmissionId { get; set; }
    public long LastSequence { get; set; }
    public int RetainedCharacters { get; set; }
    public List<ScriptFeedbackRecord> Records { get; init; } = [];
}
public sealed record ScriptCommandOutcome(string Team,ScriptFeedbackRecord Receipt);
public sealed record ScriptActivationOrigin(string Team,string EntityId,string AbilityId,long SubmissionId,string CommandId);

/// <summary>Team-local bounded feedback, independent from consumable UI event pages.</summary>
public static class ScriptFeedback
{
    public const int RetentionLimit=128;
    public const int RetentionCharacters=262144;
    static ScriptFeedbackLane Lane(WorldState world,string team){
        if(!world.ScriptFeedback.TryGetValue(team,out var lane))world.ScriptFeedback[team]=lane=new();return lane;
    }
    static string? Echo(string? value)=>value?.Length<=128?value:null;
    public static ScriptSubmission Begin(WorldState world,string team,Intent intent)=>new(++Lane(world,team).LastSubmissionId,
        Echo(intent.CommandId),intent.Kind,intent.EntityId,intent.AbilityId,intent.TargetId,intent.CommandId?.Length>128);
    static void Append(ScriptFeedbackLane lane,ScriptFeedbackRecord record){
        lane.LastSequence=record.Sequence;lane.Records.Add(record);
        lane.RetainedCharacters+=Wire.Encode(record).Length;
        while(lane.Records.Count>RetentionLimit||lane.RetainedCharacters>RetentionCharacters){
            lane.RetainedCharacters-=Wire.Encode(lane.Records[0]).Length;lane.Records.RemoveAt(0);
        }
    }
    public static void Receipt(WorldState world,string team,ScriptSubmission submission,CombatEvent ev,ScriptFeedbackStatus status,bool remember=false){
        var lane=Lane(world,team);
        var original=status==ScriptFeedbackStatus.duplicate?world.ScriptCommandOutcomes[CommandIdentity.Key(team,submission.CommandId!)].Receipt:null;
        var record=new ScriptFeedbackRecord(lane.LastSequence+1,world.TimeUs,ev.Sequence,ScriptFeedbackKind.command,status,submission,
            submission.EntityId,submission.AbilityId,submission.TargetId,ev.Reason,
            original is null?null:new(original.Submission!.Id,original.Status,original.ReasonCode),null,null,null);
        Append(lane,record);
        if(remember)world.ScriptCommandOutcomes.Add(CommandIdentity.Key(team,submission.CommandId!),new(team,record));
        if(status==ScriptFeedbackStatus.accepted&&EntityCommandPolicy.ActivationCommand(submission.Kind)&&submission.EntityId is {} entity&&submission.AbilityId is {} ability
            &&world.Ships.Any(s=>s.Id==entity&&s.Team==team&&s.Abilities.Any(a=>a.Id==ability)))
            world.ScriptActivationOrigins[CommandIdentity.Key(entity,ability)]=new(team,entity,ability,submission.Id,submission.CommandId!);
    }
    public static void Activation(WorldState world,CombatEvent ev){
        if(ev.Kind is not("Activated" or "ActivationFailed"))return;
        var ship=world.Ships.FirstOrDefault(s=>s.Id==ev.SourceId);
        if(ship is null||ev.EntityId is not {} ability)return;
        var lane=Lane(world,ship.Team);var origin=world.ScriptActivationOrigins.GetValueOrDefault(CommandIdentity.Key(ship.Id,ability));
        // A failed attempt can mention a formerly visible target. Do not disclose its current hidden state.
        var target=world.Ships.FirstOrDefault(s=>s.Id==ev.TargetId);
        var visibleTarget=target is not null&&(target.Team==ship.Team||SensorSystem.Visible(world,ship.Team,target))?target.Id:null;
        Append(lane,new(lane.LastSequence+1,world.TimeUs,ev.Sequence,ScriptFeedbackKind.activation,
            ev.Kind=="Activated"?ScriptFeedbackStatus.paid:ScriptFeedbackStatus.failed,null,ship.Id,ability,visibleTarget,ev.Reason,
            null,origin?.SubmissionId,origin?.CommandId,ev.Kind=="Activated"?ev.Amount:null));
    }
    public static ScriptFeedbackWindow Observe(WorldState world,string team)=>world.ScriptFeedback.TryGetValue(team,out var lane)
        ?new(RetentionLimit,RetentionCharacters,lane.LastSequence-lane.Records.Count+1,lane.LastSequence,lane.Records.ToArray())
        :new(RetentionLimit,RetentionCharacters,1,0,[]);

    public static void Validate(WorldState world){
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_SCRIPT_FEEDBACK","Invalid team feedback, command outcome or activation origin.");}
        Need(world.ScriptFeedback is not null&&world.ScriptCommandOutcomes is not null&&world.ScriptActivationOrigins is not null);
        foreach(var (team,lane) in world.ScriptFeedback!){
            Need(world.Memory.ContainsKey(team)&&lane is not null);
            Need(lane!.LastSequence>=0&&lane.LastSequence<=world.EventSequence&&lane.LastSubmissionId>=0&&lane.LastSubmissionId<=lane.LastSequence
                &&lane.Records is not null&&lane.Records.Count<=Math.Min(RetentionLimit,lane.LastSequence));
            Need(lane.RetainedCharacters==lane.Records!.Sum(r=>Wire.Encode(r).Length)&&lane.RetainedCharacters<=RetentionCharacters);
            long previousEvent=0,previousTime=0;
            foreach(var (record,index) in lane.Records!.Select((r,i)=>(r,i))){
                Need(record is not null);Need(record!.Sequence==lane.LastSequence-lane.Records.Count+index+1
                    &&record.EventSequence>previousEvent&&record.EventSequence<=world.EventSequence&&record.TimeUs>=previousTime&&record.TimeUs<=world.TimeUs);
                previousEvent=record.EventSequence;previousTime=record.TimeUs;
                ValidateRecord(team,lane,record);
            }
        }
        Need(world.Commands.Count==world.ScriptCommandOutcomes!.Count);
        foreach(var (key,outcome) in world.ScriptCommandOutcomes!){
            Need(outcome is not null&&world.ScriptFeedback.ContainsKey(outcome.Team));
            var record=outcome!.Receipt;Need(record?.Submission?.CommandId is not null);
            Need(key==CommandIdentity.Key(outcome.Team,record!.Submission!.CommandId!)&&world.Commands.ContainsKey(key)
                &&record.Kind==ScriptFeedbackKind.command&&record.Status is ScriptFeedbackStatus.accepted or ScriptFeedbackStatus.rejected);
            ValidateRecord(outcome.Team,world.ScriptFeedback[outcome.Team],record);
        }
        foreach(var (key,origin) in world.ScriptActivationOrigins!){
            Need(origin is not null&&key==CommandIdentity.Key(origin.EntityId,origin.AbilityId));
            Need(world.Ships.Any(s=>s.Id==origin!.EntityId&&s.Team==origin.Team&&s.Abilities.Any(a=>a.Id==origin.AbilityId)));
            Need(world.ScriptCommandOutcomes.TryGetValue(CommandIdentity.Key(origin!.Team,origin.CommandId),out var outcome)
                &&outcome.Receipt.Status==ScriptFeedbackStatus.accepted&&outcome.Receipt.Submission is {} submission
                &&submission.Id==origin.SubmissionId&&EntityCommandPolicy.ActivationCommand(submission.Kind)&&submission.EntityId==origin.EntityId&&submission.AbilityId==origin.AbilityId);
        }
        foreach(var group in world.ScriptCommandOutcomes.Values.GroupBy(o=>o.Team))
            Need(group.Select(o=>o.Receipt.Submission!.Id).Distinct().Count()==group.Count());
        foreach(var group in world.ScriptCommandOutcomes.Values.Where(o=>o.Receipt.Status==ScriptFeedbackStatus.accepted
            &&EntityCommandPolicy.ActivationCommand(o.Receipt.Submission!.Kind)&&world.Ships.Any(s=>s.Id==o.Receipt.EntityId&&s.Team==o.Team&&s.Abilities.Any(a=>a.Id==o.Receipt.AbilityId)))
            .GroupBy(o=>CommandIdentity.Key(o.Receipt.EntityId!,o.Receipt.AbilityId!))){
            var latest=group.MaxBy(o=>o.Receipt.Submission!.Id)!;
            Need(world.ScriptActivationOrigins.TryGetValue(group.Key,out var origin)&&origin.SubmissionId==latest.Receipt.Submission!.Id);
        }
        void ValidateRecord(string team,ScriptFeedbackLane lane,ScriptFeedbackRecord r){
            Need(r.Sequence>0&&r.Sequence<=lane.LastSequence&&r.TimeUs>=0&&r.TimeUs<=world.TimeUs&&r.EventSequence>0&&r.EventSequence<=world.EventSequence);
            if(r.Kind==ScriptFeedbackKind.command){
                Need(r.Submission is not null&&r.Submission.Id>0&&r.Submission.Id<=lane.LastSubmissionId
                    &&r.EntityId==r.Submission.EntityId&&r.AbilityId==r.Submission.AbilityId&&r.TargetId==r.Submission.TargetId
                    &&r.OriginSubmissionId is null&&r.OriginCommandId is null&&r.PaidCapacitorGJ is null);
                var s=r.Submission!;Need(s.CommandId is null||s.CommandId.Length<=128);
                Need(r.Status is ScriptFeedbackStatus.accepted or ScriptFeedbackStatus.rejected or ScriptFeedbackStatus.duplicate);
                Need(r.Status==ScriptFeedbackStatus.accepted?r.ReasonCode is null:r.ReasonCode is not null);
                if(r.Status==ScriptFeedbackStatus.duplicate){
                    Need(s.CommandId is not null&&world.ScriptCommandOutcomes!.TryGetValue(CommandIdentity.Key(team,s.CommandId),out var original)
                        &&r.OriginalOutcome==new ScriptOriginalOutcome(original.Receipt.Submission!.Id,original.Receipt.Status,original.Receipt.ReasonCode)
                        &&r.OriginalOutcome.SubmissionId<s.Id);
                }else {
                    Need(r.OriginalOutcome is null);
                    if(r.Status==ScriptFeedbackStatus.accepted||r.ReasonCode is not("INVALID_COMMAND_ID" or "COMMAND_ID_REUSED"))
                        Need(s.CommandId is not null&&world.ScriptCommandOutcomes!.TryGetValue(CommandIdentity.Key(team,s.CommandId),out var stored)&&stored.Team==team&&stored.Receipt==r);
                }
            }else{
                Need(r.Kind==ScriptFeedbackKind.activation&&r.Submission is null&&r.OriginalOutcome is null
                    &&world.Ships.Any(s=>s.Id==r.EntityId&&s.Team==team&&s.Abilities.Any(a=>a.Id==r.AbilityId)));
                Need(r.Status==ScriptFeedbackStatus.paid?r.ReasonCode is null&&r.PaidCapacitorGJ is double amount&&double.IsFinite(amount)&&amount>=0
                    :r.Status==ScriptFeedbackStatus.failed&&r.ReasonCode is not null&&r.PaidCapacitorGJ is null);
                if(r.OriginSubmissionId is {} id){
                    Need(r.OriginCommandId is not null&&world.ScriptCommandOutcomes!.TryGetValue(CommandIdentity.Key(team,r.OriginCommandId),out var o)
                        &&o.Receipt.EventSequence<r.EventSequence&&o.Receipt.Status==ScriptFeedbackStatus.accepted&&o.Receipt.Submission is {} s&&s.Id==id&&EntityCommandPolicy.ActivationCommand(s.Kind)&&s.EntityId==r.EntityId&&s.AbilityId==r.AbilityId);
                }else Need(r.OriginCommandId is null);
            }
        }
    }
}
