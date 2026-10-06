namespace NEngine.Core.Dogma;

/// <summary>Own every mutable graph container and formula; immutable scalar records can be shared.</summary>
internal static class DogmaGraphCopy
{
    internal const int MaximumFormulaDepth=24;
    internal const int MaximumFormulaNodes=128;
    public static DogmaGraph Copy(DogmaGraph graph){
        if(graph is null||graph.Definitions is null||graph.Items is null||graph.Modifiers is null)
            throw new EngineException("DOGMA_GRAPH","Graph containers are required.");
        return graph with{
            Definitions=new(graph.Definitions),
            Items=graph.Items.Select(item=>item with{Attributes=new(item.Attributes),RequiredSkills=new(item.RequiredSkills)}).ToList(),
            Modifiers=graph.Modifiers.Select(modifier=>modifier with{Formula=CopyFormula(modifier.Formula)}).ToList()
        };
    }
    private static DogmaFormula? CopyFormula(DogmaFormula? formula){
        if(formula is null)return null;var nodes=0;return CopyFormula(formula,0,ref nodes);
    }
    private static DogmaFormula CopyFormula(DogmaFormula formula,int depth,ref int nodes){
        if(formula is null||depth>MaximumFormulaDepth||++nodes>MaximumFormulaNodes||formula.Arguments is null)
            throw new EngineException("DOGMA_FORMULA","Formula is too large or malformed.");
        var arguments=new List<DogmaFormula>(formula.Arguments.Count);
        foreach(var child in formula.Arguments)arguments.Add(CopyFormula(child,depth+1,ref nodes));
        return formula with{Arguments=arguments};
    }
}
