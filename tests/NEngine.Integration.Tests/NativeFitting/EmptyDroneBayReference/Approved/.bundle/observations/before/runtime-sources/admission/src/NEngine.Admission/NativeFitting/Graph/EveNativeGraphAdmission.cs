using NEngine.Admission.EveStaticData;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public static class EveNativeGraphAdmission
{
    public static EveNativeGraphAdmissionResult Compile(EveFitInstancePlan instances, AdmittedEveStaticData data,
        IReadOnlyList<EveNativeEffectSelection> orderedSelections, IReadOnlyList<StaticAttributeQuery> orderedQueries)
        => CompileCore(instances, data, orderedSelections, orderedQueries, null);

    /// <summary>Consume exact admitted expansions from this instance plan, without re-running effect rules.</summary>
    public static EveNativeGraphAdmissionResult CompileExpanded(EveFitInstancePlan instances,
        AdmittedEveStaticData data,
        IReadOnlyList<EveDeclarativeEffectPlan> orderedExpansions, IReadOnlyList<StaticAttributeQuery> orderedQueries)
        => CompileExpandedCore(instances, data, orderedExpansions, orderedQueries, null);

    public static EveNativeGraphAdmissionResult CompileExpandedQualified(EveFitInstancePlan instances,
        AdmittedEveStaticData data, IReadOnlyList<EveDeclarativeEffectPlan> orderedExpansions,
        IReadOnlyList<StaticAttributeQuery> orderedQueries, AdmittedEveNativeQualificationRootPlan rootPlan)
    {
        if (rootPlan is null || !ReferenceEquals(rootPlan.InstancePlan, instances))
            return new(null, new(EveNativeGraphFailure.DataBinding, "rootPlan"), []);
        return CompileExpandedCore(instances, data, orderedExpansions, orderedQueries, rootPlan);
    }

    private static EveNativeGraphAdmissionResult CompileExpandedCore(EveFitInstancePlan instances,
        AdmittedEveStaticData data, IReadOnlyList<EveDeclarativeEffectPlan> orderedExpansions,
        IReadOnlyList<StaticAttributeQuery> orderedQueries, AdmittedEveNativeQualificationRootPlan? rootPlan)
    {
        if (orderedExpansions is null)
            return new(null, new(EveNativeGraphFailure.Selections, "selections"), []);
        if (orderedExpansions.Count > 256)
            return new(null, new(EveNativeGraphFailure.Budget, "selections"), []);
        var owned = new EveDeclarativeEffectPlan[orderedExpansions.Count];
        var selections = new EveNativeEffectSelection[owned.Length];
        for (var i = 0; i < owned.Length; i++)
        {
            var expansion = orderedExpansions[i];
            if (expansion is null || !ReferenceEquals(expansion.InstancePlan, instances))
                return new(null, new(EveNativeGraphFailure.DataBinding, $"expansions[{i}]", i), []);
            owned[i] = expansion;
            selections[i] = new(expansion.SourceId, expansion.EffectId);
        }
        return CompileCore(instances, data, selections, orderedQueries, owned, rootPlan);
    }

    private static EveNativeGraphAdmissionResult CompileCore(EveFitInstancePlan instances, AdmittedEveStaticData data,
        IReadOnlyList<EveNativeEffectSelection> orderedSelections, IReadOnlyList<StaticAttributeQuery> orderedQueries,
        EveDeclarativeEffectPlan[]? provided, AdmittedEveNativeQualificationRootPlan? rootPlan = null)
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
        var selected = new HashSet<(EveNativeEffectSelection Selection, bool PilotMissileDamage)>();
        for (var i = 0; i < selections.Length; i++)
        {
            var selection = orderedSelections[i];
            if (selection is null || string.IsNullOrWhiteSpace(selection.SourceId)
                || selection.EffectId <= 0 || !selected.Add((selection, provided?[i].IsPilotMissileDamage == true)))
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
            EveDeclarativeEffectPlan expansion;
            if (provided is null)
            {
                var result = EveDeclarativeEffectExpansion.Compile(instances, data,
                    selection.SourceId, selection.EffectId);
                bindings.AddRange(result.SemanticBindings);
                if (!result.Succeeded)
                    return Fail(new(EveNativeGraphFailure.Effect, $"selections[{i}]", i, result.Error));
                expansion = result.Expansion!;
            }
            else
            {
                expansion = provided[i];
                bindings.AddRange(expansion.SemanticBindings);
            }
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
                e.Edge.PenaltyEligible, e.Edge.PenaltyGroup, e.Edge.BoundFormula)).ToArray());
        return EveNativeQueryPlanner.Create(instances, selections, queries, expansions, bindings, edges,
            graph, rootPlan);
    }
}
