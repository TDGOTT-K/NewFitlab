using System;
using System.Collections.Generic;
using System.Linq;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.Static;

internal sealed class StaticQueryPreparation
{
    internal required StaticAttributeQuery Query { get; init; }
    internal required StaticDefinitionMetadata? Definition { get; init; }
    internal required StaticItemMetadata? Item { get; init; }
    internal required string? Origin { get; init; }
    internal required IReadOnlyList<StaticModifierMetadata> Modifiers { get; init; }
    internal StaticQueryStatus? PreStatus { get; set; }
}

internal static class StaticQueryPlanner
{
    internal static StaticAdmissionResult Create(
        StaticSnapshotDocument document,
        IReadOnlyList<StaticAttributeQuery> queries)
    {
        var validated = DogmaProgramCompiler.Compile(document.Graph, Array.Empty<AttributeKey>());
        if (!validated.Compiled)
            return new(null, StaticAdmissionError.GraphInvalid,
                validated.Location.Length == 0 ? validated.Error.ToString() : validated.Location);
        var preparations = new StaticQueryPreparation[queries.Count];
        var roots = new List<AttributeKey>();
        var rootQueries = new List<int>();
        var stopIndex = -1;
        for (var i = 0; i < queries.Count; i++)
        {
            var query = queries[i];
            var key = query.Key;
            document.Metadata.Items.TryGetValue(query.ItemId, out var item);
            document.Metadata.Definitions.TryGetValue(query.AttributeId, out var definition);
            var hasExplicit = item?.Attributes.ContainsKey(query.AttributeId) == true;
            var baseline = document.BaselineKeys.Contains(query.ItemId + "/" + query.AttributeId);
            var modified = document.ModifiersByTarget.ContainsKey(key);
            var status = PrepareStatus(query, item, definition, hasExplicit, baseline, modified);
            var origin = hasExplicit ? item!.Attributes[query.AttributeId].Origin : null;
            var modifiers = document.ModifiersByTarget.TryGetValue(key, out var list)
                ? list
                : Array.Empty<StaticModifierMetadata>();
            preparations[i] = new()
            {
                Query = query,
                Item = item,
                Definition = definition,
                Origin = origin,
                Modifiers = modifiers,
                PreStatus = status,
            };
            if (status is not null) continue;
            if (stopIndex >= 0) continue;
            var candidate = new AttributeKey[roots.Count + 1];
            roots.CopyTo(candidate, 0);
            candidate[^1] = key;
            var result = DogmaProgramCompiler.Compile(document.Graph, candidate);
            if (result.Compiled)
            {
                roots.Add(key);
                rootQueries.Add(i);
                continue;
            }
            if (result.Error is GraphError.UnsupportedCycle or GraphError.UnsupportedQueryDepth)
            {
                stopIndex = i;
                preparations[i].PreStatus = result.Error == GraphError.UnsupportedCycle
                    ? StaticQueryStatus.UnsupportedCycle
                    : StaticQueryStatus.UnsupportedQueryDepth;
                continue;
            }
            return new(null, StaticAdmissionError.GraphInvalid,
                result.Location.Length == 0 ? result.Error.ToString() : result.Location);
        }
        var compiled = roots.Count == 0
            ? validated.Value
            : DogmaProgramCompiler.Compile(document.Graph, roots).Value;
        return new(new AdmittedStaticQuery(document, queries, preparations, compiled,
            rootQueries.ToArray(), stopIndex), StaticAdmissionError.None, "");
    }

    private static StaticQueryStatus? PrepareStatus(
        StaticAttributeQuery query,
        StaticItemMetadata? item,
        StaticDefinitionMetadata? definition,
        bool hasExplicit,
        bool baseline,
        bool modified)
    {
        if (item is null) return StaticQueryStatus.UnknownItem;
        if (definition is null) return StaticQueryStatus.UnknownAttribute;
        if (hasExplicit || baseline || modified) return null;
        if (definition.DefaultValue is not null)
            return query.AllowDeclaredDefault ? null : StaticQueryStatus.DefaultNotAllowed;
        return StaticQueryStatus.MissingValue;
    }
}

