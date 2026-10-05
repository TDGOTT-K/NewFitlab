namespace NEngine.Core.Dogma;

/// <summary>Portable native graph, kept outside script observations. Hashes establish consistency, not SDE authenticity.</summary>
public sealed record EveFittingGraphSnapshot
{
    public const string CurrentVersion="eve-fitting-graph-snapshot-v1";
    public string Version { get; init; } = CurrentVersion;
    public required EveDataBinding Source { get; init; }
    public required string FitHash { get; init; }
    public required string GraphHash { get; init; }
    public required string BaseTracesHash { get; init; }
    public required List<string> EvaluationKeys { get; init; }
    public required DogmaGraph Graph { get; init; }

    /// <summary>Validate against the caller's pinned source, then reproduce all original reads including defaults.</summary>
    public IReadOnlyDictionary<string,DogmaTrace> EvaluateBase(EveDataBinding expectedSource)
    {
        if(Version!=CurrentVersion||Source is null||Source!=expectedSource||Source.RuleVersion!=EveFitting.RuleVersion
            ||!IsHash(FitHash)||!IsHash(GraphHash)||!IsHash(BaseTracesHash)||Graph is null
            ||EvaluationKeys is null||EvaluationKeys.Count is <1 or >100000
            ||EvaluationKeys.Distinct(StringComparer.Ordinal).Count()!=EvaluationKeys.Count)
            throw new EngineException("EVE_GRAPH_SNAPSHOT","Unsupported or inconsistent fitting graph binding.");
        // Own the evaluation input so later caller edits cannot alter an in-flight evaluator.
        var graph=DogmaGraphCopy.Copy(Graph);
        if(Wire.Hash(graph)!=GraphHash)throw new EngineException("EVE_GRAPH_SNAPSHOT","Fitting graph hash mismatch.");
        var evaluator=new DogmaEvaluator(graph);
        foreach(var key in EvaluationKeys){
            var slash=key?.LastIndexOf('/')??-1;
            if(slash<=0||!int.TryParse(key![(slash+1)..],System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,out var attribute)||attribute<=0)
                throw new EngineException("EVE_GRAPH_SNAPSHOT","Invalid fitting graph evaluation key.");
            evaluator.Evaluate(key![..slash],attribute);
        }
        var traces=evaluator.Traces();
        if(Wire.Hash(traces)!=BaseTracesHash)throw new EngineException("EVE_GRAPH_SNAPSHOT","Fitting graph no longer reproduces its baseline traces.");
        return traces;
    }
    private static bool IsHash(string? value)=>value is {Length:64}&&value.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
}
