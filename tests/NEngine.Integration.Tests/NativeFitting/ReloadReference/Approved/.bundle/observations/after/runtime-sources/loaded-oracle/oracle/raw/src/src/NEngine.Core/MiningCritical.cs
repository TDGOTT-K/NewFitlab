namespace NEngine.Core;

public sealed record MiningCriticalParameters(double Probability,decimal BonusYieldMultiplier){
    public string? ProbabilityOrigin {get;init;}
    public string? BonusYieldOrigin {get;init;}
}
public sealed record MiningCriticalResult(double Roll,bool Success,long StandardCollectedUnits,long BonusCollectedUnits,long ResourceConsumedUnits);
public sealed record MiningCriticalCycle(string Policy,MiningCriticalParameters Parameters,MiningCriticalResult? Result);

/// <summary>Explicit boundary policy: bonus is based on actual whole-unit standard extraction,
/// clipped to remaining cargo space, and never consumes source stock or creates residue.</summary>
public static class MiningCritical
{
    public const string Policy="native-miner-single-paid-cycle-critical-actual-standard-first-cargo-clip-experiment-v1";
    public static void Validate(MiningCriticalParameters p){
        if(!double.IsFinite(p.Probability)||p.Probability is <0 or >1||p.BonusYieldMultiplier is <0 or >1000000)
            throw new EngineException("MINING_CRITICAL_PARAMETERS","Finite probability in [0,1] and bounded nonnegative bonus multiplier required.");
    }
    public static MiningCriticalResult Calculate(CollectionExtractionResult standard,decimal unitVolume,decimal freeVolume,MiningCriticalParameters p,double roll){
        Validate(p);
        if(!double.IsFinite(roll)||roll is <0 or >=1||unitVolume<=0||freeVolume<0||standard.CollectedUnits is <0 or >CollectionSites.MaximumUnits||standard.WastedUnits is <0 or >CollectionSites.MaximumUnits||standard.CollectedUnits*unitVolume>freeVolume)
            throw new EngineException("MINING_CRITICAL_INPUT","Valid standard extraction, capacity and random sample required.");
        var success=roll<p.Probability;
        var room=decimal.Floor(freeVolume/unitVolume)-standard.CollectedUnits;
        var bonus=success?(long)Math.Min(CollectionSites.MaximumUnits-standard.CollectedUnits,Math.Min(room,decimal.Floor(standard.CollectedUnits*p.BonusYieldMultiplier))):0;
        return new(roll,success,standard.CollectedUnits,bonus,checked(standard.CollectedUnits+standard.WastedUnits));
    }
}
