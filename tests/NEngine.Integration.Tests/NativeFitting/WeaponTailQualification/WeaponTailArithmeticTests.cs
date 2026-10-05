using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.FinalWeaponQualification;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceValidation;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;

public sealed class WeaponTailArithmeticTests
{
    [Theory]
    [InlineData(0.3, 0.1, 5000)] [InlineData(1e-28, 1e-28, 0)]
    [InlineData(100000.999, 1, 0)] [InlineData(100001, 1, -1)]
    [InlineData(100001.00001, 1, -1)] [InlineData(1, 1e-29, -1)]
    [InlineData(0, 1, -1)] [InlineData(0.02, 0.03, -1)] [InlineData(1, 1, -1)]
    public void Local_same_session_projection_keeps_raw_decimal_and_ieee_rule_order(
        double capacity, double volume, double duration)
    {
        var files = WeaponTailFixture.Files(capacity: capacity, volume: volume, duration: duration);
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request());
        var plan = WeaponTailFixture.Plan(fixture); var session = Query(plan).BeginQualifiedExplanation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        var final = result.CompletedWeaponChecks[0];
        EveReloadProjection? expected = null;
        var error = Record.Exception(() => expected = EveReload.Project(capacity, volume, duration / 1000,
            final.VolleyDamage, final.CycleSeconds, ["module.z.gun.20/38", "charge.z.gun.20/161",
                "module.z.gun.20/1795", "module.z.gun.20/56", "module.z.gun.20/51"]));
        if (error is not null)
        {
            var raw = Assert.IsType<EngineException>(error); var actual = result.Failure!;
            Assert.Equal(raw.Code, actual.Code); Assert.Equal(raw.Message, actual.Message);
            Assert.Null(actual.Details); Assert.Null(actual.Issues); Assert.Null(actual.Attempt);
            Assert.Null(actual.ReadIndex); Assert.Equal(EveOrdinaryQualificationFailureKind.WeaponReload, actual.Kind);
            Assert.Single(result.CompletedWeaponChecks); Assert.Empty(result.CompletedWeaponTails);
            var context = Assert.IsType<EveOrdinaryWeaponReloadResult>(actual.ReloadContext);
            Assert.False(context.Succeeded); Assert.Null(context.Projection); Assert.Same(final, context.Final);
            Assert.Equal(plan.TailPlan!.Pairs[0].RootOffset + 4, result.Reads.Count);
            for (var i = 0; i < 3; i++) Assert.Same(result.Reads[result.Reads.Count - 3 + i], context.Reads[i]);
        }
        else
        {
            Assert.True(result.IsComplete);
            var reload = result.CompletedWeaponTails[0].Reload!;
            Equal(Serialize(expected), Serialize(reload.Projection));
            Assert.Equal(2, result.CompletedWeaponTails.Count);
        }
        Assert.Equal(result.PermitsUserReads ? 2 : 0,
            session.CompleteUserExplanation(result.PermitsUserReads).Reads.Count);
        WeaponTailAssertions.Actual(result);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Last_nominal_divide_is_after_reload_and_stops_later_final(bool reloadFirst)
    {
        var files = WeaponTailFixture.Files(capacity: reloadFirst ? 0 : 1, volume: 1);
        WeaponSourceFixture.Value(files, 20, 51, 1e-300);
        WeaponSourceFixture.Value(files, 30, 116, 1e100);
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request());
        var plan = WeaponTailFixture.Plan(fixture); var session = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        Assert.Single(result.CompletedWeaponChecks); Assert.Empty(result.CompletedWeaponTails);
        var final = result.CompletedWeaponChecks[0]; var failure = result.Failure!;
        Assert.Equal(reloadFirst ? "EVE_RELOAD_VOLUME" : "NON_FINITE", failure.Code);
        Assert.Equal(plan.TailPlan!.Pairs[0].RootOffset + 4, result.Reads.Count);
        Assert.Null(failure.Attempt); Assert.Null(failure.ReadIndex);
        if (reloadFirst) Assert.NotNull(failure.ReloadContext);
        else
        {
            Assert.Null(failure.ReloadContext);
            Assert.Equal(EveOrdinaryQualificationFailureKind.ConsumerArithmetic, failure.Kind);
            var context = failure.WeaponContext!;
            Assert.Equal(EveOrdinaryWeaponOperation.FiniteDivide, context.Operation);
            Assert.Same(final.PairPlan, context.PairPlan);
            StaticDataFixture.Bits(final.VolleyDamage, context.Operands[0]);
            StaticDataFixture.Bits(final.CycleSeconds, context.Operands[1]);
            StaticDataFixture.Bits(final.VolleyDamage / final.CycleSeconds, context.AttemptedValue);
            Assert.Equal(AttributeFault.NonFinite, context.ArithmeticFault);
            Assert.Equal(final.Reads.Take(9), context.OperandReads);
            Assert.Equal("NON_FINITE", Assert.Throws<EngineException>(() =>
                AttributeEvaluator.Finite(final.VolleyDamage / final.CycleSeconds)).Code);
        }
        Assert.DoesNotContain(result.Reads, r => r.Key.Item == "module.a.gun.3" && r.Key.Attribute == 51);
        Assert.Empty(session.CompleteUserEvaluation(false).CompletedRootIndices);
    }

    [Fact]
    public void Reload_arithmetic_nonfinite_preserves_original_nullable_result()
    {
        var files = WeaponTailFixture.Files(capacity: 2, volume: 1, duration: 0);
        WeaponSourceFixture.Value(files, 30, 116, double.MaxValue / 1.5);
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request());
        var plan = WeaponTailFixture.Plan(fixture); var session = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session);
        var failure = result.Failure!;
        Assert.Equal(EveOrdinaryQualificationFailureKind.ConsumerArithmetic, failure.Kind);
        Assert.Equal("NON_FINITE", failure.Code); Assert.Null(failure.Attempt); Assert.Null(failure.WeaponContext);
        var reload = failure.ReloadContext!; Assert.Same(result.CompletedWeaponChecks[0], reload.Final);
        Assert.Equal(EveOrdinaryWeaponReloadFailureKind.ConsumerArithmetic, reload.Failure!.Kind);
        Assert.Equal(AttributeFault.NonFinite, reload.Failure.ArithmeticFault);
        Assert.True(double.IsPositiveInfinity(reload.Failure.AttemptedValue!.Value));
        Assert.Throws<EngineException>(() => EveReload.Project(2, 1, 0, reload.Final.VolleyDamage,
            reload.Final.CycleSeconds, []));
        Assert.Empty(result.CompletedWeaponTails); Assert.Equal(5, result.Resources.Count);
        Assert.Empty(session.CompleteUserEvaluation(false).CompletedRootIndices);
    }

    [Theory]
    [InlineData(100000, 1, 1.7976931348623157e308, 0)]
    [InlineData(1, 4.9406564584124654e-324, 1.7976931348623157e308, 0)]
    [InlineData(1, 0, 1000, -0.0)]
    public void Real_produced_finals_keep_ieee_intermediate_overflow_underflow_and_signed_reload_zero(
        double count, double damage, double cycleMs, double duration)
    {
        var files = WeaponTailFixture.Files(capacity: count, volume: 1, duration: duration);
        WeaponSourceFixture.Value(files, 20, 51, cycleMs); WeaponSourceFixture.Value(files, 30, 116, damage);
        using var fixture = new EffectFixture(files, WeaponTailFixture.Request(1));
        var plan = WeaponTailFixture.Plan(fixture); var session = Query(plan).BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, session); Assert.True(result.IsComplete);
        var tail = Assert.Single(result.CompletedWeaponTails);
        var final = tail.Final;
        var raw = EveReload.Project(count, 1, duration / 1000, final.VolleyDamage, final.CycleSeconds, []);
        StaticDataFixture.Bits(raw.ColdSustainedDps, tail.Reload!.Projection!.ColdSustainedDps);
        StaticDataFixture.Bits(raw.ReloadSeconds, tail.Reload.Projection.ReloadSeconds);
        StaticDataFixture.Bits(AttributeEvaluator.Finite(final.VolleyDamage / final.CycleSeconds), tail.NominalDps);
        if (count == 100000)
        {
            Assert.True(double.IsPositiveInfinity(count * final.CycleSeconds));
            Assert.Equal(0, tail.Reload.Projection.ColdSustainedDps);
        }
        if (damage == double.Epsilon) Assert.Equal(0, tail.NominalDps);
        if (BitConverter.DoubleToInt64Bits(duration) == long.MinValue)
            Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(tail.Reload.Projection.ReloadSeconds));
        session.CompleteUserEvaluation(true);
    }
}
