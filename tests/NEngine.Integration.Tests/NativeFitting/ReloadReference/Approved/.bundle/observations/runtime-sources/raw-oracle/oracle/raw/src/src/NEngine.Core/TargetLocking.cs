namespace NEngine.Core;

public sealed record TargetingDefinition(string RuleVersion,string ScanResolutionRef);
public sealed record TargetingSettings(string RuleVersion,double ScanResolutionMm);
public sealed record TargetLockSample(string SourceId,string TargetId,double ScanResolutionMm,double SignatureRadiusMeters,double DurationMultiplier,double DurationSeconds,
    string RuleVersion=TargetLocking.FormulaVersion);
public sealed record TargetLockTiming(long AnchoredAtUs,double ProgressAtAnchor,TargetLockSample Sample,string RuleVersion=TargetLocking.TimingVersion);
public static class TargetLocking
{
    public const string FormulaVersion="scan-signature-community-v1";
    public const string TimingVersion="anchored-lock-work-v1";
    public static void ValidateSettings(TargetingSettings settings){
        if(settings.RuleVersion!=FormulaVersion||!double.IsFinite(settings.ScanResolutionMm)||settings.ScanResolutionMm is <=0 or >1e9)
            throw new EngineException("TARGETING_SETTINGS","Explicit positive scan resolution and admitted formula version required.");
    }
    public static double Duration(double scan,double signature,double multiplier=1){
        if(!double.IsFinite(scan)||scan is <=0 or >1e9||!double.IsFinite(signature)||signature is <=0 or >1e9||!double.IsFinite(multiplier)||multiplier is <=0 or >3600)
            throw new EngineException("TARGET_LOCK_INPUT","Positive bounded scan resolution, target signature and duration factor required.");
        var value=40000/(scan*Math.Pow(Math.Asinh(signature),2))*multiplier;
        if(!double.IsFinite(value)||value is <.001 or >3600)throw new EngineException("TARGET_LOCK_TIME","Calculated lock time is outside supported bounds; no implicit server clamp is applied.");
        return value;
    }
    public static TargetLockSample Sample(ShipState source,ShipState target){
        var scan=source.Capabilities?.ScanResolutionMm??throw new EngineException("TARGET_SCAN_REQUIRED","Scanner capability is unavailable.");
        var signature=target.Capabilities?.SignatureRadiusMeters??throw new EngineException("TARGET_SIGNATURE_REQUIRED","Target signature is unavailable.");
        var factor=source.Capabilities!.LockDurationMultiplier;
        return new(source.Id,target.Id,scan,signature,factor,Duration(scan,signature,factor));
    }
    public static long Deadline(TargetLockTiming timing)=>checked(timing.AnchoredAtUs+(long)Math.Ceiling((1-timing.ProgressAtAnchor)*timing.Sample.DurationSeconds*1e6));
    public static double Progress(TargetLockTiming timing,long now)=>Math.Min(1,timing.ProgressAtAnchor+(now-timing.AnchoredAtUs)/1e6/timing.Sample.DurationSeconds);
    public static TargetLockTiming? Refresh(ShipState source,ShipState target,long now){
        if(source.Targeting is null)return null;
        var sample=Sample(source,target);var progress=source.LockProgress.GetValueOrDefault(target.Id);
        if(source.LockTimings.TryGetValue(target.Id,out var old)&&(old.Sample==sample||progress>=1))return null;
        var timing=new TargetLockTiming(now,progress,sample);source.LockTimings[target.Id]=timing;return timing;
    }
    public static void Validate(WorldState world,ShipState source){
        if(source.LockTimings is null||source.Targeting is null&&source.LockTimings.Count!=0)
            throw new EngineException("CHECKPOINT_TARGETING","Lock timing requires target-dependent policy.");
        foreach(var (id,timing) in source.LockTimings){
            var target=world.Ships.SingleOrDefault(s=>s.Id==id);var sample=timing?.Sample;
            if(target is null||timing is null||sample is null||!source.Locks.ContainsKey(id)||!source.LockProgress.ContainsKey(id)||timing.RuleVersion!=TimingVersion||sample.RuleVersion!=FormulaVersion
                ||sample.SourceId!=source.Id||sample.TargetId!=id||timing.AnchoredAtUs<0||timing.AnchoredAtUs>world.TimeUs||!double.IsFinite(timing.ProgressAtAnchor)||timing.ProgressAtAnchor is <0 or >1
                ||sample.DurationSeconds!=Duration(sample.ScanResolutionMm,sample.SignatureRadiusMeters,sample.DurationMultiplier)
                ||Math.Abs(source.LockProgress[id]-Progress(timing,world.TimeUs))>1e-12)
                throw new EngineException("CHECKPOINT_TARGETING","Invalid targeting sample, anchor or progress.");
            if(source.Locks[id]!=Deadline(timing)||source.CompletedLocks.Contains(id)!=(source.Locks[id]<=world.TimeUs)
                ||!source.CompletedLocks.Contains(id)&&sample!=Sample(source,target))
                throw new EngineException("CHECKPOINT_TARGETING","Pending lock differs from current targeting inputs or deadline.");
        }
        if(source.Targeting is not null&&source.Locks.Keys.Any(id=>!source.LockTimings.ContainsKey(id)))
            throw new EngineException("CHECKPOINT_TARGETING","Target-dependent locks require timing records.");
    }
}
