using System.Text.Json;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeEcmEnergyDroneInput(int TypeId,int EffectId,JsonElement Effect,long CycleUs,double RangeMeters,
    SensorStrengths? JamStrengths,long? JamDurationUs,double? NeutralizationGJ,double? UnboundDischargeAttributeGJ,
    double VolumeCubicMeters,double BandwidthMegabitsPerSecond,double SignatureRadiusMeters,double MaximumSpeedMetersPerSecond,IReadOnlyList<LayerDefense> DefenseLayers)
{
    public string Policy {get;init;}=NativeEcmEnergyDrone.Policy;
    public string SourceCostState=>"unknown";
    public double? SourceCostGJ=>null;
    public string SourceCostReason=>"EFFECT_HAS_NO_DISCHARGE_BINDING";
    public double ExperimentalCostGJ=>0;
}
/// <summary>Source-bound ECM and energy actions; explicit timing/payment choices, common execution systems.</summary>
public static class NativeEcmEnergyDrone
{
    public const string Policy="native-utility-ecm-energy-zero-cost-hard-range-attribute2822-jam-experiment-v1";
    public static bool Recognized(int id)=>id is 6691 or 6695;
    public static int CycleAttribute(int id)=>id==6695?929:942;
    public static int RangeAttribute(int id)=>id==6695?936:98;
    public static string AbilityId(int id)=>id==6695?"ecm":"neutralize";
    public static void Source(JsonElement e,int id){
        if(!Recognized(id)||SdeCompiler.Integer(e,"_key")!=id||e.GetProperty("name").GetString()!=(id==6695?"entityECMFalloff":"entityEnergyNeutralizerFalloff")
            ||SdeCompiler.Integer(e,"effectCategoryID")!=2||SdeCompiler.Integer(e,"durationAttributeID")!=CycleAttribute(id)||SdeCompiler.Integer(e,"rangeAttributeID")!=RangeAttribute(id)
            ||SdeCompiler.Integer(e,"resistanceAttributeID")!=(id==6695?2253:2045)||SdeCompiler.Integer(e,"npcActivationChanceAttributeID")!=(id==6695?930:931)
            ||(id==6695?SdeCompiler.Integer(e,"distribution")!=1:e.TryGetProperty("distribution",out _))
            ||e.TryGetProperty("dischargeAttributeID",out _)||e.TryGetProperty("falloffAttributeID",out _)||e.TryGetProperty("modifierInfo",out _)
            ||!e.GetProperty("isOffensive").GetBoolean()||new[]{"isAssistance","isWarpSafe","disallowAutoRepeat","rangeChance","electronicChance","propulsionChance"}.Any(k=>e.GetProperty(k).GetBoolean()))
            throw new EngineException("ECM_ENERGY_DRONE_SOURCE","Pinned ECM/energy metadata differs.");
    }
    public static NativeEcmEnergyDroneInput Compile(SdeStore store,DogmaEvaluator eval,DogmaItem node,EveDroneRole role){
        var id=role.EffectId;var ecm=id==6695;
        if(!Recognized(id)||store.Manifest.Source.BuildNumber!=3503375||node.CategoryId!=18||node.GroupId!=(ecm?639:544)||!store.Read("types",node.TypeId).GetProperty("published").GetBoolean())throw new EngineException("ECM_ENERGY_DRONE_SOURCE","Published pinned native drone required.");
        var effect=store.Read("dogmaEffects",id);Source(effect,id);
        double R(int a,int? unit){var t=eval.Evaluate(node.Id,a);if(t.UnitId!=unit||t.Origin=="declared_dogma_default"||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("ECM_ENERGY_DRONE_SOURCE","Explicit source required: "+t.Key);return t.Value;}
        var cycle=R(CycleAttribute(id),101);var range=R(RangeAttribute(id),1);var chance=R(ecm?930:931,null);
        var jam=ecm?new SensorStrengths(R(241,null),R(239,null),R(240,null),R(238,null)):null;
        long? duration=ecm?checked((long)Math.Round(R(2822,101)*1000)):null;double? amount=ecm?null:R(97,114);
        if(cycle is <1 or >3600000||range<=0||chance!=1||duration is <=0 or >3600000000||amount is <=0)throw new EngineException("ECM_ENERGY_DRONE_SOURCE","Invalid native duration, range, amount or NPC activation chance.");
        if(jam is not null)EcmSystem.Validate(new EcmSettings(jam,0));
        var layers=ShipMetrics.DefenseAttributes.Select(d=>ShipMetrics.Layer(d.Name,R(d.Hp,113),new Dictionary<string,double>{{"em",R(d.Em,108)},{"explosive",R(d.Explosive,108)},{"kinetic",R(d.Kinetic,108)},{"thermal",R(d.Thermal,108)}},DamageProfile.Omni)).ToArray();
        return new(node.TypeId,id,effect,checked((long)Math.Round(cycle*1000)),range,jam,duration,amount,node.Attributes.ContainsKey(6)?R(6,114):null,R(161,9),R(1272,128),R(552,1),R(37,11),layers);
    }
    public static List<EffectPayload>? Effects(NativeEcmEnergyDroneInput p,Func<int,double> read)=>p.EffectId!=6695?null:
        [new("ecm",EffectChannel.Ecm,checked((long)Math.Round(read(2822)*1000)),1,0,null,false){Ecm=new(new(read(241),read(239),read(240),read(238)),0)}];
    public static EnergyPayload? Energy(NativeEcmEnergyDroneInput p,Func<int,double> read)=>p.EffectId!=6691?null:new("neutralize","always",read(97),0);
    public static AbilityDefinition Build(NativeEcmEnergyDroneInput p,Func<string,double,string,string> value){
        var a=new AbilityDefinition{Id=AbilityId(p.EffectId),Mechanism=p.EffectId==6695?"effect":"energy",Ammo=0,AmmoPerActivation=0,
            Stats=new(){["cycle"]=value("cycle",p.CycleUs/1e6,"s"),["range"]=value("optimal",p.RangeMeters,"m"),["capacitorCost"]=value("experimentalCost",0,"gj")}};
        if(p.EffectId==6691)return a with{Energy=new("neutralize","always",value("neutralization",p.NeutralizationGJ!.Value,"gj"),value("falloff",0,"m"))};
        var jam=p.JamStrengths!;
        return a with{Effects=[new(){Id="ecm",Channel=EffectChannel.Ecm,DurationRef=value("jamDuration",p.JamDurationUs!.Value/1e6,"s"),ChanceRef=value("chance",1,"scalar"),
            Ecm=new(value("radar",jam.Radar,"scalar"),value("ladar",jam.Ladar,"scalar"),value("magnetometric",jam.Magnetometric,"scalar"),value("gravimetric",jam.Gravimetric,"scalar"),value("falloff",0,"m"))}]};
    }
    public static void Validate(NativeDroneBinding b,ShipState ship,Func<int,double> read){
        var p=b.Body.EcmEnergyDrone!;Source(p.Effect,p.EffectId);var ecm=p.EffectId==6695;var node=b.Snapshot.Graph.Items.Single(i=>i.Id==b.Body.GraphItemId);var a=ship.Abilities.Single();
        if(b.Experiment.UtilityPolicy!=Policy||p.Policy!=Policy||node.CategoryId!=18||node.GroupId!=(ecm?639:544)||node.TypeId!=p.TypeId
            ||p.UnboundDischargeAttributeGJ!=(node.Attributes.ContainsKey(6)?read(6):(double?)null)||read(ecm?930:931)!=1
            ||p.CycleUs!=checked((long)Math.Round(read(CycleAttribute(p.EffectId))*1000))||p.RangeMeters!=read(RangeAttribute(p.EffectId))
            ||p.JamStrengths!=(ecm?new SensorStrengths(read(241),read(239),read(240),read(238)):null)||p.JamDurationUs!=(ecm?checked((long)Math.Round(read(2822)*1000)):(long?)null)||p.NeutralizationGJ!=(ecm?null:(double?)read(97))
            ||p.VolumeCubicMeters!=read(161)||p.BandwidthMegabitsPerSecond!=read(1272)||p.SignatureRadiusMeters!=read(552)||p.MaximumSpeedMetersPerSecond!=read(37)
            ||a.Id!=AbilityId(p.EffectId)||a.Mechanism!=(ecm?"effect":"energy")||a.CycleUs!=p.CycleUs||a.Range!=p.RangeMeters||a.CapacitorCost!=0||a.Damage!=0||a.Turret is not null||a.Repair is not null||a.Energy!=Energy(p,read)||a.AmmoPerActivation!=0||a.ReloadSettings is not null||a.SpoolSettings is not null
            ||Wire.Hash(a.Effects)!=Wire.Hash(Effects(p,read)??[]))throw new EngineException("ECM_ENERGY_DRONE_BINDING","Source action, explicit policy or timing/payment binding differs.");
        foreach(var d in ShipMetrics.DefenseAttributes){var l=p.DefenseLayers.Single(x=>x.Layer==d.Name);if(l.Hitpoints!=read(d.Hp)||l.Resonances["em"]!=read(d.Em)||l.Resonances["explosive"]!=read(d.Explosive)||l.Resonances["kinetic"]!=read(d.Kinetic)||l.Resonances["thermal"]!=read(d.Thermal))throw new EngineException("ECM_ENERGY_DRONE_BINDING","Physical source differs.");}
    }
}
