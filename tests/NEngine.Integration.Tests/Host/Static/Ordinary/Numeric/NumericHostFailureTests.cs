using NEngine.Admission.NativeFitting;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Numeric;

public sealed class NumericHostFailureTests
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
        var service = new EveNativeStaticService(f.Data);
        StaticAttributeQuery[] users = [new("bad", 49), new("ship", 999999), new("ship", 49), new("ship", 15)];
        var bytes = InstanceFixture.Bytes(CalibrationCases.Request(c));
        var explained = explain ? service.ExplainOrdinaryInitialEvaluation(bytes, users) : null;
        var evaluated = explain ? null : service.EvaluateOrdinary(bytes, users);
        var result = explained?.Qualification ?? evaluated!.Qualification!;
        var plan = result.Plan;
        var explanation = explained?.Explanation;
        var evaluation = explanation?.Evaluation ?? evaluated!.Evaluation!;
        Assert.Equal(EveNativeStaticState.QualificationRejected, explained?.State ?? evaluated!.State);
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
            Assert.Equal(EveNativeQualificationStatus.Unsupported, evaluation.Qualification!.Status);
        }
        else
        {
            Assert.Equal(EveOrdinaryQualificationFailureKind.ReadFault, failure.Kind);
            Assert.Equal(AttributeFault.DefaultMissing, attempt.Fault); Assert.Null(attempt.Value);
            Assert.Same(attempt, result.Reads[^1]); Assert.NotNull(attempt.Slot);
            Assert.Equal(EveNativeQualificationStatus.Faulted, evaluation.Qualification!.Status);
        }
        Assert.Equal(-1, evaluation.FirstFaultIndex); Assert.Empty(evaluation.CompletedRootIndices);
        Assert.Equal(StaticQueryStatus.UnknownItem, evaluation.Results[0].Status);
        Assert.Equal(StaticQueryStatus.UnknownAttribute, evaluation.Results[1].Status);
        Assert.All(evaluation.Results.Skip(2), r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
        if (explanation is not null) Assert.Empty(explanation.Reads);
        ExplanationAssertions.ReadOnly(result.Reads);
    }

}
