using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record BeamDoomsdayAim(string Policy,long StartedAtUs,Vec3 Origin,Vec3 AimPoint,Vec3? EndAimPoint,
    IReadOnlyList<long> PulseOrdinals,IReadOnlyList<BeamPointSample> Targets);
public sealed record BeamDoomsdayPulsePlan(string Family,long StartedAtUs,long WarningDurationUs,long DamageDurationUs,long IntervalUs,
    long FirstAtUs,long EndExclusiveUs,long PulseCount,BeamGeometryDefinition Geometry);
public sealed record BeamDoomsdayPulseSample(long Ordinal,long TimeUs,double SweepFraction,Vec3 DirectionUnitVector,IReadOnlyList<BeamPointIntersection> Targets);
public sealed record BeamDoomsdayPreviewResult(string Policy,string SourceRule,string SourceFitHash,string ModuleId,int TypeId,BeamDoomsdayPulsePlan Plan,IReadOnlyList<BeamDoomsdayPulseSample> Samples)
{
    public bool NativeBattleSupported=>false;
    public bool NativeTimingVerified=>false;
    public bool DamageOrEnergyDelivered=>false;
}
/// <summary>Pure preparation only. Actual world scheduling must use the shared pulse clock and validate the source separately.</summary>
public static class BeamDoomsdayPreview
{
    public const string Policy="beam-warning-start-end-exclusive-anchored-shortest-arc-experiment-v1";
    public static BeamDoomsdayPulsePlan Plan(string family,long start,long warning,long duration,long interval,BeamGeometryDefinition geometry){
        BeamGeometry.Validate(geometry);
        if(geometry.Family!=family||start<0||warning<=0||duration<=0||interval<=0||warning>3_600_000_000||duration>3_600_000_000||interval>duration)
            throw new EngineException("BEAM_CLOCK","Explicit bounded independent warning, damage duration and pulse interval required.");
        long first,end;try{first=checked(start+warning);end=checked(first+duration);}catch(OverflowException){throw new EngineException("BEAM_CLOCK","Absolute pulse clock overflow.");}
        var count=PeriodicPulseSchedule.CountThrough(first,interval,end,end-1);
        return new(family,start,warning,duration,interval,first,end,count,geometry);
    }
    public static BeamDoomsdayPulseSample Sample(BeamDoomsdayPulsePlan plan,long ordinal,IReadOnlyList<BeamPointSample> targets){
        if(plan is null)throw new EngineException("BEAM_CLOCK","Explicit pulse plan required.");
        var expected=Plan(plan.Family,plan.StartedAtUs,plan.WarningDurationUs,plan.DamageDurationUs,plan.IntervalUs,plan.Geometry);
        if(expected!=plan)throw new EngineException("BEAM_CLOCK","Retained plan clocks differ from their source durations.");
        if(ordinal<0||ordinal>=plan.PulseCount)throw new EngineException("BEAM_PULSE_ORDINAL","Pulse ordinal outside end-exclusive damage window.");
        BeamGeometry.ValidateTargets(targets);
        var time=PeriodicPulseSchedule.Next(plan.FirstAtUs,plan.IntervalUs,plan.EndExclusiveUs,ordinal)!.Value;
        var fraction=(double)(time-plan.FirstAtUs)/plan.DamageDurationUs;
        return new(ordinal,time,fraction,BeamGeometry.Direction(plan.Geometry,fraction),targets.Select(t=>BeamGeometry.Intersect(plan.Geometry,fraction,t)).ToArray());
    }
    public static BeamDoomsdayPreviewResult Preview(EveBeamDoomsdayInput input,BeamDoomsdayAim aim){
        if(input is null||input.Parameters is null||aim is null||aim.Policy!=Policy||aim.PulseOrdinals is null||aim.PulseOrdinals.Count>256||aim.PulseOrdinals.Distinct().Count()!=aim.PulseOrdinals.Count)
            throw new EngineException("BEAM_POLICY","Explicit experimental policy and at most 256 distinct pulse ordinals required.");
        BeamGeometry.ValidateTargets(aim.Targets);
        var p=input.Parameters;var g=new BeamGeometryDefinition(input.Family,aim.Origin,aim.AimPoint,aim.EndAimPoint,p.SourceRangeMeters,p.DamageRadiusMeters);
        var plan=Plan(input.Family,aim.StartedAtUs,p.WarningDurationUs,p.DamageDurationUs,p.DamageCycleTimeUs,g);
        return new(Policy,input.RuleVersion,input.FitHash,input.ModuleId,input.TypeId,plan,aim.PulseOrdinals.Select(i=>Sample(plan,i,aim.Targets)).ToArray());
    }
}
