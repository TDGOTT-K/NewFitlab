using NEngine.Admission.EveStaticData;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

internal static class EveNativeQueryPlanner
{
    internal static EveNativeGraphAdmissionResult Create(EveFitInstancePlan plan,
        EveNativeEffectSelection[] selections, StaticAttributeQuery[] queries,
        List<EveDeclarativeEffectPlan> expansions, List<EveDeclarativeSemanticBinding> bindings,
        List<EveNativeEdgeSource> edges, AttributeGraph graph, CompiledAttributeGraph compiled)
    {
        var items = plan.Instances.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var definitions = plan.Definitions.ToDictionary(d => d.Record.Id);
        var targets = edges.GroupBy(e => new AttributeKey(e.Edge.TargetId, e.Edge.TargetAttribute))
            .ToDictionary(g => g.Key, g => (IReadOnlyList<EveNativeEdgeSource>)Array.AsReadOnly(g.ToArray()));
        var preparations = new EveNativeQueryPreparation[queries.Length];
        var roots = new List<AttributeKey>();
        var indices = new List<int>();
        var unsupported = -1;
        for (var i = 0; i < queries.Length; i++)
        {
            var query = queries[i];
            items.TryGetValue(query.ItemId, out var item);
            definitions.TryGetValue(query.AttributeId, out var definition);
            targets.TryGetValue(query.Key, out var modifiers);
            var hasExplicit = item?.Attributes.ContainsKey(query.AttributeId) == true;
            StaticQueryStatus? status = item is null ? StaticQueryStatus.UnknownItem
                : definition is null ? StaticQueryStatus.UnknownAttribute
                : hasExplicit || modifiers is not null ? null
                : definition.DefaultValue is null ? StaticQueryStatus.MissingValue
                : query.AllowDeclaredDefault ? null : StaticQueryStatus.DefaultNotAllowed;
            var origin = hasExplicit ? item!.Attributes[query.AttributeId].Origin
                : definition?.DefaultValue is not null ? "declared_dogma_default" : null;
            var location = $"queries[{i}]";
            if (status is null && unsupported < 0)
            {
                roots.Add(query.Key);
                var candidate = DogmaProgramCompiler.Compile(graph, roots);
                if (candidate.Compiled) { compiled = candidate.Value!; indices.Add(i); }
                else
                {
                    roots.RemoveAt(roots.Count - 1);
                    if (candidate.Error is not (GraphError.UnsupportedCycle or GraphError.UnsupportedQueryDepth))
                        return new(null, new(EveNativeGraphFailure.Graph, "graph",
                            GraphError: candidate.Error, Location: candidate.Location), bindings.AsReadOnly());
                    unsupported = i;
                    status = candidate.Error == GraphError.UnsupportedCycle
                        ? StaticQueryStatus.UnsupportedCycle : StaticQueryStatus.UnsupportedQueryDepth;
                    location = candidate.Location;
                }
            }
            preparations[i] = new(query, definition, item, origin,
                modifiers ?? Array.Empty<EveNativeEdgeSource>(), status, location);
        }
        var queryPlan = new AdmittedEveNativeQuery(plan, Array.AsReadOnly(selections), Array.AsReadOnly(queries),
            expansions.AsReadOnly(), bindings.AsReadOnly(), preparations, compiled, indices.ToArray(), unsupported,
            EveNativeGraphIdentity.Selections(selections), graph, edges);
        return new(queryPlan, null, queryPlan.SemanticBindings);
    }
}

public sealed partial class AdmittedEveNativeQuery
{
    private readonly EveNativeQueryPreparation[] preparations;
    private readonly CompiledAttributeGraph compiled;
    private readonly int[] rootIndices;
    private readonly int unsupported;
    private readonly IReadOnlyList<EveNativeEdgeSource> edges;

    internal AdmittedEveNativeQuery(EveFitInstancePlan plan, IReadOnlyList<EveNativeEffectSelection> selections,
        IReadOnlyList<StaticAttributeQuery> queries, IReadOnlyList<EveDeclarativeEffectPlan> expansions,
        IReadOnlyList<EveDeclarativeSemanticBinding> bindings, EveNativeQueryPreparation[] preparations,
        CompiledAttributeGraph compiled, int[] rootIndices, int unsupported, string selectionSha256,
        AttributeGraph graph, List<EveNativeEdgeSource> edges)
    {
        InstancePlan = plan; Selections = selections; Queries = queries; Expansions = expansions;
        SemanticBindings = bindings; this.preparations = preparations; this.compiled = compiled;
        this.rootIndices = rootIndices; this.unsupported = unsupported; SelectionSha256 = selectionSha256;
        this.edges = edges.AsReadOnly();
        GraphSha256 = EveNativeGraphIdentity.Graph(this, graph, edges);
    }

    public string RuleVersion => "native-explicit-graph-v1";
    public EveFitInstancePlan InstancePlan { get; }
    public IReadOnlyList<EveNativeEffectSelection> Selections { get; }
    public IReadOnlyList<StaticAttributeQuery> Queries { get; }
    public IReadOnlyList<EveDeclarativeEffectPlan> Expansions { get; }
    public IReadOnlyList<EveDeclarativeSemanticBinding> SemanticBindings { get; }
    public string InputSha256 => InstancePlan.InputSha256;
    public EveStaticDataBinding Binding => InstancePlan.Binding;
    public string SubsetSha256 => InstancePlan.SubsetSha256;
    public string SourceManifestSha256 => InstancePlan.SourceManifestSha256;
    public string SelectionSha256 { get; }
    public string GraphSha256 { get; }

    public EveNativeQueryEvaluation Evaluate()
    {
        var state = compiled.CreateState();
        return ReadInitialEvaluation(state.FaultOf, state.Get);
    }

    private EveNativeQueryEvaluation ReadInitialEvaluation(Func<int, AttributeFault> faultOf,
        Func<int, double> get, Action<int, int, int, EveNativeQueryValue>? read = null)
    {
        var results = new EveNativeQueryValue[preparations.Length];
        for (var i = 0; i < results.Length; i++)
            results[i] = Result(i, preparations[i].Status ?? StaticQueryStatus.NotEvaluated, null, AttributeFault.None);
        var completed = new List<int>();
        var firstFault = -1;
        for (var root = 0; root < rootIndices.Length; root++)
        {
            var index = rootIndices[root];
            var slot = compiled.RootSlot(root);
            var fault = faultOf(slot);
            if (fault != AttributeFault.None)
            {
                firstFault = index;
                results[index] = Result(index, fault == AttributeFault.DefaultMissing
                    ? StaticQueryStatus.MissingValue : StaticQueryStatus.ArithmeticFault, null, fault);
                read?.Invoke(index, root, slot, results[index]);
                break;
            }
            results[index] = Result(index, StaticQueryStatus.Success, get(slot), AttributeFault.None);
            read?.Invoke(index, root, slot, results[index]);
            completed.Add(index);
        }
        if (firstFault >= 0)
            for (var i = firstFault + 1; i < results.Length; i++)
                if (preparations[i].Status is null or StaticQueryStatus.UnsupportedCycle
                    or StaticQueryStatus.UnsupportedQueryDepth)
                    results[i] = Result(i, StaticQueryStatus.NotEvaluated, null, AttributeFault.None);
        return new(Array.AsReadOnly(results), completed.AsReadOnly(), firstFault, unsupported);
    }

    private EveNativeQueryValue Result(int i, StaticQueryStatus status, double? value, AttributeFault fault)
    {
        var p = preparations[i];
        return new(i, p.Query, status, value, fault, p.Location, p.Definition, p.Item, p.Origin, p.Modifiers);
    }
}
