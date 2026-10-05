using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;

public sealed class FinalWeaponBoundaryTests
{
    public static IEnumerable<object[]> Parameters => new[] { 54, 160, 620, 158, 654, 653, 1353 }
        .SelectMany(a => new[] { "unit", "fault", "unsupported" }.Select(k => new object[] { a, k }));

    [Theory]
    [MemberData(nameof(Parameters))]
    public void Every_final_parameter_preserves_fault_before_unit_and_the_exact_read_prefix(int attribute, string kind)
    {
        var missile = attribute >= 653;
        var files = FinalWeaponFixture.Files(missile);
        if (kind == "unit") WeaponSourceFixture.Unit(files, attribute, 115);
        else
        {
            // A wrong unit coexists; original fault/capability must win before the consumer's unit rule.
            WeaponSourceFixture.Unit(files, attribute, 115);
            FinalWeaponFixture.Bound(files, attribute, null, cycle: kind == "unsupported");
        }
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = FinalWeaponFixture.Plan(f);
        var query = Query(plan, [new("ship", 49, true), new("ship", 48, true)]);
        var tail = FinalWeaponAssertions.Tail(InstanceFixture.BasicRequest(), f.Data);
        var position = Array.FindIndex(tail, t => t.Key.EndsWith("/" + attribute, StringComparison.Ordinal));
        var offset = FinalWeaponAssertions.Prefix(plan).Length;
        foreach (var explain in new[] { false, true })
        {
            var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
            var result = EveOrdinaryQualification.Consume(plan, s);
            var failure = result.Failure!; var unsupported = kind == "unsupported";
            Assert.Equal(kind == "unit" ? EveOrdinaryQualificationFailureKind.Unit
                : unsupported ? EveOrdinaryQualificationFailureKind.Unsupported
                : EveOrdinaryQualificationFailureKind.ReadFault, failure.Kind);
            Assert.Equal(offset + position, failure.ReadIndex);
            Assert.Equal(offset + position + (unsupported ? 0 : 1), result.Reads.Count);
            Assert.Equal(tail[position].Key, $"{failure.Attempt!.Key.Item}/{failure.Attempt.Key.Attribute}");
            Assert.Equal(plan.WeaponPlan!.Pairs[0].Pair, failure.WeaponContext!.Pair);
            Assert.Empty(result.CompletedWeaponChecks); Assert.Equal(5, result.Resources.Count);
            Assert.False(s.IsCompleted); Assert.False(result.PermitsUserReads);
            if (unsupported)
            {
                Assert.Equal(GraphError.UnsupportedCycle, failure.Capability!.Error);
                Assert.Null(failure.Attempt.Slot); Assert.Null(failure.Attempt.Value);
                Assert.Equal(AttributeFault.None, failure.Attempt.Fault);
                Assert.DoesNotContain(failure.Attempt, result.Reads);
            }
            else
            {
                Assert.Same(failure.Attempt, result.Reads[^1]);
                Assert.Equal(kind == "fault" ? AttributeFault.DefaultMissing : AttributeFault.None,
                    failure.Attempt.Fault);
            }
            var evaluation = explain ? s.CompleteUserExplanation(false).Evaluation : s.CompleteUserEvaluation(false);
            Assert.Empty(evaluation.CompletedRootIndices);
            Assert.All(evaluation.Results, r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
            Assert.Equal(-1, evaluation.FirstFaultIndex);
        }
    }

    [Theory]
    [InlineData(160, false)] [InlineData(160, true)] [InlineData(620, false)] [InlineData(158, false)]
    [InlineData(654, false)] [InlineData(653, false)] [InlineData(1353, false)]
    public void Parameter_rule_waits_for_all_parameter_reads_and_later_unit_or_fault_can_win(
        int invalid, bool laterUnit)
    {
        var missile = invalid >= 653;
        var files = FinalWeaponFixture.Files(missile);
        WeaponSourceFixture.Value(files, missile ? 30 : 20, invalid, invalid == 158 ? -1 : 0);
        if (laterUnit) WeaponSourceFixture.Unit(files, 158, 115);
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = FinalWeaponFixture.Plan(f); var s = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
        Assert.Empty(result.CompletedWeaponChecks);
        Assert.Equal(laterUnit ? "EVE_UNIT" : missile ? "MISSILE_APPLICATION_PARAMETERS" : "TURRET_PARAMETERS",
            result.Failure!.Code);
        Assert.Equal(laterUnit ? EveOrdinaryQualificationFailureKind.Unit
            : EveOrdinaryQualificationFailureKind.WeaponParameters, result.Failure.Kind);
        s.CompleteUserEvaluation(false);
    }

    [Theory]
    [InlineData("negative")] [InlineData("fault")] [InlineData("unsupported")]
    public void Negative_component_is_checked_only_after_cycle_and_later_root_fault_or_capability_wins(string kind)
    {
        var files = FinalWeaponFixture.Files();
        FinalWeaponFixture.Bound(files, 64, -1);
        if (kind != "negative")
        {
            // Different bound ID for cycle; the raw cycle source remains original and positive.
            WeaponSourceFixture.Edit(files, "dogmaAttributes", 51, r => r["maxAttributeID"] = 990002);
            var defs = NEngine.Integration.Tests.NativeFitting.Application.ApplicationFixture
                .Rows(files, "dogmaAttributes");
            var bound = InstanceFixture.Attribute(990002);
            if (kind == "unsupported") bound["maxAttributeID"] = 990002;
            defs.Add(bound); InstanceFixture.Rows(files, "dogmaAttributes", defs.ToArray());
        }
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = FinalWeaponFixture.Plan(f); var s = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        var offset = plan.WeaponPlan!.Pairs[0].RootOffset;
        Assert.Equal(offset + (kind == "unsupported" ? 8 : 9), result.Reads.Count);
        Assert.Equal(kind == "negative" ? EveOrdinaryQualificationFailureKind.WeaponValue
            : kind == "fault" ? EveOrdinaryQualificationFailureKind.ReadFault
            : EveOrdinaryQualificationFailureKind.Unsupported, result.Failure!.Kind);
        Assert.Equal("module.a/51", $"{plan.RootPlan.Roots[offset + 8].ItemId}/"
            + plan.RootPlan.Roots[offset + 8].AttributeId);
        Assert.Empty(result.CompletedWeaponChecks); Assert.Equal(5, result.Resources.Count);
        s.CompleteUserEvaluation(false);
    }

    [Theory]
    [InlineData(0L)] [InlineData(unchecked((long)0xbff0000000000000UL))] [InlineData(1L)]
    public void Final_cycle_zero_negative_and_underflow_are_local_session_invariants_only(long bits)
    {
        var files = FinalWeaponFixture.Files();
        FinalWeaponFixture.Bound(files, 51, BitConverter.Int64BitsToDouble(bits));
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = FinalWeaponFixture.Plan(f); var s = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.Equal("EVE_WEAPON_VALUE", result.Failure!.Code); Assert.Equal("a", result.Failure.Message);
        Assert.Equal(plan.WeaponPlan!.Pairs[0].RootOffset + 9, result.Reads.Count);
        Assert.Empty(result.CompletedWeaponChecks);
        s.CompleteUserEvaluation(false);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Arithmetic_failure_retains_successful_root_attempts_and_actual_nonfinite_operation(bool sum)
    {
        var files = FinalWeaponFixture.Files();
        WeaponSourceFixture.Value(files, 30, 114, double.MaxValue);
        WeaponSourceFixture.Value(files, 30, 116, double.MaxValue);
        WeaponSourceFixture.Value(files, 20, 64, sum ? 1 : 2);
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = FinalWeaponFixture.Plan(f); var s = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s); var failure = result.Failure!;
        Assert.Equal(EveOrdinaryQualificationFailureKind.ConsumerArithmetic, failure.Kind);
        Assert.Equal("NON_FINITE", failure.Code); Assert.Equal("Non-finite number.", failure.Message);
        Assert.Null(failure.Attempt); Assert.Null(failure.ReadIndex); Assert.Null(failure.Capability);
        Assert.Null(failure.Details); Assert.Null(failure.Issues);
        var context = failure.WeaponContext!;
        Assert.Same(plan.WeaponPlan!.Pairs[0].Pair, context.Pair);
        Assert.Equal(sum ? EveOrdinaryWeaponOperation.OrderedSumFinite
            : EveOrdinaryWeaponOperation.FiniteMultiply, context.Operation);
        Assert.Equal(AttributeFault.NonFinite, context.ArithmeticFault);
        Assert.True(double.IsPositiveInfinity(context.AttemptedValue!.Value));
        Assert.Equal(sum ? 8 : 2, context.OperandReads.Count);
        Assert.Equal(sum ? 4 : 2, context.Operands.Count);
        Assert.All(context.OperandReads, r =>
        {
            Assert.Same(result.Reads[r.ReadIndex], r); Assert.Equal(AttributeFault.None, r.Fault);
            Assert.Equal(EveNativeQualificationStatus.Completed, r.Status);
        });
        Assert.Equal(plan.WeaponPlan.Pairs[0].RootOffset + (sum ? 9 : 2), result.Reads.Count);
        Assert.Equal(5, result.Resources.Count); Assert.Empty(result.CompletedWeaponChecks);
        ExplanationAssertions.ReadOnly(context.OperandReads); ExplanationAssertions.ReadOnly(context.Operands);
        s.CompleteUserEvaluation(false);
    }
}
