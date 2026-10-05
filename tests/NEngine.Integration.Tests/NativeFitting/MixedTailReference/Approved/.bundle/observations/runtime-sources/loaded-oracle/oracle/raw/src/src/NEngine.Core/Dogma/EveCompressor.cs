using System.Text.Json;
namespace NEngine.Core.Dogma;

/// <summary>Compressor static parameters; item conversion and discharge policy are not inferred.</summary>
public static class EveCompressor
{
    public const int EffectId=8364;
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect){
        bool Number(string k,int expected)=>effect.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
        if(module.CategoryId!=7||module.GroupId!=4174||!module.RequiredSkills.ContainsKey(62450)&&!module.RequiredSkills.ContainsKey(62451)
            ||!Number("_key",EffectId)||effect.GetProperty("name").GetString()!="industrialItemCompression"||!Number("effectCategoryID",1)||!Number("durationAttributeID",73)
            ||new[]{"rangeChance","electronicChance","propulsionChance","isAssistance","isOffensive","isWarpSafe","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||new[]{"dischargeAttributeID","rangeAttributeID","falloffAttributeID","resistanceAttributeID","modifierInfo"}.Any(k=>effect.TryGetProperty(k,out _)))
            throw new EngineException("COMPRESSOR_METADATA","Reviewed compressor signature required; source does not declare discharge binding.");
        foreach(var (attribute,unit) in new (int,int?)[]{(6,114),(73,101),(54,1),(3255,null),(3265,null)}){
            if(!module.Attributes.TryGetValue(attribute,out var value)||value.Origin=="declared_dogma_default"||!double.IsFinite(value.Value)||value.Value<0
                ||attribute is 73 or 3255&&value.Value==0||attribute==3255&&(value.Value!=Math.Truncate(value.Value)||value.Value>int.MaxValue)||attribute==3265&&value.Value!=1
                ||!graph.Definitions.TryGetValue(attribute,out var definition)||definition.UnitId!=unit)
                throw new EngineException("COMPRESSOR_ATTRIBUTE","Explicit finite source with correct unit and active-core requirement required: "+module.Id+"/"+attribute);
        }
    }
}
