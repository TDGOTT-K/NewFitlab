using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeWarpTravelSample(EveDataBinding Source,string BaseGraphHash,long EffectSequence,
    IReadOnlyList<string> MotionEffectIds,IReadOnlyDictionary<string,DogmaTrace> Attributes,
    WarpTravelInput Parameters,WarpTravelTiming Timing,long ArriveAtUs)
{
    public string RuleVersion { get; init; }=NativeWarpTravel.RuleVersion;
}
/// <summary>Departure-sampled timing under the declared experiment order, not EVE entry permission.</summary>
public static class NativeWarpTravel
{
    public const string RuleVersion="native-departure-warp-timing-v2";
    public static void ValidatePlan(SpatialTrip plan){
        if(plan.NativeTravelDistanceMeters is not double distance)return;
        if(!plan.NativePayment||plan.ArriveAtUs is not null||plan.WarpTravel is not null
            ||!double.IsFinite(distance)||distance<150000||distance>1000*WarpTravel.AstronomicalUnitMeters)
            throw new EngineException("NATIVE_WARP_TRAVEL_PLAN","Native distance requires native payment, no frozen timing or arrival, and 150km..1000AU.");
    }
    public static NativeWarpTravelSample Sample(WorldState world,SpatialTrip plan,long sequence,bool enforceHorizon=true,WarpPaymentRecord? payment=null){
        ValidatePlan(plan);
        if(plan.NativeTravelDistanceMeters is not double distance||!world.FittingGraphs.TryGetValue(plan.ShipId,out var binding))
            throw new EngineException("NATIVE_WARP_TRAVEL_BINDING","A distance and retained fitting graph are required.");
        if(payment is not null&&plan.PartialRoute is not null){
            if(!payment.Paid||payment.Sequence!=sequence||payment.TripId!=plan.Id)throw new EngineException("NATIVE_WARP_TRAVEL_PAYMENT","A matching successful funding receipt required.");
            distance=PartialWarp.Endpoint(plan,payment)!.FundedDistanceMeters;
        }
        var sampled=ReadInputs(world,plan,sequence,distance);var parameters=sampled.Parameters;var timing=WarpTravel.Calculate(parameters);
        var arrival=checked(plan.DepartAtUs+timing.DurationUs);
        if(enforceHorizon&&arrival>Math.Min(world.TimeLimitUs??3600_000_000L,3600_000_000L))
            throw new EngineException("NATIVE_WARP_TRAVEL_HORIZON","Sampled arrival exceeds the scenario horizon; no payment or departure is committed.");
        return new(binding.Snapshot.Source,binding.Snapshot.GraphHash,sequence-1,sampled.EffectIds,sampled.Inputs,parameters,timing,arrival);
    }
    // Source admission does not require a departure-time duration while valid speed is zero.
    public static void ValidatePreparation(WorldState world,SpatialTrip plan,long sequence){
        ValidatePlan(plan);
        if(plan.NativeTravelDistanceMeters is not double distance||!world.FittingGraphs.ContainsKey(plan.ShipId))throw new EngineException("NATIVE_WARP_TRAVEL_BINDING","Native route and source graph required.");
        var input=ReadInputs(world,plan,sequence,distance).Parameters;
        WarpTravel.ValidateInput(input,allowStationary:true);
        if(input.MaximumSubwarpMetersPerSecond>0)_=WarpTravel.Calculate(input);
    }
    static (WarpTravelInput Parameters,SortedDictionary<string,DogmaTrace> Inputs,string[] EffectIds) ReadInputs(WorldState world,SpatialTrip plan,long sequence,double distance){
        var historical=world with{Ships=world.Ships.Select(s=>ChargeSwitching.Historical(world,s,sequence)).ToList()};
        historical=ScriptSwitching.Historical(historical,sequence);var ship=historical.Ships.Single(s=>s.Id==plan.ShipId);
        var effects=world.Effects.Where(e=>e.TargetId==ship.Id&&e.Channel is EffectChannel.Mass or EffectChannel.Propulsion or EffectChannel.MaxSpeed
            &&e.StartEventSequence<sequence&&(e.EndEventSequence is null||e.EndEventSequence>=sequence)).OrderBy(e=>e.Id,StringComparer.Ordinal).Select(e=>e with{Status="active"}).ToArray();
        if(effects.Any(e=>e.FalloffMeters is not null))throw new EngineException("NATIVE_WARP_TRAVEL_GEOMETRY","Ranged motion sampling requires historical geometry.");
        var ranges=effects.ToDictionary(e=>e.Id,_=>(RangedEffectApplication?)null,StringComparer.Ordinal);
        var traces=NativeMotionGraph.Query(historical,ship,effects,ranges,[1281,600])!;
        var basis=traces["ship/1281"];var multiplier=traces["ship/600"];var speed=traces["ship/37"];
        if(basis.UnitId!=144||multiplier.UnitId!=104||speed.UnitId!=11||new[]{basis,multiplier,speed}.Any(t=>t.Origin=="declared_dogma_default"))
            throw new EngineException("NATIVE_WARP_TRAVEL_UNITS","Explicit base warp AU/s, multiplier and subwarp speed units required.");
        var parameters=new WarpTravelInput(distance,basis.Value*multiplier.Value,speed.Value);
        var inputs=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);var pending=new Queue<string>(new[]{basis.Key,multiplier.Key,speed.Key});
        while(pending.TryDequeue(out var key)){if(inputs.ContainsKey(key))continue;if(!traces.TryGetValue(key,out var trace))throw new EngineException("NATIVE_WARP_TRAVEL_TRACE",key);inputs.Add(key,trace);foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);}
        return (parameters,inputs,effects.Select(e=>e.Id).ToArray());
    }

    public static void ValidateRecord(SpatialTripState trip,WorldState world){
        var expected=trip.Plan.NativeTravelDistanceMeters is not null&&(trip.Status is "inTransit" or "arrived" or "interrupted"||trip.Status=="rejected"&&trip.Plan.PartialRoute is null);
        if(expected!=(trip.Travel is not null))throw new EngineException("CHECKPOINT_NATIVE_WARP_TRAVEL","Missing or unexpected timing receipt.");
        if(trip.Travel is not {} t)return;
        if(t.RuleVersion!=RuleVersion||trip.Payment is null||t.EffectSequence!=trip.Payment.Sequence-1
            ||t.Parameters.DistanceMeters!=(trip.Endpoint?.FundedDistanceMeters??trip.Plan.NativeTravelDistanceMeters)||Wire.Hash(t.Timing)!=Wire.Hash(WarpTravel.Calculate(t.Parameters))
            ||t.ArriveAtUs!=trip.Plan.DepartAtUs+t.Timing.DurationUs||t.ArriveAtUs>Math.Min(world.TimeLimitUs??3600_000_000L,3600_000_000L))
            throw new EngineException("CHECKPOINT_NATIVE_WARP_TRAVEL","Timing receipt, payment boundary or arrival differs.");
    }
    public static void Validate(WorldState world){
        foreach(var trip in world.SpatialTrips.Where(t=>t.Travel is not null))
            if(Wire.Hash(trip.Travel)!=Wire.Hash(Sample(world,trip.Plan,trip.Payment!.Sequence,payment:trip.Payment)))
                throw new EngineException("CHECKPOINT_NATIVE_WARP_TRAVEL","Departure timing differs from historical source attributes and effects.");
    }
}
