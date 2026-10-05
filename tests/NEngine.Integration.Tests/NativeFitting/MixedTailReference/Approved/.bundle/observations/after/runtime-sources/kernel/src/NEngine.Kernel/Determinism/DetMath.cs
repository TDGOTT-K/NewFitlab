namespace NEngine.Kernel.Determinism;

/// <summary>
/// Bitwise-deterministic elementary functions (fdlibm 5.3 ports, pure IEEE double arithmetic).
/// <c>+ - * /</c> and <see cref="Sqrt"/> are correctly rounded by IEEE 754 and may be used directly.
/// Never call <c>System.Math</c> transcendental functions from rule code; their results vary by platform CRT.
/// </summary>
public static partial class DetMath
{
    public const double PositiveInfinity = double.PositiveInfinity;

    /// <summary>IEEE 754 square root (correctly rounded on every conforming platform).</summary>
    public static double Sqrt(double x) => System.Math.Sqrt(x);

    public static double Abs(double x) =>
        BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) & long.MaxValue);

    /// <summary>Same semantics as <c>Math.Max</c>: NaN propagates, +0 is greater than -0.</summary>
    public static double Max(double a, double b) => System.Math.Max(a, b);

    /// <summary>Same semantics as <c>Math.Min</c>: NaN propagates, -0 is less than +0.</summary>
    public static double Min(double a, double b) => System.Math.Min(a, b);

    public static double Floor(double x) => System.Math.Floor(x);

    public static double Ceiling(double x) => System.Math.Ceiling(x);

    /// <summary>Round half to even (banker's rounding), exact.</summary>
    public static double RoundEven(double x) => System.Math.Round(x, MidpointRounding.ToEven);

    internal static int High(double x) => (int)(BitConverter.DoubleToInt64Bits(x) >> 32);

    internal static uint Low(double x) => (uint)BitConverter.DoubleToInt64Bits(x);

    internal static double FromWords(int high, uint low) =>
        BitConverter.Int64BitsToDouble(((long)high << 32) | low);

    internal static double WithHigh(double x, int high) => FromWords(high, Low(x));

    internal static double WithLow(double x, uint low) => FromWords(High(x), low);
}
