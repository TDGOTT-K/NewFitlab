using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.OrdinaryQualification;

public sealed class QualificationFailureTests
{
    [Theory]
    [InlineData(false, false, false)] [InlineData(false, false, true)]
    [InlineData(true, false, false)] [InlineData(true, false, true)]
    [InlineData(false, true, false)] [InlineData(false, true, true)]
    [InlineData(true, true, false)] [InlineData(true, true, true)]
    public void Early_unit_failure_precedes_later_numeric_fault_or_unsupported_without_fake_reads(
        bool wrongUnit, bool unsupported, bool explain)
    {
        var c = new CalibrationCase("fault-order", CpuUnit: wrongUnit ? 107 : null);
        var files = CalibrationCases.Files(c, []);
        Change(files, "dogmaAttributes", 15, row => row["minAttributeID"] = unsupported ? 15 : 1153);
        if (!unsupported) Change(files, "dogmaAttributes", 1153, row => row.Remove("defaultValue"));
        using var f = new EffectFixture(files, CalibrationCases.Request(c));
        var plan = Plan(f);
        var q = Query(plan, [new("bad", 49), new("ship", 999999), new("ship", 49), new("ship", 15)]);
        var s = explain ? q.BeginQualifiedExplanation() : q.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads);
        Assert.Empty(result.Resources); Assert.Empty(result.Warnings);
        var failure = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
        var start = plan.RootPlan.Roots.ToList().FindIndex(r => r.ItemId == "ship" && r.AttributeId == 49);
        var expectedIndex = start + (wrongUnit ? 0 : 2);
        Assert.Equal(expectedIndex, failure.ReadIndex);
        Assert.Equal(expectedIndex + (unsupported && !wrongUnit ? 0 : 1), result.Reads.Count);
        var attempt = Assert.IsType<EveNativeQualificationRead>(failure.Attempt);
        Assert.Equal(expectedIndex, attempt.ReadIndex); Assert.Null(failure.Details);
        if (wrongUnit)
        {
            Assert.Equal(EveOrdinaryQualificationFailureKind.Unit, failure.Kind);
            Assert.Equal("EVE_UNIT", failure.Code); Assert.Equal("ship/49", failure.Message);
            Assert.Equal(AttributeFault.None, attempt.Fault); Assert.NotNull(attempt.Value);
            Assert.Equal(EveNativeQualificationStatus.Completed, attempt.Status);
        }
        else if (unsupported)
        {
            Assert.Equal(EveOrdinaryQualificationFailureKind.Unsupported, failure.Kind);
            Assert.Equal(GraphError.UnsupportedCycle, failure.Capability!.Error);
            Assert.Null(attempt.Slot); Assert.Null(attempt.Value); Assert.Equal(AttributeFault.None, attempt.Fault);
            Assert.DoesNotContain(attempt, result.Reads);
            Assert.Equal(EveNativeQualificationStatus.Unsupported, s.Status);
        }
        else
        {
            Assert.Equal(EveOrdinaryQualificationFailureKind.ReadFault, failure.Kind);
            Assert.Equal(AttributeFault.DefaultMissing, attempt.Fault); Assert.Null(attempt.Value);
            Assert.Same(attempt, result.Reads[^1]); Assert.NotNull(attempt.Slot);
            Assert.Equal(EveNativeQualificationStatus.Faulted, s.Status);
        }
        var explanation = explain ? s.CompleteUserExplanation(result.PermitsUserReads) : null;
        var evaluation = explanation?.Evaluation ?? s.CompleteUserEvaluation(result.PermitsUserReads);
        Assert.Equal(-1, evaluation.FirstFaultIndex); Assert.Empty(evaluation.CompletedRootIndices);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[0].Status);
        Assert.Equal(StaticQueryStatus.UnknownAttribute, evaluation.Results[1].Status);
        Assert.All(evaluation.Results.Skip(2), r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
        if (explanation is not null) Assert.Empty(explanation.Reads);
        ExplanationAssertions.ReadOnly(result.Reads);
    }

    [Fact]
    public void Failed_result_owns_observed_prefix_even_if_caller_later_advances_session()
    {
        var c = new CalibrationCase("unit-prefix", CpuUnit: 107);
        using var f = new EffectFixture(CalibrationCases.Files(c, []), CalibrationCases.Request(c));
        var plan = Plan(f); var s = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.Equal(EveOrdinaryQualificationFailureKind.Unit, result.Failure!.Kind);
        var count = result.Reads.Count;
        s.ReadNextQualificationRoot();
        Assert.Equal(count, result.Reads.Count); Assert.Equal(count + 1, s.Reads.Count);
        Assert.Same(result.Reads[^1], result.Failure.Attempt);
        s.CompleteUserEvaluation(false);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void All_roots_succeed_before_resource_value_failure_and_no_partial_warning_escapes(bool explain)
    {
        var c = new CalibrationCase("cpu-warning-calibration-negative", Rigs: [31680, 31680],
            Cpu: 200, CostSmall: -100);
        using var f = new EffectFixture(CalibrationCases.Files(c, []), CalibrationCases.Request(c));
        var plan = Plan(f); var q = Query(plan);
        var s = explain ? q.BeginQualifiedExplanation() : q.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
        Assert.Equal(EveOrdinaryQualificationFailureKind.ResourceValue, result.Failure!.Kind);
        Assert.Equal("calibration", result.Failure.Message); Assert.Null(result.Failure.ReadIndex);
        Assert.Null(result.Failure.Attempt); Assert.Empty(result.Resources); Assert.Empty(result.Warnings);
        Assert.All(result.Reads, r => Assert.Equal(EveNativeQualificationStatus.Completed, r.Status));
        if (explain) Assert.Empty(s.CompleteUserExplanation(false).Reads);
        else Assert.Empty(s.CompleteUserEvaluation(false).CompletedRootIndices);
    }
}
