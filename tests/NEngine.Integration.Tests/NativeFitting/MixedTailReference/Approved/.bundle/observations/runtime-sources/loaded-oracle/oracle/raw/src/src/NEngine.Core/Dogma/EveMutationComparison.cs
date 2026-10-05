namespace NEngine.Core.Dogma;

public sealed record EveMutationComparison(double? Difference,string? DifferenceReason,
    double? RelativeChange,string? RelativeChangeReason,string ChangeState,string? DirectionReason)
{
    public string RuleVersion=>"mutation-comparison-v2";
    public string RelativeChangeConvention=>"value_minus_base_divided_by_absolute_base";
    public NEngine.Core.Data.SdeRecordSource? DirectionSource { get; init; }
    public string DirectionPolicy=>"dynamic_explicit_then_dogma_explicit_else_unknown-v1";
    public string Scope=>"single_attribute_numeric_direction_not_overall_combat_utility";
    public static EveMutationComparison Compare(EveMutationRange range,double value){
        var delta=value-range.BaseValue;
        if(!double.IsFinite(delta))return new(null,"COMPARISON_NONFINITE",null,"COMPARISON_NONFINITE","unknown","COMPARISON_NONFINITE");
        var relative=range.BaseValue==0?(double?)null:delta/Math.Abs(range.BaseValue);
        var reason=range.BaseValue==0?"ZERO_BASELINE":relative is double r&&!double.IsFinite(r)?"COMPARISON_NONFINITE":null;
        if(reason is not null)relative=null;
        var change=delta==0?"unchanged":range.HighIsGood is null?"unknown":(delta>0)==range.HighIsGood.Value?"improved":"degraded";
        return new(delta,null,relative,reason,change,change=="unknown"?"UNKNOWN_IMPROVEMENT_DIRECTION":null){DirectionSource=range.DirectionSource};
    }
}
public sealed record EveMutationComparisonSummary(int Total,int Improved,int Degraded,int Unchanged,int Unknown)
{
    public string Scope=>"counts_of_attribute_directions_not_a_combined_quality_score";
}
