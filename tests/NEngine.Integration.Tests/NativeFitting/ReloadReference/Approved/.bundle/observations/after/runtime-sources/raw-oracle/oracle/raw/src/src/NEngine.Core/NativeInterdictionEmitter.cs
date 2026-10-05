using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record InterdictionEmitterSettings(double RadiusMeters,double SignatureBonusPercent)
{
    public string RuleVersion { get; init; }=NativeInterdictionEmitter.RuleVersion;
    public string Experiment { get; init; }="nullsec_paid_cycle";
}
public static class NativeInterdictionEmitter
{
    public const string RuleVersion="native-hic-local-emission-experiment-v1";
    public static bool Manages(NativeMotionBinding b,string id)=>b.ActivationCosts.TryGetValue(id,out var c)&&c.EffectId==3380;
    public static void ValidatePayload(EffectPayload p){
        if(p.Channel!=EffectChannel.InterdictionEmission){if(p.Emitter is not null)throw new EngineException("HIC_FIELD_PAYLOAD","Emitter settings belong only to the emission channel.");return;}
        if(p.Emitter is not {} e||e.RuleVersion!=RuleVersion||e.Experiment!="nullsec_paid_cycle"||!double.IsFinite(e.RadiusMeters)||e.RadiusMeters is <=0 or >1e9
            ||!double.IsFinite(e.SignatureBonusPercent)||e.SignatureBonusPercent is <0 or >1000||p.Percent!=0||p.Chance!=1||p.StackingGroup is not null||p.MaintainRange||p.DurationMode!="paid_cycle"
            ||p.BubbleImmunity is not null||p.WarpStrength is not null||p.Scrambler is not null||p.ModuleBlock is not null||p.Propulsion is not null||p.Ecm is not null||p.FalloffMeters is not null||p.LocalSensorBoost||p.RemoteSensorBoost||p.SensorDampening)
            throw new EngineException("HIC_FIELD_PAYLOAD","One complete certain self emission, signature and support-inhibition bundle required.");
    }
    public static string? TargetFailure(WorldState w,ShipState s,EffectPayload p)=>p.Channel!=EffectChannel.InterdictionEmission?null:
        !w.FittingGraphs.ContainsKey(s.Id)||s.Fighter is not null||s.Drone is not null||s.Motion is null||s.EffectResistances.GetValueOrDefault(p.Channel)!=0||s.EffectImmunities.Contains(p.Channel)?"HIC_FIELD_NATIVE_RECEIVER":null;
    public static void Evaluate(NativeMotionBinding b,DogmaEvaluator e){foreach(var id in b.ActivationCosts.Keys.Where(id=>Manages(b,id)))foreach(var a in new[]{73,103,554,854})e.Evaluate("module."+id,a);}
    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects){foreach(var effect in effects.Where(e=>e.Channel==EffectChannel.InterdictionEmission)){
        var s=effect.Emitter??throw new EngineException("HIC_FIELD_PAYLOAD","Missing emission bundle.");var id="external."+effect.Id+".emitter";
        var module=new DogmaItem{Id=id,OwnerId="character",ShipId="ship",Attributes=new(){[554]=new(s.SignatureBonusPercent,"paid_hic_signature"),[854]=new(1,"paid_hic_assistance_block")}};
        graph.Items.Add(module);graph.Modifiers.AddRange(EveInterdictionEmitter.Modifiers(module));
    }}
    public static NativeEffectOutput Read(NativeMotionBinding b,AbilityState a,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(!Manages(b,a.Id)||a.Mechanism!="selfEffect"||a.Range!=0||a.Effects.Count!=1||a.Effects[0].Channel!=EffectChannel.InterdictionEmission)throw new EngineException("NATIVE_HIC_FIELD","Complete self emission required.");ValidatePayload(a.Effects[0]);
        double Read(int id,int unit){if(!traces.TryGetValue("module."+a.Id+"/"+id,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Origin=="declared_dogma_default")throw new EngineException("NATIVE_HIC_FIELD","Explicit native field parameters required.");return t.Value;}
        var cycle=Read(73,101);var p=a.Effects[0] with{Emitter=new(Read(103,1),Read(554,124))};ValidatePayload(p);
        if(cycle is <1 or >3600000||Read(854,137)!=1)throw new EngineException("NATIVE_HIC_FIELD","Bounded native paid cycle and assistance restriction required.");
        return new(checked((long)Math.Round(cycle*1000)),0,[p]);
    }
    public static void Validate(NativeMotionBinding b,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(ship.Abilities.Any(a=>a.Effects.Any(p=>p.Emitter is not null)&&!Manages(b,a.Id)))throw new EngineException("NATIVE_HIC_FIELD","Every emitter must bind its native source activation.");
        foreach(var a in ship.Abilities.Where(a=>Manages(b,a.Id))){
        var module=b.Snapshot.Graph.Items.Single(i=>i.Id=="module."+a.Id);var p=Read(b,a,traces);
        if(module.CategoryId!=7||module.GroupId!=899||!module.Online||module.Overheated||module.OtherId is not null||ship.InertiaSeconds is null
            ||b.Snapshot.Graph.Items.Single(i=>i.Id=="ship").GroupId!=894||b.Snapshot.Graph.Modifiers.Any(m=>m.SourceId==module.Id&&m.EffectId==3380)
            ||p.CycleUs!=a.CycleUs||Wire.Hash(p.Effects)!=Wire.Hash(a.Effects))throw new EngineException("NATIVE_HIC_FIELD","Cold inactive source-bound emitter required.");
    }}
}
