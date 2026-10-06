using NEngine.Core.Dogma;

namespace NEngine.Core;

// Explicit arena input, never inferred from missing discharge metadata.
public sealed record BastionExperiment(string Policy,double ActivationCostGJ);
public sealed record BastionCycleSettings(long DurationUs,bool AutoRepeat,double ActivationCostGJ,ScriptNumber SourcedCost)
{
    public string Policy { get; init; }=BastionCycle.Policy;
}
public sealed record BastionCycleState(string SourceId,string AbilityId,long OriginalReceiptSequence,long ActivationSequence,
    long StartedAtUs,long DueAtUs,BastionCycleSettings Settings)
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

/// <summary>Pure cycle transitions for future scheduler integration. Does not debit resources or emit events.</summary>
public static class BastionCycle
{
    public const string Policy="bastion-explicit-cost-boundary-stop-experiment-v1";
    public static BastionCycleSettings Configure(EveBastionInput input,BastionExperiment experiment)
    {
        if(experiment is null||experiment.Policy!=Policy||!input.DisallowEarlyDeactivation)
            throw new EngineException("BASTION_POLICY","Explicit arena cost and source prohibition of early deactivation required.");
        var settings=new BastionCycleSettings(input.DurationUs,!input.DisallowAutoRepeat,experiment.ActivationCostGJ,input.CapacitorCostGJ);
        ValidateSettings(settings);return settings;
    }
    public static void ValidateSettings(BastionCycleSettings s)
    {
        if(s is null||s.Policy!=Policy||s.DurationUs is <1 or >3_600_000_000L||!double.IsFinite(s.ActivationCostGJ)||s.ActivationCostGJ is <0 or >1e9
            ||s.SourcedCost!=new ScriptNumber(ScriptValueState.unknown,null,"DISCHARGE_METADATA_NOT_DECLARED"))
            throw new EngineException("BASTION_POLICY","Bounded explicit experiment cost must remain separate from unknown sourced cost.");
    }
    internal static ModeCycleState ToMode(BastionCycleState p){
        if(p is null)throw new EngineException("BASTION_CYCLE_STATE","Cycle required.");
        ValidateSettings(p.Settings);
        return new(p.SourceId,p.AbilityId,p.OriginalReceiptSequence,p.ActivationSequence,p.StartedAtUs,p.DueAtUs,new(p.Settings.DurationUs,p.Settings.AutoRepeat)){
            PreviousActivationSequence=p.PreviousActivationSequence,StopReceiptSequence=p.StopReceiptSequence,StopRequestedAtUs=p.StopRequestedAtUs,
            Status=p.Status,EndedAtUs=p.EndedAtUs,EndSequence=p.EndSequence,CauseSequence=p.CauseSequence,Reason=p.Reason};
    }
    internal static BastionCycleState FromMode(ModeCycleState p,BastionCycleSettings settings)=>new(p.SourceId,p.AbilityId,p.OriginalReceiptSequence,p.ActivationSequence,p.StartedAtUs,p.DueAtUs,settings){
        PreviousActivationSequence=p.PreviousActivationSequence,StopReceiptSequence=p.StopReceiptSequence,StopRequestedAtUs=p.StopRequestedAtUs,
        Status=p.Status,EndedAtUs=p.EndedAtUs,EndSequence=p.EndSequence,CauseSequence=p.CauseSequence,Reason=p.Reason};
    static T Adapt<T>(Func<T> action){try{return action();}catch(EngineException e)when(e.Code.StartsWith("MODE_",StringComparison.Ordinal)){
        throw new EngineException("BASTION_"+e.Code[5..],e.Message);
    }}
    public static BastionCycleState Begin(string source,string ability,long receipt,long activation,long now,BastionCycleSettings settings){
        ValidateSettings(settings);
        return Adapt(()=>FromMode(ModeCycle.Begin(source,ability,receipt,activation,now,new(settings.DurationUs,settings.AutoRepeat)),settings));
    }
    public static void Validate(BastionCycleState p)=>Adapt(()=>{ModeCycle.Validate(ToMode(p));return true;});
    public static BastionCycleState RequestStop(BastionCycleState p,long now,long receipt)=>Adapt(()=>FromMode(ModeCycle.RequestStop(ToMode(p),now,receipt),p.Settings));
    public static BastionCycleState Expire(BastionCycleState p,long now,long sequence)=>Adapt(()=>FromMode(ModeCycle.Expire(ToMode(p),now,sequence),p.Settings));
    public static BastionCycleState ForceEnd(BastionCycleState p,long now,long sequence,string reason)=>Adapt(()=>FromMode(ModeCycle.ForceEnd(ToMode(p),now,sequence,reason),p.Settings));
    public static BastionCycleState Renew(BastionCycleState p,long activation)=>Adapt(()=>FromMode(ModeCycle.Renew(ToMode(p),activation),p.Settings));
}
