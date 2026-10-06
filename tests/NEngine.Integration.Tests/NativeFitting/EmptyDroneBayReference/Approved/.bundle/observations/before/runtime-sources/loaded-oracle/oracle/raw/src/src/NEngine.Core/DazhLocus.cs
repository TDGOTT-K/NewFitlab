namespace NEngine.Core;

public sealed record DazhPulseSettings(long FirstPulseAtUs,string StabilizationPolicy)
{
    public string RuleVersion { get; init; }=DazhLocus.RuleVersion;
    public long IntervalUs=>540_000_000;
    public double Chance=>.6;
}
public sealed record DazhPulseState(string Id,DazhPulseSettings Definition,long ProcessedUntilUs=-1,long PulsesIssued=0,long? StoppedAtUs=null)
{
    public string RuleVersion { get; init; }=DazhLocus.RuleVersion;
}
public sealed record DazhPulse(string SourceId,long Ordinal,long TimeUs);
public sealed record DazhPulseAdvance(DazhPulseState State,IReadOnlyList<DazhPulse> Pulses);

/// <summary>Documented cadence with explicitly unverified phase/stabilization; no NPC combat or region buffs.</summary>
public static class DazhLocus
{
    public const string RuleVersion="dazh-pulse-explicit-phase-experiment-v1";
    public const string Respect="respect-stabilization-experiment";
    public const string Ignore="ignore-stabilization-experiment";
    public static DazhPulseState Create(DazhPulseSettings p,string id){Validate(p);var state=new DazhPulseState(id,p);Validate(p,state,0);return state;}
    public static void Validate(DazhPulseSettings p){
        if(p is null||p.RuleVersion!=RuleVersion||p.FirstPulseAtUs<0||p.StabilizationPolicy is not(Respect or Ignore))
            throw new EngineException("DAZH_SETTINGS","Explicit first pulse phase and stabilization hypothesis required; no inferred default.");
    }
    public static void Validate(DazhPulseSettings p,DazhPulseState s,long now){
        Validate(p);
        if(s is null||s.RuleVersion!=RuleVersion||s.Definition!=p||string.IsNullOrWhiteSpace(s.Id)||s.Id.Length>80||now<0||s.ProcessedUntilUs< -1||s.ProcessedUntilUs>now
            ||s.StoppedAtUs is long stop&&(stop<0||stop>s.ProcessedUntilUs)
            ||s.PulsesIssued!=PeriodicPulseSchedule.CountThrough(p.FirstPulseAtUs,p.IntervalUs,s.StoppedAtUs,s.ProcessedUntilUs))
            throw new EngineException("DAZH_STATE","Pulse count, stop time and processing clock disagree.");
    }
    public static long? Next(DazhPulseSettings p,DazhPulseState s){
        Validate(p,s,Math.Max(0,s.ProcessedUntilUs));return s.StoppedAtUs is null?PeriodicPulseSchedule.Next(p.FirstPulseAtUs,p.IntervalUs,null,s.PulsesIssued):null;
    }
    public static DazhPulseAdvance Advance(DazhPulseSettings p,DazhPulseState s,long now){
        Validate(p,s,now);var count=PeriodicPulseSchedule.CountThrough(p.FirstPulseAtUs,p.IntervalUs,s.StoppedAtUs,now);
        if(count-s.PulsesIssued>10000)throw new EngineException("DAZH_PULSE_BUDGET","At most 10000 pulses may be materialized in one advance.");
        var pulses=Enumerable.Range(0,(int)(count-s.PulsesIssued)).Select(i=>{
            var n=s.PulsesIssued+i;return new DazhPulse(s.Id,n+1,p.FirstPulseAtUs+n*p.IntervalUs);
        }).ToArray();return new(s with{ProcessedUntilUs=now,PulsesIssued=count},pulses);
    }
    public static DazhPulseState Stop(DazhPulseSettings p,DazhPulseState s,long now){
        Validate(p,s,now);if(s.StoppedAtUs is not null)return s;
        if(PeriodicPulseSchedule.CountThrough(p.FirstPulseAtUs,p.IntervalUs,null,now-1)!=s.PulsesIssued)
            throw new EngineException("DAZH_STOP_ORDER","Process earlier pulses and stop before dispatch at the same boundary.");
        return s with{ProcessedUntilUs=now,StoppedAtUs=now};
    }
    public static CloakingTransition Apply(DazhPulseSettings p,DazhPulse pulse,CloakingSettings cloak,CloakingState state,double keyedSample){
        Validate(p);
        if(pulse is null||string.IsNullOrWhiteSpace(pulse.SourceId)||pulse.Ordinal<=0
            ||PeriodicPulseSchedule.Next(p.FirstPulseAtUs,p.IntervalUs,null,pulse.Ordinal-1)!=pulse.TimeUs)
            throw new EngineException("DAZH_PULSE","Pulse ordinal must match its declared global phase.");
        return Cloaking.Pulse(cloak,state,pulse.TimeUs,p.Chance,keyedSample,p.StabilizationPolicy==Respect);
    }
}
