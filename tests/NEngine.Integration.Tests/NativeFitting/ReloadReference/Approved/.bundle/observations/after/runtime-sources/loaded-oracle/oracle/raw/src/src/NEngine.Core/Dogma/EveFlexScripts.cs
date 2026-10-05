using NEngine.Core.Data;
namespace NEngine.Core.Dogma;

// Admission only. The resistance and script modifiers remain source-driven Dogma effects.
public static class EveFlexScripts
{
    public static bool Group(int group)=>group is 1699 or 1700;
    public static void ValidatePair(SdeStore store,DogmaItem module,DogmaItem charge){
        var armor=module.GroupId==1699;
        if(module.CategoryId!=7||!Group(module.GroupId)||charge.CategoryId!=8||charge.GroupId!=(armor?1701:1702)
            ||!EveWeaponBaseline.ChargeGroupAttributeIds.Any(id=>module.Attributes.TryGetValue(id,out var a)&&a.Value==charge.GroupId)
            ||!module.Attributes.TryGetValue(128,out var size)||!charge.Attributes.TryGetValue(128,out var chargeSize)||size.Value!=chargeSize.Value)
            throw new EngineException("EVE_FLEX_SCRIPT_PAIR","Flex hardener requires its matching armor or shield resistance script and declared size.");
        var effectId=armor?5231:5230;
        var effect=store.Read("dogmaEffects",effectId);
        if(!SdeCompiler.Array(store.Read("typeDogma",module.TypeId),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==effectId&&e.GetProperty("isDefault").GetBoolean())
            ||SdeCompiler.Integer(effect,"effectCategoryID")!=1
            ||effect.GetProperty("name").GetString()!=(armor?"modifyActiveArmorResonancePostPercent":"modifyActiveShieldResonancePostPercent")
            ||!SdeCompiler.Array(store.Read("typeDogma",charge.TypeId),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==6629))
            throw new EngineException("EVE_FLEX_SCRIPT_SOURCE","Expected source-declared flex resistance and script effects.");
    }
}
