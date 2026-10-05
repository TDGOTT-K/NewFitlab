using NEngine.Core.Dogma;
namespace NEngine.Core.Data;

public sealed record EveModuleEffectDiscovery(int EffectId,int Category,bool IsDefault,SdeRecordSource Source);
public sealed record EveModuleConfiguration(IReadOnlyDictionary<string,EveCapabilityStatus> States,
    IReadOnlyList<EveModuleEffectDiscovery> Effects,EveCapabilityStatus ChargeDiscovery,IReadOnlyList<SdeValue> DeclaredChargeGroups,
    SdeValue? DeclaredChargeSize,string ChargePolicy,string InstancePolicy,SdeRecordSource TypeSource,SdeRecordSource DogmaSource)
{
    public string RuleVersion=>"module-configuration-discovery-v4";
    public string Scope=>"declared_type_metadata_not_fitted_values_or_installation_activation_or_charge_compatibility_approval";
    public string CandidateFilter=>"catalog_search_groupId_from_declaredChargeGroups_then_fit_preview_input";
    public string MissingSemantics=>"unknown_is_not_false_and_requested_state_must_not_be_silently_normalized";
}
public static class EveModuleConfigurations
{
    public static EveModuleConfiguration Describe(SdeStore store,CatalogItem item)=>Describe(store,item.TypeId,item.GroupId);
    public static EveModuleConfiguration Describe(SdeStore store,int typeId,int groupId){
        var effects=SdeCompiler.Array(store.Read("typeDogma",typeId),"dogmaEffects").Select(e=>{
            var id=SdeCompiler.Integer(e,"effectID");return new EveModuleEffectDiscovery(id,SdeCompiler.Integer(store.Read("dogmaEffects",id),"effectCategoryID"),e.GetProperty("isDefault").GetBoolean(),store.Source("dogmaEffects",id));
        }).ToArray();
        var defaults=effects.Where(e=>e.IsDefault).ToArray();var activation=effects.Where(e=>e.EffectId!=16&&e.Category is 1 or 2).ToArray();
        // Multiple passive default markers do not make activation ambiguous.
        // Keep ambiguity conservative whenever an actual activation effect exists.
        var active=activation.Length>0&&defaults.Length>1?new EveCapabilityStatus("unknown","AMBIGUOUS_DEFAULT_EFFECT"):
            defaults.Length==1&&defaults[0].EffectId!=16&&defaults[0].Category is 1 or 2?new("requires_fit_validation","DECLARED_DEFAULT_ACTIVATION_EFFECT_NOT_MECHANISM_SUPPORT_GUARANTEE"):
            activation.Length>0&&EveStaticJumpPortal.ReviewedEffect(store,typeId,groupId) is not null?new("requires_fit_validation","REVIEWED_JUMP_PORTAL_NONDEFAULT_ACTIVATION"):
            activation.Length>0?new("unknown","ACTIVATION_EFFECT_WITHOUT_UNIQUE_DEFAULT"):
            effects.Any(e=>e.Category is not(0 or 1 or 2 or 4 or 5))?new("unknown","UNINTERPRETED_EFFECT_CATEGORY"):
            new("not_applicable","NO_DECLARED_ACTIVATION_EFFECT");
        var states=new Dictionary<string,EveCapabilityStatus>{["offline"]=new("requires_fit_validation","INSTALLATION_SKILLS_SLOTS_AND_OFFLINE_REQUIREMENTS_STILL_APPLY"),
            ["online"]=new("requires_fit_validation","INSTALLATION_AND_RESOURCE_VALIDATION_REQUIRED"),["active"]=active,
            ["overheated"]=effects.Any(e=>e.Category==5)?new("requires_fit_validation","DECLARED_OVERLOAD_EFFECT_NOT_RUNTIME_HEAT_GUARANTEE"):new("not_applicable","NO_DECLARED_OVERLOAD_EFFECT")};
        var explicitValues=store.ExplicitAttributes(typeId);var groups=new List<SdeValue>();
        foreach(var id in EveWeaponBaseline.ChargeGroupAttributeIds)if(explicitValues.ContainsKey(id))groups.Add(store.Attribute(typeId,id));
        var valid=groups.All(g=>g.UnitId==115&&g.Value>0&&g.Value==Math.Truncate(g.Value)&&store.Contains("groups",(int)g.Value));
        var discovery=groups.Count==0?new EveCapabilityStatus("unknown","NO_DECLARED_CHARGE_GROUPS_NOT_PROOF_OF_NO_CHARGE_CAPABILITY"):
            valid?new("requires_fit_validation","DECLARED_GROUP_FILTER_IS_NOT_FULL_PAIR_COMPATIBILITY"):new("unsupported","INVALID_DECLARED_CHARGE_GROUP_METADATA");
        var policy=groupId==53?"installed_crystal_not_consumable_magazine":
            EveFlexScripts.Group(groupId)?"script_pair_requires_native_validation":
            groupId==4807?"breacher_pod_loading_only_output_unavailable":
            effects.Any(e=>EveTrackingScripts.Recognized(e.EffectId)||EveDisruption.Recognized(e.EffectId)||EveSensorBoost.Recognized(e.EffectId)||EveLocalSensorBoost.Recognized(e.EffectId))?"script_pair_requires_native_validation":
            groupId==862?"bomb_payload_requires_native_pair_validation":groupId==76?"capacitor_charge_requires_native_pair_validation":
            EveAncillaryRepairs.Group(groupId)?"ancillary_fuel_selected_charge_reference_requires_pair_validation":
            defaults.Length==1&&defaults[0].EffectId is 34 or 101 or 6995 or 8037?"weapon_ammunition_requires_native_pair_validation":"unresolved_charge_family_requires_preview";
        var raw=store.Read("types",typeId);var dynamic=raw.TryGetProperty("isDynamicType",out var d)&&d.ValueKind==System.Text.Json.JsonValueKind.True;
        return new(states,effects,discovery,groups,explicitValues.ContainsKey(128)?store.Attribute(typeId,128):null,policy,
            dynamic?"complete_mutation_instance_required_not_type_only_values":groupId==53?"damageable_crystal_reference_requires_selected_physical_instance_and_explicit_policy":"inventory_quantities_and_resource_state_require_explicit_input",
            store.Source("types",typeId),store.Source("typeDogma",typeId));
    }
}
