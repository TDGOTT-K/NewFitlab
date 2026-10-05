using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class NativeFighterMotion
{
    public const string Policy="live_carrier_weapons_and_motion_v3";
    public static bool Enabled(string policy)=>policy is Policy or FighterShieldSystem.CarrierPolicy;
    public static void Apply(WorldState world,ShipState ship,AttributeDocument capabilities){
        if(!world.NativeFighters.TryGetValue(ship.Id,out var binding)||!Enabled(binding.Experiment.CarrierUpdates))return;
        var owner=world.Ships.Single(s=>s.Id==binding.OwnerId);var evaluator=new DogmaEvaluator(NativeDroneRuntime.CarrierGraph(world,owner));
        var target=capabilities.Objects.Single(o=>o.Id=="target");
        foreach(var (name,attribute,unit) in new[]{("maxSpeed",37,11),("mass",4,2),("inertiaModifier",70,104),("signatureRadius",552,1)}){
            var trace=evaluator.Evaluate("fighter."+binding.Roster.Id,attribute);
            if(trace.UnitId!=unit||!double.IsFinite(trace.Value)||trace.Value<0||attribute!=37&&trace.Value==0)
                throw new EngineException("NATIVE_FIGHTER_MOTION","Sourced finite motion inputs with matching units required.");
            var prior=target.Attributes[name];target.Attributes[name]=new(prior.Unit,new(){Value=trace.Value,Unit=prior.Unit});
        }
    }
}
