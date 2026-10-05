using NEngine.Core.Dogma;

namespace NEngine.Core.Data;

public sealed record EveCapabilityStatus(string State,string Reason);
public sealed record EveAbilityCapabilities(int Slot,int AbilityId,string Role,EveCapabilityStatus FittedParameters,
    EveCapabilityStatus DamageProjection,EveCapabilityStatus TargetApplication,SdeRecordSource AbilitySource,SdeRecordSource AssignmentSource);
public sealed record EveTypeCapabilities(string Role,EveCapabilityStatus StaticInventory,EveCapabilityStatus FittedParameters,
    EveCapabilityStatus DamageProjection,EveCapabilityStatus TargetApplication,EveCapabilityStatus NativeBattle,bool RequiresMutationInstance)
{
    public EveModuleConfiguration? ModuleConfiguration { get; init; }
    public EveHullConfiguration? HullConfiguration { get; init; }
    public List<EveAbilityCapabilities> Abilities { get; init; } = [];
    public string RuleVersion=>"static-type-capabilities-v4";
    public string StaticRuleVersion=>EveFitting.RuleVersion;
    public string Scope=>"type_family_discovery_actual_fitting_skills_resources_and_runtime_require_validation";
    public string CandidateQuery=>"fit_preview_or_fit_analyze";
}
public static class EveTypeCapabilityDiscovery
{
    public static EveTypeCapabilities? Describe(SdeStore store,CatalogItem item){
        if(item.CategoryId==7){
            var module=EveModuleConfigurations.Describe(store,item);
            var fit=new EveCapabilityStatus("requires_fit_validation","TYPE_DISCOVERY_NOT_FITTED_MECHANISM_OR_INSTALLATION_APPROVAL");
            return new("module",fit,fit,fit,fit,new("requires_runtime_validation","NATIVE_BATTLE_ADMISSION_REQUIRED"),module.InstancePolicy.StartsWith("complete_mutation",StringComparison.Ordinal)){ModuleConfiguration=module};
        }
        if(item.CategoryId==6){
            var fit=new EveCapabilityStatus("requires_fit_validation","FITTED_CAPACITIES_SKILLS_AND_CONFIGURATION_REQUIRED");
            return new("ship",new("not_applicable","HULL_NOT_INVENTORY_ITEM"),fit,fit,new("requires_target_and_fit","SELECT_FITTED_CONTRIBUTIONS_AND_TARGET"),new("requires_runtime_validation","NATIVE_BATTLE_ADMISSION_REQUIRED"),false){HullConfiguration=EveHullConfigurations.Describe(store,item)};
        }
        if(item.CategoryId==87){
            try{
                var role=EveFighterEntities.Validate(store,item.TypeId);var fit=new EveCapabilityStatus("requires_fit_validation","FIGHTER_SKILLS_MEMBERS_BAY_TUBES_AND_STATIC_EFFECTS_REQUIRE_VALIDATION");
                return new("fighter_"+role,fit,fit,role=="support"?new("not_applicable","NON_DAMAGE_PRIMARY_ROLE"):fit,
                    role=="support"?new("unsupported","SUPPORT_FIGHTER_TARGET_ADAPTER_REQUIRED"):new("requires_target_and_fit","SOURCED_FIGHTER_PRIMARY_APPLICATION"),
                    EveFighterEntities.NativeFamily(store,item.TypeId,role)?new("requires_runtime_validation","NATIVE_FIGHTER_POLICY_AND_BODY_ADMISSION_REQUIRED"):new("unsupported","FIGHTER_ROLE_NATIVE_BATTLE_UNSUPPORTED"),false){Abilities=FighterAbilities(store,item.TypeId)};
            }catch(EngineException e){var unavailable=new EveCapabilityStatus("unsupported",e.Code);return new("fighter_unresolved",unavailable,unavailable,unavailable,unavailable,unavailable,false);}
        }
        if(item.CategoryId!=18)return null;
        var dynamic=store.Read("types",item.TypeId).TryGetProperty("isDynamicType",out var v)&&v.ValueKind==System.Text.Json.JsonValueKind.True;
        try{
            var utility=EveUtilityDrones.Validate(store,item.TypeId,item.GroupId,item.CategoryId);
            var fitted=new EveCapabilityStatus("requires_fit_validation","SKILLS_RESOURCE_CAPACITY_AND_STATIC_EFFECTS_MUST_BE_CHECKED");
            return new(utility?.Role??"combat",dynamic?new("requires_mutation_instance","COMPLETE_SOURCE_BOUND_ROLLED_ATTRIBUTES_REQUIRED"):fitted,fitted,
                utility is null?fitted:new("not_applicable","NON_DAMAGE_DRONE_ROLE"),
                utility is null?new("requires_target_and_fit","FITTED_TURRET_APPLICATION"):new("unsupported","UTILITY_DRONE_TARGET_AND_LIFECYCLE_ADAPTER_REQUIRED"),
                utility is null?new("requires_runtime_validation","NATIVE_DRONE_EXPERIMENT_AND_BODY_ADMISSION_REQUIRED"):new("unsupported","UTILITY_DRONE_NATIVE_BATTLE_UNSUPPORTED"),dynamic);
        }catch(EngineException e){var unsupported=new EveCapabilityStatus("unsupported",e.Code);return new("unresolved",unsupported,unsupported,unsupported,unsupported,unsupported,dynamic);}
    }
    static List<EveAbilityCapabilities> FighterAbilities(SdeStore store,int typeId){
        var catalog=FighterAbilityMetadata.Analyze(store,typeId);
        return catalog.Abilities.Select(a=>{
            var role=a.Duration?.EffectId switch{6465=>"primary",6431=>a.Charges is null?"missile_primary":"finite_rockets",6485=>"bomb",6554=>"sacrifice",_=>"utility"};
            var knownUtility=a.AbilityId is 2 or 4 or 5 or 9 or 10 or 11 or 12 or 13 or 16;
            var supported=role is "primary" or "missile_primary" or "finite_rockets" or "bomb" or "sacrifice"||knownUtility;
            var metadataKnown=a.UninterpretedFields.Count==0&&catalog.UninterpretedAssignmentFields.Count==0;
            var parameters=new EveCapabilityStatus("requires_fit_validation","FITTED_SOURCE_PARAMETERS_REQUIRE_SKILLS_AND_EFFECT_VALIDATION");
            var damage=!metadataKnown?new("unsupported","FIGHTER_ABILITY_METADATA_UNINTERPRETED"):
                !supported?new("unsupported","OUTPUT_ABILITY_UNSUPPORTED"):
                knownUtility?new("not_applicable","NON_DAMAGE_ABILITY"):
                new EveCapabilityStatus("requires_fit_validation",role=="bomb"?"SINGLE_LINKED_PAYLOAD_NOT_ASSUMED_SQUADRON_SALVO":"FITTED_DAMAGE_PROJECTION");
            var target=damage.State=="unsupported"?damage:role=="sacrifice"?new("unsupported","SACRIFICE_TARGET_APPLICATION_AND_DELIVERY_ADAPTER_REQUIRED"):knownUtility?new("unsupported","FIGHTER_UTILITY_TARGET_ADAPTER_REQUIRED"):
                new EveCapabilityStatus("requires_target_and_fit","STATIC_APPLICATION_NOT_COMBAT_DELIVERY_GUARANTEE");
            return new EveAbilityCapabilities(a.Slot,a.AbilityId,role,parameters,damage,target,a.AbilitySource,a.AssignmentSource);
        }).ToList();
    }
}
