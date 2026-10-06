namespace NEngine.Core;

public sealed record ShipMicroJumpSettings(double DistanceMeters,long PreparationUs,double CapacitorCostGJ,long ReactivationDelayUs,double SignatureBonusPercent)
{ public GroupMicroJumpSettings? Group { get; init; } }
public sealed record ShipMicroJumpPlan(string SourceId,string AbilityId,long ActivationSequence,long StartedAtUs,long DueAtUs,ShipMicroJumpSettings Settings)
{
    public GroupMicroJumpResult? GroupResult { get; init; }
    public string RuleVersion { get; init; }=ShipMicroJump.RuleVersion;
    public string Status { get; init; }="preparing";
    public long? EndedAtUs { get; init; }
    public long? EndSequence { get; init; }
    public long? CauseSequence { get; init; }
    public Intent? StopIntent { get; init; }
    public long? ReactivationReadyAtUs { get; init; }
    public string? Reason { get; init; }
    public string? BlockerEffectId { get; init; }
    public Vec3? Before { get; init; }
    public Vec3? After { get; init; }
    public Vec3? CompletionHeading { get; init; }
    public Vec3? RetainedVelocity { get; init; }
}
// Pure transition kernel used by the scheduler and checkpoint replay. Paid activation is a caller precondition.
// Explicit experiment: completion-time heading, completion-relative displacement, cooldown from actual termination.
public static class ShipMicroJump
{
    public const string RuleVersion="ship-mjd-completion-heading-termination-cooldown-experiment-v1";
    public static void ValidateSettings(ShipMicroJumpSettings s){
        GroupMicroJump.ValidateSettings(s?.Group);
        if(s is null||!double.IsFinite(s.DistanceMeters)||s.DistanceMeters is <=0 or >1e9||s.PreparationUs is <1000 or >3600_000_000L
            ||!double.IsFinite(s.CapacitorCostGJ)||s.CapacitorCostGJ is <0 or >1e9||s.ReactivationDelayUs is <0 or >3600_000_000L
            ||!double.IsFinite(s.SignatureBonusPercent)||s.SignatureBonusPercent is <0 or >1000)
            throw new EngineException("SHIP_MJD_SETTINGS","Bounded sourced ship microjump settings required.");
    }
    public static ShipMicroJumpPlan Prepare(string sourceId,string abilityId,long sequence,long now,ShipMicroJumpSettings settings){
        ValidateSettings(settings);
        if(string.IsNullOrWhiteSpace(sourceId)||string.IsNullOrWhiteSpace(abilityId)||sequence<=0||now<0||now>long.MaxValue-settings.PreparationUs-settings.ReactivationDelayUs)
            throw new EngineException("SHIP_MJD_ACTIVATION","Valid paid activation identity and bounded clock required.");
        return new(sourceId,abilityId,sequence,now,checked(now+settings.PreparationUs),settings);
    }
    static void Pending(ShipMicroJumpPlan p,long now){
        if(p is null)throw new EngineException("SHIP_MJD_TRANSITION","Microjump preparation required.");
        ValidateSettings(p.Settings);
        if(p.RuleVersion!=RuleVersion||p.Status!="preparing"||string.IsNullOrWhiteSpace(p.SourceId)||string.IsNullOrWhiteSpace(p.AbilityId)||p.ActivationSequence<=0
            ||p.StartedAtUs<0||p.StartedAtUs>long.MaxValue-p.Settings.PreparationUs-p.Settings.ReactivationDelayUs
            ||p.DueAtUs!=p.StartedAtUs+p.Settings.PreparationUs
            ||now<p.StartedAtUs||now>p.DueAtUs||p.EndedAtUs is not null||p.ReactivationReadyAtUs is not null||p.Reason is not null
            ||p.GroupResult is not null||p.EndSequence is not null||p.CauseSequence is not null||p.StopIntent is not null||p.BlockerEffectId is not null||p.Before is not null||p.After is not null||p.CompletionHeading is not null||p.RetainedVelocity is not null)
            throw new EngineException("SHIP_MJD_TRANSITION","Unterminated microjump preparation and valid transition time required.");
    }
    static bool InBounds(Vec3? p)=>p is not null&&double.IsFinite(p.X)&&double.IsFinite(p.Y)&&double.IsFinite(p.Z)
        &&Math.Abs(p.X)<=1e9&&Math.Abs(p.Y)<=1e9&&Math.Abs(p.Z)<=1e9;
    static bool UnitHeading(Vec3? p)=>InBounds(p)&&Math.Abs(p!.Length()-1)<=1e-9;
    public static ShipMicroJumpPlan Complete(ShipMicroJumpPlan p,long now,Vec3 position,Vec3 heading,Vec3 velocity){
        Pending(p,now);
        if(now!=p.DueAtUs||!UnitHeading(heading)||!InBounds(position)||!InBounds(velocity))
            throw new EngineException("SHIP_MJD_GEOMETRY","Completion time, explicit unit heading and finite bounded geometry required.");
        var destination=position+heading*p.Settings.DistanceMeters;var valid=InBounds(destination);
        return p with{Status=valid?"completed":"failed",EndedAtUs=now,ReactivationReadyAtUs=checked(now+p.Settings.ReactivationDelayUs),
            Before=position,After=valid?destination:null,CompletionHeading=heading,RetainedVelocity=velocity,Reason=valid?null:"DESTINATION_OUT_OF_BOUNDS"};
    }
    public static ShipMicroJumpPlan Cancel(ShipMicroJumpPlan p,long now,string reason,string? blocker=null){
        Pending(p,now);
        if(reason is not("SOURCE_DESTROYED" or "SPATIAL_DEPARTURE" or "MICROJUMP_INHIBITED" or "MODE_MICROJUMP_INHIBITED" or "MANUAL_STOP" or "MODULE_BURNED_OUT" or "SOURCE_CLOAKED")
            ||(reason=="MICROJUMP_INHIBITED"?string.IsNullOrWhiteSpace(blocker):blocker is not null))
            throw new EngineException("SHIP_MJD_CANCEL","Explicit termination reason and causal blocker required for interruption.");
        return p with{Status="cancelled",EndedAtUs=now,ReactivationReadyAtUs=checked(now+p.Settings.ReactivationDelayUs),Reason=reason,BlockerEffectId=blocker};
    }
}
