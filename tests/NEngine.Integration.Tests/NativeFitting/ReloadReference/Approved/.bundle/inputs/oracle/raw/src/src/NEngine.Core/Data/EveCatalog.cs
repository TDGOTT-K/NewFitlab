using System.Collections.ObjectModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NEngine.Core.Data;

public sealed record CatalogSource(int BuildNumber,string ArchiveHash,string IndexHash,string ContractVersion="eve-catalog-v1");
public sealed record CatalogQuery(string Text="",int? GroupId=null,int? CategoryId=null,int? MetaGroupId=null,bool PublishedOnly=true,int Limit=50,string? Cursor=null,int? FamilyOfTypeId=null, IReadOnlyList<CatalogAttributeFilter>? Filters=null, IReadOnlyList<string>? Attributes=null, string? SortBy=null, bool Descending=false, string? AttributeSearch=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? HullTypeId { get; init; }
}
public sealed record CatalogHullFilter(int HullTypeId,int HullGroupId)
{
    public string Scope=>"module_source_hull_allowlist_only_requires_fit_preview_for_skills_slots_resources_and_support";
}
public sealed record CatalogItem(int TypeId,int GroupId,int CategoryId,bool Published,IReadOnlyDictionary<string,string> Names,
    int? MetaGroupId,IReadOnlyDictionary<string,string> MetaGroupNames,int? VariationParentTypeId,int? IconId,int? MarketGroupId,double? TechLevel,double? MetaLevel);
public sealed record CatalogAttributeFilter(string Attribute,double? Min=null,double? Max=null);
public sealed record CatalogAttributeInfo(int AttributeId,string Name,IReadOnlyDictionary<string,string> Labels,int? UnitId,string? UnitName);
public sealed record CatalogAttributeValue(int AttributeId,double? Value,string State);
public sealed record CatalogFacet(int Id,IReadOnlyDictionary<string,string> Names,int Count);
public sealed record CatalogPage(CatalogSource Source,string QueryHash,int Total,IReadOnlyList<CatalogItem> Items,string? NextCursor,int? FamilyRootTypeId)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public CatalogHullFilter? HullFilter { get; init; }
    public IReadOnlyList<CatalogAttributeInfo> Attributes { get; init; } = [];
    public IReadOnlyDictionary<int,IReadOnlyList<CatalogAttributeValue>> Values { get; init; } = new Dictionary<int,IReadOnlyList<CatalogAttributeValue>>();
    public IReadOnlyList<CatalogFacet> Groups { get; init; } = [];
    public int ExcludedMissingAttributes { get; init; }
    public string Scope => "explicit_base_attributes_native_units_not_fitted_or_support_certification";
}
public sealed record CatalogTrait(string Kind,int? SkillTypeId,int Ordinal,int? Importance,double? Bonus,int? UnitId,
    bool? IsPositive,IReadOnlyDictionary<string,string> Text);
public sealed record CatalogDetail(CatalogSource Source,CatalogItem Item,IReadOnlyDictionary<string,string> Description,
    IReadOnlyDictionary<string,string> GroupNames,IReadOnlyDictionary<string,string> CategoryNames,IReadOnlyList<CatalogTrait> Traits,
    IReadOnlyDictionary<int,JsonElement> Units,SdeRecordSource TypeSource,SdeRecordSource? TraitsSource)
{
    public string TextFormat=>"untrusted_sde_markup";
    public EveTypeCapabilities? Capabilities { get; init; }
    public string Scope=>"source_metadata_not_fitted_values_or_gameplay_coverage";
}

