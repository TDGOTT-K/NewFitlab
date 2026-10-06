using System.Text.Json;
namespace NEngine.Core.Dogma;

/// <summary>Area burst jammer source parameters; cycle is not a target jam duration.</summary>
public static class EveBurstJammer
{
    public const int EffectId=6714;
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect){
        bool Number(string k,int expected)=>effect.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
        if(module.CategoryId!=7||module.GroupId!=80||!module.RequiredSkills.ContainsKey(3427)||!Number("_key",EffectId)
            ||effect.GetProperty("name").GetString()!="ECMBurstJammer"||!Number("effectCategoryID",1)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)
            ||!Number("rangeAttributeID",142)||!Number("resistanceAttributeID",2253)||effect.GetProperty("isOffensive").ValueKind!=JsonValueKind.True
            ||new[]{"rangeChance","electronicChance","propulsionChance","isAssistance","isWarpSafe","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||new[]{"modifierInfo","falloffAttributeID","distribution","fittingUsageChanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _)))
            throw new EngineException("STATIC_BURST_JAMMER_METADATA","Reviewed burst jammer group, skill and source activation signature required.");
        foreach(var (id,unit) in new (int,int?)[]{(6,114),(73,101),(142,1),(238,null),(239,null),(240,null),(241,null)}){
            if(!module.Attributes.TryGetValue(id,out var value)||value.Origin=="declared_dogma_default"||!double.IsFinite(value.Value)||value.Value<0||(id==73&&value.Value==0)
                ||!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit)
                throw new EngineException("STATIC_BURST_JAMMER_ATTRIBUTE","Explicit dimensioned source parameter required: "+module.Id+"/"+id);
        }
    }
}
