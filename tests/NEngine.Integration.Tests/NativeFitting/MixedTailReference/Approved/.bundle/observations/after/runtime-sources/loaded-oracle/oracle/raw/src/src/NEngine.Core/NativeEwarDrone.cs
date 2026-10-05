using System.Text.Json;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeEwarDroneInput(int TypeId,int EffectId,JsonElement Effect,Dictionary<EffectChannel,double> Strengths,
    long CycleUs,double RangeMeters,int ReceiverAttributeId,double? SourceCostGJ,
    double VolumeCubicMeters,double BandwidthMegabitsPerSecond,double SignatureRadiusMeters,double MaximumSpeedMetersPerSecond,IReadOnlyList<LayerDefense> DefenseLayers)
{
    public string Policy {get;init;}=NativeEwarDrone.Policy;
    public string SourceCostState=>"unknown";
    public string SourceCostReason=>"REFERENCED_DISCHARGE_ATTRIBUTE_NOT_EXPLICIT";
    public double ExperimentalCostGJ=>0;
}

/// <summary>Explicit experiment over native EWAR parameters, using the common maintained effect lifecycle.</summary>
public static class NativeEwarDrone
{
    public const string Policy="native-utility-repair-and-ewar-zero-cost-hard-range-maintained-experiment-v1";
    public static bool Recognized(int effect)=>effect is 6690 or 6692 or 6693 or 6694;
    public static bool RepairEnabled(string? policy)=>policy is Policy or NativeRepairDrone.Policy or NativeEcmEnergyDrone.Policy;
    public static bool Enabled(string? policy)=>policy is Policy or NativeEcmEnergyDrone.Policy;
    public static int Receiver(int effect)=>effect switch{6690=>2115,6692=>2114,6693=>2112,6694=>2113,_=>throw new EngineException("EWAR_DRONE_SOURCE","Unsupported role.")};
    public static (EffectChannel Channel,int Attribute)[] Channels(int effect)=>effect switch{
        6690=>[(EffectChannel.MaxSpeed,20)],6692=>[(EffectChannel.SignatureRadius,554)],
        6693=>[(EffectChannel.LockRange,309),(EffectChannel.ScanResolution,566)],
        6694=>[(EffectChannel.TurretTracking,767),(EffectChannel.TurretOptimal,351),(EffectChannel.TurretFalloff,349)],
        _=>throw new EngineException("EWAR_DRONE_SOURCE","Unsupported role.")};
    public static void Source(JsonElement e,int id){
        var role=EveUtilityDrones.Definition(id==6690?641:639,id);
        if(role is null||!Recognized(id)||SdeCompiler.Integer(e,"_key")!=id||e.GetProperty("name").GetString()!=role.EffectName
            ||SdeCompiler.Integer(e,"effectCategoryID")!=2||SdeCompiler.Integer(e,"durationAttributeID")!=73||SdeCompiler.Integer(e,"rangeAttributeID")!=54
            ||SdeCompiler.Integer(e,"dischargeAttributeID")!=6||SdeCompiler.Integer(e,"distribution")!=1||e.TryGetProperty("modifierInfo",out _)
            ||!e.GetProperty("isOffensive").GetBoolean()||new[]{"isAssistance","isWarpSafe","disallowAutoRepeat","rangeChance","electronicChance","propulsionChance"}.Any(k=>e.GetProperty(k).GetBoolean())
            ||(id==6694?SdeCompiler.Integer(e,"resistanceAttributeID")!=2113:e.TryGetProperty("resistanceAttributeID",out _)))
            throw new EngineException("EWAR_DRONE_SOURCE","Pinned native EWAR metadata differs.");
    }
    public static NativeEwarDroneInput Compile(SdeStore store,DogmaEvaluator evaluator,DogmaItem node,EveDroneRole role){
        if(store.Manifest.Source.BuildNumber!=3503375||node.CategoryId!=18||node.GroupId!=(role.EffectId==6690?641:639)||!Recognized(role.EffectId)||!store.Read("types",node.TypeId).GetProperty("published").GetBoolean())
            throw new EngineException("EWAR_DRONE_SOURCE","Published pinned EWAR drone required.");
        var effect=store.Read("dogmaEffects",role.EffectId);Source(effect,role.EffectId);
        double R(int a,int unit){var t=evaluator.Evaluate(node.Id,a);if(t.UnitId!=unit||t.Origin=="declared_dogma_default"||!double.IsFinite(t.Value))throw new EngineException("EWAR_DRONE_SOURCE","Explicit dimensioned source required: "+t.Key);return t.Value;}
        if(node.Attributes.ContainsKey(6))throw new EngineException("EWAR_DRONE_COST_POLICY","This experiment only admits absent source costs; never override a known cost.");
        var strengths=Channels(role.EffectId).ToDictionary(x=>x.Channel,x=>R(x.Attribute,x.Attribute is 20 or 554?124:105));
        if(strengths.Any(p=>p.Key==EffectChannel.SignatureRadius?p.Value is <=0 or >1000:p.Value is >=0 or <=-100))throw new EngineException("EWAR_DRONE_SOURCE","Unexpected strength sign or magnitude.");
        var ms=R(73,101);var range=R(54,1);var receiver=(int)R(2138,119);
        if(ms is <1 or >3600000||range<=0||R(2138,119)!=Receiver(role.EffectId))throw new EngineException("EWAR_DRONE_SOURCE","Invalid timing, range or receiver selector.");
        var layers=ShipMetrics.DefenseAttributes.Select(d=>ShipMetrics.Layer(d.Name,R(d.Hp,113),new Dictionary<string,double>{{"em",R(d.Em,108)},{"explosive",R(d.Explosive,108)},{"kinetic",R(d.Kinetic,108)},{"thermal",R(d.Thermal,108)}},DamageProfile.Omni)).ToArray();
        return new(node.TypeId,role.EffectId,effect,strengths,checked((long)Math.Round(ms*1000)),range,receiver,null,R(161,9),R(1272,128),R(552,1),R(37,11),layers);
    }
    public static List<EffectPayload> Payloads(NativeEwarDroneInput p,Func<int,double> read)=>Channels(p.EffectId).Select(x=>new EffectPayload(x.Channel.ToString(),x.Channel,checked((long)Math.Round(read(73)*1000)),1,read(x.Attribute),x.Channel==EffectChannel.MaxSpeed?"webifier":x.Channel==EffectChannel.SignatureRadius?"signature":"default",true){SensorDampening=p.EffectId==6693}).ToList();
    public static void Validate(NativeDroneBinding b,ShipState ship,Func<int,double> read){
        var p=b.Body.EwarDrone!;Source(p.Effect,p.EffectId);var node=b.Snapshot.Graph.Items.Single(i=>i.Id==b.Body.GraphItemId);var a=ship.Abilities.Single();
        if(!Enabled(b.Experiment.UtilityPolicy)||p.Policy!=Policy||node.CategoryId!=18||node.GroupId!=(p.EffectId==6690?641:639)||node.TypeId!=p.TypeId||node.Attributes.ContainsKey(6)||p.SourceCostGJ is not null
            ||p.ReceiverAttributeId!=Receiver(p.EffectId)||read(2138)!=p.ReceiverAttributeId||p.CycleUs!=checked((long)Math.Round(read(73)*1000))||p.RangeMeters!=read(54)
            ||p.Strengths.Count!=Channels(p.EffectId).Length||Channels(p.EffectId).Any(x=>!p.Strengths.TryGetValue(x.Channel,out var n)||n!=read(x.Attribute))
            ||p.VolumeCubicMeters!=read(161)||p.BandwidthMegabitsPerSecond!=read(1272)||p.SignatureRadiusMeters!=read(552)||p.MaximumSpeedMetersPerSecond!=read(37)
            ||a.Id!="ewar"||a.Mechanism!="effect"||a.CycleUs!=p.CycleUs||a.Range!=p.RangeMeters||a.CapacitorCost!=p.ExperimentalCostGJ||a.Damage!=0||a.Turret is not null||a.Repair is not null||a.Energy is not null||a.AmmoPerActivation!=0||a.ReloadSettings is not null||a.SpoolSettings is not null
            ||Wire.Hash(a.Effects)!=Wire.Hash(Payloads(p,read)))throw new EngineException("EWAR_DRONE_BINDING","EWAR source, action, receiver or explicit experimental payment differs.");
        foreach(var d in ShipMetrics.DefenseAttributes){var l=p.DefenseLayers.Single(x=>x.Layer==d.Name);if(l.Hitpoints!=read(d.Hp)||l.Resonances["em"]!=read(d.Em)||l.Resonances["explosive"]!=read(d.Explosive)||l.Resonances["kinetic"]!=read(d.Kinetic)||l.Resonances["thermal"]!=read(d.Thermal))throw new EngineException("EWAR_DRONE_BINDING","Physical drone source differs.");}
    }
}
