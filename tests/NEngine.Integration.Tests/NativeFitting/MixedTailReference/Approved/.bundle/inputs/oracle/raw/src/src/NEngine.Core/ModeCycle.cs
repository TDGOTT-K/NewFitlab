namespace NEngine.Core;

// Resource settlement is deliberately outside the lifecycle state machine.
public sealed record ModeCycleSettings(long DurationUs,bool AutoRepeat);
public sealed record ModeCycleState(string SourceId,string AbilityId,long OriginalReceiptSequence,long ActivationSequence,
    long StartedAtUs,long DueAtUs,ModeCycleSettings Settings)
{
    public long? PreviousActivationSequence { get; init; }
    public long? StopReceiptSequence { get; init; }
    public long? StopRequestedAtUs { get; init; }
    public string Status { get; init; }="active";
    public long? EndedAtUs { get; init; }
    public long? EndSequence { get; init; }
    public long? CauseSequence { get; init; }
    public string? Reason { get; init; }
}

/// <summary>Shared paid-period transitions. Caller proves resource settlement before Begin/Renew.</summary>
public static class ModeCycle
{
    public const string RuleVersion="paid-mode-boundary-stop-v1";
    public static void ValidateSettings(ModeCycleSettings s){
        if(s is null||s.DurationUs is <1 or >3_600_000_000L)
            throw new EngineException("MODE_POLICY","Bounded positive duration required.");
    }
    // Payment completion is a caller precondition, as for the ship-MJD transition kernel.
    public static ModeCycleState Begin(string source,string ability,long receipt,long activation,long now,ModeCycleSettings settings)
    {
        ValidateSettings(settings);
        if(string.IsNullOrWhiteSpace(source)||string.IsNullOrWhiteSpace(ability)||receipt<=0||activation<=receipt||now<0||now>long.MaxValue-settings.DurationUs)
            throw new EngineException("MODE_CYCLE_START","Original accepted receipt, later paid activation and bounded simulation time required.");
        return new(source,ability,receipt,activation,now,now+settings.DurationUs,settings);
    }
    public static void Validate(ModeCycleState p)
    {
        if(p is null)throw new EngineException("MODE_CYCLE_STATE","Cycle required.");
        ValidateSettings(p.Settings);
        _=Begin(p.SourceId,p.AbilityId,p.OriginalReceiptSequence,p.ActivationSequence,p.StartedAtUs,p.Settings);
        if(p.DueAtUs!=p.StartedAtUs+p.Settings.DurationUs
            ||p.PreviousActivationSequence is {} previous&&(previous<=p.OriginalReceiptSequence||previous>=p.ActivationSequence)
            ||p.StopReceiptSequence.HasValue!=p.StopRequestedAtUs.HasValue
            ||p.StopReceiptSequence is {} stop&&(stop<=p.ActivationSequence||p.StopRequestedAtUs<p.StartedAtUs||p.StopRequestedAtUs>=p.DueAtUs)
            ||p.Status is not("active" or "ended")
            ||p.Status=="active"&&(p.EndedAtUs is not null||p.EndSequence is not null||p.Reason is not null||p.CauseSequence is not null)
            ||p.CauseSequence is {} cause&&(cause<=p.ActivationSequence||p.EndSequence is null||cause>=p.EndSequence||p.Reason is "STOP_REQUESTED" or "CYCLE_EXPIRED")
            ||p.Status=="ended"&&(p.EndedAtUs is null||p.EndedAtUs<p.StartedAtUs||p.EndedAtUs>p.DueAtUs||p.EndSequence is null
                ||p.EndSequence<=Math.Max(p.ActivationSequence,p.StopReceiptSequence??0)||p.EndedAtUs<p.StopRequestedAtUs
                ||p.Reason is not("STOP_REQUESTED" or "CYCLE_EXPIRED" or "SOURCE_DESTROYED" or "MODULE_BURNED_OUT" or "SOURCE_NOT_IN_SPACE" or "MODULE_OFFLINE")
                ||p.Reason is "STOP_REQUESTED" or "CYCLE_EXPIRED"&&(p.EndedAtUs!=p.DueAtUs||(p.Reason=="STOP_REQUESTED")!=p.StopReceiptSequence.HasValue)))
            throw new EngineException("MODE_CYCLE_STATE","Inconsistent cycle times, state or causal sequence.");
    }
    static void Active(ModeCycleState p,long now,long sequence)
    {
        Validate(p);
        if(p.Status!="active"||now<p.StartedAtUs||now>p.DueAtUs||now<p.StopRequestedAtUs||sequence<=Math.Max(p.ActivationSequence,p.StopReceiptSequence??0))
            throw new EngineException("MODE_CYCLE_TRANSITION","Active cycle and increasing causal time/sequence required.");
    }
    public static ModeCycleState RequestStop(ModeCycleState p,long now,long receipt)
    {
        Active(p,now,receipt);
        if(now==p.DueAtUs)throw new EngineException("MODE_BOUNDARY_ORDER","Settle expiry/renewal before commands at the same boundary.");
        // An accepted duplicate stop must not rewrite the actual first stop origin.
        return p.StopReceiptSequence is not null?p:p with{StopReceiptSequence=receipt,StopRequestedAtUs=now};
    }
    public static ModeCycleState Expire(ModeCycleState p,long now,long sequence)
    {
        Active(p,now,sequence);
        if(now!=p.DueAtUs)throw new EngineException("MODE_CYCLE_DUE","Expiry must occur at the exact engine boundary.");
        return p with{Status="ended",EndedAtUs=now,EndSequence=sequence,Reason=p.StopReceiptSequence is null?"CYCLE_EXPIRED":"STOP_REQUESTED"};
    }
    public static ModeCycleState ForceEnd(ModeCycleState p,long now,long sequence,string reason)
    {
        Active(p,now,sequence);
        if(reason is not("SOURCE_DESTROYED" or "MODULE_BURNED_OUT" or "SOURCE_NOT_IN_SPACE" or "MODULE_OFFLINE"))
            throw new EngineException("MODE_FORCED_END","Explicit physical termination cause required; manual stop cannot cancel a paid cycle.");
        return p with{Status="ended",EndedAtUs=now,EndSequence=sequence,Reason=reason};
    }
    public static ModeCycleState Renew(ModeCycleState previous,long activation)
    {
        Validate(previous);
        if(previous.Status!="ended"||previous.Reason!="CYCLE_EXPIRED"||!previous.Settings.AutoRepeat||activation<=previous.EndSequence)
            throw new EngineException("MODE_RENEWAL","Only a normally expired repeat-enabled cycle can begin a separately paid successor.");
        return Begin(previous.SourceId,previous.AbilityId,previous.OriginalReceiptSequence,activation,previous.DueAtUs,previous.Settings)
            with{PreviousActivationSequence=previous.ActivationSequence};
    }
}
