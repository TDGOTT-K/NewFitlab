namespace NEngine.Core;

/// <summary>Shared arithmetic only; the world remains the sole scheduler. End time is exclusive.</summary>
public static class PeriodicPulseSchedule
{
    static void Validate(long first,long interval,long? end,long through){
        if(first<0||interval<=0||end is <0||through< -1)throw new EngineException("PULSE_SCHEDULE","Nonnegative first/end times, positive interval and a valid processing clock required.");
    }
    public static long CountThrough(long first,long interval,long? end,long through){
        Validate(first,interval,end,through);var last=end is long e?Math.Min(through,e-1):through;
        if(last<first)return 0;var preceding=(last-first)/interval;
        if(preceding==long.MaxValue)throw new EngineException("PULSE_SCHEDULE_LIMIT","Pulse count exceeds the ordinal representation.");
        return preceding+1;
    }
    public static long? Next(long first,long interval,long? end,long issued){
        Validate(first,interval,end,-1);
        if(issued<0)throw new EngineException("PULSE_SCHEDULE","Nonnegative issued count required.");
        if(end is long e&&issued>=CountThrough(first,interval,end,e-1)||issued>(long.MaxValue-first)/interval)return null;
        return first+issued*interval;
    }
}
