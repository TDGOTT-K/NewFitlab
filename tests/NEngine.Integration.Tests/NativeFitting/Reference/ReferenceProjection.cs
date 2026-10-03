using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Reference;

internal static class ReferenceProjection
{
    // Identity matching is explicit; sequence checks separately preserve declaration/edge/root order.
    internal static void Instances(FrozenFitReference reference, EveFittingGraphSnapshot snapshot,
        EveFitInstancePlan plan)
    {
        var full = reference.Definitions;
        Assert.Equal(full.Keys.Order(), plan.Definitions.Select(d => d.Record.Id).Order());
        foreach (var actual in plan.Definitions)
        {
            Definition(full[actual.Record.Id], actual);
            Assert.NotEmpty(actual.Record.Sources);
            if (snapshot.Graph.Definitions.TryGetValue(actual.Record.Id, out var visible))
                Definition(visible, actual);
        }
        Assert.Subset(full.Keys.ToHashSet(), snapshot.Graph.Definitions.Keys.ToHashSet());
        Assert.Equal(snapshot.Graph.Items.Select(i => i.Id), plan.Instances.Select(i => i.Id));
        var instances = plan.Instances.ToDictionary(i => i.Id, StringComparer.Ordinal);
        foreach (var expected in snapshot.Graph.Items)
        {
            var actual = instances[expected.Id];
            Assert.Equal(expected.TypeId, actual.TypeId); Assert.Equal(expected.GroupId, actual.GroupId);
            Assert.Equal(expected.CategoryId, actual.CategoryId); Assert.Equal(expected.OwnerId, actual.OwnerId);
            Assert.Equal(expected.ShipId, actual.ShipId); Assert.Equal(expected.LocationId, actual.LocationId);
            Assert.Equal(expected.OtherId, actual.OtherId); Assert.Equal(expected.Online, actual.Online);
            Assert.Equal(expected.Overheated, actual.Overheated);
            Assert.Equal(expected.RequiredSkills.OrderBy(p => p.Key), actual.RequiredSkills.OrderBy(p => p.Key));
            Assert.Equal(expected.Attributes.Keys.Order(), actual.Attributes.Keys.Order());
            foreach (var (id, value) in expected.Attributes)
            {
                StaticDataFixture.Bits(value.Value, actual.Attributes[id].Value);
                Assert.Equal(value.Origin, actual.Attributes[id].Origin);
                Assert.NotEmpty(actual.Attributes[id].Source.Sources);
                Assert.Contains(id, snapshot.Graph.Definitions.Keys);
            }
        }
        // Bounds and every edge/formula dependency must survive; no intersect-and-drop comparison.
        foreach (var d in snapshot.Graph.Definitions.Values)
            foreach (var bound in new[] { d.MinAttributeId, d.MaxAttributeId })
                if (bound is int id) Assert.Contains(id, snapshot.Graph.Definitions.Keys);
        foreach (var edge in snapshot.Graph.Modifiers)
        {
            Assert.Contains(edge.SourceAttribute, snapshot.Graph.Definitions.Keys);
            Assert.Contains(edge.TargetAttribute, snapshot.Graph.Definitions.Keys);
            if (edge.Formula is { } formula) FormulaReferences(formula, snapshot.Graph);
        }
        foreach (var key in snapshot.EvaluationKeys)
            Assert.Contains(FrozenFitReference.Root(key).AttributeId, snapshot.Graph.Definitions.Keys);
    }

