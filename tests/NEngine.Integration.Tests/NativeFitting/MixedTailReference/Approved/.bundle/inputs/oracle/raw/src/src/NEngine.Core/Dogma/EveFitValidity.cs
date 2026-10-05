using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveFitValidity(string State,bool? IsValid,bool StaticChecksComplete,IReadOnlyList<FitIssue> BlockingIssues)
{
    public string RuleVersion=>"static-fitting-validity-v1";
    public string Scope=>"static_installation_and_skills_not_storage_permission_metric_completeness_or_combat_admission";
    public static EveFitValidity Project(EveFitAnalysis analysis){
        var blockers=analysis.Errors.Concat(analysis.Warnings.Where(w=>w.Code=="RESOURCE_EXCEEDED")).ToArray();
        var state=blockers.Length>0?"invalid":analysis.StaticCoverageComplete?"valid":"partial";
        return new(state,state=="partial"?null:state=="valid",analysis.StaticCoverageComplete,blockers);
    }
}
