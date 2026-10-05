using System.Security.Cryptography;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.WeaponReloadProjection;

public sealed class WeaponReloadProjectionTests
{
    [Fact]
    public void Direct_reference_is_the_qualified_frozen_raw_core()
    {
        var assembly = typeof(EveReload).Assembly;
        Assert.Same(assembly, typeof(ReloadSystem).Assembly);
        Assert.Equal("6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f",
            Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(assembly.Location))));
    }

    [Theory]
    [InlineData(0.3, 0.1, 5000, 3)]
    [InlineData(2, 0.025, 10000, 80)]
    [InlineData(1, 1, 0, 1)]
    [InlineData(100000, 1, 0, 100000)]
    [InlineData(100000.999, 1, 0, 100000)]
    [InlineData(1e9, 1e9, 1, 1)]
    [InlineData(1e-28, 1e-28, 0, 1)]
    public void Successful_capacity_boundaries_compare_every_frozen_projection_field(
        double capacity, double volume, double reloadMs, int count)
    {
        using var f = new ReloadNumericFixture(capacity, volume, reloadMs);
        var result = Compare(f.Inputs);
        Assert.True(result.Succeeded); Assert.Equal(count, result.Projection!.MagazineCharges);
    }

    [Theory]
    [InlineData(0, 1, -1, EveOrdinaryWeaponReloadFailureKind.Volume)]
    [InlineData(-0.0, 1, 0, EveOrdinaryWeaponReloadFailureKind.Volume)]
    [InlineData(-1, 1, 0, EveOrdinaryWeaponReloadFailureKind.Volume)]
    [InlineData(1, 0, 0, EveOrdinaryWeaponReloadFailureKind.Volume)]
    [InlineData(1, -1, 0, EveOrdinaryWeaponReloadFailureKind.Volume)]
    [InlineData(1000000001, 1, 0, EveOrdinaryWeaponReloadFailureKind.Volume)]
    [InlineData(1, 1000000001, 0, EveOrdinaryWeaponReloadFailureKind.Volume)]
    [InlineData(1, 1e-29, -1, EveOrdinaryWeaponReloadFailureKind.VolumePrecision)]
    [InlineData(100001.00001, 1, -1, EveOrdinaryWeaponReloadFailureKind.CapacityLimit)]
    [InlineData(1e9, 1e-28, 0, EveOrdinaryWeaponReloadFailureKind.CapacityLimit)]
    [InlineData(100001, 1, -1, EveOrdinaryWeaponReloadFailureKind.CapacityCount)]
    [InlineData(0.02, 0.03, -1, EveOrdinaryWeaponReloadFailureKind.CapacityCount)]
    [InlineData(1e-29, 1, 0, EveOrdinaryWeaponReloadFailureKind.CapacityCount)]
    [InlineData(1, 1, -1, EveOrdinaryWeaponReloadFailureKind.ReloadProjection)]
    public void Rejections_keep_decimal_order_and_original_exception_four_fields(
        double capacity, double volume, double reloadMs, EveOrdinaryWeaponReloadFailureKind kind)
    {
        using var f = new ReloadNumericFixture(capacity, volume, reloadMs);
        var result = Compare(f.Inputs);
        Assert.False(result.Succeeded); Assert.Null(result.Projection); Assert.Equal(kind, result.Failure!.Kind);
        Assert.Null(result.Failure.AttemptedValue); Assert.Equal(AttributeFault.None, result.Failure.ArithmeticFault);
    }

    public static TheoryData<double, double, double, double, double> ScalarCases => new()
    {
        { 3, 1, 300, 0.1, 0.2 },
        { 3, 1, 0, -0.0, 1 },
        { 3, 1, -0.0, 0, 1 },
        { 2, 1, 0, 1, double.MaxValue }, // Intermediate denominator infinity, finite zero endpoint.
        { 2, 1, 0, double.MaxValue, 1 }, // Infinite numerator, NON_FINITE endpoint.
        { 2, 1, 0, double.MaxValue, double.MaxValue }, // infinity/infinity, NON_FINITE endpoint.
        { 1, 1, 0, double.Epsilon, double.MaxValue }, // Underflow remains zero.
        { 1, 1, 0, 1, double.Epsilon },
        { 3, 1, double.MaxValue, 1e-300, 1e300 },
        { 1, 1, 0, -1, 1 },
        { 1, 1, 0, double.NaN, 1 },
        { 1, 1, 0, double.PositiveInfinity, 1 },
        { 1, 1, 0, 1, 0 },
        { 1, 1, 0, 1, -0.0 },
        { 1, 1, 0, 1, -1 },
        { 1, 1, 0, 1, double.NaN },
        { 1, 1, 0, 1, double.PositiveInfinity },
    };

    [Theory]
    [MemberData(nameof(ScalarCases))]
    public void Scalar_controls_use_original_cold_sustained_rule_and_only_endpoint_finite(
        double capacity, double volume, double reloadMs, double damage, double cycle)
    {
        using var f = new ReloadNumericFixture(capacity, volume, reloadMs);
        var inputs = f.Scalars(damage, cycle);
        var result = Compare(inputs);
        var count = EveReload.MagazineCharges(capacity, volume);
        var reloadSeconds = reloadMs / 1000;
        if (result.Succeeded)
        {
            Bits(ReloadSystem.ColdSustainedDps(count, reloadSeconds, damage, cycle),
                result.Projection!.ColdSustainedDps);
            if (cycle == double.MaxValue && damage == 1) Bits(0, result.Projection.ColdSustainedDps);
        }
        else
        {
            var error = Assert.Throws<EngineException>(() =>
                ReloadSystem.ColdSustainedDps(count, reloadSeconds, damage, cycle));
            Failure(error, result.Failure!);
            if (error.Code == "NON_FINITE")
            {
                Assert.Equal(EveOrdinaryWeaponReloadFailureKind.ConsumerArithmetic, result.Failure!.Kind);
                Assert.Equal(AttributeFault.NonFinite, result.Failure.ArithmeticFault);
                Assert.True(result.Failure.AttemptedValue.HasValue);
                Assert.False(double.IsFinite(result.Failure.AttemptedValue.Value));
            }
            else Assert.Equal(EveOrdinaryWeaponReloadFailureKind.ReloadProjection, result.Failure!.Kind);
        }
    }

    [Theory]
    [InlineData(false, false)] [InlineData(true, false)]
    [InlineData(false, true)] [InlineData(true, true)]
    public void Inputs_results_and_sources_keep_original_identity_and_closed_lists(bool explain, bool missile)
    {
        using var f = new ReloadNumericFixture(explain: explain, missile: missile);
        var result = Compare(f.Inputs);
        Assert.True(result.Succeeded); Assert.Same(f.Final, result.Final);
        Assert.Same(f.Final.PairPlan, result.PairPlan); Assert.Same(f.Final.Pair, result.Pair);
        Assert.Same(f.Final.Installation, result.Installation); Assert.Same(f.Inputs.Reads, result.Reads);
        Assert.Same(f.Reads[0], f.Inputs.CapacityRead); Assert.Same(f.Reads[1], f.Inputs.ChargeVolumeRead);
        Assert.Same(f.Reads[2], f.Inputs.ReloadRead);
        for (var i = 0; i < 3; i++)
        {
            Assert.Same(f.Reads[i], result.Reads[i]); Assert.Same(f.Tail.Reads[i], result.Reads[i]);
            Assert.Same(f.Tail.Reads[i].Source, result.Reads[i].Source);
            Assert.Equal(f.Reads[i].ValueBits, result.Reads[i].ValueBits);
        }
        Assert.Equal(3, f.Tail.Reads.Count); Assert.True(f.Tail.HasNextQualificationRoot);
        var later = f.Tail.ReadNextQualificationRoot(); Assert.Equal(51, later.Key.Attribute);
        Assert.Equal(4, f.Tail.Reads.Count); Assert.Equal(3, result.Reads.Count);
        Assert.False(f.Tail.IsCompleted); Assert.Same(f.Inputs, result.Inputs);
        ExplanationAssertions.ReadOnly(result.Reads); ExplanationAssertions.ReadOnly(result.Projection!.AttributeKeys);
        Assert.Empty(typeof(EveOrdinaryWeaponReloadInputs).GetConstructors());
        Assert.Empty(typeof(EveOrdinaryWeaponReloadProjection).GetConstructors());
        Assert.Empty(typeof(EveOrdinaryWeaponReloadResult).GetConstructors());
        Assert.Null(typeof(EveOrdinaryWeaponReloadProjection).GetProperty("NominalDps"));
        Assert.Null(typeof(EveOrdinaryWeaponReloadResult).GetProperty("NominalDps"));
    }

    [Fact]
    public void Reload_rule_does_not_move_nominal_dps_output_ahead_of_the_tail()
    {
        using var f = new ReloadNumericFixture(1, 1, 1000);
        var inputs = f.Scalars(1, double.Epsilon);
        Assert.False(double.IsFinite(inputs.Final.VolleyDamage / inputs.Final.CycleSeconds));
        var result = Compare(inputs);
        Assert.True(result.Succeeded); Bits(1, result.Projection!.ColdSustainedDps);
    }

    private static EveOrdinaryWeaponReloadResult Compare(EveOrdinaryWeaponReloadInputs inputs)
    {
        // Expectations come directly from the loaded frozen Core, not an implementation of the new algorithm.
        var module = inputs.Pair.Module.Id; var charge = inputs.Pair.Charge.Id;
        string[] keys = [module + "/38", charge + "/161", module + "/1795", module + "/56", module + "/51"];
        EveReloadProjection? expected = null; EngineException? error = null;
        try
        {
            expected = EveReload.Project(inputs.CapacityRead.Value!.Value, inputs.ChargeVolumeRead.Value!.Value,
                inputs.ReloadRead.Value!.Value / 1000, inputs.Final.VolleyDamage, inputs.Final.CycleSeconds, keys);
        }
        catch (EngineException caught) { error = caught; }
        var result = EveOrdinaryWeaponReload.Project(inputs);
        Assert.Same(inputs, result.Inputs); Assert.Same(inputs.Final, result.Final);
        Assert.Same(inputs.Pair, result.Pair); Assert.Same(inputs.Installation, result.Installation);
        Assert.Same(inputs.Reads, result.Reads);
        if (error is not null)
        {
            Assert.False(result.Succeeded); Assert.Null(result.Projection); Assert.NotNull(result.Failure);
            Failure(error, result.Failure);
        }
        else
        {
            Assert.True(result.Succeeded); Assert.Null(result.Failure); Assert.NotNull(expected);
            var actual = Assert.IsType<EveOrdinaryWeaponReloadProjection>(result.Projection);
            Bits(expected.MagazineCubicMeters, actual.MagazineCubicMeters);
            Bits(expected.ChargeCubicMeters, actual.ChargeCubicMeters);
            Assert.Equal(expected.MagazineCharges, actual.MagazineCharges);
            Bits(expected.ReloadSeconds, actual.ReloadSeconds);
            Bits(expected.ColdSustainedDps, actual.ColdSustainedDps);
            Assert.Equal(expected.AttributeKeys, actual.AttributeKeys);
            Assert.Equal(expected.Scope, actual.Scope); Assert.Equal(expected.RuleVersion, actual.RuleVersion);
        }
        return result;
    }

    private static void Failure(EngineException expected, EveOrdinaryWeaponReloadFailure actual)
    {
        Assert.Equal(expected.Code, actual.Code); Assert.Equal(expected.Message, actual.Message);
        Assert.Null(expected.Details); Assert.Null(actual.Details);
        Assert.Null(expected.Issues); Assert.Null(actual.Issues);
    }

    private static void Bits(double expected, double actual)
        => Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));
}
