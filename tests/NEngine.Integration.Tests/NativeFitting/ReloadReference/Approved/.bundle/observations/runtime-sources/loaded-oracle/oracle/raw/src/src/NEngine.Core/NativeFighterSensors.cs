using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Live carrier sensor values precede ordinary external sensor effects.
/// Historical callers select the carrier graph with the existing exclusive event cursor.</summary>
public static class NativeFighterSensors
{
    public const string Policy="live_carrier_sensor_strength_v1";
    public static bool Allows(NativeFighterExperiment? policy,int attribute)=>policy?.SensorUpdates==Policy&&SensorStrength.Bindings.Any(b=>b.Attribute==attribute);
    public static void Apply(WorldState world,ShipState ship,AttributeDocument capabilities){
        if(!world.NativeFighters.TryGetValue(ship.Id,out var binding)||binding.Experiment.SensorUpdates!=Policy)return;
        var owner=world.Ships.Single(s=>s.Id==binding.OwnerId);var evaluator=new DogmaEvaluator(NativeDroneRuntime.CarrierGraph(world,owner));
        var target=capabilities.Objects.Single(o=>o.Id=="target");
        foreach(var sensor in SensorStrength.Bindings){
            var trace=evaluator.Evaluate("fighter."+binding.Roster.Id,sensor.Attribute);
            if(trace.UnitId!=120||!double.IsFinite(trace.Value)||trace.Value is <0 or >1e9)
                throw new EngineException("NATIVE_FIGHTER_SENSOR","Finite sourced sensor strength with matching units required.");
            var previous=target.Attributes[sensor.Name];target.Attributes[sensor.Name]=new(previous.Unit,new(){Value=trace.Value,Unit=previous.Unit});
        }
    }
}
