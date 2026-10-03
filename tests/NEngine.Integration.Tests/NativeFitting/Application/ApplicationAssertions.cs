using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Application;

internal static class ApplicationAssertions
{
    internal static void Provenance(EveOrdinaryEffectApplicationPlan plan)
    {
        var instances = plan.InstancePlan;
        Assert.Equal(instances.Binding, plan.Binding);
        Assert.Equal(instances.InputSha256, plan.InputSha256);
        Assert.Equal(instances.SubsetSha256, plan.SubsetSha256);
        Assert.Equal(instances.SourceManifestSha256, plan.SourceManifestSha256);
        Assert.Equal(instances.Instances.Count, plan.InstanceCoverage.Count);
        var ordinal = 0;
        for (var n = 0; n < instances.Instances.Count; n++)
        {
            var item = instances.Instances[n]; var coverage = plan.InstanceCoverage[n];
            Assert.Equal(n, coverage.InstanceOrdinal); Assert.Same(item, coverage.Instance);
            Assert.Same(instances.DeclaredStates.SingleOrDefault(s => s.InstanceId == item.Id),
                coverage.DeclaredState);
            var dogma = plan.Data.TypeDogma.SingleOrDefault(d => d.Record.Id == item.TypeId);
            Assert.Same(dogma?.Record, coverage.TypeDogmaSource);
            if (item.TypeId == 0)
            {
                Assert.Equal(EveOrdinaryInstanceState.PilotSkipped, coverage.State);
                Assert.Null(coverage.DeclaredState); Assert.Null(item.TypeSource);
                Assert.All(item.Attributes.Values, value => Assert.NotEmpty(value.Source.Sources));
                continue;
            }
            plan.Data.TryGetRecord(EveStaticTable.Groups, item.GroupId, out var group);
            plan.Data.TryGetRecord(EveStaticTable.Categories, item.CategoryId, out var category);
            Assert.Same(group, coverage.GroupSource); Assert.Same(category, coverage.CategorySource);
            Assert.NotEmpty(item.TypeSource!.Sources);
            if (dogma is null)
            { Assert.Equal(EveOrdinaryInstanceState.TypeDogmaMissing, coverage.State); continue; }
            Assert.Equal(dogma.Effects.Count == 0 ? EveOrdinaryInstanceState.EmptyEffects
                : EveOrdinaryInstanceState.HasEffects, coverage.State);
            for (var e = 0; e < dogma.Effects.Count; e++)
            {
                var effect = plan.Coverage[ordinal++];
                Assert.Equal(n, effect.InstanceOrdinal); Assert.Equal(e, effect.EffectOrdinal);
                Assert.Same(item, effect.Instance); Assert.Same(coverage.DeclaredState, effect.DeclaredState);
                Assert.Same(dogma.Effects[e], effect.Reference); Assert.Same(dogma.Record, effect.TypeDogmaSource);
                Assert.Same(group, effect.GroupSource); Assert.Same(category, effect.CategorySource);
                Assert.Same(plan.Data.Effects.Single(x => x.Record.Id == effect.Reference.EffectId), effect.Effect);
                Assert.NotEmpty(effect.TypeDogmaSource.Sources); Assert.NotEmpty(effect.Effect.Record.Sources);
            }
        }
        Assert.Equal(ordinal, plan.Coverage.Count);
        foreach (var selection in plan.Selections)
        {
            var coverage = plan.Coverage.Single(c => c.InstanceOrdinal == selection.InstanceOrdinal
                && c.EffectOrdinal == selection.EffectOrdinal);
            Assert.Equal(coverage.Instance.Id, selection.SourceId);
            Assert.Equal(coverage.Reference.EffectId, selection.EffectId);
            Assert.Same(coverage.Effect.Record, selection.Expansion.EffectSource);
            Assert.Equal(instances.InputSha256, selection.Expansion.InputSha256);
            Assert.Equal(plan.Binding, selection.Expansion.Binding);
            Assert.Equal(plan.SubsetSha256, selection.Expansion.SubsetSha256);
            Assert.Equal(plan.SourceManifestSha256, selection.Expansion.SourceManifestSha256);
        }
    }
}