/// <summary>Source-bound discovery metadata. No independent fitting formulas or guessed variant relationships.</summary>
public sealed partial class EveCatalog
{
    private sealed record Cursor(string QueryHash,int AfterTypeId);
    private readonly SdeStore store;
    private readonly CatalogSource source;
    private readonly Lazy<IReadOnlyDictionary<int,CatalogItem>> items;
    public EveCatalog(SdeStore store){
        this.store=store;var manifest=store.Manifest;
        source=new(manifest.Source.BuildNumber,manifest.Source.Sha256,manifest.IndexSha256);
        items=new(Build,LazyThreadSafetyMode.ExecutionAndPublication);
        definitions=new(BuildDefinitions,LazyThreadSafetyMode.ExecutionAndPublication);
    }
    private static IReadOnlyDictionary<string,string> Text(JsonElement row,string field){
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        if(row.TryGetProperty(field,out var map)){
            if(map.ValueKind!=JsonValueKind.Object)throw new EngineException("CATALOG_METADATA","Localized text must be an object.");
            foreach(var p in map.EnumerateObject())result.Add(p.Name,p.Value.GetString()??throw new EngineException("CATALOG_METADATA","Localized text cannot be null."));
        }
        return new ReadOnlyDictionary<string,string>(result);
    }
    private static int? Integer(JsonElement row,string key)=>row.TryGetProperty(key,out var v)?v.GetInt32():null;
    private static double? Number(JsonElement row,string key)=>row.TryGetProperty(key,out var v)?AttributeEvaluator.Finite(v.GetDouble()):null;
    private IReadOnlyDictionary<int,CatalogItem> Build(){
        var groups=store.Records("groups").ToDictionary(r=>r.GetProperty("_key").GetInt32(),r=>r.GetProperty("categoryID").GetInt32());
        var meta=store.Records("metaGroups").ToDictionary(r=>r.GetProperty("_key").GetInt32(),r=>Text(r,"name"));
        var result=new Dictionary<int,CatalogItem>();
        foreach(var row in store.Records("types")){
            var id=row.GetProperty("_key").GetInt32();var group=row.GetProperty("groupID").GetInt32();var m=Integer(row,"metaGroupID");
            if(!groups.TryGetValue(group,out var category)||m is not null&&!meta.ContainsKey(m.Value))throw new EngineException("CATALOG_REFERENCE","Missing group or meta group.");
            result.Add(id,new(id,group,category,row.GetProperty("published").GetBoolean(),Text(row,"name"),m,
                m is null?new ReadOnlyDictionary<string,string>(new Dictionary<string,string>()):meta[m.Value],Integer(row,"variationParentTypeID"),
                Integer(row,"iconID"),Integer(row,"marketGroupID"),Number(row,"techLevel"),Number(row,"metaLevel")));
        }
        return new ReadOnlyDictionary<int,CatalogItem>(result);
    }
    private CatalogItem Item(int id)=>items.Value.TryGetValue(id,out var item)?item:throw new EngineException("CATALOG_TYPE","Unknown catalog type.");
    private int Root(int id){
        var visited=new HashSet<int>();var item=Item(id);
        while(item.VariationParentTypeId is int parent){
            if(!visited.Add(item.TypeId))throw new EngineException("CATALOG_VARIATION","Cyclic official variation relationship.");
            if(!items.Value.TryGetValue(parent,out item!))throw new EngineException("CATALOG_VARIATION","Missing official variation parent.");
        }
        return item.TypeId;
    }
    private HashSet<int> Family(int root){
        var children=items.Value.Values.Where(i=>i.VariationParentTypeId is not null).ToLookup(i=>i.VariationParentTypeId!.Value);
        var result=new HashSet<int>();var pending=new Stack<int>();pending.Push(root);
        while(pending.TryPop(out var id)){
            if(!result.Add(id))throw new EngineException("CATALOG_VARIATION","Cyclic official variation relationship.");
            foreach(var child in children[id])pending.Push(child.TypeId);
        }
        return result;
    }
    public CatalogPage Variants(int typeId,int limit=50,string? cursor=null,bool publishedOnly=true)=>Search(new(Limit:limit,Cursor:cursor,PublishedOnly:publishedOnly,FamilyOfTypeId:typeId));
    public CatalogDetail Detail(int typeId){
        var item=Item(typeId);var row=store.Read("types",typeId);var traits=new List<CatalogTrait>();var units=new Dictionary<int,JsonElement>();
        SdeRecordSource? traitSource=null;
        if(store.Contains("typeBonus",typeId)){
            var bonus=store.Read("typeBonus",typeId);traitSource=store.Source("typeBonus",typeId);
            if(bonus.TryGetProperty("roleBonuses",out var roles))Add("role",null,roles);
            if(bonus.TryGetProperty("types",out var skills))foreach(var skill in skills.EnumerateArray()){
                var skillId=skill.GetProperty("_key").GetInt32();_=Item(skillId);Add("skill_per_level",skillId,skill.GetProperty("_value"));
            }
            if(bonus.TryGetProperty("miscBonuses",out var misc))Add("misc",null,misc);
        }
        return new(source,item,Text(row,"description"),Text(store.Read("groups",item.GroupId),"name"),Text(store.Read("categories",item.CategoryId),"name"),
            traits.ToArray(),new ReadOnlyDictionary<int,JsonElement>(units),store.Source("types",typeId),traitSource){Capabilities=EveTypeCapabilityDiscovery.Describe(store,item)};
        void Add(string kind,int? skill,JsonElement values){
            var ordinal=0;
            foreach(var value in values.EnumerateArray()){
                var unit=Integer(value,"unitID");if(unit is int u)units[u]=store.Read("dogmaUnits",u).Clone();
                traits.Add(new(kind,skill,ordinal++,Integer(value,"importance"),Number(value,"bonus"),unit,
                    value.TryGetProperty("isPositive",out var positive)?positive.GetBoolean():null,Text(value,"bonusText")));
            }
        }
    }
}
