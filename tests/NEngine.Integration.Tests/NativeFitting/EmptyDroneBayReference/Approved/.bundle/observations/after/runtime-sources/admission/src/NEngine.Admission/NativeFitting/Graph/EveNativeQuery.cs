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
        List<EveNativeEdgeSource> edges, AttributeGraph graph,
        AdmittedEveNativeQualificationRootPlan? rootPlan = null)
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
            if (status is null) { roots.Add(query.Key); indices.Add(i); }
            preparations[i] = new(query, definition, item, origin,
                modifiers ?? Array.Empty<EveNativeEdgeSource>(), status, location);
        }
        var sources = rootPlan?.Roots.Select(r => new EveNativeQualificationSource(items[r.ItemId],
            definitions[r.AttributeId], definitions[r.AttributeId].UnitId is int unit
                ? plan.Data.Units.Single(u => u.Record.Id == unit) : null,
            targets.GetValueOrDefault(r.Key) ?? Array.Empty<EveNativeEdgeSource>())).ToArray() ?? [];
        if (rootPlan?.ReloadSpans.Count > 0)
        {
            var conditional = DogmaProgramCompiler.CompileConditionalPrefix(graph,
                rootPlan.Roots.Select(r => r.Key).ToArray(), roots);
            if (conditional.Value is null)
                return new(null, new(EveNativeGraphFailure.Graph, "graph", GraphError: conditional.Error,
                    Location: conditional.Location), bindings.AsReadOnly());
            var query = new AdmittedEveNativeQuery(plan, Array.AsReadOnly(selections), Array.AsReadOnly(queries),
                expansions.AsReadOnly(), bindings.AsReadOnly(), preparations, conditional.Value, indices.ToArray(),
                EveNativeGraphIdentity.Selections(selections), graph, edges, rootPlan, sources);
            return new(query, null, query.SemanticBindings);
        }
        var prefix = DogmaProgramCompiler.CompileSegmentedPrefix(graph,
            rootPlan?.Roots.Select(r => r.Key).ToArray() ?? [], roots);
        if (prefix.Value is null)
            return new(null, new(EveNativeGraphFailure.Graph, "graph", GraphError: prefix.Error,
                Location: prefix.Location), bindings.AsReadOnly());
        var compiled = prefix.Value;
        if (prefix.StoppedSegment == GraphRootSegment.User)
        {
            unsupported = indices[prefix.StoppedRootIndex];
            preparations[unsupported] = preparations[unsupported] with
            {
                Status = prefix.Error == GraphError.UnsupportedCycle
                    ? StaticQueryStatus.UnsupportedCycle : StaticQueryStatus.UnsupportedQueryDepth,
                Location = prefix.Location,
            };
            indices.RemoveRange(prefix.StoppedRootIndex, indices.Count - prefix.StoppedRootIndex);
        }
        if (prefix.StoppedSegment == GraphRootSegment.Qualification) indices.Clear();
        var queryPlan = new AdmittedEveNativeQuery(plan, Array.AsReadOnly(selections), Array.AsReadOnly(queries),
            expansions.AsReadOnly(), bindings.AsReadOnly(), preparations, compiled, indices.ToArray(), unsupported,
            EveNativeGraphIdentity.Selections(selections), graph, edges, rootPlan, prefix,
            sources);
        return new(queryPlan, null, queryPlan.SemanticBindings);
    }
}

public sealed partial class AdmittedEveNativeQuery
{
    private readonly EveNativeQueryPreparation[] preparations;
    private readonly CompiledAttributeGraph? compiled;
    private readonly ConditionalPrefixDescriptor? conditional;
    private readonly int[] rootIndices;
    private readonly int unsupported;
    private readonly IReadOnlyList<EveNativeEdgeSource> edges;

    internal AdmittedEveNativeQuery(EveFitInstancePlan plan, IReadOnlyList<EveNativeEffectSelection> selections,
        IReadOnlyList<StaticAttributeQuery> queries, IReadOnlyList<EveDeclarativeEffectPlan> expansions,
        IReadOnlyList<EveDeclarativeSemanticBinding> bindings, EveNativeQueryPreparation[] preparations,
        CompiledAttributeGraph compiled, int[] rootIndices, int unsupported, string selectionSha256,
        AttributeGraph graph, List<EveNativeEdgeSource> edges)
        : this(plan, selections, queries, expansions, bindings, preparations, compiled, null,
            rootIndices, unsupported, selectionSha256, graph, edges) { }

    private AdmittedEveNativeQuery(EveFitInstancePlan plan, IReadOnlyList<EveNativeEffectSelection> selections,
        IReadOnlyList<StaticAttributeQuery> queries, IReadOnlyList<EveDeclarativeEffectPlan> expansions,
        IReadOnlyList<EveDeclarativeSemanticBinding> bindings, EveNativeQueryPreparation[] preparations,
        CompiledAttributeGraph? compiled, ConditionalPrefixDescriptor? conditional, int[] rootIndices,
        int unsupported, string selectionSha256, AttributeGraph graph, List<EveNativeEdgeSource> edges)
    {
        InstancePlan = plan; Selections = selections; Queries = queries; Expansions = expansions;
        SemanticBindings = bindings; this.preparations = preparations; this.compiled = compiled;
        this.conditional = conditional;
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

    /// <summary>Drain raw qualification reads, then read users; this does not apply business rules.</summary>
    public EveNativeQueryEvaluation Evaluate()
    {
        RejectConditionalDrain();
        var session = BeginQualifiedEvaluation();
        while (session.HasNextQualificationRoot) session.ReadNextQualificationRoot();
        return session.CompleteUserEvaluation(true);
    }

    private EveNativeQueryEvaluation ReadInitialEvaluation(Func<int, AttributeFault> faultOf,
        Func<int, double> get, Action<int, int, int, EveNativeQueryValue>? read = null, bool release = true)
    {
        var results = new EveNativeQueryValue[preparations.Length];
        for (var i = 0; i < results.Length; i++)
            results[i] = Result(i, preparations[i].Status ?? StaticQueryStatus.NotEvaluated, null, AttributeFault.None);
        var completed = new List<int>();
        var firstFault = -1;
        if (!release)
        {
            for (var i = 0; i < results.Length; i++)
                if (preparations[i].Status is null or StaticQueryStatus.UnsupportedCycle
                    or StaticQueryStatus.UnsupportedQueryDepth)
                    results[i] = Result(i, StaticQueryStatus.NotEvaluated, null, AttributeFault.None);
            return new(Array.AsReadOnly(results), completed.AsReadOnly(), -1, unsupported);
        }
        for (var root = 0; root < rootIndices.Length; root++)
        {
            var index = rootIndices[root];
            var slot = compiled!.RootSlot(root);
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
