using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveCollectionEnvironment
{
    public static CollectionEnvironment Compile(SdeStore store,CollectionEnvironmentRequest request,IEnumerable<string> shipIds){
        if(request is null||request.Sites is null||request.Sites.Count is <1 or >4096||request.Sites.Any(s=>s is null||s.Contents is null||s.Contents.Count>64||s.Contents.Any(x=>x is null)))throw new EngineException("COLLECTION_ENVIRONMENT","Bounded site definitions required.");
        var items=new Dictionary<int,CollectionItemSource>();
        foreach(var id in request.Sites.SelectMany(s=>s.Contents).Select(s=>s.TypeId).Distinct().Order()){
            var type=store.Read("types",id);var groupId=SdeCompiler.Integer(type,"groupID");var group=store.Read("groups",groupId);
            if(!type.TryGetProperty("volume",out var v)||!v.TryGetDecimal(out var volume)||volume<=0)throw new EngineException("COLLECTION_ITEM_VOLUME","Explicit positive native item volume required.");
            items.Add(id,new(id,groupId,SdeCompiler.Integer(group,"categoryID"),volume,type,group));
        }
        var result=new CollectionEnvironment(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,CollectionSites.RuleVersion),Wire.Clone(request),items);
        CollectionSites.ValidateDefinition(result,shipIds);return result;
    }
}
