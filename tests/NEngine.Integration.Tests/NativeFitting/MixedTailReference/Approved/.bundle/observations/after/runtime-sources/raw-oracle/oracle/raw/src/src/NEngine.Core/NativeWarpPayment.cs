using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeWarpPaymentSample(EveDataBinding Source,string BaseGraphHash,long EffectSequence,
    IReadOnlyList<string> MassEffectIds,IReadOnlyDictionary<string,DogmaTrace> Attributes)
{
    public string RuleVersion { get; init; }=NativeWarpPayment.RuleVersion;
}
public static class NativeWarpPayment
{
    public const string RuleVersion="native-departure-warp-cost-sample-v1";
    public static NativeWarpPaymentSample Sample(WorldState world,string shipId,long sequence){
        if(!world.FittingGraphs.TryGetValue(shipId,out var binding))throw new EngineException("NATIVE_WARP_PAYMENT_BINDING","Native payment requires the retained fitted attribute graph.");
        // Reconstruct selected charge/script, overload and online state at this event boundary.
        var historical=world with{Ships=world.Ships.Select(s=>ChargeSwitching.Historical(world,s,sequence)).ToList()};
        historical=ScriptSwitching.Historical(historical,sequence);var ship=historical.Ships.Single(s=>s.Id==shipId);
        var effects=world.Effects.Where(e=>e.TargetId==shipId&&e.Channel is EffectChannel.Mass or EffectChannel.Propulsion
            &&e.StartEventSequence<sequence&&(e.EndEventSequence is null||e.EndEventSequence>=sequence)).OrderBy(e=>e.Id,StringComparer.Ordinal).Select(e=>e with{Status="active"}).ToArray();
        if(effects.Any(e=>e.FalloffMeters is not null))throw new EngineException("NATIVE_WARP_PAYMENT_GEOMETRY","Ranged mass sampling requires a historical geometry adapter.");
        var ranges=effects.ToDictionary(e=>e.Id,_=>(RangedEffectApplication?)null,StringComparer.Ordinal);
        var traces=NativeMotionGraph.Query(historical,ship,effects,ranges,[153])!;
        var mass=traces["ship/4"];var need=traces["ship/153"];
        if(mass.UnitId!=2||need.UnitId is not null||need.Name!="warpCapacitorNeed"||mass.Origin=="declared_dogma_default"||need.Origin=="declared_dogma_default")
            throw new EngineException("NATIVE_WARP_PAYMENT_UNITS","Explicit kg and GJ/(kg AU) bindings required.");
        var inputs=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);var pending=new Queue<string>(new[]{mass.Key,need.Key});
        while(pending.TryDequeue(out var key)){if(inputs.ContainsKey(key))continue;if(!traces.TryGetValue(key,out var t))throw new EngineException("NATIVE_WARP_PAYMENT_TRACE","Missing dependency: "+key);inputs.Add(key,t);foreach(var d in t.Dependencies)pending.Enqueue(d);}
        return new(binding.Snapshot.Source,binding.Snapshot.GraphHash,sequence-1,effects.Select(e=>e.Id).ToArray(),inputs);
    }
    public static WarpPaymentDefinition Parameters(NativeWarpPaymentSample sample){
        if(sample.RuleVersion!=RuleVersion||!sample.Attributes.TryGetValue("ship/4",out var mass)||!sample.Attributes.TryGetValue("ship/153",out var need))
            throw new EngineException("NATIVE_WARP_PAYMENT_SAMPLE","Versioned mass and coefficient traces required.");
        return new(mass.Value,need.Value);
    }
    public static void Validate(WorldState world){
        foreach(var trip in world.SpatialTrips.Where(t=>t.Plan.NativePayment&&t.Payment is not null)){
            var p=trip.Payment!;
            if(p.NativeSample is null||Wire.Hash(p.NativeSample)!=Wire.Hash(Sample(world,trip.Plan.ShipId,p.Sequence)))
                throw new EngineException("CHECKPOINT_NATIVE_WARP_PAYMENT","Departure sample differs from source graph and historical effects.");
        }
    }
}
