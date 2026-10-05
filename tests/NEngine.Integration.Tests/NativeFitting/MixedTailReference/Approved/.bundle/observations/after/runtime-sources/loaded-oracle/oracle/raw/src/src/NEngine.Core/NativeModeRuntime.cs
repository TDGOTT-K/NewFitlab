using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeModeReceiverSample(int AttributeId,double PercentAtUnity,double Multiplier)
{
    public double Percent=>PercentAtUnity*Multiplier;
}

public static class NativeModeRuntime
{
    public static string? At(WorldState world,ShipState ship,long sequence)=>world.ModeHistory.Where(h=>h.ShipId==ship.Id&&h.EffectSequence<sequence).LastOrDefault()?.Current??ship.InitialModeId;
    public static WorldState Historical(WorldState world,long sequence)=>world with{
        ReactiveArmorBeforeSequence=sequence,
        NativeGraphBeforeSequence=sequence,
        Ships=world.Ships.Select(s=>NativeCloaking.Historical(world,world.FittingGraphs.GetValueOrDefault(s.Id)?.TacticalModes is null?s:s with{CurrentModeId=At(world,s,sequence)},sequence)).ToList()};
    public static DogmaGraph Graph(WorldState world,ShipState ship,NativeMotionBinding native)
    {
        var graph=ModuleThermal.Overlay(ship,native,WeaponOverload.Overlay(ship,native,ChargeSwitching.SelectedGraph(world,ship,native)));
        graph=native.TacticalModes is {} modes?EveTacticalModeGraph.Apply(graph,modes,ship.CurrentModeId):graph;
        foreach(var (id,input) in native.Bastions)graph=EveBastionGraph.Apply(graph,input,
            world.NativeGraphBeforeSequence is {} cursor?BastionHistory.BeforeEvent(world.BastionCycles,ship.Id,id,cursor) is not null:
            world.BastionCycles.Any(p=>p.SourceId==ship.Id&&p.AbilityId==id&&p.Status=="active"));
        foreach(var (id,input) in native.CycleModes)graph=EveCycleModeGraph.Apply(graph,input,
            CycleModeRuntime.All(world).Any(p=>p.SourceId==ship.Id&&p.AbilityId==id&&CycleModeRuntime.ActiveAt(world,p)));
        NativeAncillaryRepair.Overlay(graph,world,ship,native);
        return graph;
    }
    public static void Validate(NativeMotionBinding native,ShipState ship)
    {
        if(native.TacticalModes is not {} modes){if(ship.Modes.Count!=0||native.Snapshot.Graph.Items.Any(i=>i.Id=="mode"))throw new EngineException("NATIVE_MODE_BINDING","A native mode graph requires its registered lifecycle; synthetic mode modifiers cannot overlay a native fitting.");return;}
        EveTacticalModeGraph.Validate(modes,native.Snapshot);
        if(ship.InitialModeId!=modes.InitialMode||ship.ModeSwitchCooldownUs!=modes.CooldownUs
            ||!ship.Modes.Select(m=>m.Id).Order().SequenceEqual(modes.Variants.Keys.Order())||ship.Modes.Any(m=>m.Modifiers.Count!=0))
            throw new EngineException("NATIVE_MODE_BINDING","Native mode state must select the complete registered family without synthetic modifiers.");
    }
    static double Multiplier(DogmaEvaluator e,int attribute){var t=e.Evaluate("ship",attribute);if(t.UnitId!=108||!double.IsFinite(t.Value)||t.Value<=0||t.Value>1)throw new EngineException("NATIVE_MODE_RECEIVER","Pinned positive bounded receiver multiplier required.");return t.Value;}
    static DogmaGraph ReceiverGraph(WorldState world,ShipState ship,NativeMotionBinding native){
        var graph=Graph(world,ship,native);
        CommandBursts.Overlay(graph,world.Effects.Where(e=>e.TargetId==ship.Id&&e.Status=="active"&&e.CommandBurst is not null).ToArray());return graph;
    }
    public static NativeModeReceiverSample? SampleReceiver(WorldState world,ShipState ship,EffectPayload payload)
    {
        if(world.FittingGraphs.GetValueOrDefault(ship.Id) is not {} native||native.TacticalModes is null&&native.Bastions.Count==0&&native.CycleModes.Count==0&&!CommandBursts.HasReceiverModifiers(world))return null;
        var attribute=payload.RemoteSensorBoost||payload.RemoteTrackingBoost?2135:payload.SensorDampening?2112:EveDisruption.ReceiverChannels.Contains(payload.Channel)?2113:0;
        if(attribute==0||payload.LocalSensorBoost||payload.LocalWeaponBoost)return null;
        var current=Multiplier(new DogmaEvaluator(ReceiverGraph(world,ship,native)),attribute);
        if(payload.RemoteTrackingBoost)return new(attribute,payload.Percent,current);
        var baseline=Multiplier(new DogmaEvaluator(native.Snapshot.Graph),attribute);
        return new(attribute,LocalSensorBoosting.Percent(ship,payload)/baseline,current);
    }
    public static EffectState[] LiveEffects(WorldState world,ShipState ship,IEnumerable<EffectState> effects)
    {
        var list=effects.ToArray();if(world.FittingGraphs.GetValueOrDefault(ship.Id) is not {} native||native.TacticalModes is null&&native.Bastions.Count==0&&native.CycleModes.Count==0&&!list.Any(e=>e.NativeModeReceiver is not null))return list;
        DogmaEvaluator? evaluator=null;DogmaEvaluator? receiverEvaluator=null;
        return list.Select(effect=>{
            if(effect.NativeModeReceiver is {} receiver){receiverEvaluator??=new(ReceiverGraph(world,ship,native));var current=receiver with{Multiplier=Multiplier(receiverEvaluator,receiver.AttributeId)};return effect with{Percent=current.Percent,NativeModeReceiver=current};}
            if(native.TacticalModes is not null&&effect.Propulsion is {} propulsion){evaluator??=new(Graph(world,ship,native));NativePropulsionGraph.Evaluate(native,evaluator);return effect with{Propulsion=NativePropulsionGraph.Parameters(effect.AbilityId,propulsion.Kind,evaluator.Traces())};}
            return effect;
        }).ToArray();
    }
}
