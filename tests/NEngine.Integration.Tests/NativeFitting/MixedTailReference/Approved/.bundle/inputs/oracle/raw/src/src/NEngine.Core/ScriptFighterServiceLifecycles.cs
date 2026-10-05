namespace NEngine.Core;

public sealed record ScriptFighterServiceCharge(string AbilityId,int RequestedCharges,int ReservedCharges,
    ScriptNumber DeliveredCharges,ScriptNumber RefundedCharges);
public sealed record ScriptFighterServiceDetails(long RequestedAtUs,long DueAtUs,
    IReadOnlyList<ScriptFighterServiceCharge> Charges,IReadOnlyList<string> ReservedReplacementMemberIds,
    IReadOnlyList<string> DeliveredReplacementMemberIds,IReadOnlyList<string> RefundedReplacementMemberIds,
    ScriptNumber DeliveredReplacementMembers,ScriptNumber RefundedReplacementMembers,ScriptNumber RestoredShieldHp);

/// <summary>Phase-specific facts from engine service transactions. Reservations are never deliveries.</summary>
public static class ScriptFighterServiceLifecycles
{
    static ScriptNumber NotDelivered(ScriptLifecyclePhase phase)=>new(ScriptValueState.notApplicable,null,
        phase==ScriptLifecyclePhase.started?"SERVICE_PENDING":"SERVICE_CANCELLED");
    public static ScriptLifecycleRecord Record(FighterServiceRecord service,long sequence,long eventSequence,long time,ScriptLifecyclePhase phase){
        var source=service.Origin??throw new EngineException("CHECKPOINT_FIGHTER_SERVICE_ORIGIN","Service lifecycle has no accepted origin.");
        var complete=phase==ScriptLifecyclePhase.completed;var cancel=phase==ScriptLifecyclePhase.ended;
        var reserved=service.Replacements.Select(r=>r.ReplacementMemberId).ToArray();
        var delivered=complete?service.DeliveredMembers!.Select(m=>m.Id).ToArray():[];
        ScriptNumber Refund(int count)=>phase==ScriptLifecyclePhase.started?new(ScriptValueState.notApplicable,null,"SERVICE_PENDING"):ScriptNumber.Known(cancel?count:0);
        var details=new ScriptFighterServiceDetails(source.RequestedAtUs,service.DueAtUs,
            service.Rearm.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new ScriptFighterServiceCharge(p.Key,p.Value.Requested,p.Value.Reserved,
                complete?ScriptNumber.Known(p.Value.Reserved):NotDelivered(phase),Refund(p.Value.Reserved))).ToArray(),
            reserved,delivered,cancel?reserved.ToArray():[],complete?ScriptNumber.Known(delivered.Length):NotDelivered(phase),Refund(reserved.Length),
            complete?ScriptNumber.Known(service.DeliveredShields!.Sum(s=>s.After-s.Before)):NotDelivered(phase));
        return new(sequence,time,eventSequence,service.Id,"fighter_service",phase,source.OwnerId,null,service.SquadronId,
            new(source.Kind,service.StartedAtUs,service.StartSequence,source.Submission.Id,source.Submission.CommandId),null,
            cancel?service.Reason:null,null,null,new(ScriptValueState.notApplicable,null,"MULTIPLE_SERVICE_RESULTS")){FighterService=details};
    }
    public static bool SameRecord(ScriptLifecycleRecord a,ScriptLifecycleRecord b)=>
        a with{FighterService=null}==b with{FighterService=null}&&Wire.Encode(a.FighterService)==Wire.Encode(b.FighterService);
}
