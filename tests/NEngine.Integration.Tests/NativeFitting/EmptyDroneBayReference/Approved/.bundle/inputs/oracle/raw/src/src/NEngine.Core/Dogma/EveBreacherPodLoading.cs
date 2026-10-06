using NEngine.Core.Data;
namespace NEngine.Core.Dogma;

// Static installation and source parameters only; no conventional missile damage projection.
public static class EveBreacherPodLoading
{
    public const string OutputUnavailable="BREACHER_POD_OUTPUT_UNAVAILABLE";
    public static void ValidatePair(SdeStore store,DogmaItem module,DogmaItem charge){
        if(module.CategoryId!=7||module.GroupId!=4807||charge.CategoryId!=8||charge.GroupId!=4808
            ||!EveWeaponBaseline.ChargeGroupAttributeIds.Any(id=>module.Attributes.TryGetValue(id,out var a)&&a.Value==charge.GroupId)
            ||!module.Attributes.TryGetValue(128,out var size)||!charge.Attributes.TryGetValue(128,out var chargeSize)||size.Value!=chargeSize.Value)
            throw new EngineException("EVE_BREACHER_POD_PAIR","Breacher launcher requires a SCARAB pod of the declared group and size.");
        foreach(var (type,id,name,category) in new[]{(module.TypeId,101,"useMissiles",1),(charge.TypeId,12174,"dotMissileLaunching",2)}){
            var effect=store.Read("dogmaEffects",id);
            if(!SdeCompiler.Array(store.Read("typeDogma",type),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==id&&e.GetProperty("isDefault").GetBoolean())
                ||effect.GetProperty("name").GetString()!=name||SdeCompiler.Integer(effect,"effectCategoryID")!=category)
                throw new EngineException("EVE_BREACHER_POD_SOURCE","Expected source-declared launcher and damage-over-time pod effects.");
        }
        foreach(var id in new[]{5735,5736,5737})
            if(!charge.Attributes.TryGetValue(id,out var value)||!double.IsFinite(value.Value)||value.Value<=0)
                throw new EngineException("EVE_BREACHER_POD_SOURCE","Positive duration, damage cap and target HP percentage must be explicitly sourced.");
    }
}
