using System.Text.Json;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeRepairDroneInput(int TypeId,int EffectId,JsonElement Effect,string Layer,double Amount,double CostGJ,long CycleUs,double RangeMeters,
    double VolumeCubicMeters,double BandwidthMegabitsPerSecond,double SignatureRadiusMeters,double MaximumSpeedMetersPerSecond,IReadOnlyList<LayerDefense> DefenseLayers)
{
    public string Policy {get;init;}=NativeRepairDrone.Policy;
}
/// <summary>Native repair actions share the ordinary drone body and remote repair scheduler.</summary>
public static class NativeRepairDrone
{
    public const string Policy="native-repair-drone-shared-remote-timing-no-owner-experiment-v1";
    public static bool Recognized(int effect)=>effect is 6687 or 6688 or 6689;
    public static int AmountAttribute(string layer)=>layer switch{"armor"=>84,"shield"=>68,"hull"=>83,_=>throw new EngineException("REPAIR_DRONE_SOURCE","Unknown repair layer.")};
    public static void Source(JsonElement effect,int id){
        if(!Recognized(id)||SdeCompiler.Integer(effect,"_key")!=id||effect.GetProperty("name").GetString()!=(id==6687?"npcEntityRemoteArmorRepairer":id==6688?"npcEntityRemoteShieldBooster":"npcEntityRemoteHullRepairer")
            ||SdeCompiler.Integer(effect,"effectCategoryID")!=2||SdeCompiler.Integer(effect,"durationAttributeID")!=73||SdeCompiler.Integer(effect,"dischargeAttributeID")!=6
            ||SdeCompiler.Integer(effect,"rangeAttributeID")!=54||SdeCompiler.Integer(effect,"resistanceAttributeID")!=2116||effect.TryGetProperty("modifierInfo",out _)
            ||!effect.GetProperty("isAssistance").GetBoolean()||new[]{"isOffensive","isWarpSafe","disallowAutoRepeat","rangeChance","electronicChance","propulsionChance"}.Any(k=>effect.GetProperty(k).GetBoolean()))
            throw new EngineException("REPAIR_DRONE_SOURCE","Pinned repair drone effect metadata differs.");
    }
    public static NativeRepairDroneInput Compile(SdeStore store,DogmaEvaluator evaluator,DogmaItem node,EveDroneRole role){
        if(store.Manifest.Source.BuildNumber!=3503375||node.CategoryId!=18||node.GroupId!=640||!Recognized(role.EffectId)||!store.Read("types",node.TypeId).GetProperty("published").GetBoolean())throw new EngineException("REPAIR_DRONE_SOURCE","Published pinned repair drone family required.");
        var effect=store.Read("dogmaEffects",role.EffectId);Source(effect,role.EffectId);var layer=role.EffectId==6687?"armor":role.EffectId==6688?"shield":"hull";
        double R(int a,int unit){var t=evaluator.Evaluate(node.Id,a);if(t.UnitId!=unit||t.Origin=="declared_dogma_default"||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("REPAIR_DRONE_SOURCE","Explicit finite correctly dimensioned source required: "+t.Key);return t.Value;}
        var amount=R(AmountAttribute(layer),113);var cost=R(6,114);var ms=R(73,101);var range=R(54,1);
        if(amount<=0||ms is <1 or >3600000||range<=0)throw new EngineException("REPAIR_DRONE_SOURCE","Positive bounded repair amount, cycle and range required.");
        var layers=ShipMetrics.DefenseAttributes.Select(d=>ShipMetrics.Layer(d.Name,R(d.Hp,113),new Dictionary<string,double>{{"em",R(d.Em,108)},{"explosive",R(d.Explosive,108)},{"kinetic",R(d.Kinetic,108)},{"thermal",R(d.Thermal,108)}},DamageProfile.Omni)).ToArray();
        return new(node.TypeId,role.EffectId,effect,layer,amount,cost,checked((long)Math.Round(ms*1000)),range,R(161,9),R(1272,128),R(552,1),R(37,11),layers);
    }
    public static RepairPayload Payload(NativeRepairDroneInput p)=>new(p.Layer,"remote",p.Layer=="shield"?"start":"end",p.Amount,"completion",0);
    public static void Validate(NativeDroneBinding binding,ShipState ship,Func<int,double> read){
        var p=binding.Body.RepairDrone??throw new EngineException("REPAIR_DRONE_BINDING","Repair source required.");var node=binding.Snapshot.Graph.Items.Single(i=>i.Id==binding.Body.GraphItemId);var a=ship.Abilities.Single();
        Source(p.Effect,p.EffectId);
        if(!NativeEwarDrone.RepairEnabled(binding.Experiment.UtilityPolicy)||p.Policy!=Policy||binding.Body.Combat is not null||node.CategoryId!=18||node.GroupId!=640||p.TypeId!=node.TypeId
            ||p.Layer!=(p.EffectId==6687?"armor":p.EffectId==6688?"shield":"hull")||p.Amount!=read(AmountAttribute(p.Layer))||p.CostGJ!=read(6)||p.CycleUs!=checked((long)Math.Round(read(73)*1000))||p.RangeMeters!=read(54)
            ||p.VolumeCubicMeters!=read(161)||p.BandwidthMegabitsPerSecond!=read(1272)||p.SignatureRadiusMeters!=read(552)||p.MaximumSpeedMetersPerSecond!=read(37)
            ||a.Id!="repair"||a.Mechanism!="repair"||a.Repair!=Payload(p)||a.CycleUs!=p.CycleUs||a.Range!=p.RangeMeters||a.CapacitorCost!=p.CostGJ||a.Damage!=0||a.Turret is not null||a.Energy is not null||a.Effects.Count!=0||a.AmmoPerActivation!=0||a.ReloadSettings is not null||a.SpoolSettings is not null)
            throw new EngineException("REPAIR_DRONE_BINDING","Native repair body, action, source graph or explicit lifecycle policy differs.");
        foreach(var d in ShipMetrics.DefenseAttributes){var l=p.DefenseLayers.Single(x=>x.Layer==d.Name);if(l.Hitpoints!=read(d.Hp)||l.Resonances["em"]!=read(d.Em)||l.Resonances["explosive"]!=read(d.Explosive)||l.Resonances["kinetic"]!=read(d.Kinetic)||l.Resonances["thermal"]!=read(d.Thermal))throw new EngineException("REPAIR_DRONE_BINDING","Repair drone physical layers differ.");}
    }
}
