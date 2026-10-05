using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using NEngine.Core.Dogma;

namespace NEngine.Core.Data;

public sealed partial class EveCatalog
{
    private readonly ConcurrentDictionary<int,IReadOnlyDictionary<int,double>> searchValues = new();
    private readonly ConcurrentDictionary<int,EveHullInstallation.Rule[]> hullRules = new();
    private IReadOnlyDictionary<int,double> Values(int id)=>searchValues.GetOrAdd(id,key=>store.Contains("typeDogma",key)
        ? SdeCompiler.Array(store.Read("typeDogma",key),"dogmaAttributes").ToDictionary(a=>a.GetProperty("attributeID").GetInt32(),a=>AttributeEvaluator.Finite(a.GetProperty("value").GetDouble()))
        : new Dictionary<int,double>());
    private readonly Lazy<CatalogAttributeInfo[]> definitions;
    private CatalogAttributeInfo[] BuildDefinitions()=>store.Records("dogmaAttributes").Select(r=>new CatalogAttributeInfo(
        r.GetProperty("_key").GetInt32(),r.GetProperty("name").GetString()!,Text(r,"displayName"),Integer(r,"unitID"),Integer(r,"unitID") is int u?store.Read("dogmaUnits",u).GetProperty("name").GetString():null)).OrderBy(r=>r.AttributeId).ToArray();
    private static bool Matches(CatalogAttributeInfo a,string name)=>a.AttributeId.ToString()==name||a.Name.Equals(name,StringComparison.OrdinalIgnoreCase)||a.Labels.Values.Any(v=>v.Equals(name,StringComparison.OrdinalIgnoreCase));
    public CatalogPage Search(CatalogQuery query){
        if(query is null||query.Text is null||query.Text.Length>120||query.Limit is <1 or >100
            ||query.GroupId is <=0||query.CategoryId is <=0||query.MetaGroupId is <=0||query.FamilyOfTypeId is <=0
            ||query.Filters?.Count>20||query.Attributes?.Count>20||query.AttributeSearch?.Length>120||query.HullTypeId is <=0)
            throw new EngineException("CATALOG_QUERY","Bounded text, positive filter IDs, at most 20 attributes/filters and limit 1..100 required.");
        var filters=query.Filters??[];var names=query.Attributes??[];
        CatalogItem? hull=null;
        if(query.HullTypeId is int hullId){
            if(query.AttributeSearch is not null||query.CategoryId is not(null or 7)||!items.Value.TryGetValue(hullId,out hull)||hull.CategoryId!=6)
                throw new EngineException("CATALOG_HULL","Hull filter requires a known ship type and module category (7 or omitted), without attributeSearch.");
        }
        foreach(var f in filters)if(f is null||string.IsNullOrWhiteSpace(f.Attribute)||f.Min is null&&f.Max is null||f.Min>f.Max
            ||f.Min is double lo&&!double.IsFinite(lo)||f.Max is double hi&&!double.IsFinite(hi))
            throw new EngineException("CATALOG_QUERY","Each filter needs an attribute and finite inclusive min/max in native source units, min <= max.");
        var definitions=names.Count>0||filters.Count>0||query.SortBy is not null||query.AttributeSearch is not null?this.definitions.Value:[];
        CatalogAttributeInfo Resolve(string name){
            if(string.IsNullOrWhiteSpace(name)||name.Length>120)throw new EngineException("CATALOG_ATTRIBUTE","Use an exact attribute name or ID.");
            var found=definitions.Where(a=>a.AttributeId.ToString()==name.Trim()||a.Name.Equals(name.Trim(),StringComparison.Ordinal)).ToArray();
            if(found.Length==0)found=definitions.Where(a=>Matches(a,name.Trim())).ToArray();
            if(found.Length!=1)throw new EngineException("CATALOG_ATTRIBUTE",$"Attribute '{name}' is unknown or ambiguous. Use attributeSearch to discover IDs; matches: {string.Join(", ",found.Take(10).Select(a=>$"{a.AttributeId}:{a.Name}"))}");
            return found[0];
        }
        var resolved=filters.Select(f=>(Spec:f,Id:Resolve(f.Attribute).AttributeId)).ToArray();
        var sort=query.SortBy is null?null:Resolve(query.SortBy);
        var selected=names.Select(Resolve).Concat(filters.Select(f=>Resolve(f.Attribute))).Concat(sort is null?[]:new[]{sort}).DistinctBy(a=>a.AttributeId).ToArray();
        var hash=Wire.Hash(new{source,Query=query with{Cursor=null,Limit=1}});var after=0;
        if(query.Cursor is not null){
            if(query.Cursor.Length>2048)throw new EngineException("CATALOG_CURSOR","Oversized cursor.");
            Cursor cursor;
            try{cursor=Wire.Parse<Cursor>(Encoding.UTF8.GetString(Convert.FromBase64String(query.Cursor)));}
            catch(Exception e)when(e is JsonException or FormatException or EngineException){throw new EngineException("CATALOG_CURSOR","Invalid cursor.");}
            if(cursor.QueryHash!=hash||cursor.AfterTypeId<=0)throw new EngineException("CATALOG_CURSOR","Cursor belongs to another query or source.");
            after=cursor.AfterTypeId;
        }
        string? Next(int total,int last)=>total>query.Limit?Convert.ToBase64String(Encoding.UTF8.GetBytes(Wire.Encode(new Cursor(hash,last)))):null;
        if(query.AttributeSearch is string term){
            if(query.Text.Length>0||query.GroupId is not null||query.CategoryId is not null||query.MetaGroupId is not null||query.FamilyOfTypeId is not null||filters.Count>0||names.Count>0||sort is not null||query.Descending)
                throw new EngineException("CATALOG_QUERY","attributeSearch discovers definitions; do not combine with item filters/sorting.");
            var found=definitions.Where(a=>a.Name.Contains(term,StringComparison.OrdinalIgnoreCase)||a.Labels.Values.Any(v=>v.Contains(term,StringComparison.OrdinalIgnoreCase))||a.AttributeId.ToString()==term).ToArray();
            if(after!=0&&!found.Any(a=>a.AttributeId==after))throw new EngineException("CATALOG_CURSOR","Attribute cursor not in result.");
            var rest=found.Where(a=>a.AttributeId>after).ToArray();var page=rest.Take(query.Limit).ToArray();
            return new(source,hash,found.Length,[],page.Length==0?null:Next(rest.Length,page[^1].AttributeId),null){Attributes=page};
        }
        var family=query.FamilyOfTypeId is int id?(int?)Root(id):null;var familyIds=family is int root?Family(root):null;
        var candidates=items.Value.Values.Where(i=>(!query.PublishedOnly||i.Published)
            &&(query.GroupId is null||i.GroupId==query.GroupId)&&(query.CategoryId is null||i.CategoryId==query.CategoryId)
            &&(query.MetaGroupId is null||i.MetaGroupId==query.MetaGroupId)
            &&(query.Text.Trim().Length==0||i.Names.Values.Any(n=>n.Contains(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)))
            &&(familyIds is null||familyIds.Contains(i.TypeId))).ToArray();
        var hullDefinitions=hull is null?null:this.definitions.Value.ToDictionary(d=>d.AttributeId);
        var missing=0;var matches=new List<CatalogItem>();
        foreach(var item in candidates){
            if(hull is not null){
                if(item.CategoryId!=7)continue;
                var rules=hullRules.GetOrAdd(item.TypeId,id=>EveHullInstallation.Rules(Values(id).Select(p=>{
                    var d=hullDefinitions![p.Key];return(p.Key,d.Name,d.UnitId,p.Value);
                })));
                if(!EveHullInstallation.Allows(hull.TypeId,hull.GroupId,rules))continue;
            }
            if(resolved.Length>0||sort is not null){
                var values=Values(item.TypeId);
                if(resolved.Any(f=>!values.ContainsKey(f.Id))||sort is not null&&!values.ContainsKey(sort.AttributeId)){missing++;continue;}
                if(resolved.Any(f=>values[f.Id]<f.Spec.Min||values[f.Id]>f.Spec.Max))continue;
            }
            matches.Add(item);
        }
        var ordered=sort is null?matches.OrderBy(i=>i.TypeId):query.Descending
            ?matches.OrderByDescending(i=>Values(i.TypeId)[sort.AttributeId]).ThenBy(i=>i.TypeId)
            :matches.OrderBy(i=>Values(i.TypeId)[sort.AttributeId]).ThenBy(i=>i.TypeId);
        var all=ordered.ToArray();var offset=after==0?0:Array.FindIndex(all,i=>i.TypeId==after)+1;
        if(after!=0&&offset==0)throw new EngineException("CATALOG_CURSOR","Cursor item not in result.");
        var result=all.Skip(offset).Take(query.Limit).ToArray();
        return new(source,hash,all.Length,result,result.Length==0?null:Next(all.Length-offset,result[^1].TypeId),family){
            HullFilter=hull is null?null:new(hull.TypeId,hull.GroupId),
            Attributes=selected,ExcludedMissingAttributes=missing,
            Groups=all.GroupBy(i=>i.GroupId).OrderBy(g=>g.Key).Select(g=>new CatalogFacet(g.Key,Text(store.Read("groups",g.Key),"name"),g.Count())).ToArray(),
            Values=selected.Length==0?new Dictionary<int,IReadOnlyList<CatalogAttributeValue>>():result.ToDictionary(i=>i.TypeId,i=>(IReadOnlyList<CatalogAttributeValue>)selected.Select(a=>Values(i.TypeId).TryGetValue(a.AttributeId,out var v)?new CatalogAttributeValue(a.AttributeId,v,"explicit"):new CatalogAttributeValue(a.AttributeId,null,"missing")).ToArray())
        };
    }
}
