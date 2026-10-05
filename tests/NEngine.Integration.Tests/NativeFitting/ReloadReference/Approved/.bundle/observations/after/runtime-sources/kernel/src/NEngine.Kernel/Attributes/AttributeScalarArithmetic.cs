namespace NEngine.Kernel.Attributes;

// Shared IEEE scalar operations for formula evaluation and admitted root consumers.
// These operations do not create attribute state or attach game-specific failure context.
internal static class AttributeScalarArithmetic
{
    internal static double Add(double left, double right) => left + right;

    internal static double Multiply(double left, double right) => left * right;

    internal static double IeeeDivide(double left, double right) => left / right;

    internal static AttributeFault Finite(double value)
        => double.IsFinite(value) ? AttributeFault.None : AttributeFault.NonFinite;

    internal static AttributeFault FiniteMultiply(double left, double right, out double result)
    {
        result = Multiply(left, right);
        return Finite(result);
    }

    internal static AttributeFault OrderedSumFinite(ReadOnlySpan<double> values, out double result)
    {
        result = 0.0;
        for (var i = 0; i < values.Length; i++) result = Add(result, values[i]);
        return Finite(result);
    }
}
