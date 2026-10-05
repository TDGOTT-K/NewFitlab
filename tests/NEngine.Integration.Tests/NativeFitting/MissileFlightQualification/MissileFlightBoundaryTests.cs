using NEngine.Admission.NativeFitting;
using NEngine.Dogma;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightQualification;

public sealed class MissileFlightBoundaryTests
{
    public static IEnumerable<object[]> Reads => new[] { 37, 281, 9, 552 }.SelectMany(a =>
        new[] { "unit", "fault", "unsupported" }.SelectMany(k =>
            new[] { new object[] { a, k, false }, new object[] { a, k, true } }));

    [Theory]
    [MemberData(nameof(Reads))]
    public void Each_flight_read_keeps_fault_or_capability_before_unit_and_actual_prefix(
        int attribute, string kind, bool explain)
    {
        var files = MissileFlightFixture.Files();
        WeaponSourceFixture.Unit(files, attribute, 115);
        if (kind != "unit") FinalWeaponFixture.Bound(files, attribute, null, cycle: kind == "unsupported");
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = MissileFlightFixture.Plan(f); var query = Query(plan);
        var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        var flight = plan.FlightPlan!.Pairs[0];
        var position = Array.IndexOf(new[] { 37, 281, 9, 552 }, attribute);
        var index = flight.RootOffset + position; var failure = result.Failure!;
        Assert.Equal(kind == "unit" ? EveOrdinaryQualificationFailureKind.Unit
            : kind == "fault" ? EveOrdinaryQualificationFailureKind.ReadFault
            : EveOrdinaryQualificationFailureKind.Unsupported, failure.Kind);
        Assert.Equal(index, failure.ReadIndex);
        Assert.Equal(index + (kind == "unsupported" ? 0 : 1), result.Reads.Count);
        Assert.Equal(attribute, failure.Attempt!.Key.Attribute);
        Assert.Equal("charge.a", failure.Attempt.Key.Item);
        Assert.Same(plan.WeaponPlan!.Pairs[0], failure.WeaponContext!.PairPlan);
        Assert.Same(failure.Attempt, Assert.Single(failure.WeaponContext.OperandReads));
        Assert.Single(result.CompletedWeaponChecks); Assert.Empty(result.CompletedMissileFlights);
        Assert.Equal(5, result.Resources.Count); Assert.False(s.IsCompleted); Assert.False(result.PermitsUserReads);
        if (kind == "unsupported")
        {
            Assert.Equal(GraphError.UnsupportedCycle, failure.Capability!.Error);
            Assert.Null(failure.Attempt.Slot); Assert.Null(failure.Attempt.Value);
            Assert.Equal(AttributeFault.None, failure.Attempt.Fault);
            Assert.DoesNotContain(failure.Attempt, result.Reads);
        }
        else
        {
            Assert.Same(result.Reads[^1], failure.Attempt);
            Assert.Equal(kind == "fault" ? AttributeFault.DefaultMissing : AttributeFault.None, failure.Attempt.Fault);
        }
        var replay = explain ? s.CompleteUserExplanation(false) : null;
        var evaluation = replay?.Evaluation ?? s.CompleteUserEvaluation(false);
        Assert.Empty(evaluation.CompletedRootIndices); Assert.Equal(-1, evaluation.FirstFaultIndex);
        if (replay is not null) Assert.Empty(replay.Reads);
    }

    [Theory]
    [InlineData(37, "none")] [InlineData(281, "none")] [InlineData(9, "none")]
    [InlineData(37, "unit")] [InlineData(37, "fault")] [InlineData(37, "unsupported")]
    public void Three_positive_rules_wait_for_552_so_later_failures_win(int invalid, string later)
    {
        var files = MissileFlightFixture.Files();
        WeaponSourceFixture.Value(files, 30, invalid, 0);
        if (later == "unit") WeaponSourceFixture.Unit(files, 552, 115);
        else if (later != "none") FinalWeaponFixture.Bound(files, 552, null, cycle: later == "unsupported");
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = MissileFlightFixture.Plan(f); var query = Query(plan);
        foreach (var explain in new[] { false, true })
        {
            var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
            var result = EveOrdinaryQualification.Consume(plan, s);
            Assert.Equal(later == "none" ? "EVE_MISSILE_FLIGHT" : later == "unit" ? "EVE_UNIT"
                : later == "fault" ? "QUALIFICATION_READ_FAULT" : "QUALIFICATION_UNSUPPORTED", result.Failure!.Code);
            Assert.Equal(plan.RootPlan.Roots.Count - (later == "unsupported" ? 1 : 0), result.Reads.Count);
            Assert.Single(result.CompletedWeaponChecks); Assert.Empty(result.CompletedMissileFlights);
            if (later == "none")
            {
                Assert.Equal("Positive flight speed, lifetime and HP required.", result.Failure.Message);
                Assert.Null(result.Failure.Attempt); Assert.Equal(4, result.Failure.WeaponContext!.OperandReads.Count);
            }
            else Assert.Equal(552, result.Failure.Attempt!.Key.Attribute);
            Assert.Null(result.Failure.Details); Assert.Null(result.Failure.Issues);
            if (explain) s.CompleteUserExplanation(false); else s.CompleteUserEvaluation(false);
        }
    }

