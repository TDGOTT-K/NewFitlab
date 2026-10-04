using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.OnlineResources;

public sealed class OnlineResourceEdgeTests(FrozenFitReference reference) : IClassFixture<FrozenFitReference>
{
    [Theory]
    [InlineData(ReferenceVariant.Original, 67, 330)]
    [InlineData(ReferenceVariant.Offline, 65, 329)]
    [InlineData(ReferenceVariant.Active, 67, 331)]
    [InlineData(ReferenceVariant.Overheated, 68, 331)]
    [InlineData(ReferenceVariant.Reversed, 67, 330)]
    public void CompleteRifterGraphAndEveryRootMatchFrozenPublicReference(ReferenceVariant variant,
        int edgeCount, int rootCount)
    {
        var bytes = reference.Request("rifter-example-skills", variant);
        var expected = reference.Qualify(bytes);
        Assert.Null(expected.Rejection); Assert.Empty(expected.Analysis.Errors);
        var snapshot = expected.Snapshot!;
        Assert.Equal(edgeCount, snapshot.Graph.Modifiers.Count);
        Assert.Equal(rootCount, snapshot.EvaluationKeys.Count);
        var instances = reference.Input.Plan(bytes);
        var applied = EveOrdinaryEffectApplication.Compile(instances, instances.Data);
        Assert.Null(applied.Error);
        var plan = Assert.IsType<EveOrdinaryEffectPlan>(applied.Plan);
        Assert.Same(instances, plan.InstancePlan);
        ReferenceProjection.Instances(reference, snapshot, instances);
        Assert.Equal(68, plan.Coverage.Count);
        Assert.All(plan.Coverage.Where(c => c.EffectId == 16),
            c => Assert.Equal(EveOrdinaryEffectState.InstallationMarker, c.State));
        Assert.Equal(EveFitPendingStatus.Pending, instances.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, instances.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, instances.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, instances.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, instances.Resources);
        var resources = plan.Expansions.Where(e => e.EffectId == 16).ToArray();
        Assert.Equal(instances.Instances.Where(i => i.Id.StartsWith("module.", StringComparison.Ordinal)
            && i.Online).Select(i => i.Id), resources.Select(e => e.SourceId));
        Assert.Equal(resources, plan.Expansions.TakeLast(resources.Length));
        foreach (var expansion in resources)
        {
            Assert.Equal(EveDeclarativeEffectState.ResolvedTargets, expansion.State);
            Assert.Same(instances.Data.Effects.Single(e => e.Record.Id == 16).Record, expansion.EffectSource);
            Assert.Equal(new[] { expansion.SourceId + ".cpu-load", expansion.SourceId + ".power-load" },
                expansion.Edges.Select(e => e.Id));
            Assert.Empty(expansion.SemanticBindings);
        }
        var compared = new List<string>();
        foreach (var batch in snapshot.EvaluationKeys.Chunk(256))
        {
            var query = Query(plan, batch.Select(FrozenFitReference.Root).ToArray());
            ReferenceProjection.Edges(snapshot, query);
            ReferenceProjection.Roots(expected, query);
            Explain(query);
            compared.AddRange(batch);
        }
        Assert.Equal(snapshot.EvaluationKeys, compared);
        var loads = Query(plan, [new("ship", 49), new("ship", 15),
            new("module.gun1", 50), new("module.gun1", 30)]);
        ReferenceProjection.Roots(expected, loads);
        Explain(loads);
    }

