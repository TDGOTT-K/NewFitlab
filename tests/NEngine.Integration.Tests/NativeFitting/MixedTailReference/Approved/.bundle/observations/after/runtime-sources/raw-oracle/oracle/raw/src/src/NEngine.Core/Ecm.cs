using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record EcmDefinition(string RadarRef,string LadarRef,string MagnetometricRef,string GravimetricRef,string FalloffRef);
public sealed record EcmSettings(SensorStrengths Strengths,double FalloffMeters);
public sealed record EcmReceiver(bool Allowed,double StrengthMultiplier);
public sealed record EcmApplication(long TimeUs,EcmSettings Settings,SensorStrengths Sensors,EffectChannel SensorChannel,
    double JamStrength,double SensorStrength,double ReceiverMultiplier,double GenericResistance,bool ReceiverAllowed,bool ChannelImmune,
    RangedEffectApplication Geometry,double Chance,IReadOnlyList<EffectContribution> TargetEffects,string RuleVersion=EcmSystem.RuleVersion);
public sealed record EcmAttempt(long ActivationSequence,string SourceId,string AbilityId,string TargetId,string RuleId,long ActivationOrdinal,EffectRoll Roll);
public static class EcmSystem
{
    public const string RuleVersion="racial-ecm-community-v1";
    public static void Validate(EcmSettings settings){SensorStrength.Validate(settings.Strengths);_=RangedEffects.Maximum(0,settings.FalloffMeters);if(!SensorStrength.Bindings.Any(b=>SensorStrength.Value(settings.Strengths,b.Channel)>0))throw new EngineException("ECM_SETTINGS","Positive ECM strength required.");}
    public static void Validate(EcmReceiver receiver){if(!double.IsFinite(receiver.StrengthMultiplier)||receiver.StrengthMultiplier is <0 or >1)throw new EngineException("ECM_RECEIVER","Explicit ECM receiver multiplier in [0,1] required.");}
    public static void ValidatePayload(EffectPayload p){if(p.Ecm is null)return;Validate(p.Ecm);
        if(p.Channel!=EffectChannel.Ecm||p.Percent!=0||p.Chance!=1||p.StackingGroup is not null||p.MaintainRange||p.DurationMode!="fixed"||p.FalloffMeters is not null||p.SensorDampening||p.RemoteSensorBoost||p.Propulsion is not null)
            throw new EngineException("ECM_PAYLOAD","Native ECM requires a dedicated fixed-cycle binary payload and sampled chance.");
    }
    public static string? Failure(ShipState source,ShipState target,EffectPayload p){if(p.Ecm is null)return null;
        if(source.Id==target.Id)return "REMOTE_TARGET_REQUIRED";
        if(target.EcmReceiver is null)return "TARGET_ECM_RECEIVER_REQUIRED";
        var sensors=target.Capabilities?.SensorStrengths??target.SensorStrengths;
        return sensors is null||SensorStrength.Bindings.Count(b=>SensorStrength.Value(sensors,b.Channel)>0)!=1?"TARGET_ECM_SENSOR_TYPE_REQUIRED":null;
    }
    public static EcmApplication Calculate(long time,EcmSettings settings,SensorStrengths sensors,EcmReceiver receiver,double resistance,bool immune,Vec3 source,Vec3 target,double optimal,IReadOnlyList<EffectContribution>? effects=null){
        Validate(settings);Validate(receiver);SensorStrength.Validate(sensors);
        if(!double.IsFinite(resistance)||resistance is <0 or >1)throw new EngineException("ECM_RESISTANCE","Bounded generic resistance required.");
        var types=SensorStrength.Bindings.Where(b=>SensorStrength.Value(sensors,b.Channel)>0).ToArray();if(types.Length!=1)throw new EngineException("TARGET_ECM_SENSOR_TYPE_REQUIRED","Exactly one positive target sensor type is currently admitted.");
        var channel=types[0].Channel;var sensor=SensorStrength.Value(sensors,channel);var jam=SensorStrength.Value(settings.Strengths,channel);
        var geometry=RangedEffects.Apply(time,source,target,optimal,settings.FalloffMeters,1);
        var chance=Math.Min(1,jam*receiver.StrengthMultiplier*geometry.RangeMultiplier/sensor)*(1-resistance);
        return new(time,settings,sensors,channel,jam,sensor,receiver.StrengthMultiplier,resistance,receiver.Allowed,immune,geometry,chance,effects??[]);
    }
    internal static EcmReceiver Receiver(ShipState target,CapabilitySnapshot capabilities){
        var receiver=target.EcmReceiver??throw new EngineException("TARGET_ECM_RECEIVER_REQUIRED","Missing ECM receiver.");
        if(capabilities.NativeGraphTraces is {} traces){
            if(!traces.TryGetValue("ship/872",out var allowed)||!traces.TryGetValue("ship/2253",out var strength)||strength.UnitId!=108)
                throw new EngineException("NATIVE_ECM_BINDING","Missing native ECM receiver attributes.");
            receiver=new(allowed.Value==0,strength.Value);
        }
        Validate(receiver);return receiver;
    }
    public static EcmApplication? Capture(ActivationContext c,EffectPayload p){
        if(p.Ecm is null)return null;
        var target=c.Target!;var capabilities=target.Capabilities!;
        return Calculate(c.TimeUs,p.Ecm,
            capabilities.SensorStrengths??throw new EngineException("TARGET_ECM_SENSOR_TYPE_REQUIRED","Missing target sensors."),
            Receiver(target,capabilities),target.EffectResistances.GetValueOrDefault(EffectChannel.Ecm),target.EffectImmunities.Contains(EffectChannel.Ecm),
            c.Source.Position,target.Position,c.Ability.Range,capabilities.Contributions.Where(e=>SensorStrength.Manages(e.Channel)).OrderBy(e=>e.EffectId,StringComparer.Ordinal).ToArray());
    }
    public static void ValidateNative(ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(ship.EcmReceiver is {} receiver&&(!traces.TryGetValue("ship/2253",out var t)||t.UnitId!=108||t.Value!=receiver.StrengthMultiplier||!traces.TryGetValue("ship/872",out var allowed)||receiver.Allowed!=(allowed.Value==0)))
            throw new EngineException("NATIVE_ECM_BINDING","ECM receiver differs from retained native graph.");
        foreach(var a in ship.Abilities)foreach(var p in a.Effects.Where(p=>p.Ecm is not null)){
            double Read(int id,int? unit){if(!traces.TryGetValue("module."+a.Id+"/"+id,out var t)||t.UnitId!=unit)throw new EngineException("NATIVE_ECM_BINDING","Missing native ECM attribute.");return t.Value;}
            var strengths=new SensorStrengths(Read(241,null),Read(239,null),Read(240,null),Read(238,null));
            if(p.Ecm!.Strengths!=strengths||p.Ecm.FalloffMeters!=Read(2044,1)||a.Range!=Read(54,1)||p.DurationUs!=Read(73,101)*1000||a.CycleUs!=p.DurationUs||Read(2138,119)!=2253)
                throw new EngineException("NATIVE_ECM_BINDING","ECM payload differs from fitted module.");
        }
    }
    public static IReadOnlyDictionary<string,EcmAttempt> ValidateHistory(WorldState world){
        if(world.EcmAttempts is null||world.EcmAttempts.Count>50000||world.EcmAttempts.Any(a=>a is null||a.Roll is null)||world.EcmAttempts.Select(a=>a.Roll.EffectId).Distinct().Count()!=world.EcmAttempts.Count)throw new EngineException("ECM_HISTORY","Missing, duplicate or excessive ECM attempts.");
        var map=world.EcmAttempts.ToDictionary(a=>a.Roll.EffectId,StringComparer.Ordinal);
        foreach(var ship in world.Ships)foreach(var a in ship.Abilities)foreach(var p in a.Effects.Where(p=>p.Ecm is not null)){
            var attempts=world.EcmAttempts.Where(x=>x.SourceId==ship.Id&&x.AbilityId==a.Id&&x.RuleId==p.RuleId).OrderBy(x=>x.ActivationOrdinal).ToArray();
            if(attempts.LongLength!=a.Activations||attempts.Where((x,i)=>x.ActivationOrdinal!=i+1).Any())throw new EngineException("ECM_HISTORY","Every paid ECM activation requires one ordered attempt.");
            for(var i=1;i<attempts.Length;i++)if(attempts[i].ActivationSequence<=attempts[i-1].ActivationSequence||attempts[i].Roll.Ecm?.TimeUs<attempts[i-1].Roll.Ecm?.TimeUs)throw new EngineException("ECM_HISTORY","ECM attempt order is inconsistent.");
        }
        foreach(var attempt in world.EcmAttempts){
            var source=world.Ships.FirstOrDefault(s=>s.Id==attempt.SourceId);var target=world.Ships.FirstOrDefault(s=>s.Id==attempt.TargetId);
            var ability=source?.Abilities.FirstOrDefault(a=>a.Id==attempt.AbilityId);var payload=ability?.Effects.FirstOrDefault(p=>p.RuleId==attempt.RuleId);
            var sample=attempt.Roll.Ecm;
            if(source is null||target is null||source.Id==target.Id||payload?.Ecm is null||target.EcmReceiver is null||sample is null||sample.Geometry is null||sample.TimeUs<0||sample.TimeUs>world.TimeUs||sample.Geometry.DistanceMeters>sample.Geometry.MaximumMeters
                ||attempt.ActivationSequence<=0||attempt.ActivationSequence>world.EventSequence||attempt.ActivationOrdinal<=0||attempt.ActivationOrdinal>ability!.Activations)
                throw new EngineException("ECM_HISTORY","Invalid ECM attempt identity or settings.");
            var relevant=world.Effects.Where(e=>e.TargetId==target.Id&&SensorStrength.Manages(e.Channel)&&e.StartEventSequence<attempt.ActivationSequence&&(e.EndEventSequence is null||e.EndEventSequence>attempt.ActivationSequence)).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
            if(sample.TargetEffects is null||!sample.TargetEffects.Select(e=>e.EffectId).SequenceEqual(relevant.Select(e=>e.Id)))throw new EngineException("ECM_HISTORY","ECM target effects differ from activation history.");
            var restored=new List<EffectState>();var positions=new Dictionary<string,Vec3>();
            foreach(var (effect,contribution) in relevant.Zip(sample.TargetEffects)){
                var range=contribution.RangeApplication;double percent=effect.Percent;
                if(effect.FalloffMeters is double falloff){
                    if(range is null||range.TargetPosition!=sample.Geometry.TargetPosition||range.TimeUs!=sample.TimeUs||range!=RangedEffects.Apply(sample.TimeUs,range.SourcePosition,range.TargetPosition,effect.Range,falloff,effect.Percent)
                        ||positions.TryGetValue(effect.SourceId,out var pos)&&pos!=range.SourcePosition||effect.SourceId==source.Id&&range.SourcePosition!=sample.Geometry.SourcePosition)throw new EngineException("ECM_HISTORY","Inconsistent sampled sensor effect geometry.");
                    positions[effect.SourceId]=range.SourcePosition;percent=range.EffectivePercent;
                }else if(range is not null)throw new EngineException("ECM_HISTORY","Unexpected sensor range sample.");
                if(Wire.Hash(contribution)!=Wire.Hash(new EffectContribution(effect.Id,effect.SourceId,effect.AbilityId,effect.Channel,percent,effect.ExpiresAtUs){RangeApplication=range}))throw new EngineException("ECM_HISTORY","Sensor contribution differs from source effect.");
                restored.Add(effect with{Status="active",Percent=percent,FalloffMeters=null});
            }
            var mode=world.ModeHistory.Where(h=>h.ShipId==target.Id&&h.EffectSequence<attempt.ActivationSequence).LastOrDefault()?.Current??target.InitialModeId;
            var scriptHistory=ScriptSwitching.Historical(world,attempt.ActivationSequence);
            if(world.NativeDrones.ContainsKey(source.Id)||world.NativeDrones.ContainsKey(target.Id))scriptHistory=NativeModeRuntime.Historical(NativeDroneRuntime.Historical(scriptHistory,attempt.ActivationSequence),attempt.ActivationSequence);
            var bursts=CommandBursts.SourceSample(scriptHistory,attempt.ActivationSequence).Effects;
            var historical=scriptHistory with{Effects=restored.Concat(bursts).ToList(),Ships=scriptHistory.Ships.Select(s=>s.Id==target.Id?s with{CurrentModeId=mode}:s).ToList()};
            var targetCapabilities=EffectSystem.Query(historical,target.Id);
            var sensors=targetCapabilities.SensorStrengths??throw new EngineException("ECM_HISTORY","Missing historical sensors.");
            var receiver=Receiver(target,targetCapabilities);
            var sourceMode=world.ModeHistory.Where(h=>h.ShipId==source.Id&&h.EffectSequence<attempt.ActivationSequence).LastOrDefault()?.Current??source.InitialModeId;
            var sourceWorld=scriptHistory with{Ships=scriptHistory.Ships.Select(s=>s.Id==source.Id?s with{CurrentModeId=sourceMode}:s).ToList()};
            var sourceAbility=EffectSystem.Query(CommandBursts.SourceSample(sourceWorld,attempt.ActivationSequence),source.Id).Abilities[ability.Id];
            payload=sourceAbility.NativeEffects?.Single(p=>p.RuleId==attempt.RuleId)??payload;
            payload=NativeFighterEcm.SampleAt(world,source,ability,attempt.ActivationSequence)?.Single(p=>p.RuleId==attempt.RuleId)??payload;
            var optimal=sourceAbility.Range;
            var expected=Calculate(sample.TimeUs,payload.Ecm??throw new EngineException("ECM_HISTORY","Missing sampled ECM settings."),sensors,receiver,target.EffectResistances.GetValueOrDefault(EffectChannel.Ecm),target.EffectImmunities.Contains(EffectChannel.Ecm),sample.Geometry.SourcePosition,sample.Geometry.TargetPosition,optimal,sample.TargetEffects);
            var roll=DeterministicRandom.EffectSample(world.Seed,source.Id,ability.Id,attempt.ActivationOrdinal,payload.RuleId,target.Id);
            var rejection=!expected.ReceiverAllowed||expected.ChannelImmune?"IMMUNE":roll>=expected.Chance?"CHANCE_FAILED":null;
            if(Wire.Hash(expected)!=Wire.Hash(sample)||attempt.Roll.Sample!=roll||attempt.Roll.Chance!=expected.Chance||attempt.Roll.Rejection!=rejection||attempt.Roll.Applied!=(rejection is null)
                ||attempt.Roll.EffectId!="effect-"+attempt.ActivationSequence+"-"+payload.RuleId)throw new EngineException("ECM_HISTORY","ECM probability or draw differs from recorded inputs.");
            var effectState=world.Effects.FirstOrDefault(e=>e.Id==attempt.Roll.EffectId);
            if((effectState is not null)!=attempt.Roll.Applied||effectState is not null&&(effectState.SourceId!=source.Id||effectState.TargetId!=target.Id||effectState.AbilityId!=ability.Id||effectState.RuleId!=payload.RuleId
                ||effectState.ActivationOrdinal!=attempt.ActivationOrdinal||effectState.CauseId!=attempt.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture)||effectState.StartedAtUs!=sample.TimeUs))throw new EngineException("ECM_HISTORY","ECM success state differs from attempt history.");
        }
        return map;
    }
}
