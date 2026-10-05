namespace NEngine.Core;

public sealed record ScriptNaniteModule(string ModuleId,double HitpointsHP,double CapacityHP,double RateHPPerMinute,
    ScriptNumber ExperimentalPasteUnitsPerHP,ScriptNumber NativePasteQuantity);
public sealed record ScriptNaniteJob(string Id,string ModuleId,string CommandId,string? StopCommandId,string Status,
    long StartedAtUs,long DueAtUs,long StartEventSequence,long? EndedAtUs,long? EndEventSequence,string? ReasonCode,
    double InitialHitpointsHP,double TargetHitpointsHP,double RestoredHitpointsHP,int ReservedPaste,
    int? ConsumedPaste,int? ReturnedPaste,int? LostPaste);
public sealed record ScriptNaniteRepairs(ScriptSupport Support,string ReasonCode,string? Policy,string? NumericalRule,
    int? AvailablePaste,int RetentionLimit,int OmittedJobs,IReadOnlyList<ScriptNaniteModule> Modules,IReadOnlyList<ScriptNaniteJob> Jobs);

/// <summary>Allowlisted projection of own-team observations; support is never an admission promise.</summary>
public static class ScriptNaniteRepairViews
{
    public static ScriptNaniteRepairs Missing()=>new(ScriptSupport.unsupported,"NANITE_NOT_REGISTERED",null,null,null,64,0,[],[]);
    public static ScriptNaniteRepairs Describe(string shipId,Observation observation){
        var view=observation.NaniteRepairs.SingleOrDefault(v=>v.ShipId==shipId);
        if(view is null)return Missing();
        return new(ScriptSupport.supported,"EXPLICIT_NANITE_EXPERIMENT_NOT_ADMISSION",view.Policy,view.NumericalRule,
            view.AvailablePaste,64,view.OmittedJobs,view.Modules.Select(m=>m with{NativePasteQuantity=m.NativePasteQuantity with{},ExperimentalPasteUnitsPerHP=m.ExperimentalPasteUnitsPerHP with{}}).ToArray(),
            view.RecentJobs.Select(j=>new ScriptNaniteJob(j.Id,j.ModuleId,j.Command.CommandId,j.StopCommand?.CommandId,j.Status,
                j.StartedAtUs,j.DueAtUs,j.StartSequence,j.EndedAtUs,j.EndSequence,j.Reason,j.InitialHitpoints,j.TargetHitpoints,
                j.RestoredHitpoints,j.ReservedPaste,j.ConsumedPaste,j.ReturnedPaste,j.LostPaste)).ToArray());
    }
}
