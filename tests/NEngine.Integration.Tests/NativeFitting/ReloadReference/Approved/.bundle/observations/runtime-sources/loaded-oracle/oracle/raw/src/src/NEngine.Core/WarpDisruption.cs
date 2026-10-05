using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class WarpDisruption
{
    public const string RuleVersion="native-warp-disruption-runtime-experiment-v4";
    public static int Strength(double value){
        if(!double.IsFinite(value)||value<1||value>1e9||value!=Math.Truncate(value))throw new EngineException("WARP_DISRUPTION_STRENGTH","Positive integral flat strength required.");
        return (int)value;
    }
    public static void ValidatePayload(EffectPayload p){
        NativeFocusedInterdiction.ValidatePayload(p);WarpScrambler.ValidatePayload(p);
        if(p.Channel==EffectChannel.WarpStabilization){WarpStabilizer.ValidatePayload(p);return;}
        if(p.Channel!=EffectChannel.WarpScrambleStatus){if(p.WarpStrength is not null)throw new EngineException("WARP_DISRUPTION_PAYLOAD","Strength belongs only to the warp status channel.");return;}
        if(p.WarpStrength is not int strength||strength<1||strength>1e9||p.Percent!=0||p.Chance!=1||p.StackingGroup is not null||!p.MaintainRange
            ||p.FalloffMeters is not null||p.DurationMode!="fixed"||p.Propulsion is not null||p.Ecm is not null||p.LocalSensorBoost||p.RemoteSensorBoost||p.SensorDampening)
            throw new EngineException("WARP_DISRUPTION_PAYLOAD","Dedicated integral additive maintained warp strength without percent, stacking or falloff required.");
    }
    public static string? TargetFailure(WorldState w,ShipState target,EffectPayload p)=>NativeFocusedInterdiction.TargetFailure(w,target,p) is string focusedFailure?focusedFailure:p.Channel==EffectChannel.InterdictionEmission?NativeInterdictionEmitter.TargetFailure(w,target,p):p.Channel==EffectChannel.InterdictionNullification?NativeNullifier.TargetFailure(w,target):p.Channel==EffectChannel.WarpStabilization?WarpStabilizer.TargetFailure(w,target):p.Channel!=EffectChannel.WarpScrambleStatus?null:
        target.Fighter is not null?FighterTackle.TargetFailure(target):target.Drone is not null?NativeDroneWarpReceiver.Failure(w,target,p):!w.FittingGraphs.TryGetValue(target.Id,out var binding)||!binding.Snapshot.Graph.Definitions.TryGetValue(104,out var status)
            ||status.Name!="warpScrambleStatus"||status.UnitId is not null?"WARP_NATIVE_RECEIVER_REQUIRED":
        target.EffectResistances.GetValueOrDefault(p.Channel)!=0?"WARP_PERCENT_RESISTANCE_UNSUPPORTED":WarpScrambler.TargetFailure(w,target,p);
    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects,string targetItem="ship"){
        foreach(var e in effects.Where(e=>e.Channel is EffectChannel.WarpScrambleStatus or EffectChannel.WarpStabilization)){
            if(e.WarpStrength is not int strength||(e.Channel==EffectChannel.WarpStabilization?strength>=0:strength<1))throw new EngineException("WARP_DISRUPTION_STATE","Typed strength missing.");
            var id="external."+e.Id+".warp";
            graph.Items.Add(new(){Id=id,OwnerId="character",ShipId="ship",Attributes=new(){[105]=new(strength,"runtime_warp_scramble_strength")}});
            graph.Modifiers.Add(new(id,id,105,targetItem,104,2,false,0,"default"));
        }
    }
    public static int? Status(IReadOnlyDictionary<string,DogmaTrace>? traces,string targetItem="ship"){
        if(traces is null||!traces.TryGetValue(targetItem+"/104",out var t))return null;
        if(t.Name!="warpScrambleStatus"||t.UnitId is not null||!double.IsFinite(t.Value)||Math.Abs(t.Value)>1e9||t.Value!=Math.Truncate(t.Value))
            throw new EngineException("WARP_STATUS","Bounded integral signed status required.");
        return (int)t.Value;
    }
}

public static class NativeWarpDisruptionGraph
{
    public static bool Manages(NativeMotionBinding native,string id)=>native.ActivationCosts.TryGetValue(id,out var binding)&&binding.EffectId is 39 or 5934;
    public static void Evaluate(NativeMotionBinding native,DogmaEvaluator evaluator){
        foreach(var id in native.ActivationCosts.Keys.Where(id=>Manages(native,id)))foreach(var attribute in native.ActivationCosts[id].EffectId==5934?new[]{73,54,105,1350,1470}:new[]{73,54,105})evaluator.Evaluate("module."+id,attribute);
    }
    public static NativeEffectOutput Read(NativeMotionBinding native,AbilityState ability,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(!Manages(native,ability.Id)||ability.Mechanism!="effect"||ability.Effects.Count!=1||ability.Effects[0].Channel!=EffectChannel.WarpScrambleStatus)
            throw new EngineException("NATIVE_WARP_SOURCE","Exactly one complete conventional disruption payload required.");
        var p=ability.Effects[0];WarpDisruption.ValidatePayload(p);
        if((native.ActivationCosts[ability.Id].EffectId==5934)!=(p.Scrambler is not null))throw new EngineException("NATIVE_WARP_SOURCE","Source identity and complete scrambler bundle differ.");
        double Read(int attribute,int? unit){if(!traces.TryGetValue("module."+ability.Id+"/"+attribute,out var t)||t.UnitId!=unit||t.Origin=="declared_dogma_default"||!double.IsFinite(t.Value))throw new EngineException("NATIVE_WARP_SOURCE","Explicit native source and unit required.");return t.Value;}
        var duration=Read(73,101);var range=Read(54,1);var strength=WarpDisruption.Strength(Read(105,null));
        if(duration is <1 or >3600000||range is <0 or >1e9)throw new EngineException("NATIVE_WARP_SOURCE","Bounded source timing and range required.");
        var cycle=checked((long)Math.Round(duration*1000));var payload=p with{DurationUs=cycle,WarpStrength=strength,Scrambler=p.Scrambler is null?null:WarpScrambler.Payload(WarpDisruption.Strength(Read(1350,null)),Read(1470,104))};
        WarpDisruption.ValidatePayload(payload);return new(cycle,range,[payload]);
    }
    public static void Validate(NativeMotionBinding native,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        foreach(var ability in ship.Abilities.Where(a=>Manages(native,a.Id))){var p=Read(native,ability,traces);
            if(ability.CycleUs!=p.CycleUs||ability.Range!=p.Range||Wire.Hash(ability.Effects)!=Wire.Hash(p.Effects))throw new EngineException("NATIVE_WARP_SOURCE","Source differs from retained graph.");}
    }
}
