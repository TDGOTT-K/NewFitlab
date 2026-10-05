using System.Text.Json;

namespace NEngine.Core.Dogma;

public sealed record EveLocalSensorBoostInput(string ModuleId,int TypeId,string InactiveFitHash,string ActiveFitHash,
    CapacitorConsumer Activation,Dictionary<EffectChannel,double> Bonuses)
{
    public string RuleVersion=>"eve-local-sensor-boost-input-v1";
    public bool FullCombatSupported=>false;
}
public static class EveLocalSensorBoost
{
    public static IReadOnlyList<(EffectChannel Channel,int Source,int Target)> Mappings { get; }=Array.AsReadOnly(new[]{
        (EffectChannel.ScanResolution,566,564),(EffectChannel.LockRange,309,76),(EffectChannel.GravimetricStrength,1027,211),
        (EffectChannel.MagnetometricStrength,1029,210),(EffectChannel.RadarStrength,1030,208),(EffectChannel.LadarStrength,1028,209)});
    public static bool Recognized(int id)=>id==2670;
    static bool Number(JsonElement e,string key,int value)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==value;
    static bool Text(JsonElement e,string key,string value)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String&&v.GetString()==value;
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        if(!isDefault||module.CategoryId!=7||module.GroupId!=212||!module.RequiredSkills.ContainsKey(3428)||!Number(effect,"_key",2670)||!Text(effect,"name","sensorBoosterActivePercentage")
            ||!Number(effect,"effectCategoryID",1)||!Number(effect,"durationAttributeID",73)||!Number(effect,"dischargeAttributeID",6)
            ||new[]{"rangeChance","electronicChance","propulsionChance","disallowAutoRepeat","isOffensive","isAssistance"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||new[]{"rangeAttributeID","falloffAttributeID","resistanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _)))throw new EngineException("EVE_LOCAL_SENSOR_METADATA","Local sensor activation metadata differs from admitted rules.");
        foreach(var (id,unit) in Mappings.Select(m=>(m.Source,105)).Concat(new[]{(6,114),(73,101)}))
            if(!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=unit||!module.Attributes.TryGetValue(id,out var v)||!double.IsFinite(v.Value)||v.Value<0||id==73&&v.Value==0)throw new EngineException("EVE_LOCAL_SENSOR_ATTRIBUTE","Explicit sensor strength and activation inputs required.");
        var mods=effect.TryGetProperty("modifierInfo",out var info)&&info.ValueKind==JsonValueKind.Array?info.EnumerateArray().ToArray():[];
        if(mods.Length!=Mappings.Count)throw new EngineException("EVE_LOCAL_SENSOR_METADATA","Exactly six local sensor modifiers required.");
        for(var i=0;i<mods.Length;i++)if(!Text(mods[i],"domain","shipID")||!Text(mods[i],"func","ItemModifier")||!Number(mods[i],"operation",6)||!Number(mods[i],"modifyingAttributeID",Mappings[i].Source)||!Number(mods[i],"modifiedAttributeID",Mappings[i].Target))throw new EngineException("EVE_LOCAL_SENSOR_METADATA","Local sensor modifier mapping differs.");
    }
    static DogmaModifier At(DogmaItem module,int i){var m=Mappings[i];return new($"{module.Id}.2670.{i}.{module.ShipId}",module.Id,m.Source,module.ShipId,m.Target,6,true,2670);}
    public static IReadOnlyList<DogmaModifier> Modifiers(DogmaItem module)=>Mappings.Select((_,i)=>At(module,i)).ToArray();
    public static DogmaModifier Modifier(DogmaItem module,EffectChannel channel){for(var i=0;i<Mappings.Count;i++)if(Mappings[i].Channel==channel)return At(module,i);throw new EngineException("LOCAL_SENSOR_CHANNEL","Local sensor channel required.");}
    public static EveLocalSensorBoostInput Compile(EveFitItem item,EveFitAnalysis baseline,EveFitAnalysis active){
        foreach(var a in new[]{baseline,active})if(!a.StaticCoverageComplete||a.Errors.Count!=0||a.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")||a.Capacitor is null)throw new EngineException("EVE_LOCAL_SENSOR_FIT","Covered resource-valid fitting required.");
        if(!item.Online||item.Overheated||!active.Coverage.Any(c=>c.SourceId=="module."+item.Id&&c.EffectId==2670&&c.Status=="applied_static"))throw new EngineException("EVE_LOCAL_SENSOR_SELECTION","Online cold local sensor booster required.");
        EveWeaponBatteryAdapter.RequireFixedAttributes(baseline,active,"EVE_LOCAL_SENSOR_SCOPE",Mappings.Select(m=>"ship/"+m.Target).ToHashSet());
        var bonuses=Mappings.ToDictionary(m=>m.Channel,m=>{var t=active.Attributes["module."+item.Id+"/"+m.Source];if(t.UnitId!=105||!double.IsFinite(t.Value)||t.Value is <0 or >1000)throw new EngineException("EVE_LOCAL_SENSOR_VALUE","Bounded local sensor percentages required.");return t.Value;});
        var activation=active.Capacitor!.Consumers.Single(c=>c.InstanceId==item.Id);if(activation.EffectId!=2670||activation.CycleSeconds is <.001 or >3600||activation.CapacitorPerCycle is <0 or >1e9)throw new EngineException("EVE_LOCAL_SENSOR_ACTIVATION","Invalid local sensor activation.");
        return new(item.Id,item.TypeId,baseline.FitHash,active.FitHash,activation,bonuses);
    }
}