    private static void Definition(DogmaAttribute expected, NEngine.Admission.EveStaticData.EveAttributeMetadata actual)
    {
        Assert.Equal(expected.Id, actual.Record.Id); Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.UnitId, actual.UnitId); Assert.Equal(expected.Stackable, actual.Stackable);
        StaticDataFixture.Bits(expected.DefaultValue, actual.DefaultValue);
        Assert.Equal(expected.MinAttributeId, actual.MinAttributeId);
        Assert.Equal(expected.MaxAttributeId, actual.MaxAttributeId);
    }

    private static void FormulaReferences(DogmaFormula formula, DogmaGraph graph)
    {
        if (formula.AttributeId is int id) Assert.Contains(id, graph.Definitions.Keys);
        if (formula.ItemId is { } item) Assert.Contains(graph.Items, i => i.Id == item);
        foreach (var child in formula.Arguments) FormulaReferences(child, graph);
    }

    internal static void Edges(EveFittingGraphSnapshot snapshot, AdmittedEveNativeQuery query)
    {
        var edges = query.Expansions.SelectMany(e => e.Edges).ToArray();
        Assert.Equal(snapshot.Graph.Modifiers.Select(e => e.Id), edges.Select(e => e.Id));
        for (var i = 0; i < edges.Length; i++)
        {
            var expected = snapshot.Graph.Modifiers[i]; var actual = edges[i];
            Assert.Equal(expected.SourceId, actual.SourceId);
            Assert.Equal(expected.SourceAttribute, actual.SourceAttribute);
            Assert.Equal(expected.TargetId, actual.TargetId);
            Assert.Equal(expected.TargetAttribute, actual.TargetAttribute);
            Assert.Equal(expected.Operation, actual.Operation);
            Assert.Equal(expected.PenaltyEligible, actual.PenaltyEligible);
            Assert.Equal(expected.EffectId, actual.EffectId); Assert.Equal(expected.PenaltyGroup, actual.PenaltyGroup);
            Formula(expected.Formula, actual.Formula);
        }
    }

    internal static void Formula(DogmaFormula? expected, object? actual)
    {
        if (expected is null) { Assert.Null(actual); return; }
        var formula = Assert.IsType<NEngine.Dogma.AttributeFormula>(actual);
        Assert.Equal("reference", expected.Operation);
        Assert.Equal(NEngine.Kernel.Attributes.FormulaOp.Slot, formula.Operation);
        StaticDataFixture.Bits(expected.Constant, formula.Constant);
        Assert.Equal(expected.ItemId, formula.Reference?.Item);
        Assert.Equal(expected.AttributeId, formula.Reference?.Attribute);
        Assert.Equal(expected.RequirePositive, formula.RequirePositive);
        Assert.Equal(expected.Arguments.Count, formula.Arguments?.Count ?? 0);
        for (var i = 0; i < expected.Arguments.Count; i++)
            Formula(expected.Arguments[i], formula.Arguments![i]);
    }

    internal static void Roots(FrozenQualification reference, AdmittedEveNativeQuery query)
    {
        var result = query.Evaluate();
        Assert.Equal(-1, result.FirstFaultIndex); Assert.Equal(-1, result.UnsupportedQueryIndex);
        Assert.Equal(query.Queries.Count, result.Results.Count);
        Assert.Equal(Enumerable.Range(0, query.Queries.Count), result.CompletedRootIndices);
        for (var i = 0; i < result.Results.Count; i++)
        {
            var actual = result.Results[i]; var root = query.Queries[i];
            var key = root.ItemId + "/" + root.AttributeId;
            Assert.Contains(key, reference.Snapshot!.EvaluationKeys);
            var expected = reference.BaseTraces![key];
            Assert.Equal(i, actual.RequestIndex); Assert.Equal(root, actual.Query);
            Assert.Equal(StaticQueryStatus.Success, actual.Status);
            Assert.Equal(NEngine.Kernel.Attributes.AttributeFault.None, actual.Fault);
            Assert.Equal(expected.Origin, actual.Origin);
            Assert.Equal(expected.AttributeId, actual.Definition!.Record.Id);
            Assert.Equal(expected.Name, actual.Definition.Name);
            Assert.Equal(expected.UnitId, actual.Definition.UnitId);
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Value), actual.ValueBits);
        }
    }
}
