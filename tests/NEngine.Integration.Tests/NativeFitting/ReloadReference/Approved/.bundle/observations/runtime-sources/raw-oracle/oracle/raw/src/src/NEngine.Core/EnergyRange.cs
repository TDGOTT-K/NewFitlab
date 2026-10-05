using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record EnergyRangeInputs([property:JsonRequired] Vec3 SourcePosition,[property:JsonRequired] Vec3 TargetPosition,
    [property:JsonRequired] double OptimalMeters,[property:JsonRequired] double FalloffMeters,
    [property:JsonRequired] string RuleVersion=EnergyRange.RuleVersion)
{
    public double DistanceMeters=>(TargetPosition-SourcePosition).Length();
    public double MaximumMeters=>EnergyRange.Maximum(OptimalMeters,FalloffMeters);
    public bool InRange=>EnergyRange.InRange(DistanceMeters,OptimalMeters,FalloffMeters);
    public double Multiplier=>EnergyRange.Multiplier(DistanceMeters,OptimalMeters,FalloffMeters);
    public void Validate(){
        if(RuleVersion!=EnergyRange.RuleVersion||SourcePosition is null||TargetPosition is null)
            throw new EngineException("ENERGY_RANGE_INPUT","Current rule and both positions required.");
        WorldFactory.CheckVector(SourcePosition);WorldFactory.CheckVector(TargetPosition);
        _=Multiplier;
    }
}

/// <summary>Community-described capacitor falloff with explicit center geometry and cutoff policy.</summary>
public static class EnergyRange
{
    public const string RuleVersion="energy-center-falloff-v1";
    public static double Maximum(double optimal,double falloff){
        if(!double.IsFinite(optimal)||!double.IsFinite(falloff)||optimal<0||falloff<0||optimal+3*falloff>1e9)
            throw new EngineException("ENERGY_RANGE_VALUE","Finite nonnegative ranges bounded to 1e9 meters required.");
        return optimal+3*falloff;
    }
    public static bool InRange(double distance,double optimal,double falloff){
        var maximum=Maximum(optimal,falloff);
        if(!double.IsFinite(distance)||distance<0)throw new EngineException("ENERGY_RANGE_VALUE","Finite nonnegative distance required.");
        return distance<=optimal||(falloff>0&&distance<maximum);
    }
    public static double Multiplier(double distance,double optimal,double falloff){
        if(!InRange(distance,optimal,falloff))return 0;
        return distance<=optimal?1:Math.Pow(.5,Math.Pow((distance-optimal)/falloff,2));
    }
}
