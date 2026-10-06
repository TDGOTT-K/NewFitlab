using System.Text.Json;
namespace NEngine.Core.Dogma;

/// <summary>Local activation parameters for targeting utilities and fitted tractor beams.</summary>
public static class EveTargetingUtility
{
    public static bool Recognized(int effect)=>effect is 54 or 55 or 2255;
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect){
        var id=effect.GetProperty("_key").GetInt32();
        var group=id switch{54=>82,55=>96,2255=>650,_=>throw new EngineException("TARGETING_UTILITY_EFFECT","Unreviewed utility effect.")};
        var name=id switch{54=>"targetPassively",55=>"targetHostiles",_=>"tractorBeamCan"};
        bool Number(string k,int expected)=>effect.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
        if(module.CategoryId!=7||module.GroupId!=group||effect.GetProperty("name").GetString()!=name
            ||(id==2255?!module.RequiredSkills.ContainsKey(3402)&&!module.RequiredSkills.ContainsKey(11446):!module.RequiredSkills.ContainsKey(3429))
            ||!Number("effectCategoryID",id==55?1:2)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)
            ||(id==2255?!Number("rangeAttributeID",54):effect.TryGetProperty("rangeAttributeID",out _))
            ||new[]{"rangeChance","electronicChance","propulsionChance","isAssistance","isOffensive","isWarpSafe","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||new[]{"modifierInfo","falloffAttributeID","resistanceAttributeID","distribution","fittingUsageChanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _)))
            throw new EngineException("TARGETING_UTILITY_METADATA","Reviewed fitted module group, skill and complete source activation signature required.");
        var attrs=new List<(int,int?)>{(6,114),(73,101)};
        if(id==55){attrs.Add((143,1));attrs.Add((235,139));}
        if(id==2255){attrs.Add((54,1));attrs.Add((1045,10));}
        foreach(var (attribute,unit) in attrs){
            if(!module.Attributes.TryGetValue(attribute,out var value)||value.Origin=="declared_dogma_default"||!double.IsFinite(value.Value)||value.Value<0||(attribute==73&&value.Value==0)
                ||(attribute==235&&(value.Value!=Math.Truncate(value.Value)||value.Value>100000))
                ||!graph.Definitions.TryGetValue(attribute,out var definition)||definition.UnitId!=unit)
                throw new EngineException("TARGETING_UTILITY_ATTRIBUTE","Explicit finite source parameter with correct unit required: "+module.Id+"/"+attribute);
        }
    }
}
