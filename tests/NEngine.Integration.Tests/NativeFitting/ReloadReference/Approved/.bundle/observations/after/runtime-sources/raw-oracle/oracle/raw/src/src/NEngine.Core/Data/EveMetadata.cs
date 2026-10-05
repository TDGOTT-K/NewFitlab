using System.Text.Json;

namespace NEngine.Core.Data;

public sealed record EveAttributeMetadata(int AttributeId,JsonElement Definition,JsonElement? Unit,SdeRecordSource Source,SdeRecordSource? UnitSource);
public sealed record EveTypeAttributeMetadata(SdeValue Value,EveAttributeMetadata Metadata);
public sealed record EveTypeEffectMetadata(int EffectId,bool IsDefault,JsonElement Definition,SdeRecordSource Source);
public sealed record EveTypeMetadata(CatalogSource Source,int TypeId,JsonElement Type,JsonElement? Dogma,
    List<EveTypeAttributeMetadata> Attributes,List<EveTypeEffectMetadata> Effects,SdeRecordSource TypeSource,SdeRecordSource? DogmaSource)
{
    public string RuleVersion=>"static-type-metadata-v1";
    public string Scope=>"official_metadata_not_fitted_values_or_gameplay_support_certification";
    public string MarketTreeState=>"requires_separate_versioned_resource_not_in_pinned_index";
    public string OfflineIconsState=>"requires_separate_versioned_resource_not_in_pinned_index";
}
public static class EveMetadata
{
    public static EveAttributeMetadata Attribute(SdeStore store,int attributeId){
        var definition=store.Read("dogmaAttributes",attributeId);
        var unit=definition.TryGetProperty("unitID",out var id)?id.GetInt32():(int?)null;
        return new(attributeId,definition,unit is int u?store.Read("dogmaUnits",u):null,store.Source("dogmaAttributes",attributeId),unit is int n?store.Source("dogmaUnits",n):null);
    }
    public static EveTypeMetadata Type(SdeStore store,int typeId){
        var raw=store.Read("types",typeId);var dogma=store.Contains("typeDogma",typeId)?store.Read("typeDogma",typeId):(JsonElement?)null;
        var attributes=dogma is {} d?SdeCompiler.Array(d,"dogmaAttributes").Select(a=>SdeCompiler.Integer(a,"attributeID")).Order()
            .Select(id=>new EveTypeAttributeMetadata(store.Attribute(typeId,id),Attribute(store,id))).ToList():[];
        var effects=dogma is {} e?SdeCompiler.Array(e,"dogmaEffects").Select(x=>new EveTypeEffectMetadata(SdeCompiler.Integer(x,"effectID"),x.GetProperty("isDefault").GetBoolean(),
            store.Read("dogmaEffects",SdeCompiler.Integer(x,"effectID")),store.Source("dogmaEffects",SdeCompiler.Integer(x,"effectID")))).ToList():[];
        var source=store.Manifest;
        return new(new(source.Source.BuildNumber,source.Source.Sha256,source.IndexSha256),typeId,raw,dogma,attributes,effects,store.Source("types",typeId),dogma is null?null:store.Source("typeDogma",typeId));
    }
}
