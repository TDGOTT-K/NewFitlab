using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.OnlineResources;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ImperativeSkills;

public sealed class CompleteMissileGraphTests(FrozenFitReference reference) : IClassFixture<FrozenFitReference>
{
    [Theory]
    [InlineData(ReferenceVariant.Original, 111, 503)]
    [InlineData(ReferenceVariant.Offline, 105, 501)]
    [InlineData(ReferenceVariant.Active, 111, 505)]
    [InlineData(ReferenceVariant.Overheated, 112, 505)]
    [InlineData(ReferenceVariant.Reversed, 111, 503)]
    [InlineData(ReferenceVariant.AllActive, 111, 513)]
    [InlineData(ReferenceVariant.AllOverheated, 116, 513)]
    public void AllLegalCaracalGraphsAndEveryObservedRootMatchFrozenReference(ReferenceVariant variant,
        int edges, int roots)
    {
        var bytes = reference.Request("caracal-heavy-example-skills", variant);
        var expected = reference.Qualify(bytes);
        Assert.Null(expected.Rejection); Assert.Empty(expected.Analysis.Errors);
        Assert.Empty(expected.Analysis.Warnings); Assert.True(expected.Analysis.StaticCoverageComplete);
        var snapshot = expected.Snapshot!;
        Assert.Equal(edges, snapshot.Graph.Modifiers.Count); Assert.Equal(roots, snapshot.EvaluationKeys.Count);
        var instances = reference.Input.Plan(bytes);
        var result = EveOrdinaryEffectApplication.Compile(instances, instances.Data);
        Assert.Null(result.Error);
        var plan = Assert.IsType<EveOrdinaryEffectPlan>(result.Plan);
        Assert.Same(instances, plan.InstancePlan);
        ReferenceProjection.Instances(reference, snapshot, instances);
        Assert.Equal(64, plan.Coverage.Count);
        var ordinal = 0;
        foreach (var (item, i) in instances.Instances.Select((item, i) => (item, i)))
        {
            if (item.TypeId == 0) continue;
            var dogma = instances.Data.TypeDogma.Single(d => d.Record.Id == item.TypeId);
            for (var j = 0; j < dogma.Effects.Count; j++)
            {
                var row = plan.Coverage[ordinal++]; var effect = dogma.Effects[j];
                Assert.Equal(i, row.InstanceOrdinal); Assert.Equal(j, row.EffectOrdinal);
                Assert.Equal(item.Id, row.SourceId); Assert.Equal(item.TypeId, row.TypeId);
                Assert.Equal(item.CategoryId, row.CategoryId); Assert.Equal(item.GroupId, row.GroupId);
                Assert.Equal(item.Online, row.Online); Assert.Equal(item.Overheated, row.Overheated);
                Assert.Equal(effect.EffectId, row.EffectId); Assert.Equal(effect.IsDefault, row.IsDefault);
                Assert.Same(dogma.Record, row.TypeDogmaSource);
                var metadata = instances.Data.Effects.Single(e => e.Record.Id == effect.EffectId);
                Assert.Same(metadata.Record, row.EffectSource);
                Assert.Equal(metadata.Name, row.Name); Assert.Equal(metadata.CategoryId, row.EffectCategoryId);
                Assert.Same(instances.DeclaredStates.Single(s => s.InstanceId == item.Id), row.DeclaredState);
                Assert.Null(row.Error);
            }
        }
        Assert.Equal(plan.Coverage.Count, ordinal);
        var selected = plan.Coverage.Where(c => c.State is EveOrdinaryEffectState.AppliedStatic
            or EveOrdinaryEffectState.ResolvedNoTargets).ToArray();
        Assert.Equal(selected.Select(c => (c.SourceId, c.EffectId)),
            plan.Expansions.Where(e => e.EffectId is not (16 or 763)).Select(e => (e.SourceId, e.EffectId)));
        foreach (var row in selected)
        {
            var expansion = plan.Expansions.Single(e => e.SourceId == row.SourceId && e.EffectId == row.EffectId);
            Assert.Same(row.EffectSource, expansion.EffectSource); Assert.Equal(row.TargetCount, expansion.Edges.Count);
        }
        Assert.Equal(plan.Expansions.SelectMany(e => e.SemanticBindings), plan.SemanticBindings);
        var skills = plan.Expansions.Where(e => e.EffectId is 660 or 661 or 662 or 668).ToArray();
        Assert.Equal(8, skills.Length);
        Assert.Equal(new[] { "skill.3321", "skill.3324" }, skills.Select(e => e.SourceId).Distinct());
        Assert.All(skills, e => Assert.Empty(e.SemanticBindings));
        var resources = plan.Expansions.Where(e => e.EffectId == 16).ToArray();
        Assert.Equal(instances.Instances.Where(i => i.CategoryId == 7 && i.Online).Select(i => i.Id),
            resources.Select(e => e.SourceId));
        Assert.Equal(resources, plan.Expansions.Skip(selected.Length).Take(resources.Length));
        var bindings = plan.Expansions.Skip(selected.Length + resources.Length).ToArray();
        Assert.All(bindings, e => Assert.Equal(763, e.EffectId));
        Assert.Equal(resources.Select(e => e.SourceId), bindings.Select(e => e.SourceId));
        foreach (var batch in snapshot.EvaluationKeys.Chunk(256))
        {
            var query = OnlineResourceEdgeTests.Query(plan, batch.Select(FrozenFitReference.Root).ToArray());
            ReferenceProjection.Edges(snapshot, query); ReferenceProjection.Roots(expected, query);
            OnlineResourceEdgeTests.Explain(query);
        }
        Assert.Equal(EveFitPendingStatus.Pending, instances.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, instances.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, instances.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, instances.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, instances.Resources);
    }
}
