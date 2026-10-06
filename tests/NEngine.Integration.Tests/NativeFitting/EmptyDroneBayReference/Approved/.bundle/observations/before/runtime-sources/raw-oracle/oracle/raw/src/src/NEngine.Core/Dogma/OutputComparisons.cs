namespace NEngine.Core.Dogma;

public sealed record OutputComparison(string Metric,string BaselineMetric,string Unit,
    OutputReadout Current,OutputReadout Baseline,OutputReadout Delta,OutputReadout Ratio,OutputReadout RelativeChange)
{
    public string RuleVersion=>"output-comparison-v1";
    public string Scope=>"same_fit_same_contribution_set_nominal_baseline_not_cross_target_addition";
    public string RatioConvention=>"current_divided_by_baseline_not_clamped";
    public string RelativeChangeConvention=>"current_minus_baseline_divided_by_absolute_baseline";
}

public static class OutputComparisons
{
    public static string? BaselineMetric(string metric)=>metric switch{
        "appliedCycleDps" or "effectiveCycleDps"=>"nominalCycleDps",
        "appliedLoadedCycleDps" or "effectiveLoadedCycleDps"=>"loadedCycleDps",
        "appliedVolley" or "effectiveVolley"=>"volleyDamage",
        "appliedPerMemberDamage" or "effectivePerMemberDamage"=>"perMemberDamage",
        _=>null};

    public static OutputComparison Compare(string metric,string baselineMetric,OutputReadout current,OutputReadout baseline){
        OutputReadout Missing(string unit,string reason)=>new("unavailable",null,unit,null,reason);
        OutputReadout Value(double value,string unit)=>double.IsFinite(value)?new("available",value,unit,null,null):Missing(unit,"COMPARISON_NONFINITE");
        var failure=current.State!="available"||current.Value is null?"CURRENT_READOUT_UNAVAILABLE":
            baseline.State!="available"||baseline.Value is null?"BASELINE_READOUT_UNAVAILABLE":
            current.Unit!=baseline.Unit?"COMPARISON_UNIT_MISMATCH":null;
        if(failure is not null)return new(metric,baselineMetric,current.Unit,current,baseline,
            Missing(current.Unit,failure),Missing("ratio",failure),Missing("ratio",failure));
        var delta=current.Value!.Value-baseline.Value!.Value;
        return new(metric,baselineMetric,current.Unit,current,baseline,Value(delta,current.Unit),
            baseline.Value==0?Missing("ratio","ZERO_BASELINE"):Value(current.Value.Value/baseline.Value.Value,"ratio"),
            baseline.Value==0?Missing("ratio","ZERO_BASELINE"):Value(delta/Math.Abs(baseline.Value.Value),"ratio"));
    }

    public static Dictionary<string,OutputComparison> ForItem(OutputContribution item)=>item.Metrics
        .Where(p=>BaselineMetric(p.Key) is {} b&&item.Metrics.ContainsKey(b))
        .ToDictionary(p=>p.Key,p=>Compare(p.Key,BaselineMetric(p.Key)!,p.Value,item.Metrics[BaselineMetric(p.Key)!]));

    public static OutputComparison? ForSelection(List<OutputContribution> items,OutputAggregate? selection){
        if(selection is null||BaselineMetric(selection.Metric) is not {} baselineMetric)return null;
        var ids=selection.Groups.SelectMany(g=>g.ContributionIds).Concat(selection.Exclusions.Select(e=>e.ContributionId)).ToList();
        var baseline=OutputContributions.Aggregate(items,new(baselineMetric,ids));
        OutputReadout Read(OutputAggregate a)=>a.CompleteSelection&&a.Total is double value&&a.Groups.Count==1
            ?new("available",value,a.Groups[0].Unit,a.Groups[0].AggregationKey,null)
            :new(a.Status,null,a.Groups.FirstOrDefault()?.Unit??items.FirstOrDefault()?.Metrics[a.Metric].Unit??"unknown",null,"SELECTION_NOT_COMPLETE");
        return Compare(selection.Metric,baselineMetric,Read(selection),Read(baseline));
    }
}