public sealed class AdmittedStaticQuery
{
    private readonly IReadOnlyList<StaticAttributeQuery> queries;
    private readonly StaticQueryPreparation[] preparations;
    private readonly CompiledAttributeGraph? compiled;
    private readonly int[] compiledQueryIndices;
    private readonly int unsupportedQueryIndex;

    internal AdmittedStaticQuery(
        StaticSnapshotDocument document,
        IReadOnlyList<StaticAttributeQuery> queries,
        StaticQueryPreparation[] preparations,
        CompiledAttributeGraph? compiled,
        int[] compiledQueryIndices,
        int unsupportedQueryIndex)
    {
        Snapshot = document.Metadata;
        this.queries = Array.AsReadOnly(queries.ToArray());
        this.preparations = preparations;
        this.compiled = compiled;
        this.compiledQueryIndices = compiledQueryIndices;
        this.unsupportedQueryIndex = unsupportedQueryIndex;
    }

    public StaticSnapshotMetadata Snapshot { get; }
    public IReadOnlyList<StaticAttributeQuery> Queries => queries;
    public int UnsupportedQueryIndex => unsupportedQueryIndex;
    public StaticAttributeState CreateState() => new(this, compiled?.CreateState());

    public StaticQueryEvaluation Evaluate() => Evaluate(CreateState());

    public StaticQueryEvaluation Evaluate(StaticAttributeState state)
    {
        if (!ReferenceEquals(state.Owner, this)) throw new ArgumentException("State belongs to another query.");
        state.Settle();
        var results = new StaticQueryResult[queries.Count];
        for (var i = 0; i < results.Length; i++) results[i] = Initial(i);
        var completed = new List<int>(compiledQueryIndices.Length);
        var firstFault = -1;
        if (compiled is not null)
            for (var root = 0; root < compiledQueryIndices.Length; root++)
            {
                var queryIndex = compiledQueryIndices[root];
                if (firstFault >= 0) break;
                var slot = compiled.RootSlot(root);
                var fault = state.Core!.FaultOf(slot);
                if (fault != AttributeFault.None)
                {
                    results[queryIndex] = Result(queryIndex, FaultStatus(fault), fault, null);
                    firstFault = queryIndex;
                    break;
                }
                results[queryIndex] = Result(queryIndex, StaticQueryStatus.Success,
                    AttributeFault.None, state.Core.Get(slot));
                completed.Add(queryIndex);
            }
        if (firstFault >= 0)
            for (var i = firstFault + 1; i < results.Length; i++)
                if (preparations[i].PreStatus is null || preparations[i].PreStatus is
                    StaticQueryStatus.UnsupportedCycle or StaticQueryStatus.UnsupportedQueryDepth)
                    results[i] = Initial(i, StaticQueryStatus.NotEvaluated);
        return new StaticQueryEvaluation(Array.AsReadOnly(results),
            Array.AsReadOnly(completed.ToArray()), firstFault);
    }

    internal AttributeState? CoreState(StaticAttributeState state) => state.Core;

    internal bool TrySlot(AttributeKey key, out int slot)
    {
        if (compiled is null)
        {
            slot = -1;
            return false;
        }
        return compiled.TrySlot(key, out slot);
    }

    private StaticQueryResult Initial(int index, StaticQueryStatus? overrideStatus = null)
    {
        var preparation = preparations[index];
        var status = overrideStatus ?? preparation.PreStatus ?? StaticQueryStatus.NotEvaluated;
        return Result(index, status, AttributeFault.None, null);
    }

    private StaticQueryResult Result(int index, StaticQueryStatus status, AttributeFault fault, double? value)
    {
        var preparation = preparations[index];
        return new(index, preparation.Query, status, value, fault, "queries[" + index + "]",
            preparation.Definition, preparation.Item, preparation.Origin, preparation.Modifiers);
    }

    private static StaticQueryStatus FaultStatus(AttributeFault fault) =>
        fault == AttributeFault.DefaultMissing ? StaticQueryStatus.MissingValue : StaticQueryStatus.ArithmeticFault;
}
