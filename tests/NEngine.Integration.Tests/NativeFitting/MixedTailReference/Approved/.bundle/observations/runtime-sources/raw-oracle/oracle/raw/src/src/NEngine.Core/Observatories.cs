namespace NEngine.Core;

public sealed record ObservatorySettings(string LifetimePolicy,long ActivationDelayUs,long PulseIntervalUs,long LifetimeUs,double DecloakChance)
{
    public string RuleVersion { get; init; }=Observatories.RuleVersion;
}
public sealed record ObservatoryState(string Id,long DeployedAtUs,long ProcessedUntilUs,int PulsesIssued,long? DestroyedAtUs=null)
{
    public string RuleVersion { get; init; }=Observatories.RuleVersion;
}
public sealed record ObservatoryPulse(string ObservatoryId,int Ordinal,long TimeUs,double Chance);
public sealed record ObservatoryAdvance(ObservatoryState State,IReadOnlyList<ObservatoryPulse> Pulses);

/// <summary>Pure lifecycle, driven by the existing world clock. No independent scheduler or random stream.</summary>
public static class Observatories
{
    public const string RuleVersion="mobile-observatory-lifecycle-experiment-v1";
    public const string PatchLifetime="ccp-2021-06-08-patch-6030s";
    public const string AnnouncementLifetime="ccp-2021-06-08-announcement-7200s";
    public static ObservatorySettings Settings(string policy)=>new(policy,600_000_000,600_000_000,policy switch{
        PatchLifetime=>6_030_000_000,AnnouncementLifetime=>7_200_000_000,
        _=>throw new EngineException("OBSERVATORY_LIFETIME_POLICY","Select a documented lifetime explicitly; conflicting sources have no implicit default.")},.4);
    public static void Validate(ObservatorySettings p){
        if(p is null||p.RuleVersion!=RuleVersion||p!=Settings(p.LifetimePolicy))
            throw new EngineException("OBSERVATORY_SETTINGS","Documented, versioned pulse parameters and an explicit lifetime policy required.");
    }
    public static ObservatoryState Deploy(ObservatorySettings p,string id,long now){
        Validate(p);
        if(string.IsNullOrWhiteSpace(id)||id.Length>80||now<0||now>long.MaxValue-p.LifetimeUs)
            throw new EngineException("OBSERVATORY_DEPLOYMENT","Bounded identity and representable nonnegative deployment time required.");
        return new(id,now,now,0);
    }
    static int Count(ObservatorySettings p,ObservatoryState s,long through){
        var end=s.DeployedAtUs+p.LifetimeUs;
        if(s.DestroyedAtUs is long destroyed)end=Math.Min(end,destroyed);
        return checked((int)PeriodicPulseSchedule.CountThrough(s.DeployedAtUs+p.ActivationDelayUs,p.PulseIntervalUs,end,through));
    }
    public static void Validate(ObservatorySettings p,ObservatoryState s,long now){
        Validate(p);
        if(s is null||s.RuleVersion!=RuleVersion||string.IsNullOrWhiteSpace(s.Id)||s.Id.Length>80||s.DeployedAtUs<0||s.DeployedAtUs>long.MaxValue-p.LifetimeUs
            ||s.ProcessedUntilUs<s.DeployedAtUs||s.ProcessedUntilUs>now
            ||s.DestroyedAtUs is long destroyed&&(destroyed<s.DeployedAtUs||destroyed>s.ProcessedUntilUs||destroyed>=s.DeployedAtUs+p.LifetimeUs)
            ||s.PulsesIssued!=Count(p,s,s.ProcessedUntilUs))
            throw new EngineException("OBSERVATORY_STATE","Pulse ordinal, destruction and monotonic processing clock must agree.");
    }
    public static string Status(ObservatorySettings p,ObservatoryState s,long now){
        Validate(p,s,now);return s.DestroyedAtUs is not null?"destroyed":now>=s.DeployedAtUs+p.LifetimeUs?"expired":now>=s.DeployedAtUs+p.ActivationDelayUs?"active":"deploying";
    }
    public static long? NextPulseAt(ObservatorySettings p,ObservatoryState s){
        Validate(p,s,s.ProcessedUntilUs);
        return s.DestroyedAtUs is null?PeriodicPulseSchedule.Next(s.DeployedAtUs+p.ActivationDelayUs,p.PulseIntervalUs,s.DeployedAtUs+p.LifetimeUs,s.PulsesIssued):null;
    }
    public static ObservatoryAdvance Advance(ObservatorySettings p,ObservatoryState s,long now){
        Validate(p,s,now);var count=Count(p,s,now);
        var due=Enumerable.Range(s.PulsesIssued+1,count-s.PulsesIssued).Select(n=>new ObservatoryPulse(s.Id,n,s.DeployedAtUs+p.ActivationDelayUs+(long)(n-1)*p.PulseIntervalUs,p.DecloakChance)).ToArray();
        return new(s with{ProcessedUntilUs=now,PulsesIssued=count},due);
    }
    public static ObservatoryState Destroy(ObservatorySettings p,ObservatoryState s,long now){
        Validate(p,s,now);
        if(s.DestroyedAtUs is not null||now>=s.DeployedAtUs+p.LifetimeUs)return s;
        // A pulse already issued at this time cannot be erased by later destruction.
        if(Count(p,s,now)!=Count(p,s,now-1)&&s.PulsesIssued==Count(p,s,now))
            throw new EngineException("OBSERVATORY_PULSE_ORDER","Destruction at a pulse boundary must precede pulse dispatch.");
        if(Count(p,s,now-1)!=s.PulsesIssued)throw new EngineException("OBSERVATORY_UNPROCESSED_PULSES","Process earlier pulse boundaries before destruction.");
        return s with{ProcessedUntilUs=now,DestroyedAtUs=now};
    }
    public static CloakingTransition ApplyPulse(ObservatoryPulse pulse,CloakingSettings settings,CloakingState cloak,double keyedSample){
        if(pulse is null||string.IsNullOrWhiteSpace(pulse.ObservatoryId)||pulse.Ordinal<=0||pulse.TimeUs<0||pulse.Chance!=.4)
            throw new EngineException("OBSERVATORY_PULSE","A documented per-ship pulse sample is required.");
        return Cloaking.Pulse(settings,cloak,pulse.TimeUs,pulse.Chance,keyedSample,true);
    }
}
