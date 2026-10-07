using NEngine.Core;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes;

public sealed class AttributeScalarArithmeticTests
{
    [Theory]
    [InlineData(2.125, 3.375)]
    [InlineData(double.Epsilon, 0.5)]
    [InlineData(-double.Epsilon, 0.5)]
    [InlineData(double.MaxValue, 0.5)]
    public void Multiply_matches_frozen_finite_operation_bits(double left, double right)
        => AssertProduct(left, right);

    [Fact]
    public void Multiply_preserves_each_signed_zero_operand_combination()
    {
        AssertProduct(-0.0, 2.0);
        AssertProduct(+0.0, -2.0);
        AssertProduct(-0.0, -2.0);
    }

    private static void AssertProduct(double left, double right)
    {
        var expected = AttributeEvaluator.Finite(left * right);
        Assert.Equal(AttributeFault.None, AttributeScalarArithmetic.FiniteMultiply(left, right, out var actual));
        Bits(expected, actual);
    }

    [Theory]
    [InlineData(double.MaxValue, 2.0)]
    [InlineData(-double.MaxValue, 2.0)]
    public void Multiply_preserves_the_nonfinite_attempt_and_frozen_fault(double left, double right)
    {
        var expected = Assert.Throws<EngineException>(() => AttributeEvaluator.Finite(left * right));
        Assert.Equal("NON_FINITE", expected.Code);
        Assert.Equal("Non-finite number.", expected.Message);
        Assert.Equal(AttributeFault.NonFinite,
            AttributeScalarArithmetic.FiniteMultiply(left, right, out var actual));
        Bits(left * right, actual);
    }

    [Theory]
    [InlineData(3500.0, 1000.0, 3.5)]
    [InlineData(-0.0, 1000.0, -0.0)]
    [InlineData(double.Epsilon, 1000.0, +0.0)]
    [InlineData(-double.Epsilon, 1000.0, -0.0)]
    [InlineData(1.0, +0.0, double.PositiveInfinity)]
    [InlineData(1.0, -0.0, double.NegativeInfinity)]
    [InlineData(0.0, 0.0, double.NaN)]
    public void Divide_preserves_IEEE_bits_without_formula_zero_policy(double left, double right, double expected)
        => Bits(expected, AttributeScalarArithmetic.IeeeDivide(left, right));

    [Fact]
    public void Sum_matches_frozen_dictionary_value_order_including_signed_zero_and_empty()
    {
        AssertSum([]);
        AssertSum([-0.0]);
        AssertSum([-0.0, -0.0, +0.0, -0.0]);
        AssertSum([1e16, 1, -1e16, 1]);
        AssertSum([1e16, -1e16, 1, 1]);
        AssertSum([double.Epsilon, double.Epsilon, -double.Epsilon, 0]);
        AttributeScalarArithmetic.OrderedSumFinite([1e16, 1, -1e16, 1], out var first);
        AttributeScalarArithmetic.OrderedSumFinite([1e16, -1e16, 1, 1], out var reordered);
        Assert.NotEqual(BitConverter.DoubleToInt64Bits(first), BitConverter.DoubleToInt64Bits(reordered));
    }

    [Theory]
    [InlineData(double.MaxValue, double.MaxValue, -double.MaxValue, -double.MaxValue)]
    [InlineData(-double.MaxValue, -double.MaxValue, double.MaxValue, double.MaxValue)]
    public void Sum_retains_final_nonfinite_attempt_after_all_ordered_additions(double a, double b,
        double c, double d)
    {
        var values = new Dictionary<string, double> { ["em"] = a, ["explosive"] = b,
            ["kinetic"] = c, ["thermal"] = d };
        var expected = Assert.Throws<EngineException>(() => AttributeEvaluator.Finite(values.Values.Sum()));
        Assert.Equal("NON_FINITE", expected.Code);
        Assert.Equal("Non-finite number.", expected.Message);
        Assert.Equal(AttributeFault.NonFinite,
            AttributeScalarArithmetic.OrderedSumFinite([a, b, c, d], out var actual));
        Bits(values.Values.Sum(), actual);
    }

    [Fact]
    public void Sum_checks_finite_only_after_the_final_addition()
    {
        var values = new Dictionary<string, double> { ["em"] = double.MaxValue,
            ["explosive"] = double.MaxValue, ["kinetic"] = double.NegativeInfinity, ["thermal"] = 0 };
        Assert.Equal(AttributeFault.NonFinite, AttributeScalarArithmetic.OrderedSumFinite(
            [double.MaxValue, double.MaxValue, double.NegativeInfinity, 0], out var actual));
        // Returning at the intermediate overflow would retain infinity instead of the final NaN.
        Assert.True(double.IsNaN(actual));
        Bits(values.Values.Sum(), actual);
        Assert.Equal("NON_FINITE", Assert.Throws<EngineException>(
            () => AttributeEvaluator.Finite(values.Values.Sum())).Code);
    }

    private static void AssertSum(double[] values)
    {
        var ordered = new Dictionary<int, double>();
        for (var i = 0; i < values.Length; i++) ordered.Add(i, values[i]);
        var expected = AttributeEvaluator.Finite(ordered.Values.Sum());
        Assert.Equal(AttributeFault.None, AttributeScalarArithmetic.OrderedSumFinite(values, out var actual));
        Bits(expected, actual);
    }

    private static void Bits(double expected, double actual)
        => Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));
}
