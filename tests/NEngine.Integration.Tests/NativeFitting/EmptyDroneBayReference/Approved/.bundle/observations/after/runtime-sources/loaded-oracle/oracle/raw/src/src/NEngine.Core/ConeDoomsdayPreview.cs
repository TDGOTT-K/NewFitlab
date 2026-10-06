using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record ConeDoomsdayAim(string Policy,long StartedAtUs,Vec3 Origin,Vec3 AimPoint,double ExperimentalHalfAngleDegrees,
    IReadOnlyList<long> PulseOrdinals,IReadOnlyList<BeamPointSample> Targets);
public sealed record ConeDoomsdayPulsePlan(long StartedAtUs,long WarningDurationUs,long DamageDurationUs,long IntervalUs,
    long FirstAtUs,long EndExclusiveUs,long PulseCount,ConeGeometryDefinition Geometry);
public sealed record ConeDoomsdayPulseSample(long Ordinal,long TimeUs,Vec3 DirectionUnitVector,IReadOnlyList<ConePointIntersection> Targets);
public sealed record ConeDoomsdayPreviewResult(string Policy,string GeometryRule,string SourceRule,string SourceFitHash,string ModuleId,int TypeId,
    ScriptNumber NativeHalfAngleDegrees,ConeDoomsdayPulsePlan Plan,IReadOnlyList<ConeDoomsdayPulseSample> Samples)
{
    public bool NativeBattleSupported=>false;
    public bool NativeGeometryVerified=>false;
    public bool NativeTimingVerified=>false;
    public bool DamageOrEnergyDelivered=>false;
}

/// <summary>Pure experiment preparation. Source authentication is required at the external boundary.</summary>
public static class ConeDoomsdayPreview
{
    public const string Policy="cone-explicit-angle-radial-range-warning-start-end-exclusive-experiment-v1";
    public static ConeDoomsdayPulsePlan Plan(long start,long warning,long duration,long interval,ConeGeometryDefinition geometry){
        _=ConeGeometry.Direction(geometry);
        if(start<0||warning<=0||duration<=0||interval<=0||warning>3_600_000_000||duration>3_600_000_000||interval>duration)
            throw new EngineException("CONE_CLOCK","Bounded independent warning, damage window and pulse interval required.");
        long first,end;try{first=checked(start+warning);end=checked(first+duration);}catch(OverflowException){throw new EngineException("CONE_CLOCK","Absolute pulse clock overflow.");}
        return new(start,warning,duration,interval,first,end,PeriodicPulseSchedule.CountThrough(first,interval,end,end-1),geometry);
    }
    public static ConeDoomsdayPulseSample Sample(ConeDoomsdayPulsePlan plan,long ordinal,IReadOnlyList<BeamPointSample> targets){
        if(plan is null||Plan(plan.StartedAtUs,plan.WarningDurationUs,plan.DamageDurationUs,plan.IntervalUs,plan.Geometry)!=plan)
            throw new EngineException("CONE_CLOCK","Retained plan differs from explicit source durations.");
        if(ordinal<0||ordinal>=plan.PulseCount)throw new EngineException("CONE_PULSE_ORDINAL","Pulse ordinal outside end-exclusive window.");
        ValidateTargets(targets);
        var time=PeriodicPulseSchedule.Next(plan.FirstAtUs,plan.IntervalUs,plan.EndExclusiveUs,ordinal)!.Value;
        return new(ordinal,time,ConeGeometry.Direction(plan.Geometry),targets.Select(t=>ConeGeometry.Intersect(plan.Geometry,t)).ToArray());
    }
    static void ValidateTargets(IReadOnlyList<BeamPointSample> targets){
        if(targets is null||targets.Count>256||targets.Any(t=>t is null||string.IsNullOrWhiteSpace(t.Id)||t.PositionMeters is null)
            ||targets.Select(t=>t.Id).Distinct(StringComparer.Ordinal).Count()!=targets.Count)
            throw new EngineException("CONE_TARGETS","At most 256 uniquely identified finite target centers required.");
        foreach(var target in targets)WorldFactory.CheckVector(target.PositionMeters);
    }
    public static ConeDoomsdayPreviewResult Preview(EveConeDoomsdayInput input,ConeDoomsdayAim aim){
        if(input is null||input.Parameters is null||input.Family!="cone"||aim is null||aim.Policy!=Policy||aim.PulseOrdinals is null
            ||aim.PulseOrdinals.Count>256||aim.PulseOrdinals.Distinct().Count()!=aim.PulseOrdinals.Count)
            throw new EngineException("CONE_POLICY","Explicit cone source, experimental policy and at most 256 distinct ordinals required.");
        ValidateTargets(aim.Targets);
        var p=input.Parameters;var g=new ConeGeometryDefinition(aim.Origin,aim.AimPoint,p.SourceRangeMeters,aim.ExperimentalHalfAngleDegrees);
        var plan=Plan(aim.StartedAtUs,p.WarningDurationUs,p.DamageDurationUs,p.DamageCycleTimeUs,g);
        return new(Policy,ConeGeometry.RuleVersion,input.RuleVersion,input.FitHash,input.ModuleId,input.TypeId,input.ConeHalfAngleDegrees,
            plan,aim.PulseOrdinals.Select(i=>Sample(plan,i,aim.Targets)).ToArray());
    }
}
