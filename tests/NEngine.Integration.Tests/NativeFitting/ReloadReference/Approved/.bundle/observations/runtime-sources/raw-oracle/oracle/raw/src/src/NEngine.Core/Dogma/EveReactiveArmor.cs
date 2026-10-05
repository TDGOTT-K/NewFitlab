using System.Text.Json;
namespace NEngine.Core.Dogma;

/// <summary>Explicit initial snapshot only; no approximation of adaptive redistribution.</summary>
public static class EveReactiveArmor
{
    public const int EffectId=4928;
    public const string Scope="paper_ehp_with_explicit_initial_reactive_armor_without_adaptation_repairs_regeneration_or_bleedthrough";
    public static void Validate(DogmaGraph graph,DogmaItem module,JsonElement effect,bool isDefault){
        bool Number(string k,int n)=>effect.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var x)&&x==n;
        if(!isDefault||module.CategoryId!=7||module.GroupId!=1150||!module.RequiredSkills.ContainsKey(3394)
            ||!Number("_key",EffectId)||effect.GetProperty("name").GetString()!="adaptiveArmorHardener"
            ||effect.GetProperty("guid").GetString()!="effects.ArmorHardening"||!Number("effectCategoryID",1)||!Number("durationAttributeID",73)||!Number("dischargeAttributeID",6)
            ||new[]{"rangeChance","electronicChance","propulsionChance","isAssistance","isOffensive","disallowAutoRepeat"}.Any(k=>!effect.TryGetProperty(k,out var v)||v.ValueKind!=JsonValueKind.False)
            ||!effect.TryGetProperty("isWarpSafe",out var warp)||warp.ValueKind!=JsonValueKind.True
            ||new[]{"modifierInfo","rangeAttributeID","falloffAttributeID","resistanceAttributeID"}.Any(k=>effect.TryGetProperty(k,out _)))
            throw new EngineException("REACTIVE_ARMOR_METADATA","Reviewed reactive armor self activation signature required.");
        foreach(var (id,unit) in new (int,int?)[]{(6,114),(73,101),(267,108),(268,108),(269,108),(270,108),(1849,null)}){
            if(!module.Attributes.TryGetValue(id,out var value)||value.Origin=="declared_dogma_default"||!double.IsFinite(value.Value)
                ||value.Value<0||id==73&&value.Value==0||id is >=267 and <=270&&value.Value>1
                ||!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit||id is >=267 and <=270&&definition.Stackable)
                throw new EngineException("REACTIVE_ARMOR_ATTRIBUTE","Explicit finite source with correct unit required: "+module.Id+"/"+id);
        }
    }
    // This existing penalty group is shared by damage-control effect2302; it is
    // separate from ordinary energized membranes and active armor hardeners.
    public static IEnumerable<DogmaModifier> Modifiers(string source)=>new[]{267,268,269,270}.Select(id=>
        new DogmaModifier(source+".reactiveInitial."+id,source,id,"ship",id,4,true,EffectId,"damage_control"));
}
