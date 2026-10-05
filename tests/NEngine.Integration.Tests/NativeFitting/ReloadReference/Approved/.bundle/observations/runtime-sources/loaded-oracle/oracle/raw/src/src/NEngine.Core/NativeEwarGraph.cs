using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeEffectOutput(long CycleUs,double Range,IReadOnlyList<EffectPayload> Effects);
/// <summary>Native source parameters sampled into a paid targeted effect, separate from receiver and distance application.</summary>
public static class NativeEwarGraph
{
    public static bool Recognized(int effect)=>effect is 6422 or 6423 or 6424 or 6425 or 6426 or 6427 or 6428 or 6470;
    public static bool Manages(NativeMotionBinding native,string id)=>native.ActivationCosts.TryGetValue(id,out var b)&&Recognized(b.EffectId);
    static (EffectChannel Channel,int Attribute,int? Unit)[] Channels(int effect)=>effect switch{
        6426=>[(EffectChannel.MaxSpeed,20,124)],6425=>[(EffectChannel.SignatureRadius,554,124)],
        6422=>[(EffectChannel.LockRange,309,105),(EffectChannel.ScanResolution,566,105)],
        6424=>[(EffectChannel.TurretTracking,767,105),(EffectChannel.TurretOptimal,351,105),(EffectChannel.TurretFalloff,349,105)],
        6428=>EveRemoteTracking.Channels.Select(c=>(c.Channel,c.Attribute,(int?)105)).ToArray(),
        6423=>[(EffectChannel.MissileFlightSpeed,547,105),(EffectChannel.MissileFlightTime,596,121),(EffectChannel.MissileExplosionVelocity,847,105),(EffectChannel.MissileExplosionRadius,848,105)],
        6427=>EveSensorBoost.Channels.Select(c=>(c.Channel,c.Attribute,(int?)105)).ToArray(),
        6470=>[(EffectChannel.RadarStrength,241,null),(EffectChannel.LadarStrength,239,null),(EffectChannel.MagnetometricStrength,240,null),(EffectChannel.GravimetricStrength,238,null)],
        _=>throw new EngineException("NATIVE_EWAR_BINDING","Unrecognized targeted effect.")};
    public static void Evaluate(NativeMotionBinding native,DogmaEvaluator evaluator){
        foreach(var (id,b) in native.ActivationCosts.Where(p=>Recognized(p.Value.EffectId)))
            foreach(var attribute in Channels(b.EffectId).Select(c=>c.Attribute).Concat(new[]{73,54,2044}))evaluator.Evaluate("module."+id,attribute);
    }
    public static NativeEffectOutput Read(NativeMotionBinding native,AbilityState a,IReadOnlyDictionary<string,DogmaTrace> traces){
        var kind=native.ActivationCosts[a.Id].EffectId;
        double Value(int attribute,int? unit){if(!traces.TryGetValue("module."+a.Id+"/"+attribute,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value))throw new EngineException("NATIVE_EWAR_BINDING","Native source attribute and unit required.");return t.Value;}
        var milliseconds=Value(73,101);if(milliseconds is <1 or >3600000)throw new EngineException("NATIVE_EWAR_CYCLE","Bounded native EWAR duration required.");
        var cycle=checked((long)Math.Round(milliseconds*1000));var range=Value(54,1);var falloff=Value(2044,1);_=RangedEffects.Maximum(range,falloff);
        var strengths=Channels(kind).ToDictionary(c=>c.Channel,c=>Value(c.Attribute,c.Unit));
        EcmSettings? ecm=kind==6470?new(new(strengths[EffectChannel.RadarStrength],strengths[EffectChannel.LadarStrength],strengths[EffectChannel.MagnetometricStrength],strengths[EffectChannel.GravimetricStrength]),falloff):null;
        if(ecm is not null)EcmSystem.Validate(ecm);
        if(a.Effects.Count==0||a.Effects.Any(p=>p.DurationMode!="fixed"||p.LocalSensorBoost||p.Propulsion is not null||p.RemoteTrackingBoost!=(kind==6428)||(p.Ecm is not null)!=(kind==6470)||kind!=6470&&!strengths.ContainsKey(p.Channel)))throw new EngineException("NATIVE_EWAR_BINDING","Dedicated native targeted payload required.");
        var payloads=a.Effects.Select(p=>p with{DurationUs=cycle,Percent=ecm is null?strengths[p.Channel]:p.Percent,FalloffMeters=ecm is null?falloff:null,Ecm=ecm}).ToArray();
        if(payloads.Any(p=>p.Percent is < -100 or >1000))throw new EngineException("NATIVE_EWAR_STRENGTH","Bounded source effect strength required.");
        foreach(var payload in payloads)RemoteTrackingBoosting.ValidatePayload(payload);
        if(kind==6428&&(!a.Effects.Select(p=>p.Channel).Order().SequenceEqual(strengths.Where(p=>p.Value!=0).Select(p=>p.Key).Order())
            ||a.Effects.Any(p=>p.RuleId!=p.Channel.ToString())))throw new EngineException("NATIVE_EWAR_BINDING","Remote tracking must retain every nonzero source channel exactly once.");
        return new(cycle,range,payloads);
    }
    public static void Validate(NativeMotionBinding native,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        // JSON can spell numerically equal signed zeros differently. Compare exact record values, not serialized hashes.
        foreach(var a in ship.Abilities.Where(a=>Manages(native,a.Id))){var p=Read(native,a,traces);if(p.CycleUs!=a.CycleUs||p.Range!=a.Range||!p.Effects.SequenceEqual(a.Effects))throw new EngineException("NATIVE_EWAR_BINDING","Baseline targeted source differs from retained native graph.");}
    }
}
