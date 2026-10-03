using NEngine.Admission.EveStaticData;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public static class EveNativeGraphAdmission
{
    public static EveNativeGraphAdmissionResult Compile(EveFitInstancePlan instances, AdmittedEveStaticData data,
        IReadOnlyList<EveNativeEffectSelection> orderedSelections, IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        var bindings = new List<EveDeclarativeSemanticBinding>();
        EveNativeGraphAdmissionResult Fail(EveNativeGraphError error) => new(null, error, bindings.AsReadOnly());
        if (instances is null || data is null || instances.Binding != data.Binding
            || instances.SubsetSha256 != data.SubsetSha256
            || instances.SourceManifestSha256 != data.SourceManifestSha256)
            return Fail(new(EveNativeGraphFailure.DataBinding, "data"));
        if (orderedSelections is null) return Fail(new(EveNativeGraphFailure.Selections, "selections"));
        if (orderedSelections.Count > 256) return Fail(new(EveNativeGraphFailure.Budget, "selections"));
        var selections = new EveNativeEffectSelection[orderedSelections.Count];
        var selected = new HashSet<EveNativeEffectSelection>();
        for (var i = 0; i < selections.Length; i++)
        {
            var selection = orderedSelections[i];
            if (selection is null || string.IsNullOrWhiteSpace(selection.SourceId)
                || selection.EffectId <= 0 || !selected.Add(selection))
                return Fail(new(EveNativeGraphFailure.Selections, $"selections[{i}]", i));
            selections[i] = selection;
        }
        if (orderedQueries is null) return Fail(new(EveNativeGraphFailure.Queries, "queries"));
        if (orderedQueries.Count is < 1 or > 256) return Fail(new(EveNativeGraphFailure.Budget, "queries"));
        var queries = new StaticAttributeQuery[orderedQueries.Count];
        var queried = new HashSet<AttributeKey>();
        for (var i = 0; i < queries.Length; i++)
        {
            var query = orderedQueries[i];
            if (query is null || string.IsNullOrWhiteSpace(query.ItemId)
                || query.AttributeId <= 0 || !queried.Add(query.Key))
                return Fail(new(EveNativeGraphFailure.Queries, $"queries[{i}]"));
            queries[i] = query;
        }
        var expansions = new List<EveDeclarativeEffectPlan>();
        var edges = new List<EveNativeEdgeSource>();
        for (var i = 0; i < selections.Length; i++)
        {
            var selection = selections[i];
            var result = EveDeclarativeEffectExpansion.Compile(instances, data, selection.SourceId, selection.EffectId);
            bindings.AddRange(result.SemanticBindings);
            if (!result.Succeeded)
                return Fail(new(EveNativeGraphFailure.Effect, $"selections[{i}]", i, result.Error));
            var expansion = result.Expansion!;
            if (expansion.State == EveDeclarativeEffectState.RequiresAdapter)
                return Fail(new(EveNativeGraphFailure.RequiresAdapter, $"selections[{i}]", i));
            if (edges.Count + expansion.Edges.Count > 50000)
                return Fail(new(EveNativeGraphFailure.Budget, $"selections[{i}]", i));
            expansions.Add(expansion);
            foreach (var edge in expansion.Edges) edges.Add(new(i, selection, expansion.EffectSource, edge));
        }
        var graph = new AttributeGraph(instances.Definitions.Select(d => new AttributeDefinition(
            d.Record.Id, d.DefaultValue, d.Stackable, d.MinAttributeId, d.MaxAttributeId)).ToArray(),
            instances.Instances.Select(item => new AttributeItem(item.Id,
                item.Attributes.ToDictionary(v => v.Key, v => v.Value.Value))).ToArray(),
            edges.Select(e => new AttributeModifier(e.Edge.Id, new(e.Edge.SourceId, e.Edge.SourceAttribute),
                new(e.Edge.TargetId, e.Edge.TargetAttribute), (ModifierOperation)e.Edge.Operation,
                e.Edge.PenaltyEligible, e.Edge.PenaltyGroup)).ToArray());
        var validated = DogmaProgramCompiler.Compile(graph, Array.Empty<AttributeKey>());
        if (!validated.Compiled)
            return Fail(new(EveNativeGraphFailure.Graph, "graph", GraphError: validated.Error,
                Location: validated.Location));
        return EveNativeQueryPlanner.Create(instances, selections, queries, expansions, bindings, edges,
            graph, validated.Value!);
    }
}
