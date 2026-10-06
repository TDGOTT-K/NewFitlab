using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record EnergyInputs([property:JsonRequired] long TimeUs,[property:JsonRequired] double SourceCapacity,
    [property:JsonRequired] double TargetCapacity,[property:JsonRequired] double SourceAmount,[property:JsonRequired] double TargetAmount,
    [property:JsonRequired] string RuleVersion=EnergySystem.RuleVersion)
{
    public string SourceResourcePolicy { get; init; }="modeled_capacitor";
    public EnergyRangeInputs? Range { get; init; }
    public double? SourceFraction=>SourceCapacity==0?null:SourceAmount/SourceCapacity;
    public double? TargetFraction=>TargetCapacity==0?null:TargetAmount/TargetCapacity;
    public double SourceHeadroom=>SourceCapacity-SourceAmount;
    public double TargetHeadroom=>TargetCapacity-TargetAmount;
    public void Validate()
    {
        if(SourceResourcePolicy is not("modeled_capacitor" or "unused_native_fighter_neutralizer")
            ||SourceResourcePolicy=="unused_native_fighter_neutralizer"&&(SourceCapacity!=0||SourceAmount!=0)
            ||RuleVersion!=EnergySystem.RuleVersion||TimeUs<0||new[]{SourceCapacity,TargetCapacity,SourceAmount,TargetAmount}.Any(x=>!double.IsFinite(x)||x<0)
            ||SourceAmount>SourceCapacity||TargetAmount>TargetCapacity)
            throw new EngineException("ENERGY_STATE","Invalid captured energy capacities, amounts, time or rule version.");
        Range?.Validate();
    }
}
public sealed record EnergyLimits(double EffectiveRequest,bool ConditionSatisfied,double ResourceCeiling,double Applied,
    double Resisted,double ConditionRejected,double ResourceLimited,string? Reason,double AfterResistance,double RangeRejected,
    double AfterAssistance,double ReceiverBonus,double AssistanceRejected,double AvailableRequest);
