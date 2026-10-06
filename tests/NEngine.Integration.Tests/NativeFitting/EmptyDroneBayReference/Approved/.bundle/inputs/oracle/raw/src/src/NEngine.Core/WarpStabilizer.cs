using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class WarpStabilizer
{
    public const string RuleVersion="paid-stabilizer-planned-end-delay-experiment-v1";
    public static int Strength(double value){if(!double.IsFinite(value)||value is >=0 or < -1000000000||value!=Math.Truncate(value))throw new EngineException("STABILIZER_STRENGTH","Negative integral self stabilization required.");return (int)value;}
    public static void ValidatePayload(EffectPayload p){
        if(p.Channel!=EffectChannel.WarpStabilization||p.WarpStrength is not (<0 and >= -1000000000)||p.Percent!=0||p.Chance!=1||p.StackingGroup is not null||p.MaintainRange
            ||p.DurationMode!="paid_duration"||p.Scrambler is not null||p.ModuleBlock is not null||p.Propulsion is not null||p.Ecm is not null||p.FalloffMeters is not null||p.LocalSensorBoost||p.SensorDampening||p.RemoteSensorBoost)
            throw new EngineException("STABILIZER_PAYLOAD","Dedicated negative integral self effect with independent paid duration required.");
    }
    public static string? TargetFailure(WorldState w,ShipState target)=>target.Fighter is not null||target.Drone is not null||!w.FittingGraphs.TryGetValue(target.Id,out var b)
        ||!b.Snapshot.Graph.Definitions.TryGetValue(104,out var d)||d.Name!="warpScrambleStatus"||d.UnitId is not null?"STABILIZER_NATIVE_RECEIVER_REQUIRED":
        target.EffectResistances.GetValueOrDefault(EffectChannel.WarpStabilization)!=0||target.EffectImmunities.Contains(EffectChannel.WarpStabilization)?"STABILIZER_RECEIVER_POLICY_UNSUPPORTED":null;
    public static bool Manages(NativeMotionBinding b,string id)=>b.ActivationCosts.TryGetValue(id,out var c)&&c.EffectId==8121;
    public static void Evaluate(NativeMotionBinding b,DogmaEvaluator e){foreach(var id in b.ActivationCosts.Keys.Where(id=>Manages(b,id)))foreach(var a in new[]{73,669,105})e.Evaluate("module."+id,a);}
    public static NativeEffectOutput Read(NativeMotionBinding b,AbilityState a,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(!Manages(b,a.Id)||a.Mechanism!="selfEffect"||a.Range!=0||a.Effects.Count!=1||a.Effects[0].Channel!=EffectChannel.WarpStabilization)throw new EngineException("NATIVE_STABILIZER","One complete self stabilizer payload required.");
        ValidatePayload(a.Effects[0]);
        double Value(int id,int? unit){if(!traces.TryGetValue("module."+a.Id+"/"+id,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Origin=="declared_dogma_default")throw new EngineException("NATIVE_STABILIZER","Explicit native parameters required.");return t.Value;}
        var duration=Value(73,101);var delay=Value(669,101);if(duration<1||delay<1||duration+delay>3600000)throw new EngineException("NATIVE_STABILIZER","Bounded duration and reactivation delay required.");
        return new(checked((long)Math.Round((duration+delay)*1000)),0,[a.Effects[0] with{DurationUs=checked((long)Math.Round(duration*1000)),WarpStrength=Strength(Value(105,null))}]);
    }
    public static void Validate(NativeMotionBinding b,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        foreach(var a in ship.Abilities.Where(a=>Manages(b,a.Id))){
            var m=b.Snapshot.Graph.Items.Single(i=>i.Id=="module."+a.Id);var p=Read(b,a,traces);
            if(m.CategoryId!=7||m.GroupId!=315||!m.Online||m.Overheated||b.Snapshot.Graph.Modifiers.Any(x=>x.SourceId==m.Id&&x.EffectId==8121)||p.CycleUs!=a.CycleUs||Wire.Hash(p.Effects)!=Wire.Hash(a.Effects))throw new EngineException("NATIVE_STABILIZER","Cold inactive baseline and source-bound timing required.");
        }
    }
    public static void ValidateHistory(WorldState w){
        foreach(var ship in w.Ships){
            if(!w.FittingGraphs.TryGetValue(ship.Id,out var b))continue;
            foreach(var a in ship.Abilities.Where(a=>Manages(b,a.Id)||NativeNullifier.Manages(b,a.Id))){
                var channel=Manages(b,a.Id)?EffectChannel.WarpStabilization:EffectChannel.InterdictionNullification;var code=Manages(b,a.Id)?"STABILIZER_HISTORY":"NULLIFIER_HISTORY";
                var effects=w.Effects.Where(e=>e.SourceId==ship.Id&&e.AbilityId==a.Id).OrderBy(e=>e.ActivationOrdinal).ToArray();
                if(effects.LongLength!=a.Activations||effects.Where((e,i)=>e.ActivationOrdinal!=i+1).Any())throw new EngineException(code,"Every paid activation requires its ordered self stabilization receipt.");
                long ready=0;
                foreach(var effect in effects){
                    var snapshot=ScriptSwitching.Historical(w,long.Parse(effect.CauseId,System.Globalization.CultureInfo.InvariantCulture));
                    var sample=EffectSystem.Query(snapshot,ship.Id,false).Abilities[a.Id];
                    if(effect.SourceId!=effect.TargetId||effect.Channel!=channel||effect.StartedAtUs<ready)throw new EngineException(code,"Early repeat or nonself stabilization receipt.");
                    ready=checked(effect.StartedAtUs+sample.CycleUs);
                }
                if(a.ReadyAtUs!=ready)throw new EngineException(code,"Paid cooldown must remain anchored to the originally planned effect end.");
            }
        }
    }
}
