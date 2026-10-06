using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record BurstJammerParameters(long CycleUs,double RadiusMeters,double CapacitorCostGJ,EcmSettings Settings);
public sealed record BurstJammerRequest(long ActivationSequence,string SourceId,string AbilityId,string TargetId,long Ordinal,
    EcmApplication Application,double Draw,bool Applied,string? Rejection);
public sealed record BurstJammerAttempt(long Sequence,BurstJammerRequest Request,IReadOnlyList<BrokenLock> LocksBefore,
    string RuleVersion=NativeBurstJammer.Policy)
{
    public IReadOnlyList<string> ClearedTargets=>Request.Applied?LocksBefore.Select(l=>l.TargetId).ToArray():[];
}

/// <summary>Explicit ship-only experiment: a paid burst clears locks once, never applies a sustained jam.</summary>
public static class NativeBurstJammer
{
    public const string Policy="native-burst-jammer-paid-ship-lockbreak-v1";
    public const string DrawRule="burst-jammer-lockbreak-v1";
    public static bool Manages(NativeMotionBinding binding,string id)=>binding.ActivationCosts.TryGetValue(id,out var cost)&&cost.EffectId==EveBurstJammer.EffectId;
    public static void ValidateSettings(EcmSettings settings){
        EcmSystem.Validate(settings);
        if(settings.FalloffMeters!=0)throw new EngineException("BURST_JAMMER_SETTINGS","Burst radius has no falloff or sustained jam duration.");
    }
    public static void Evaluate(NativeMotionBinding binding,DogmaEvaluator evaluator){
        foreach(var id in binding.ActivationCosts.Keys.Where(id=>Manages(binding,id)))
            foreach(var attribute in new[]{73,142,238,239,240,241})evaluator.Evaluate("module."+id,attribute);
    }
    public static BurstJammerParameters Read(string id,IReadOnlyDictionary<string,DogmaTrace> traces){
        double Value(int attribute,int? unit){
            if(!traces.TryGetValue("module."+id+"/"+attribute,out var trace)||trace.UnitId!=unit||!double.IsFinite(trace.Value)||trace.Value<0)
                throw new EngineException("NATIVE_BURST_JAMMER","Dimensioned source parameters required.");
            return trace.Value;
        }
        var duration=Value(73,101);var radius=Value(142,1);
        if(duration is <1 or >3600000||radius is <=0 or >1e9)throw new EngineException("NATIVE_BURST_JAMMER","Bounded cycle and positive radius required.");
        var settings=new EcmSettings(new(Value(241,null),Value(239,null),Value(240,null),Value(238,null)),0);
        ValidateSettings(settings);return new(checked((long)Math.Round(duration*1000)),radius,Value(6,114),settings);
    }
    public static BurstJammerParameters Read(string id,DogmaGraph graph){
        var evaluator=new DogmaEvaluator(graph);
        foreach(var attribute in new[]{6,73,142,238,239,240,241})evaluator.Evaluate("module."+id,attribute);
        return Read(id,evaluator.Traces());
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        var abilities=ship.Abilities.Where(a=>Manages(binding,a.Id)).ToArray();
        if(abilities.Length==0?binding.BurstJammerPolicy is not null:binding.BurstJammerPolicy!=Policy)
            throw new EngineException("NATIVE_BURST_JAMMER_POLICY","Source-bound burst jammer experiment required, with no unrelated policy.");
        foreach(var ability in abilities){
            var module=binding.Snapshot.Graph.Items.Single(i=>i.Id=="module."+ability.Id);var parameters=Read(ability.Id,binding.Snapshot.Graph);
            if(module.CategoryId!=7||module.GroupId!=80||!module.Online||module.Overheated||ability.Mechanism!="burstJammer"
                ||ability.CycleUs!=parameters.CycleUs||ability.Range!=parameters.RadiusMeters||ability.BurstJammer!=parameters.Settings
                ||ability.CapacitorCost!=parameters.CapacitorCostGJ
                ||ability.Effects.Count!=0||ability.AmmoPerActivation!=0)
                throw new EngineException("NATIVE_BURST_JAMMER","Burst source differs from its retained native graph.");
        }
    }
    static bool Recipient(ShipState source,ShipState target,long time,double radius)=>target.Id!=source.Id&&target.Drone is null&&target.Fighter is null
        &&target.Observatory is null&&DroneSystem.InSpace(target)&&!NativeCloaking.Hidden(target)&&!NativeJumpCloaking.Protected(target,time)
        &&(target.Position-source.Position).Length()<=radius;
    public static string? ActivationFailure(WorldState world,ShipState source,AbilityState ability,double radius){
        if(ability.BurstJammer is null)return null;
        if(source.Abilities.Any(a=>a.Id!=ability.Id&&a.BurstJammer is not null&&a.Activations>0&&a.ReadyAtUs>world.TimeUs))return "BURST_JAMMER_ACTIVE_LIMIT";
        foreach(var target in world.Ships.Where(s=>Recipient(source,s,world.TimeUs,radius))){
            if(target.EcmReceiver is null||target.Capabilities?.SensorStrengths is not {} sensors)return "BURST_JAMMER_RECEIVER_REQUIRED";
            if(SensorStrength.Bindings.Count(b=>SensorStrength.Value(sensors,b.Channel)>0)!=1)return "TARGET_ECM_SENSOR_TYPE_REQUIRED";
        }
        return world.BurstJammerAttempts.Count+world.Ships.Count>100000?"BURST_JAMMER_HISTORY_BUDGET":null;
    }
    public static List<BurstJammerRequest> Capture(ActivationContext context){
        var settings=context.Ability.BurstJammer??throw new EngineException("BURST_JAMMER_SETTINGS","Explicit burst strengths required.");
        return (context.Ships??throw new EngineException("BURST_JAMMER_RECIPIENTS","Paid area recipient snapshot required."))
            .Where(s=>Recipient(context.Source,s,context.TimeUs,context.Ability.Range)).OrderBy(s=>s.Id,StringComparer.Ordinal).Select(target=>{
                var caps=target.Capabilities!;var receiver=EcmSystem.Receiver(target,caps);
                var sample=EcmSystem.Calculate(context.TimeUs,settings,caps.SensorStrengths!,receiver,target.EffectResistances.GetValueOrDefault(EffectChannel.Ecm),
                    target.EffectImmunities.Contains(EffectChannel.Ecm),context.Source.Position,target.Position,context.Ability.Range,
                    caps.Contributions.Where(e=>SensorStrength.Manages(e.Channel)).OrderBy(e=>e.EffectId,StringComparer.Ordinal).ToArray());
                var draw=DeterministicRandom.EffectSample(context.Seed,context.Source.Id,context.Ability.Id,context.Ability.Activations,DrawRule,target.Id);
                var reason=!sample.ReceiverAllowed||sample.ChannelImmune?"IMMUNE":draw>=sample.Chance?"CHANCE_FAILED":null;
                return new BurstJammerRequest(long.Parse(context.ActivationId,System.Globalization.CultureInfo.InvariantCulture),context.Source.Id,context.Ability.Id,
                    target.Id,context.Ability.Activations,sample,draw,reason is null,reason);
            }).ToList();
    }
}
