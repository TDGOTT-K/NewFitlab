using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.NativeFitting.Reference;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary;

internal static class OrdinaryAssertions
{
    internal static void Identity(EveFitInstanceResult instances, EveOrdinaryEffectResult application,
        AdmittedEveNativeQuery query)
    {
        Assert.Null(instances.Error); Assert.Null(application.Error); Assert.Empty(application.StateDiagnostics);
        var plan = Assert.IsType<EveOrdinaryEffectPlan>(application.Plan);
        Assert.Same(instances.Plan, plan.InstancePlan); Assert.Same(instances.Plan, query.InstancePlan);
        Assert.Equal(plan.Expansions.Count, query.Expansions.Count);
        for (var i = 0; i < plan.Expansions.Count; i++)
        {
            Assert.Same(plan.Expansions[i], query.Expansions[i]);
            Assert.Equal(instances.Plan!.InputSha256, query.Expansions[i].InputSha256);
            Assert.Same(instances.Plan.Binding, query.Expansions[i].Binding);
        }
        Assert.Equal(application.SemanticBindings.Count, query.SemanticBindings.Count);
        for (var i = 0; i < application.SemanticBindings.Count; i++)
            Assert.Same(application.SemanticBindings[i], query.SemanticBindings[i]);
        for (var i = 0; i < application.Coverage.Count; i++)
            Assert.Same(application.Coverage[i], plan.Coverage[i]);
        Coverage(instances.Plan!, application); Pending(instances.Plan!);
    }

    internal static void Coverage(EveFitInstancePlan instances, EveOrdinaryEffectResult application)
    {
        var ordinal = 0;
        for (var i = 0; i < instances.Instances.Count; i++)
        {
            var item = instances.Instances[i];
            var dogma = instances.Data.TypeDogma.SingleOrDefault(d => d.Record.Id == item.TypeId);
            if (item.TypeId == 0 || dogma is null) continue;
            for (var j = 0; j < dogma.Effects.Count; j++)
            {
                var row = application.Coverage[ordinal++]; var effect = dogma.Effects[j];
                Assert.Equal(i, row.InstanceOrdinal); Assert.Equal(j, row.EffectOrdinal);
                Assert.Equal(item.Id, row.SourceId); Assert.Equal(item.TypeId, row.TypeId);
                Assert.Equal(item.GroupId, row.GroupId); Assert.Equal(item.CategoryId, row.CategoryId);
                Assert.Equal(item.Online, row.Online); Assert.Equal(item.Overheated, row.Overheated);
                Assert.Equal(effect.EffectId, row.EffectId); Assert.Equal(effect.IsDefault, row.IsDefault);
                Assert.Same(dogma.Record, row.TypeDogmaSource);
                var metadata = instances.Data.Effects.Single(e => e.Record.Id == effect.EffectId);
                Assert.Same(metadata.Record, row.EffectSource);
                Assert.Equal(metadata.Name, row.Name); Assert.Equal(metadata.CategoryId, row.EffectCategoryId);
                Assert.Same(instances.DeclaredStates.SingleOrDefault(s => s.InstanceId == item.Id), row.DeclaredState);
            }
        }
        Assert.Equal(ordinal, application.Coverage.Count);
    }

    // Compare the returned Host evaluation, not a second evaluation substituted for the result under test.
    internal static void FrozenValues(FrozenQualification expected, IReadOnlyList<StaticAttributeQuery> roots,
        EveNativeQueryEvaluation actual)
    {
        Assert.Equal(-1, actual.FirstFaultIndex); Assert.Equal(-1, actual.UnsupportedQueryIndex);
        Assert.Equal(roots.Count, actual.Results.Count);
        Assert.Equal(Enumerable.Range(0, roots.Count), actual.CompletedRootIndices);
        for (var i = 0; i < roots.Count; i++)
        {
            var value = actual.Results[i]; var root = roots[i];
            var key = root.ItemId + "/" + root.AttributeId;
            Assert.Contains(key, expected.Snapshot!.EvaluationKeys);
            var trace = expected.BaseTraces![key];
            Assert.Equal(i, value.RequestIndex); Assert.Equal(root, value.Query);
            Assert.Equal(StaticQueryStatus.Success, value.Status); Assert.Equal(AttributeFault.None, value.Fault);
            Assert.Equal(BitConverter.DoubleToInt64Bits(trace.Value), value.ValueBits);
            Assert.Equal(trace.Origin, value.Origin); Assert.Equal(trace.AttributeId, value.Definition!.Record.Id);
            Assert.Equal(trace.Name, value.Definition.Name); Assert.Equal(trace.UnitId, value.Definition.UnitId);
        }
    }

    internal static void Explanation(EveNativeQueryExplanation explanation)
    {
        foreach (var read in explanation.Reads)
            Assert.Same(explanation.Evaluation.Results[read.RequestIndex], read.Result);
        foreach (var action in explanation.Events.Where(e => e.Modifier is not null))
        {
            var source = action.Modifier!;
            var expansion = explanation.Query.Expansions[source.SelectionIndex];
            Assert.Same(expansion.EffectSource, source.EffectSource);
            Assert.Same(expansion.Edges.Single(e => e.Id == source.Edge.Id), source.Edge);
            if (source.Edge.Formula is not null) Assert.Equal(101, source.EffectSource.Id);
        }
        foreach (var slot in explanation.Slots)
        {
            Assert.Same(explanation.Query.InstancePlan.Instances.Single(i => i.Id == slot.Key.Item), slot.Item);
            Assert.Same(explanation.Query.InstancePlan.Definitions.Single(d => d.Record.Id == slot.Key.Attribute),
                slot.Definition);
        }
    }

    internal static void Pending(EveFitInstancePlan plan)
    {
        Assert.Equal(EveFitPendingStatus.Pending, plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Resources);
    }
}
