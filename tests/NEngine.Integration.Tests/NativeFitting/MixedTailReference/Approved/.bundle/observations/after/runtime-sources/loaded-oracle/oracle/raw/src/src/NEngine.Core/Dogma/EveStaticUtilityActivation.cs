using System.Text.Json;

namespace NEngine.Core.Dogma;

// A target operation can have fully sourced local parameters without applying anything
// to a target in a fitting query. Runtime admission/payment remains a separate decision.
public static class EveStaticUtilityActivation
{
    public const string RuleVersion="static-utility-activation-v7";
    public static bool Recognized(int effect)=>effect==EveCompressor.EffectId||EveTargetingUtility.Recognized(effect)||EveBurstProjector.Recognized(effect)||effect is 67 or 2726 or 1738 or 2757 or 46 or 47 or EveRemoteTracking.EffectId or EveBurstJammer.EffectId;
    public static void Validate(DogmaGraph graph,DogmaItem node,JsonElement effect,bool isDefault){
        try{
            var id=effect.GetProperty("_key").GetInt32();
            if(node.CategoryId!=7||!isDefault||effect.TryGetProperty("modifierInfo",out _))
                throw new EngineException("STATIC_UTILITY_EFFECT","A default module operation without static modifier metadata is required.");
            switch(id){
                case EveCompressor.EffectId:
                    EveCompressor.Validate(graph,node,effect);break;
                case 54:case 55:case 2255:
                    EveTargetingUtility.Validate(graph,node,effect);break;
                case 6476:case 6477:case 6478:case 6479:case 6481:case 6482:case 6513:
                    EveBurstProjector.Validate(graph,node,effect);break;
                case EveBurstJammer.EffectId:
                    EveBurstJammer.Validate(graph,node,effect);break;
                case EveRemoteTracking.EffectId:
                    EveRemoteTracking.Validate(graph,node,effect);break;
                case 46:case 47:
                    ValidateScanner(graph,node,effect,id);break;
                case 67:case 2726:
                    MiningModules.ValidateEffect(effect);
                    if((MiningModules.Role(node)=="gas")!=(id==2726))throw new EngineException("STATIC_UTILITY_ROLE","Mining effect and required skill role differ.");
                    break;
                case 1738:
                    if(node.GroupId!=538)throw new EngineException("STATIC_UTILITY_ROLE","Analyzer group required.");
                    Hacking.ValidateEffect(effect);break;
                case 2757:
                    if(node.GroupId!=1122||!node.RequiredSkills.ContainsKey(25863))throw new EngineException("STATIC_UTILITY_ROLE","Salvager group and skill required.");
                    SalvageModules.ValidateEffect(effect);break;
                default:throw new EngineException("STATIC_UTILITY_EFFECT","Unreviewed operation.");
            }
        }catch(Exception e)when(e is KeyNotFoundException or InvalidOperationException or FormatException){
            throw new EngineException("STATIC_UTILITY_METADATA","Incomplete or malformed utility effect metadata.");
        }
    }
    static void ValidateScanner(DogmaGraph graph,DogmaItem node,JsonElement effect,int id){
        bool Number(string key,int value)=>effect.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==value;
        if(node.GroupId!=(id==46?48:47)||!node.RequiredSkills.ContainsKey(3426)
            ||effect.GetProperty("name").GetString()!=(id==46?"shipScan":"cargoScan")
            ||!Number("effectCategoryID",2)||!Number("dischargeAttributeID",6)||!Number("durationAttributeID",73)||!Number("rangeAttributeID",id==46?125:126)
            ||(id==46?!Number("falloffAttributeID",510):effect.TryGetProperty("falloffAttributeID",out _))
            ||new[]{"rangeChance","electronicChance","propulsionChance","isAssistance","isOffensive","isWarpSafe","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||new[]{"resistanceAttributeID","fittingUsageChanceAttributeID","distribution"}.Any(k=>effect.TryGetProperty(k,out _)))
            throw new EngineException("STATIC_SCANNER_METADATA","Scanner group, skill or complete activation signature differs from verified source.");
        var attributes=new List<(int Id,int Unit)>{(6,114),(73,101),(id==46?125:126,1)};
        if(id==46)attributes.Add((510,1));
        foreach(var (attribute,unit) in attributes){
            if(!node.Attributes.TryGetValue(attribute,out var value)||value.Origin=="declared_dogma_default"||!double.IsFinite(value.Value)||value.Value<0||(attribute==73&&value.Value==0)
                ||!graph.Definitions.TryGetValue(attribute,out var definition)||definition.UnitId!=unit)
                throw new EngineException("STATIC_SCANNER_ATTRIBUTE","Explicit finite scanner parameter with correct unit required: "+node.Id+"/"+attribute);
        }
    }

}
