using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class NativeLockingGraph
{
    public const string RuleVersion="native-locking-attributes-v2";
    public static double Read(DogmaTrace trace){
        if(trace.Key!="ship/76"||trace.UnitId!=1||!double.IsFinite(trace.Value)||trace.Value is <0 or >1e9)
            throw new EngineException("NATIVE_LOCKING_RANGE","Explicit bounded native target range in meters required.");
        return trace.Value;
    }
    public static void Validate(ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(ship.SensorDampeningReceiver is {} receiver&&(!traces.TryGetValue("ship/2112",out var sensor)||sensor.UnitId!=108||sensor.Value!=receiver.StrengthMultiplier||!traces.TryGetValue("ship/872",out var immunity)||receiver.Allowed!=(immunity.Value==0)))
            throw new EngineException("NATIVE_LOCKING_BINDING","Sensor receiver differs from retained native fitting.");
        if(!traces.TryGetValue("ship/76",out var trace)||Read(trace)!=ship.BaseLockRange)
            throw new EngineException("NATIVE_LOCKING_BINDING","Lock range differs from retained native fitting.");
        if(ship.Targeting is {} targeting&&(!traces.TryGetValue("ship/564",out var scan)||scan.UnitId!=102||scan.Value!=targeting.ScanResolutionMm))
            throw new EngineException("NATIVE_LOCKING_BINDING","Scan resolution differs from retained native fitting.");
    }
    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects,Func<EffectState,double> strength,bool scan=false){
        foreach(var effect in effects.Where(e=>e.Channel==EffectChannel.LockRange||scan&&e.Channel==EffectChannel.ScanResolution)){
            var id="external."+effect.Id+".locking";
            DogmaRuntimeSource.AddPercent(graph,id,strength(effect),effect.Channel==EffectChannel.LockRange?"synthetic_lock_range_percent":"synthetic_scan_resolution_percent");
            graph.Modifiers.Add(new(id,id,DogmaRuntimeSource.PercentAttribute,"ship",effect.Channel==EffectChannel.LockRange?76:564,6,effect.StackingGroup is not null,0,effect.StackingGroup??"default"));
        }
    }
    public static DogmaTrace? Query(WorldState world,ShipState ship,IReadOnlyList<EffectState> effects){
        if(!world.FittingGraphs.TryGetValue(ship.Id,out var binding))return null;
        effects=NativeModeRuntime.LiveEffects(world,ship,effects);
        var graph=NativeModeRuntime.Graph(world,ship,binding);
        CommandBursts.Overlay(graph,effects);
        var localSensors=LocalSensorBoosting.Overlay(world,graph,ship,effects,true);
        Overlay(graph,effects.Where(e=>!localSensors.Contains(e.Id)).ToArray(),e=>RangedEffects.Sample(world,e)?.EffectivePercent??e.Percent);
        var trace=new DogmaEvaluator(graph).Evaluate("ship",76);_=Read(trace);return trace;
    }
}
