using NEngine.Core.Data;
namespace NEngine.Core.Dogma;
// Pair admission only: source-declared script modifiers are evaluated by the existing Dogma graph.
public static class EveTrackingScripts
{
    public static bool Recognized(int effectId)=>effectId is 4559 or 6135 or 6557 or EveRemoteTracking.EffectId;
    public static void ValidatePair(SdeStore store,DogmaItem module,DogmaItem charge){
        var guidance=module.GroupId==1396;var remote=module.GroupId==209;var omni=module.GroupId==646;
        if(module.CategoryId!=7||(!guidance&&!remote&&!omni&&module.GroupId!=213)||charge.CategoryId!=8||charge.GroupId!=(guidance?1400:907))
            throw new EngineException("EVE_TRACKING_SCRIPT_PAIR","Tracking computer requires a tracking computer script.");
        var groups=EveWeaponBaseline.ChargeGroupAttributeIds.Where(module.Attributes.ContainsKey).Select(i=>module.Attributes[i].Value);
        if(!groups.Contains(charge.GroupId)||!module.Attributes.TryGetValue(128,out var size)||!charge.Attributes.TryGetValue(128,out var chargeSize)||size.Value!=chargeSize.Value)
            throw new EngineException("EVE_TRACKING_SCRIPT_PAIR","Sourced script group and size must match the module.");
        var effect=store.Read("dogmaEffects",guidance?6135:remote?EveRemoteTracking.EffectId:omni?6557:4559);
        if(effect.GetProperty("name").GetString()!=(guidance?"missileGuidanceComputerBonus4":remote?"shipModuleRemoteTrackingComputer":omni?"moduleBonusOmnidirectionalTrackingLink":"gunneryMaxRangeFalloffTrackingSpeedBonus")||effect.GetProperty("effectCategoryID").GetInt32()!=(remote?2:1))
            throw new EngineException("EVE_TRACKING_SCRIPT_SOURCE","Unrecognized tracking computer activation metadata.");
        var ids=SdeCompiler.Array(store.Read("typeDogma",charge.TypeId),"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).ToArray();
        if(!(guidance?new[]{6128,6129,6130,6131}:new[]{3599,3600,3686}).All(ids.Contains))throw new EngineException("EVE_TRACKING_SCRIPT_SOURCE","Expected sourced tracking script effects.");
        // No effect is suppressed or replaced here; unsupported modifier shapes still fail coverage.
    }
}
