using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class NativeNullifier
{
    public const string RuleVersion="paid-nullifier-local-entry-planned-end-experiment-v1";
    public static void ValidatePayload(EffectPayload p){
        if(p.Channel!=EffectChannel.InterdictionNullification){if(p.BubbleImmunity is not null)throw new EngineException("NULLIFIER_PAYLOAD","Immunity belongs only to its dedicated channel.");return;}
        if(p.BubbleImmunity!=1||p.Percent!=0||p.Chance!=1||p.StackingGroup is not null||p.MaintainRange||p.DurationMode!="paid_duration"||p.WarpStrength is not null
            ||p.Scrambler is not null||p.ModuleBlock is not null||p.Propulsion is not null||p.Ecm is not null||p.FalloffMeters is not null||p.LocalSensorBoost||p.SensorDampening||p.RemoteSensorBoost)
            throw new EngineException("NULLIFIER_PAYLOAD","Dedicated intrinsic unit immunity assignment with paid duration required.");
    }
    public static string? TargetFailure(WorldState w,ShipState s)=>w.FittingGraphs.TryGetValue(s.Id,out var burstBinding)&&burstBinding.Snapshot.Graph.Items.Any(i=>i.CategoryId==7&&i.GroupId==80)?"BURST_JAMMER_NULLIFICATION_DISABLED":s.Fighter is not null||s.Drone is not null||!w.FittingGraphs.TryGetValue(s.Id,out var b)
        ||!b.Snapshot.Graph.Definitions.TryGetValue(1538,out var d)||d.Name!="warpBubbleImmune"||d.UnitId is not null?"NULLIFIER_NATIVE_RECEIVER_REQUIRED":
        s.EffectResistances.GetValueOrDefault(EffectChannel.InterdictionNullification)!=0||s.EffectImmunities.Contains(EffectChannel.InterdictionNullification)?"NULLIFIER_RECEIVER_POLICY_UNSUPPORTED":null;
    public static bool Manages(NativeMotionBinding b,string id)=>b.ActivationCosts.TryGetValue(id,out var c)&&c.EffectId==8117;
    public static void Evaluate(NativeMotionBinding b,DogmaEvaluator e){foreach(var id in b.ActivationCosts.Keys.Where(id=>Manages(b,id)))foreach(var a in new[]{3115,669,3120})e.Evaluate("module."+id,a);}
    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects){foreach(var e in effects.Where(e=>e.Channel==EffectChannel.InterdictionNullification)){
        var id="external."+e.Id+".nullification";graph.Items.Add(new(){Id=id,OwnerId="character",ShipId="ship",Attributes=new(){[3120]=new(e.BubbleImmunity??throw new EngineException("NULLIFIER_PAYLOAD","Missing assignment."),"runtime_nullifier_bonus")}});
        graph.Modifiers.Add(new(id,id,3120,"ship",1538,-1,false,8117));
    }}
    public static NativeEffectOutput Read(NativeMotionBinding b,AbilityState a,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(!Manages(b,a.Id)||a.Mechanism!="selfEffect"||a.Range!=0||a.Effects.Count!=1||a.Effects[0].Channel!=EffectChannel.InterdictionNullification)throw new EngineException("NATIVE_NULLIFIER","One complete nullifier self payload required.");ValidatePayload(a.Effects[0]);
        double Value(int id,int? unit){if(!traces.TryGetValue("module."+a.Id+"/"+id,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Origin=="declared_dogma_default")throw new EngineException("NATIVE_NULLIFIER","Explicit native parameters required.");return t.Value;}
        var duration=Value(3115,101);var delay=Value(669,101);if(duration<1||delay<1||duration+delay>3600000||Value(3120,null)!=1)throw new EngineException("NATIVE_NULLIFIER","Bounded timing and unit immunity required.");
        return new(checked((long)Math.Round((duration+delay)*1000)),0,[a.Effects[0] with{DurationUs=checked((long)Math.Round(duration*1000))}]);
    }
    public static void Validate(NativeMotionBinding b,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){foreach(var a in ship.Abilities.Where(a=>Manages(b,a.Id))){
        var m=b.Snapshot.Graph.Items.Single(i=>i.Id=="module."+a.Id);var p=Read(b,a,traces);
        if(m.CategoryId!=7||m.GroupId!=4117||!m.Online||m.Overheated||b.Snapshot.Graph.Modifiers.Any(x=>x.SourceId==m.Id&&x.EffectId==8117)||p.CycleUs!=a.CycleUs||Wire.Hash(p.Effects)!=Wire.Hash(a.Effects))throw new EngineException("NATIVE_NULLIFIER","Cold inactive source-bound nullifier required.");
    }}
}
