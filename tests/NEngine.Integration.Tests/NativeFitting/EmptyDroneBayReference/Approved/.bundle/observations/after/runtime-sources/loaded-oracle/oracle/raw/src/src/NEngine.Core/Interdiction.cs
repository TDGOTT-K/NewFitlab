using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record InterdictionFieldPlan(string Id,Vec3 Center,double RadiusMeters,long StartsAtUs,long EndsAtUs)
{
    public string RuleVersion { get; init; }=Interdiction.RuleVersion;
}
public sealed record InterdictionFieldState(InterdictionFieldPlan Plan)
{
    public string Status { get; set; }="scheduled";
    public long? StartSequence { get; set; }
    public long? EndSequence { get; set; }
}
public sealed record InterdictionEntrySample(DogmaTrace Immunity,IReadOnlyList<string> CoveringFieldIds)
{
    public IReadOnlyList<string> CoveringEmitterIds { get; init; }=[];
    public IReadOnlyList<string> CoveringProbeIds {get;init;}=[];
    public IReadOnlyList<string> CoveringProjectorIds {get;init;}=[];
    public bool Blocked=>Immunity.Value==0&&(CoveringFieldIds.Count!=0||CoveringEmitterIds.Count!=0||CoveringProbeIds.Count!=0||CoveringProjectorIds.Count!=0);
    public string RuleVersion=>Interdiction.RuleVersion;
}
public static class Interdiction
{
    public const string RuleVersion="fixed-center-sphere-local-departure-experiment-v1";
    public static void ValidatePlans(IReadOnlyList<InterdictionFieldPlan> plans){
        if(plans is null||plans.Count>128||plans.Any(p=>p is null)||plans.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Count()!=plans.Count)
            throw new EngineException("INTERDICTION_FIELDS","At most 128 unique explicit field plans required.");
        foreach(var p in plans){
            Fitting.FittingCompiler.CheckId(p.Id);
            if(p.RuleVersion!=RuleVersion||p.Center is null||!double.IsFinite(p.RadiusMeters)||p.RadiusMeters is <=0 or >1e9||p.StartsAtUs<0||p.EndsAtUs<=p.StartsAtUs||p.EndsAtUs>3600000000L)
                throw new EngineException("INTERDICTION_FIELDS","Fixed bounded center/radius and explicit half-open lifetime required.");
            WorldFactory.CheckVector(p.Center);
        }
    }
    public static bool Contains(InterdictionFieldPlan p,Vec3 position)=>(position-p.Center).Length()<=p.RadiusMeters;
    public static bool Exists(InterdictionFieldState f,long time,long sequence)=>f.Plan.StartsAtUs<=time&&time<f.Plan.EndsAtUs&&f.StartSequence<sequence&&(f.EndSequence is null||f.EndSequence>=sequence);
    public static long Next(WorldState w,long next){foreach(var f in w.InterdictionFields){if(f.Plan.StartsAtUs>w.TimeUs)next=Math.Min(next,f.Plan.StartsAtUs);if(f.Plan.EndsAtUs>w.TimeUs)next=Math.Min(next,f.Plan.EndsAtUs);}return next;}
    public static bool Immune(DogmaTrace t){
        if(t.AttributeId!=1538||t.Name!="warpBubbleImmune"||t.UnitId is not null||t.Value is not (0 or 1))throw new EngineException("INTERDICTION_IMMUNITY","Sourced native binary warpBubbleImmune required.");return t.Value==1;
    }
    public static InterdictionEntrySample Sample(WorldState w,Vec3 position,long time,long sequence,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(!traces.TryGetValue("ship/1538",out var immunity))throw new EngineException("INTERDICTION_IMMUNITY","Native immunity definition required.");_=Immune(immunity);
        var ids=w.InterdictionFields.Where(f=>Exists(f,time,sequence)&&Contains(f.Plan,position)).Select(f=>f.Plan.Id).Order(StringComparer.Ordinal).ToArray();
        return new(immunity,ids){CoveringProjectorIds=NativeBurstProjector.Covering(w,position,time,sequence),CoveringProbeIds=WarpProbes.Covering(w,position,time,sequence),CoveringEmitterIds=InterdictionEmitters.Covering(w,position,time,sequence)};
    }
    public static void Validate(WorldState w,WorldState initial){
        if(w.InterdictionFields is null||Wire.Hash(w.InterdictionFields.Select(f=>f.Plan).ToArray())!=Wire.Hash(initial.InterdictionFields.Select(f=>f.Plan).ToArray()))throw new EngineException("CHECKPOINT_INTERDICTION","Field plans differ from the scenario.");
        var sequences=new HashSet<long>();
        foreach(var f in w.InterdictionFields){
            var expected=w.TimeUs<f.Plan.StartsAtUs?"scheduled":w.TimeUs<f.Plan.EndsAtUs?"active":"expired";
            var invalid=f.Status!=expected;
            if(expected=="scheduled")invalid|=f.StartSequence is not null||f.EndSequence is not null;
            else if(f.StartSequence is not long start||start<=0||start>w.EventSequence||!sequences.Add(start))invalid=true;
            else if(expected=="active")invalid|=f.EndSequence is not null;
            else invalid|=f.EndSequence is not long end||end<=start||end>w.EventSequence||!sequences.Add(end);
            if(invalid)throw new EngineException("CHECKPOINT_INTERDICTION","Invalid field lifecycle or event ordering.");
        }
    }
}
