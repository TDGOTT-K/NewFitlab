namespace NEngine.Core;

/// <summary>Shared module-cloak lifecycle. Gate/jump invulnerability is a separate mechanism.</summary>
public sealed record CloakingSettings(string ModuleId,int TypeId,bool WarpAllowed,double VelocityMultiplier,
    double TargetingDelaySeconds,double ReactivationDelaySeconds,double StabilizationSeconds)
{
    public string RuleVersion { get; init; }=Cloaking.RuleVersion;
}
public sealed record CloakingState
{
    public string RuleVersion { get; init; }=Cloaking.RuleVersion;
    public bool Cloaked { get; init; }
    public long? CloakedAtUs { get; init; }
    public long? DecloakedAtUs { get; init; }
    public long ReactivationReadyAtUs { get; init; }
    public long TargetingReadyAtUs { get; init; }
    public long StabilizedUntilUs { get; init; }
}
/// <summary>Facts supplied by the shared world, never inferred from a particular hull class.</summary>
public sealed record CloakingActivationFacts(bool Online,bool InSpace,bool Destroyed,int InstalledCloaks,
    bool CompletedIncomingLock,bool OtherCloakActive,bool EnvironmentProhibits,string? NearbyDecloakingObjectId);
public sealed record CloakingTransition(CloakingState State,bool Changed,string? Rejection,string Cause);
public enum CloakedAction { LockTarget, OffensiveModule, NonOffensiveModule, Reload, CargoTransfer, Overheat, Warp, ReceiveCommandBurst }

public static class Cloaking
{
    public const string RuleVersion="module-cloak-lifecycle-experiment-v1";
    public const long NonOffensiveGraceUs=5_000_000;
    public static void Validate(CloakingSettings p){
        if(p is null||p.RuleVersion!=RuleVersion||string.IsNullOrWhiteSpace(p.ModuleId)||p.TypeId<=0
            ||!double.IsFinite(p.VelocityMultiplier)||p.VelocityMultiplier is <=0 or >100
            ||new[]{p.TargetingDelaySeconds,p.ReactivationDelaySeconds,p.StabilizationSeconds}.Any(v=>!double.IsFinite(v)||v is <0 or >86400))
            throw new EngineException("CLOAK_SETTINGS","Source-bound finite cloak multipliers and delays required.");
    }
    static long Time(double seconds)=>checked((long)Math.Ceiling(seconds*1e6));
    public static void Validate(CloakingSettings p,CloakingState s,long now){
        Validate(p);
        if(s is null||s.RuleVersion!=RuleVersion||now<0||s.ReactivationReadyAtUs<0||s.TargetingReadyAtUs<0||s.StabilizedUntilUs<0
            ||s.CloakedAtUs is long start&&(start<0||start>now)
            ||s.DecloakedAtUs is long end&&(end<0||end>now)
            ||s.Cloaked&&s.CloakedAtUs is null
            ||s.CloakedAtUs is null&&(s.DecloakedAtUs is not null||s.ReactivationReadyAtUs!=0||s.TargetingReadyAtUs!=0||s.StabilizedUntilUs!=0)
            ||s.CloakedAtUs is long anchor&&s.StabilizedUntilUs!=checked(anchor+Time(p.StabilizationSeconds))
            ||s.DecloakedAtUs is long off&&(s.ReactivationReadyAtUs!=checked(off+Time(p.ReactivationDelaySeconds))||s.TargetingReadyAtUs!=checked(off+Time(p.TargetingDelaySeconds)))
            ||s.DecloakedAtUs is null&&(s.ReactivationReadyAtUs!=0||s.TargetingReadyAtUs!=0)
            ||s.Cloaked&&s.DecloakedAtUs is long prior&&(s.CloakedAtUs<prior||s.CloakedAtUs<s.ReactivationReadyAtUs)
            ||!s.Cloaked&&s.CloakedAtUs is long on&&(s.DecloakedAtUs is null||s.DecloakedAtUs<on))
            throw new EngineException("CLOAK_STATE","Cloak state, phase and timing anchors disagree.");
    }
    public static CloakingTransition Activate(CloakingSettings p,CloakingState s,long now,CloakingActivationFacts facts){
        Validate(p,s,now);
        if(facts is null||facts.InstalledCloaks<0)throw new EngineException("CLOAK_FACTS","Explicit activation facts required.");
        var reason=s.Cloaked?"ALREADY_CLOAKED":facts.Destroyed?"SOURCE_DESTROYED":!facts.InSpace?"NOT_IN_SPACE":!facts.Online?"MODULE_OFFLINE"
            :facts.InstalledCloaks!=1?"CLOAK_INTERFERENCE":facts.OtherCloakActive?"OTHER_CLOAK_ACTIVE":facts.EnvironmentProhibits?"CLOAK_ENVIRONMENT"
            :facts.CompletedIncomingLock?"ALREADY_TARGETED":facts.NearbyDecloakingObjectId is not null?"CLOAK_PROXIMITY":now<s.ReactivationReadyAtUs?"CLOAK_REACTIVATING":null;
        if(reason is not null)return new(s,false,reason,"activation");
        return new(s with{Cloaked=true,CloakedAtUs=now,StabilizedUntilUs=checked(now+Time(p.StabilizationSeconds))},true,null,"activation");
    }
    public static CloakingTransition Deactivate(CloakingSettings p,CloakingState s,long now,string cause){
        Validate(p,s,now);
        if(cause is not("manual" or "proximity" or "decloaking_pulse" or "module_offline" or "source_destroyed" or "environment" or "microjump_completed"))
            throw new EngineException("CLOAK_CAUSE","Known decloaking cause required; ordinary area damage does not decloak.");
        if(!s.Cloaked)return new(s,false,null,cause);
        return new(s with{Cloaked=false,DecloakedAtUs=now,ReactivationReadyAtUs=checked(now+Time(p.ReactivationDelaySeconds)),TargetingReadyAtUs=checked(now+Time(p.TargetingDelaySeconds))},true,null,cause);
    }
    public static CloakingTransition Pulse(CloakingSettings p,CloakingState s,long now,double chance,double sample,bool respectsStabilization){
        Validate(p,s,now);
        if(!double.IsFinite(chance)||chance is <0 or >1||!double.IsFinite(sample)||sample is <0 or >=1)
            throw new EngineException("CLOAK_PULSE","Explicit probability and externally keyed random sample required.");
        if(!s.Cloaked)return new(s,false,null,"pulse_no_cloak");
        if(respectsStabilization&&now<s.StabilizedUntilUs)return new(s,false,null,"pulse_stabilized");
        return sample<chance?Deactivate(p,s,now,"decloaking_pulse"):new(s,false,null,"pulse_missed");
    }
    public static string? ActionFailure(CloakingSettings p,CloakingState s,long now,CloakedAction action){
        Validate(p,s,now);
        if(!Enum.IsDefined(action))throw new EngineException("CLOAK_ACTION","Known action required.");
        if(!s.Cloaked)return action==CloakedAction.LockTarget&&now<s.TargetingReadyAtUs?"CLOAK_SENSOR_RECALIBRATION":null;
        if(action==CloakedAction.Warp&&p.WarpAllowed||action==CloakedAction.NonOffensiveModule&&now-s.CloakedAtUs!.Value<NonOffensiveGraceUs)return null;
        return "CLOAKED";
    }
    // Damage eligibility and spatial presence are deliberately not derived from visibility.
    public static bool Targetable(CloakingState s)=>!s.Cloaked;
}