    [Theory]
    [InlineData(37)] [InlineData(281)] [InlineData(9)]
    public void Negative_values_and_lifetime_division_underflow_are_rejected_after_four_reads(int invalid)
    {
        foreach (var value in new[] { -1.0, -0.0, invalid == 281 ? double.Epsilon : 0.0 })
        {
            var files = MissileFlightFixture.Files(); WeaponSourceFixture.Value(files, 30, invalid, value);
            using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
            var plan = MissileFlightFixture.Plan(f);
            var result = EveOrdinaryQualification.Consume(plan, Query(plan).BeginQualifiedEvaluation());
            Assert.Equal("EVE_MISSILE_FLIGHT", result.Failure!.Code);
            Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
            Assert.Single(result.CompletedWeaponChecks); Assert.Empty(result.CompletedMissileFlights);
        }
    }

    [Theory]
    [InlineData(unchecked((long)0xbff0000000000000UL))] [InlineData(long.MinValue)] [InlineData(0L)]
    public void Signature_radius_has_no_positive_rule_and_preserves_ieee_bits(long bits)
    {
        var signature = BitConverter.Int64BitsToDouble(bits);
        var files = MissileFlightFixture.Files(); Value(files, 30, 552, signature);
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = MissileFlightFixture.Plan(f);
        foreach (var explain in new[] { false, true })
        {
            var query = Query(plan);
            var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
            var result = EveOrdinaryQualification.Consume(plan, s);
            Assert.True(result.IsComplete); Assert.Null(result.Failure);
            Assert.Equal(BitConverter.DoubleToInt64Bits(signature),
                BitConverter.DoubleToInt64Bits(Assert.Single(result.CompletedMissileFlights).SignatureRadiusMeters));
            if (explain) s.CompleteUserExplanation(true); else s.CompleteUserEvaluation(true);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Nominal_path_overflow_is_reported_only_when_the_completed_getter_is_requested(bool explain)
    {
        var files = MissileFlightFixture.Files();
        WeaponSourceFixture.Value(files, 30, 37, double.MaxValue);
        WeaponSourceFixture.Value(files, 30, 281, 2000);
        using var f = new EffectFixture(files, InstanceFixture.BasicRequest());
        var plan = MissileFlightFixture.Plan(f);
        var query = Query(plan, [new("ship", 49, true), new("ship", 48, true)]);
        var s = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, s);
        Assert.True(result.IsComplete); Assert.True(result.PermitsUserReads); Assert.Null(result.Failure);
        var row = Assert.Single(result.CompletedMissileFlights);
        Assert.Equal(double.MaxValue, row.SpeedMetersPerSecond); Assert.Equal(2, row.LifetimeSeconds);
        var snapshot = result.Reads.ToArray(); var path = row.NominalPath;
        Assert.False(path.Succeeded); Assert.Equal(AttributeFault.NonFinite, path.Fault);
        Assert.True(double.IsPositiveInfinity(path.Value)); Assert.Equal("NON_FINITE", path.Code);
        Assert.Equal("Non-finite number.", path.Message); Assert.Null(path.Details); Assert.Null(path.Issues);
        Assert.True(result.IsComplete); Assert.Null(result.Failure); Assert.Equal(snapshot, result.Reads);
        var evaluation = explain ? s.CompleteUserExplanation(true).Evaluation : s.CompleteUserEvaluation(true);
        Assert.Equal(2, evaluation.CompletedRootIndices.Count);
    }
}
