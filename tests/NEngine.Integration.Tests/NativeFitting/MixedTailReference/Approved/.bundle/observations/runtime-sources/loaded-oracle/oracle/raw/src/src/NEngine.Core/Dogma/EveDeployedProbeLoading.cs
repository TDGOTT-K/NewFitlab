using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

/// <summary>Native loading of consumable sphere-launcher probes, not missile damage or scanner recall.</summary>
public static class EveDeployedProbeLoading
{
    public static bool ChargeGroup(int group)=>group is 548 or 4088;
    public static string Family(int group)=>group switch{
        548=>"warp_disruption_probe",4088=>"stasis_webification_probe",
        _=>throw new EngineException("EVE_DEPLOYED_PROBE_CHARGE","Probe payload family is not admitted.")};

    public static void ValidateHull(DogmaGraph graph,DogmaItem module,DogmaItem hull){
        if(!graph.Definitions.TryGetValue(1298,out var definition)||definition.Name!="canFitShipGroup01"||definition.UnitId!=115
            ||!module.Attributes.TryGetValue(1298,out var group)||!double.IsFinite(group.Value)||group.Value<=0
            ||group.Value!=Math.Truncate(group.Value)||hull.GroupId!=group.Value)
            throw new EngineException("EVE_DEPLOYED_PROBE_HULL","Hull must match the launcher's explicit native canFitShipGroup01 restriction.");
    }

    public static void ValidatePair(SdeStore store,DogmaItem module,DogmaItem charge){
        if(module.CategoryId!=7||module.GroupId!=589||charge.CategoryId!=8||!ChargeGroup(charge.GroupId)
            ||module.OtherId!=charge.Id||charge.OtherId!=module.Id
            ||!EveWeaponBaseline.ChargeGroupAttributeIds.Any(id=>module.Attributes.TryGetValue(id,out var a)&&a.Value==charge.GroupId)
            ||!charge.Attributes.TryGetValue(137,out var launcher)||launcher.Value!=module.GroupId)
            throw new EngineException("EVE_DEPLOYED_PROBE_CHARGE","Reciprocal native sphere launcher and declared compatible probe family required.");
        foreach(var (item,id,name) in new[]{(module,101,"useMissiles"),(charge,127,"torpedoLaunching")}){
            var defaults=SdeCompiler.Array(store.Read("typeDogma",item.TypeId),"dogmaEffects")
                .Where(e=>e.GetProperty("isDefault").GetBoolean()).Select(e=>SdeCompiler.Integer(e,"effectID")).ToArray();
            var effect=store.Read("dogmaEffects",id);
            if(defaults.Length!=1||defaults[0]!=id||effect.GetProperty("name").GetString()!=name
                ||SdeCompiler.Integer(effect,"effectCategoryID")!=1)
                throw new EngineException("EVE_DEPLOYED_PROBE_SOURCE","Native default deployment effects required.");
        }
        if(!module.Attributes.TryGetValue(38,out var capacity)||!charge.Attributes.TryGetValue(161,out var volume))
            throw new EngineException("EVE_DEPLOYED_PROBE_VOLUME","Explicit launcher capacity and probe volume required.");
        _=EveReload.MagazineCharges(capacity.Value,volume.Value);
    }
}
