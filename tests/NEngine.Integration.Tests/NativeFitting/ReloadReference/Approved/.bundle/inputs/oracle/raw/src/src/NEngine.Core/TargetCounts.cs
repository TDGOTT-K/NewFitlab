using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record TargetCountLimits(int PilotLimit,int ShipLimit)
{
    public int Maximum=>Math.Min(PilotLimit,ShipLimit);
    public string RuleVersion=>TargetCounts.RuleVersion;
}
public sealed record TargetSlotUsage(int Maximum,int InUse,int Pending,int Completed,int Available);
public static class TargetCounts
{
    public const string RuleVersion="target-count-limits-v1";
    public static int Count(double value){
        if(!double.IsFinite(value)||value is <0 or >100000||Math.Truncate(value)!=value)throw new EngineException("TARGET_COUNT_VALUE","A bounded nonnegative integer target count is required; fractional counts are not silently rounded.");
        return (int)value;
    }
    public static void Validate(TargetCountLimits limits){_=Count(limits.PilotLimit);_=Count(limits.ShipLimit);}
    public static TargetCountLimits Native(IReadOnlyDictionary<string,DogmaTrace> traces){
        int Read(string key){if(!traces.TryGetValue(key,out var t)||t.UnitId is not null)throw new EngineException("NATIVE_TARGET_COUNT","Missing native pilot or ship target count.");return Count(t.Value);}
        return new(Read("pilot/192"),Read("ship/192"));
    }
    public static TargetCountLimits ValidateNative(ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        var expected=Native(traces);if(ship.TargetCountLimits is {} specified&&specified!=expected)throw new EngineException("NATIVE_TARGET_COUNT","Target count limits differ from the retained native graph.");return expected;
    }
    public static TargetSlotUsage? View(ShipState ship)=>ship.TargetCountLimits is {} limits?new(limits.Maximum,ship.Locks.Count,ship.Locks.Count-ship.CompletedLocks.Count,ship.CompletedLocks.Count,limits.Maximum-ship.Locks.Count):null;
    public static string? AdmissionFailure(ShipState ship,string targetId)=>!ship.Locks.ContainsKey(targetId)&&ship.TargetCountLimits is {} limits&&ship.Locks.Count>=limits.Maximum?"TARGET_LIMIT_REACHED":null;
    public static void ValidateState(ShipState ship){
        if(ship.TargetCountLimits is {} limits){Validate(limits);if(ship.Locks.Count>limits.Maximum)throw new EngineException("TARGET_LIMIT_STATE","Pending and completed locks exceed the effective target count.");}
    }
}
