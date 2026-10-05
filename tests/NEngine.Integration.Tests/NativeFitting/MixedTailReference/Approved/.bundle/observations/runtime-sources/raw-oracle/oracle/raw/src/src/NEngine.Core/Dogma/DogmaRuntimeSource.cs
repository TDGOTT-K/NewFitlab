namespace NEngine.Core.Dogma;

/// <summary>Engine-authored percentages are not native speedFactor attributes.</summary>
internal static class DogmaRuntimeSource
{
    internal const int PercentAttribute = -1;
    private static readonly DogmaAttribute Definition = new(PercentAttribute,"runtimePercent",124,null,true);

    internal static void AddPercent(DogmaGraph graph,string id,double value,string origin,string owner="character")
    {
        if(graph.Definitions.TryGetValue(PercentAttribute,out var existing)&&existing!=Definition)
            throw new EngineException("DOGMA_RUNTIME_SOURCE","Reserved runtime percentage definition conflicts with the graph.");
        graph.Definitions[PercentAttribute]=Definition;
        graph.Items.Add(new(){Id=id,OwnerId=owner,ShipId="ship",Attributes=new(){[PercentAttribute]=new(value,origin)}});
    }

    internal static IReadOnlyDictionary<int,int> AddNativeSamples(DogmaGraph graph,string id,double value,string origin,IEnumerable<int> attributes)
    {
        var mapping=new Dictionary<int,int>();var values=new Dictionary<int,DogmaValue>();
        foreach(var attribute in attributes.Distinct().Order()){
            if(attribute<=0||!graph.Definitions.TryGetValue(attribute,out var native))
                throw new EngineException("DOGMA_RUNTIME_SOURCE","A native target definition is required for a dimensioned sample.");
            // -1 is the percentage carrier; native positive IDs map injectively to -2 and below.
            var sample=checked(-attribute-1);var definition=new DogmaAttribute(sample,"runtimeSample."+attribute,native.UnitId,null,true);
            if(graph.Definitions.TryGetValue(sample,out var existing)&&existing!=definition)
                throw new EngineException("DOGMA_RUNTIME_SOURCE","Reserved native sample definition conflicts with the graph.");
            graph.Definitions[sample]=definition;mapping[attribute]=sample;values[sample]=new(value,origin);
        }
        if(values.Count>0)graph.Items.Add(new(){Id=id,OwnerId="character",ShipId="ship",Attributes=values});
        return mapping;
    }
}
