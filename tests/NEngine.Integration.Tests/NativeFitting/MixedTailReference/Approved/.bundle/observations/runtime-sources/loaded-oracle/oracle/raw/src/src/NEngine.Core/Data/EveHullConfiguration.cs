using NEngine.Core.Dogma;
namespace NEngine.Core.Data;

public sealed record EveConfigurationCandidate(int TypeId,string State,string? Reason,IReadOnlyList<SdeRecordSource> Sources);
public sealed record EveSubsystemSlotDiscovery(int Slot,string Kind,bool Required,IReadOnlyList<EveConfigurationCandidate> Candidates);
public sealed record EveHullConfiguration(EveCapabilityStatus TacticalModeState,IReadOnlyList<EveConfigurationCandidate> TacticalModes,
    EveCapabilityStatus SubsystemState,IReadOnlyList<EveSubsystemSlotDiscovery> SubsystemSlots,SdeRecordSource HullSource)
{
    public string RuleVersion=>"hull-configuration-discovery-v1";
    public string ModeMappingPolicy=>EveTacticalModes.MappingPolicy;
    public string SubsystemPolicy=>EveSubsystems.RuleVersion;
    public string Scope=>"type_candidates_available_without_completed_fit_skills_resources_and_combination_require_preview";
}
public static class EveHullConfigurations
{
    public static EveHullConfiguration Describe(SdeStore store,CatalogItem item){
        var hull=new DogmaItem{Id="ship",TypeId=item.TypeId,GroupId=item.GroupId,CategoryId=item.CategoryId,OwnerId="pilot",ShipId="ship"};
        var modes=new List<EveConfigurationCandidate>();var slots=new List<EveSubsystemSlotDiscovery>();
        EveCapabilityStatus modeState=new("not_applicable","HULL_DOES_NOT_REQUIRE_TACTICAL_MODE");
        if(item.GroupId==1305){
            modeState=new("available","EXPLICIT_MODE_REQUIRED");
            var ids=EveTacticalModes.Types(item.TypeId);
            if(ids.Count==0)modeState=new("unsupported","EVE_MODE_MAPPING");
            foreach(var id in ids){
                string? reason=null;try{EveTacticalModes.Validate(store,hull,id);}catch(EngineException e){reason=e.Code;}
                modes.Add(new(id,reason is null?"requires_fit_validation":"unsupported",reason,[store.Source("types",id)]));
                if(reason is not null)modeState=new("unsupported",reason);
            }
        }
        EveCapabilityStatus subsystemState=new("not_applicable","HULL_DOES_NOT_REQUIRE_SUBSYSTEMS");
        if(item.GroupId==963){
            subsystemState=new("available","EXPLICIT_SUBSYSTEM_PER_SLOT_REQUIRED");
            try{EveSubsystems.ValidateSupportedHull(store,hull);}
            catch(EngineException e){return new(modeState,modes,new("unsupported",e.Code),slots,store.Source("types",item.TypeId));}
            var candidates=EveSubsystems.Candidates(store,hull);
            foreach(var spec in EveSubsystems.SlotDefinitions())slots.Add(new(spec.Slot,spec.Kind,true,candidates.Where(c=>c.Slot==spec.Slot).Select(c=>new EveConfigurationCandidate(c.TypeId,"requires_fit_validation",null,[store.Source("types",c.TypeId),store.Source("typeDogma",c.TypeId)])).ToArray()));
        }
        return new(modeState,modes,subsystemState,slots,store.Source("types",item.TypeId));
    }
}
