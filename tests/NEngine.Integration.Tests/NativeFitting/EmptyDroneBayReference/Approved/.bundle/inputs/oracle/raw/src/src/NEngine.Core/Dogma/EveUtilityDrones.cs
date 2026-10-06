using NEngine.Core.Data;
using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveDroneEntityProjection(string InstanceId,int TypeId,bool Deployed,string Role,double VolumeCubicMeters,
    double BandwidthMegabitsPerSecond,bool DamageProjectionSupported,bool NativeBattleFamilySupported,string? NativeBattleUnavailableReason)
{
    public string Scope=>"static_roster_resources_and_role_family_not_runtime_admission";
}
public sealed record EveUtilityDroneProjection(string InstanceId,int TypeId,string Role,int EffectId,double CycleSeconds,double RangeMeters,
    IReadOnlyDictionary<int,DogmaTrace> Attributes,SdeRecordSource EffectSource)
{
    public string RuleVersion=>EveUtilityDrones.RuleVersion;
    public string Scope=>"fitted_utility_source_attributes_not_target_application_or_delivery";
    public string DamageState=>"not_applicable";
    public string TargetApplicationState=>"unsupported";
    public string TargetApplicationUnavailableReason=>"UTILITY_DRONE_TARGET_AND_LIFECYCLE_ADAPTER_REQUIRED";
}
public sealed record EveDroneRole(string Role,int EffectId,string EffectName,int DurationAttribute,int RangeAttribute);

/// <summary>Inventory/resource and fitted utility parameters share the authoritative Dogma graph.</summary>
public static class EveUtilityDrones
{
    public const string RuleVersion="fitted-utility-drone-source-v1";
    public static EveDroneRole? Definition(int group,int effect)=>(group,effect) switch{
        (101,17)=>new("mining",17,"mining",73,54),
        (544,6691)=>new("energy_neutralizer",6691,"entityEnergyNeutralizerFalloff",942,98),
        (639,6695)=>new("ecm",6695,"entityECMFalloff",929,936),
        (639,6693)=>new("sensor_dampener",6693,"remoteSensorDampEntity",73,54),
        (639,6694)=>new("weapon_disruptor",6694,"npcEntityWeaponDisruptor",73,54),
        (639,6692)=>new("target_painter",6692,"remoteTargetPaintEntity",73,54),
        (640,6687)=>new("armor_repair",6687,"npcEntityRemoteArmorRepairer",73,54),
        (640,6688)=>new("shield_repair",6688,"npcEntityRemoteShieldBooster",73,54),
        (640,6689)=>new("hull_repair",6689,"npcEntityRemoteHullRepairer",73,54),
        (641,6690)=>new("stasis_webifier",6690,"remoteWebifierEntity",73,54),
        (1159,5163)=>new("salvage",5163,"salvageDroneEffect",73,54),
        _=>null
    };
    public static EveDroneRole? Validate(SdeStore store,DogmaItem node)=>Validate(store,node.TypeId,node.GroupId,node.CategoryId);
    public static EveDroneRole? Validate(SdeStore store,int typeId,int group,int category){
        var defaults=SdeCompiler.Array(store.Read("typeDogma",typeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(category!=18||defaults.Length!=1)throw new EngineException("EVE_DRONE_UNSUPPORTED","A drone with one recognized default role is required.");
        var effectId=SdeCompiler.Integer(defaults[0],"effectID");
        if(group==100&&effectId==10)return null;
        var role=Definition(group,effectId)??throw new EngineException("EVE_DRONE_UNSUPPORTED","Drone role is not bound to a supported static source adapter.");
        var effect=store.Read("dogmaEffects",effectId);
        if(effect.GetProperty("name").GetString()!=role.EffectName||SdeCompiler.Integer(effect,"effectCategoryID")!=2
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=role.DurationAttribute||SdeCompiler.Integer(effect,"rangeAttributeID")!=role.RangeAttribute
            ||SdeCompiler.Array(effect,"modifierInfo").Any())throw new EngineException("EVE_DRONE_METADATA","Utility drone default effect differs from the admitted source role.");
        return role;
    }
    public static EveDroneEntityProjection Entity(DogmaEvaluator evaluator,DogmaItem node,EveFitDrone input,EveDroneRole? role){
        double Read(int attr,int unit){var t=evaluator.Evaluate(node.Id,attr);if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<=0)throw new EngineException("EVE_DRONE_VALUE",t.Key);return t.Value;}
        return new(input.Id,input.TypeId,input.Deployed,role?.Role??"combat",Read(161,9),Read(1272,128),role is null,role is null,
            role is null?null:"UTILITY_DRONE_NATIVE_BATTLE_UNSUPPORTED");
    }
    public static EveUtilityDroneProjection Project(SdeStore store,DogmaEvaluator evaluator,DogmaItem node,EveFitDrone input,EveDroneRole role){
        // These are actual fitted reads, including skill/module/mutation modifiers.
        // Preserve units and signed utility strengths instead of inventing HP DPS.
        var attributes=node.Attributes.Keys.Order().ToDictionary(k=>k,k=>evaluator.Evaluate(node.Id,k));
        double Read(int attr,int unit){
            if(!attributes.TryGetValue(attr,out var t)||t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("EVE_UTILITY_DRONE_ATTRIBUTE",node.Id+"/"+attr);
            return t.Value;
        }
        var cycle=Read(role.DurationAttribute,101)/1000;var range=Read(role.RangeAttribute,1);
        if(cycle<=0)throw new EngineException("EVE_UTILITY_DRONE_ATTRIBUTE","Positive utility cycle required.");
        return new(input.Id,input.TypeId,role.Role,role.EffectId,cycle,range,attributes,store.Source("dogmaEffects",role.EffectId));
    }
}