    [Theory]
    [InlineData(ReferenceVariant.AllActive)]
    [InlineData(ReferenceVariant.AllOverheated)]
    public void ResourceApplicationDoesNotClaimRejectedInstallationIsQualified(ReferenceVariant variant)
    {
        var bytes = reference.Request("rifter-example-skills", variant);
        var expected = reference.Qualify(bytes);
        Assert.Equal("EVE_COMPILE_COVERAGE", expected.Rejection);
        Assert.Null(expected.Snapshot);
        Assert.Contains(expected.Analysis.Errors, e => e.Code == "MODULE_ACTIVE_NOT_APPLICABLE");
        var instances = reference.Input.Plan(bytes);
        var result = EveOrdinaryEffectApplication.Compile(instances, instances.Data);
        Assert.False(result.Succeeded); Assert.Null(result.Plan);
        Assert.Equal(EveOrdinaryEffectFailure.State, result.Error!.Category);
        StateAssertions.Issues(expected.Analysis.Errors, result.StateDiagnostics);
        StateAssertions.Origins(instances, result.StateDiagnostics);
        Assert.Equal(68, result.Coverage.Count);
        Assert.Equal(EveFitPendingStatus.Pending, instances.ActivationApplicability);
    }

    [Fact]
    public void CaracalSkillAdaptersPreserveCompleteResourceEdgesAndSamePlan()
    {
        var bytes = reference.Request("caracal-heavy-example-skills", ReferenceVariant.Original);
        Assert.Null(reference.Qualify(bytes).Rejection);
        var instances = reference.Input.Plan(bytes);
        var result = EveOrdinaryEffectApplication.Compile(instances, instances.Data);
        Assert.Null(result.Error); Assert.NotNull(result.Plan);
        Assert.Same(instances, result.Plan.InstancePlan);
        Assert.DoesNotContain(result.Coverage, c => c.State == EveOrdinaryEffectState.Unsupported);
        var query = Query(result.Plan, [new("ship", 49), new("ship", 15)]);
        var expected = reference.Qualify(bytes);
        ReferenceProjection.Edges(expected.Snapshot!, query);
        ReferenceProjection.Roots(expected, query);
        Explain(query);
    }

    internal static AdmittedEveNativeQuery Query(EveOrdinaryEffectPlan plan, StaticAttributeQuery[] roots)
    {
        var result = EveNativeGraphAdmission.CompileExpanded(plan.InstancePlan, plan.InstancePlan.Data,
            plan.Expansions, roots);
        Assert.Null(result.Error);
        var query = Assert.IsType<AdmittedEveNativeQuery>(result.Query);
        for (var i = 0; i < plan.Expansions.Count; i++) Assert.Same(plan.Expansions[i], query.Expansions[i]);
        return query;
    }

    internal static void Explain(AdmittedEveNativeQuery query)
    {
        var evaluation = query.Evaluate();
        var explanation = query.ExplainInitialEvaluation();
        Assert.Same(query, explanation.Query);
        Assert.Equal(evaluation.Results.Count, explanation.Evaluation.Results.Count);
        for (var i = 0; i < evaluation.Results.Count; i++)
        {
            var expected = evaluation.Results[i]; var actual = explanation.Evaluation.Results[i];
            Assert.Equal(expected.Status, actual.Status); Assert.Equal(expected.Fault, actual.Fault);
            Assert.Equal(expected.ValueBits, actual.ValueBits);
        }
        var edges = query.Expansions.SelectMany(e => e.Edges).ToDictionary(e => e.Id);
        foreach (var action in explanation.Events.Where(e => e.Modifier is not null))
        {
            Assert.Same(edges[action.Modifier!.Edge.Id], action.Modifier.Edge);
            var expansion = query.Expansions[action.Modifier.SelectionIndex];
            Assert.Same(expansion.EffectSource, action.Modifier.EffectSource);
        }
        foreach (var action in explanation.Events.Where(e => e.Modifier?.Edge.EffectId == 16
            && e.ReplayEvent.Kind == AttributeReplayKind.Source))
        {
            var edge = action.Modifier!.Edge;
            var source = explanation.Slots.Single(s => s.Key == new AttributeKey(edge.SourceId, edge.SourceAttribute));
            StaticDataFixture.Bits(source.ReplaySlot.Value, action.ReplayEvent.Result);
        }
    }
}
