namespace NEngine.Core.Dogma;

/// <summary>Isolated fixed-state compilation. Consumers overlay a copy; callers cannot mutate the retained graph or analysis.</summary>
public sealed class EveCompiledFit
{
    private readonly DogmaGraph graph;
    private readonly EveFitAnalysis analysis;
    public EveDataBinding Source { get; }
    public string GraphHash { get; }
    public string FitHash=>analysis.FitHash;
    public EveFitAnalysis Analysis=>Wire.Clone(analysis);
    internal EveCompiledFit(DogmaGraph graph,EveFitAnalysis analysis,EveDataBinding source)
    {
        this.graph=Compact(graph,analysis);this.analysis=Wire.Clone(analysis);Source=source;GraphHash=Wire.Hash(this.graph);
    }
    private static DogmaGraph Compact(DogmaGraph graph,EveFitAnalysis analysis)
    {
        // Preserve every stored value, modifier input/target, formula reference and observed default.
        // Incoming EWAR needs source attributes; entry also needs the sourced default warp status.
        var needed=new HashSet<int>{6,20,104,105,554,783,1349,1350,1470,1538,1539,1973,1974,3120,1958,5796,5967,5969,5978,5979,5985,6255};
        // Defender flight reads two absent native defaults which static stock does not sample.
        if(graph.Items.Any(m=>m.Online&&m.TypeId==EveDefenderStock.LauncherTypeId&&m.OtherId is {} id
            &&graph.Items.Any(c=>c.Id==id&&c.TypeId==EveDefenderStock.ChargeTypeId&&c.OtherId==m.Id)))
            needed.UnionWith(new[]{108,552});
        // Ordinary native hulls must also retain the receiver defaults for incoming focused HIC effects.
        foreach(var item in graph.Items)needed.UnionWith(item.Attributes.Keys);
        foreach(var trace in analysis.Attributes.Values)needed.Add(trace.AttributeId);
        void Visit(DogmaFormula formula){if(formula.AttributeId is int id)needed.Add(id);foreach(var child in formula.Arguments)Visit(child);}
        foreach(var modifier in graph.Modifiers){needed.Add(modifier.SourceAttribute);needed.Add(modifier.TargetAttribute);if(modifier.Formula is {} formula)Visit(formula);}
        // Retained overlay inputs can use a bound even when that input was not sampled yet.
        var pending=new Queue<int>(needed);
        while(pending.TryDequeue(out var id))if(graph.Definitions.TryGetValue(id,out var definition))
            foreach(var bound in new[]{definition.MinAttributeId,definition.MaxAttributeId})
                if(bound is int reference&&needed.Add(reference))pending.Enqueue(reference);
        return DogmaGraphCopy.Copy(graph with{Definitions=graph.Definitions.Where(p=>needed.Contains(p.Key)).ToDictionary(p=>p.Key,p=>p.Value)});
    }
    internal DogmaGraph CopyGraph()=>DogmaGraphCopy.Copy(graph);
    public EveFittingGraphSnapshot ExportGraph()=>new(){Source=Source,FitHash=FitHash,GraphHash=GraphHash,
        BaseTracesHash=Wire.Hash(analysis.Attributes),EvaluationKeys=analysis.Attributes.Keys.Order(StringComparer.Ordinal).ToList(),Graph=CopyGraph()};
    public IReadOnlyDictionary<string,DogmaTrace> EvaluateBase()
    {
        var evaluator=new DogmaEvaluator(graph);
        // Preserve declared-default reads included in the metric projection as well as explicit attributes.
        foreach(var key in analysis.Attributes.Keys){var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        return evaluator.Traces();
    }
}
