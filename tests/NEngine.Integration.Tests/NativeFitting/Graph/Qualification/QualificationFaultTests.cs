using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.Graph.Qualification.QualificationConsumptionTests;

namespace NEngine.Integration.Tests.NativeFitting.Graph.Qualification;

public sealed class QualificationFaultTests
{
    [Theory]
    [InlineData(1, 0.0, true, true, AttributeFault.DivideByZero, "DOGMA_DIVIDE_BY_ZERO")]
    [InlineData(2, 2.0, false, true, AttributeFault.DefaultMissing, "DOGMA_DEFAULT_MISSING")]
    [InlineData(2, 2.0, true, false, AttributeFault.DefaultMissing, "DOGMA_DEFAULT_MISSING")]
    public void Actual_qualification_fault_matches_frozen_and_is_not_a_user_read(int operation, double source,
        bool hasSource, bool targetBase, AttributeFault fault, string code)
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(operation, source, hasSource, targetBase),
            EffectFixture.Request());
        var q = Query(f, [new("pilot", 192), new("ship", 37), new("charge.gun2", 37)],
            [new("bad", 37), new("ship", 37), new("pilot", 192)], [new("module.gun2", 9000)]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        var expected = new DogmaEvaluator(NativeGraphOracle.Assemble(f.Plan, f.Store, q.Selections).Graph);
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Evaluate("pilot", 192).Value),
            s.ReadNextQualificationRoot().ValueBits);
        e.ReadNextQualificationRoot();
        var failed = s.ReadNextQualificationRoot(); var replayed = e.ReadNextQualificationRoot();
        Assert.Equal(code, Assert.Throws<EngineException>(() => expected.Evaluate("ship", 37)).Code);
        Assert.Equal(fault, failed.Fault); Assert.Null(failed.ValueBits); Assert.Equal(failed, replayed);
        Assert.Equal(1, failed.ReadIndex); Assert.Equal("qualificationRoots[1]", failed.Location);
        Assert.False(s.HasNextQualificationRoot); Assert.Equal(2, s.Reads.Count);
        var actual = s.CompleteUserEvaluation(true); var explained = e.CompleteUserExplanation(true);
        ServiceAssertions.Evaluation(actual, explained.Evaluation);
        ServiceAssertions.Evaluation(actual, q.Evaluate());
        Assert.Equal(-1, actual.FirstFaultIndex); Assert.Empty(explained.Reads);
        Assert.Empty(actual.CompletedRootIndices);
        Assert.Equal(StaticQueryStatus.UnknownItem, actual.Results[0].Status);
        Assert.All(actual.Results.Skip(1), r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
        Assert.Equal(fault, explained.Slots[failed.Slot!.Value].ReplaySlot.Fault);
    }

    [Fact]
    public void First_unsupported_is_capability_only_and_complete_never_attempts_it()
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(modifiers:
            [EffectFixture.Modifier(function: "ItemModifier", from: 114, target: 114)]), EffectFixture.Request());
        var q = Query(f, [new("ship", 114)], selections: [new("ship", 9000)]);
        var stopped = q.BeginQualifiedExplanation();
        var early = stopped.CompleteUserExplanation(false);
        Assert.Empty(stopped.Reads); Assert.Empty(early.Reads);
        Assert.Equal(EveNativeQualificationStatus.BlockedByConsumer, stopped.Status);
        Assert.Equal(0, early.Evaluation.Qualification!.Capability!.ReadIndex);
        var s = q.BeginQualifiedEvaluation(); var attempt = s.ReadNextQualificationRoot();
        Assert.Equal(EveNativeQualificationStatus.Unsupported, attempt.Status); Assert.Empty(s.Reads);
        Assert.Null(attempt.Slot); Assert.Null(attempt.ValueBits); Assert.Equal(AttributeFault.None, attempt.Fault);
        Assert.Throws<InvalidOperationException>(() => s.ReadNextQualificationRoot());
        var actual = s.CompleteUserEvaluation(true);
        Assert.Equal(EveNativeQualificationStatus.Unsupported, actual.Qualification!.Status);
        Assert.Equal(StaticQueryStatus.NotEvaluated, actual.Results[0].Status);
        Assert.Equal(-1, actual.FirstFaultIndex); Assert.Empty(actual.CompletedRootIndices);
    }

    [Fact]
    public void Reading_every_root_does_not_override_consumers_business_rejection()
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        var q = Query(f, [new("ship", 37)]);
        var s = q.BeginQualifiedEvaluation(); var e = q.BeginQualifiedExplanation();
        s.ReadNextQualificationRoot(); e.ReadNextQualificationRoot();
        Assert.Equal(EveNativeQualificationStatus.Completed, s.Status);
        var result = s.CompleteUserEvaluation(false); var explanation = e.CompleteUserExplanation(false);
        Assert.Empty(result.CompletedRootIndices); Assert.Empty(explanation.Reads);
        Assert.Equal(StaticQueryStatus.NotEvaluated, result.Results[0].Status);
        Assert.Equal(EveNativeQualificationStatus.BlockedByConsumer, result.Qualification!.Status);
        Assert.Single(result.Qualification.Reads);
        ServiceAssertions.Evaluation(result, explanation.Evaluation);
    }
}
