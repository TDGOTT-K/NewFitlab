using System.Text.Json;
namespace NEngine.Core.Dogma;

/// <summary>Source-bound self resistance to breacher pods, independent of four-channel EHP.</summary>
public static class EveBreachControl
{
    public const int EffectId=12916;
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        bool Number(string key,int expected)=>effect.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)&&n==expected;
        if(!isDefault||module.CategoryId!=7||module.GroupId!=60||!module.RequiredSkills.ContainsKey(3394)
            ||!Number("_key",EffectId)||!effect.TryGetProperty("name",out var name)||name.GetString()!="moduleBonusBreacherPodDamageControl"
            ||!Number("effectCategoryID",1)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)
            ||new[]{"rangeChance","electronicChance","propulsionChance","isOffensive","isAssistance","isWarpSafe","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||new[]{"modifierInfo","rangeAttributeID","falloffAttributeID","resistanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _)))
            throw new EngineException("BREACH_CONTROL_METADATA","Reviewed default breach control self effect and complete activation signature required.");
        foreach(var (id,unit) in new[]{(6,114),(73,101),(6257,105)}){
            if(!module.Attributes.TryGetValue(id,out var v)||v.Origin=="declared_dogma_default"||!double.IsFinite(v.Value)
                ||(id==6257?v.Value is < -100 or >0:id==73?v.Value<=0:v.Value<0)
                ||!graph.Definitions.TryGetValue(id,out var d)||d.UnitId!=unit)
                throw new EngineException("BREACH_CONTROL_ATTRIBUTE","Explicit finite source parameter with correct unit required: "+module.Id+"/"+id);
        }
        if(!graph.Definitions.TryGetValue(6255,out var target)||target.UnitId!=108||target.DefaultValue!=1||!target.Stackable)
            throw new EngineException("BREACH_CONTROL_RECEIVER","Sourced neutral breacher damage multiplier and stacking metadata required.");
    }
    public static DogmaModifier Modifier(string source)=>new(source+".breachControl",source,6257,"ship",6255,6,false,EffectId);
}
