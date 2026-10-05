using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Reference;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary;

public sealed class OrdinaryWorkflowTests(FrozenFitReference reference) : IClassFixture<FrozenFitReference>
{
    [Theory]
    [MemberData(nameof(ReferenceQualificationTests.SuccessfulCases), MemberType = typeof(ReferenceQualificationTests))]
    public void OrdinaryInputProducesCompleteFrozenGraphAndAllRoots(string name, ReferenceVariant variant,
        int items, int definitions, int edges, int roots)
    {
        var bytes = reference.Request(name, variant);
        var expected = reference.Qualify(bytes);
        Assert.Null(expected.Rejection); Assert.Empty(expected.Analysis.Errors);
        Assert.Empty(expected.Analysis.Warnings); Assert.True(expected.Analysis.StaticCoverageComplete);
        var snapshot = expected.Snapshot!;
        Assert.Equal(items, snapshot.Graph.Items.Count); Assert.Equal(definitions, snapshot.Graph.Definitions.Count);
        Assert.Equal(edges, snapshot.Graph.Modifiers.Count); Assert.Equal(roots, snapshot.EvaluationKeys.Count);
        var service = new EveNativeStaticService(reference.Input.Data);
        var compared = new List<string>();
        foreach (var batch in snapshot.EvaluationKeys.Chunk(256))
        {
            var queries = batch.Select(FrozenFitReference.Root).ToArray();
            // Explain is the first call; it must carry its own original evaluation and query.
            var explained = service.ExplainOrdinaryInitialEvaluation(bytes, queries);
            Assert.Equal(EveNativeStaticState.Evaluated, explained.State);
            var explanation = explained.Explanation!;
            Assert.Same(explained.GraphAdmission!.Query, explanation.Query);
            OrdinaryAssertions.Identity(explained.InstanceAdmission, explained.Application!, explanation.Query);
            ReferenceProjection.Instances(reference, snapshot, explained.InstanceAdmission.Plan!);
            ReferenceProjection.Edges(snapshot, explanation.Query);
            OrdinaryAssertions.FrozenValues(expected, queries, explanation.Evaluation);
            OrdinaryAssertions.Explanation(explanation);
            var actual = service.EvaluateOrdinary(bytes, queries);
            Assert.Equal(EveNativeStaticState.Evaluated, actual.State);
            OrdinaryAssertions.Identity(actual.InstanceAdmission, actual.Application!, actual.GraphAdmission!.Query!);
            ReferenceProjection.Edges(snapshot, actual.GraphAdmission.Query!);
            OrdinaryAssertions.FrozenValues(expected, queries, actual.Evaluation!);
            ServiceAssertions.Evaluation(actual.Evaluation!, explanation.Evaluation);
            Assert.Equal(actual.GraphAdmission.Query!.GraphSha256, explanation.Query.GraphSha256);
            Assert.Equal(name.StartsWith("rifter", StringComparison.Ordinal) ? 68 : 64,
                actual.Application!.Coverage.Count);
            compared.AddRange(batch);
        }
        Assert.Equal(snapshot.EvaluationKeys, compared);
    }

    [Theory]
    [InlineData(ReferenceVariant.AllActive, 1)]
    [InlineData(ReferenceVariant.AllOverheated, 2)]
    public void FrozenStateRejectionRetainsEveryDiagnosticWithoutGraph(ReferenceVariant variant, int count)
    {
        var bytes = reference.Request("rifter-example-skills", variant);
        var expected = reference.Qualify(bytes);
        Assert.Equal("EVE_COMPILE_COVERAGE", expected.Rejection); Assert.Null(expected.Snapshot);
        var service = new EveNativeStaticService(reference.Input.Data);
        // State/application rejection precedes even an invalid root list.
        var actual = service.EvaluateOrdinary(bytes, null!);
        var explained = service.ExplainOrdinaryInitialEvaluation(bytes, null!);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, actual.State);
        Assert.Equal(actual.State, explained.State);
        Assert.Null(actual.GraphAdmission); Assert.Null(actual.Evaluation);
        Assert.Null(explained.GraphAdmission); Assert.Null(explained.Explanation);
        foreach (var (instances, application) in new[] { (actual.InstanceAdmission, actual.Application!),
            (explained.InstanceAdmission, explained.Application!) })
        {
            Assert.Null(application.Plan); Assert.False(application.Succeeded);
            Assert.Equal(EveOrdinaryEffectFailure.State, application.Error!.Category);
            Assert.Null(application.Error.CoverageIndex);
            Assert.Equal(count, application.StateDiagnostics.Count);
            Assert.Equal(application.StateDiagnostics[0].Code, application.Error.Code);
            Assert.Equal($"instances[{application.StateDiagnostics[0].InstanceIndex}]/state", application.Error.Path);
            StateAssertions.Issues(expected.Analysis.Errors, application.StateDiagnostics);
            StateAssertions.Origins(instances.Plan!, application.StateDiagnostics);
            Assert.Equal(68, application.Coverage.Count);
            OrdinaryAssertions.Coverage(instances.Plan!, application);
            OrdinaryAssertions.Pending(instances.Plan!);
        }
    }

    [Fact]
    public void InterleavedRequestsPreserveOwnershipAndRequestedRootOrder()
    {
        var service = new EveNativeStaticService(reference.Input.Data);
        var bytes = reference.Request("caracal-heavy-example-skills", ReferenceVariant.Original);
        var expected = reference.Qualify(bytes);
        var roots = expected.Snapshot!.EvaluationKeys.Take(25).Reverse().Select(FrozenFitReference.Root).ToList();
        var original = roots.ToArray();
        var first = service.ExplainOrdinaryInitialEvaluation(bytes, roots);
        roots.Clear(); Array.Fill(bytes, (byte)0);
        var other = service.EvaluateOrdinary(reference.Request("rifter-example-skills", ReferenceVariant.Offline),
            [new("ship", 49)]);
        Assert.Equal(EveNativeStaticState.Evaluated, other.State);
        var rejected = service.EvaluateOrdinary(reference.Request("rifter-example-skills",
            ReferenceVariant.AllOverheated), original);
        Assert.Equal(EveNativeStaticState.ApplicationRejected, rejected.State);
        var repeated = service.EvaluateOrdinary(reference.Request("caracal-heavy-example-skills",
            ReferenceVariant.Original), original);
        Assert.NotSame(first.InstanceAdmission.Plan, repeated.InstanceAdmission.Plan);
        Assert.NotSame(first.Application, repeated.Application);
        Assert.NotSame(first.Explanation!.Evaluation.Results, repeated.Evaluation!.Results);
        OrdinaryAssertions.FrozenValues(expected, original, first.Explanation.Evaluation);
        ServiceAssertions.Evaluation(first.Explanation.Evaluation, repeated.Evaluation);
        var session = first.Explanation.Query.BeginQualifiedEvaluation();
        var qualification = EveOrdinaryQualification.Consume(first.QualificationPlanning!.Plan!, session);
        Assert.True(qualification.PermitsUserReads);
        ServiceAssertions.Evaluation(first.Explanation.Evaluation,
            session.CompleteUserEvaluation(qualification.PermitsUserReads));
        Assert.Same(service.Data, first.InstanceAdmission.Plan!.Data);
        Assert.Contains(first.Explanation.Events, e => e.Modifier?.Edge.Formula is not null
            && e.RelatedKey == new AttributeKey("pilot", 212));
    }
}
