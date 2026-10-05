namespace NEngine.Core;

public sealed record CrystalWearSettings(bool TakesDamage,decimal Hitpoints,double Probability,decimal DamagePerEvent);
public sealed record CrystalWearState(string CrystalId,decimal InitialDamage,long Cycles,long DamageEvents);
public sealed record CrystalWearLifetime(bool CanBreak,long? RemainingDamageEvents,double? ExpectedCycles,double? VarianceCycles);
public sealed record CrystalWearSample(long Cycle,double Draw,bool Damaged,decimal Before,decimal After,bool Destroyed);
public sealed record CrystalWearTransition(CrystalWearState State,CrystalWearSample Sample);

/// <summary>Per-crystal wear. The caller must invoke exactly once per admitted cycle at its declared timing anchor.</summary>
public static class CrystalWear
{
    public const string RuleVersion="independent-crystal-wear-decimal-v1";
    public const long MaximumCycles=200000;
    public static void Validate(CrystalWearSettings settings)
    {
        if(settings is null||settings.Hitpoints is <=0 or >1_000_000_000m||settings.DamagePerEvent<0.000000000000000001m||settings.DamagePerEvent>settings.Hitpoints
            ||!double.IsFinite(settings.Probability)||settings.Probability is <0 or >1)
            throw new EngineException("CRYSTAL_WEAR_SETTINGS","Explicit finite HP, positive bounded damage increment and probability in [0,1] required.");
    }
    public static CrystalWearState Create(CrystalWearSettings settings,string crystalId,decimal initialDamage)
    {
        Validate(settings);Fitting.FittingCompiler.CheckId(crystalId);
        if(initialDamage<0||initialDamage>=settings.Hitpoints)throw new EngineException("CRYSTAL_INITIAL_DAMAGE","An installed crystal must have damage in [0, HP).");
        return new(crystalId,initialDamage,0,0);
    }
    public static decimal Damage(CrystalWearSettings settings,CrystalWearState state)=>Math.Min(settings.Hitpoints,state.InitialDamage+state.DamageEvents*settings.DamagePerEvent);
    public static bool Destroyed(CrystalWearSettings settings,CrystalWearState state)=>Damage(settings,state)>=settings.Hitpoints;
    public static void Validate(CrystalWearSettings settings,CrystalWearState state)
    {
        Validate(settings);
        if(state is null)throw new EngineException("CRYSTAL_WEAR_STATE","Missing crystal state.");
        Fitting.FittingCompiler.CheckId(state.CrystalId);
        if(state.InitialDamage<0||state.InitialDamage>=settings.Hitpoints||state.Cycles is <0 or >MaximumCycles
            ||state.DamageEvents<0||state.DamageEvents>state.Cycles||(!settings.TakesDamage||settings.Probability==0)&&state.DamageEvents!=0
            ||settings.TakesDamage&&settings.Probability==1&&state.DamageEvents!=state.Cycles
            ||state.DamageEvents>0&&state.InitialDamage+(state.DamageEvents-1)*settings.DamagePerEvent>=settings.Hitpoints)
            throw new EngineException("CRYSTAL_WEAR_STATE","Invalid cycle, damage or post-destruction history.");
    }
    public static CrystalWearTransition Advance(CrystalWearSettings settings,CrystalWearState state,ulong seed)
    {
        return AdvanceWithProbability(settings,state,seed,settings.Probability);
    }
    internal static CrystalWearTransition AdvanceWithProbability(CrystalWearSettings settings,CrystalWearState state,ulong seed,double probability)
    {
        Validate(settings,state);
        if(!double.IsFinite(probability)||probability is <0 or >1)throw new EngineException("CRYSTAL_WEAR_SETTINGS","Sampled probability must be within [0,1].");
        if(Destroyed(settings,state))throw new EngineException("CRYSTAL_DESTROYED","A destroyed crystal cannot fire or regain durability.");
        if(state.Cycles==MaximumCycles)throw new EngineException("CRYSTAL_CYCLE_BUDGET","Crystal cycle history budget exhausted.");
        var cycle=state.Cycles+1;
        var draw=DeterministicRandom.EffectSample(seed,"crystal",state.CrystalId,cycle,RuleVersion,state.CrystalId);
        var hit=settings.TakesDamage&&draw<probability;
        var next=state with{Cycles=cycle,DamageEvents=state.DamageEvents+(hit?1:0)};
        return new(next,new(cycle,draw,hit,Damage(settings,state),Damage(settings,next),Destroyed(settings,next)));
    }
    public static void VerifyHistory(CrystalWearSettings settings,CrystalWearState state,ulong seed)
    {
        Validate(settings,state);var replay=Create(settings,state.CrystalId,state.InitialDamage);
        for(long n=0;n<state.Cycles;n++)replay=Advance(settings,replay,seed).State;
        if(replay!=state)throw new EngineException("CRYSTAL_WEAR_HISTORY","Stored damage events differ from this crystal's independent random history.");
    }
    public static CrystalWearLifetime Lifetime(CrystalWearSettings settings,CrystalWearState state)
    {
        Validate(settings,state);
        if(Destroyed(settings,state))return new(true,0,0,0);
        if(!settings.TakesDamage||settings.Probability==0)return new(false,null,null,null);
        var count=decimal.Ceiling((settings.Hitpoints-Damage(settings,state))/settings.DamagePerEvent);
        if(count>long.MaxValue)throw new EngineException("CRYSTAL_LIFETIME_RANGE","Required damage-event count exceeds the supported exact integer range.");
        var n=(long)count;var expected=n/settings.Probability;var variance=n*(1-settings.Probability)/(settings.Probability*settings.Probability);
        if(!double.IsFinite(expected)||!double.IsFinite(variance))throw new EngineException("CRYSTAL_LIFETIME_RANGE","Lifetime moments exceed finite numeric range.");
        return new(true,n,expected,variance);
    }
}
