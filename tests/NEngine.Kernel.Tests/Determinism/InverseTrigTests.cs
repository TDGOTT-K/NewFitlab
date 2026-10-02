using NEngine.Kernel.Determinism;
using Xunit;

namespace NEngine.Kernel.Tests.Determinism;

public sealed class InverseTrigTests
{
    private const ulong Sign = 0x8000000000000000UL;
    private const ulong HalfPi = 0x3ff921fb54442d18UL;
    private const ulong Pi = 0x400921fb54442d18UL;
    private const ulong QuarterPi = 0x3fe921fb54442d18UL;
    private const ulong ThreeQuarterPi = 0x4002d97c7f3321d2UL;
    private const ulong QuietBit = 0x0008000000000000UL;
    private const int InputCount = 4096;

    [Fact]
    public void Atan2AxesAndInfinitiesMatchExactBits()
    {
        double[] inputs = [0.0, FromBits(Sign), 1.0, -1.0, double.PositiveInfinity, double.NegativeInfinity];
        ulong[,] expected =
        {
            { 0, Pi, 0, Pi, 0, Pi },
            { Sign, Pi | Sign, Sign, Pi | Sign, Sign, Pi | Sign },
            { HalfPi, HalfPi, QuarterPi, ThreeQuarterPi, 0, Pi },
            { HalfPi | Sign, HalfPi | Sign, QuarterPi | Sign, ThreeQuarterPi | Sign, Sign, Pi | Sign },
            { HalfPi, HalfPi, HalfPi, HalfPi, QuarterPi, ThreeQuarterPi },
            { HalfPi | Sign, HalfPi | Sign, HalfPi | Sign, HalfPi | Sign, QuarterPi | Sign,
                ThreeQuarterPi | Sign },
        };

        for (var row = 0; row < inputs.Length; row++)
            for (var column = 0; column < inputs.Length; column++)
                EqualBits(expected[row, column], DetMath.Atan2(inputs[row], inputs[column]));
    }

    [Fact]
    public void AtanPreservesZerosTinyInputsAndInfinitySigns()
    {
        ulong[] exactInputs = [0, Sign, 1, Sign | 1, 0x0010000000000000UL, 0x8010000000000000UL];
        foreach (var bits in exactInputs) EqualBits(bits, DetMath.Atan(FromBits(bits)));
        EqualBits(HalfPi, DetMath.Atan(double.PositiveInfinity));
        EqualBits(HalfPi | Sign, DetMath.Atan(double.NegativeInfinity));
        EqualBits(QuarterPi, DetMath.Atan(1.0));
        EqualBits(QuarterPi | Sign, DetMath.Atan(-1.0));
        // Independent fdlibm s_atan.c high-word constants at exact reduction centers.
        EqualBits(0x3fddac670561bb4fUL, DetMath.Atan(0.5));
        EqualBits(0x3fddac670561bb4fUL | Sign, DetMath.Atan(-0.5));
        EqualBits(0x3fef730bd281f69bUL, DetMath.Atan(1.5));
        EqualBits(0x3fef730bd281f69bUL | Sign, DetMath.Atan(-1.5));
    }

    [Fact]
    public void AcosEndpointsAndDomainFailuresMatchExactBits()
    {
        EqualBits(0, DetMath.Acos(1.0));
        EqualBits(Pi, DetMath.Acos(-1.0));
        EqualBits(HalfPi, DetMath.Acos(0.0));
        EqualBits(HalfPi, DetMath.Acos(FromBits(Sign)));
        EqualBits(HalfPi, DetMath.Acos(double.Epsilon));
        EqualBits(HalfPi, DetMath.Acos(-double.Epsilon));

        double[] invalid =
        [
            FromBits(0x3ff0000000000001UL), FromBits(0xbff0000000000001UL),
            2.0, -2.0, double.MaxValue, -double.MaxValue,
            double.PositiveInfinity, double.NegativeInfinity,
        ];
        foreach (var x in invalid)
        {
            var actual = DetMath.Acos(x);
            Assert.True(double.IsNaN(actual), $"acos domain x=0x{Bits(x):x16}");
            EqualBits(Bits(double.NaN), actual);
        }
    }

    [Fact]
    public void NaNPayloadsAndSignsAreQuietedWithoutBeingLost()
    {
        ulong[] payloads =
        [
            0x7ff8000000000123UL, 0xfff8000000000456UL,
            0x7ff0000000000123UL, 0xfff0000000000456UL,
            0x7ff0000100000000UL, 0xfff0000100000000UL,
        ];
        foreach (var bits in payloads)
        {
            var x = FromBits(bits);
            var quiet = bits | QuietBit;
            EqualBits(quiet, DetMath.Atan(x));
            EqualBits(quiet, DetMath.Acos(x));
            EqualBits(quiet, DetMath.Atan2(x, 1.0));
            EqualBits(quiet, DetMath.Atan2(1.0, x));
            EqualBits(quiet, DetMath.Atan2(x, double.PositiveInfinity));
            EqualBits(quiet, DetMath.Atan2(double.NegativeInfinity, x));
            EqualBits(quiet, DetMath.Atan2(0.0, x));
            EqualBits(quiet, DetMath.Atan2(x, FromBits(Sign)));
            EqualBits(quiet, DetMath.Atan2(x, x));
        }
    }

    [Fact]
    public void ReductionBoundariesAndTheirNeighborsStayWithinOneUlp()
    {
        ulong[] atanBoundaries =
        [
            0x3e20000000000000UL, 0x3fdc000000000000UL, 0x3fe6000000000000UL,
            0x3ff3000000000000UL, 0x4003800000000000UL, 0x4410000000000000UL,
        ];
        foreach (var bits in atanBoundaries)
        {
            for (var offset = -1; offset <= 1; offset++)
            {
                var x = FromBits((ulong)((long)bits + offset));
                WithinOneUlp(Math.Atan(x), DetMath.Atan(x), $"atan x=0x{Bits(x):x16}");
                WithinOneUlp(Math.Atan(-x), DetMath.Atan(-x), $"atan x=0x{Bits(-x):x16}");
                EqualBits(Bits(DetMath.Atan(x)) | Sign, DetMath.Atan(-x));
            }
        }

        ulong[] acosBoundaries =
            [0x3c60000000000000UL, 0x3fe0000000000000UL, 0x3ff0000000000000UL];
        foreach (var bits in acosBoundaries)
        {
            for (var offset = -1; offset <= 1; offset++)
            {
                var x = FromBits((ulong)((long)bits + offset));
                if (x > 1.0) continue;
                WithinOneUlp(Math.Acos(x), DetMath.Acos(x), $"acos x=0x{Bits(x):x16}");
                WithinOneUlp(Math.Acos(-x), DetMath.Acos(-x), $"acos x=0x{Bits(-x):x16}");
            }
        }
    }

    [Fact]
    public void Atan2ExtremeRatiosAndSubnormalsStayWithinOneUlp()
    {
        double[] magnitudes =
        [
            double.Epsilon, FromBits(0x000fffffffffffffUL), FromBits(0x0010000000000000UL),
            Math.ScaleB(1.0, -62), Math.ScaleB(1.0, -61), Math.ScaleB(1.0, -60),
            1.0, Math.ScaleB(1.0, 60), Math.ScaleB(1.0, 61), Math.ScaleB(1.0, 62), double.MaxValue,
        ];
        foreach (var x in magnitudes)
        {
            foreach (var y in magnitudes)
            {
                for (var quadrant = 0; quadrant < 4; quadrant++)
                {
                    var signedY = (quadrant & 1) == 0 ? y : -y;
                    var signedX = (quadrant & 2) == 0 ? x : -x;
                    CheckAtan2(signedY, signedX);
                }
            }
        }
        EqualBits(0, DetMath.Atan2(double.Epsilon, double.MaxValue));
        EqualBits(Sign, DetMath.Atan2(-double.Epsilon, double.MaxValue));
        EqualBits(Pi, DetMath.Atan2(double.Epsilon, -double.MaxValue));
        EqualBits(Pi | Sign, DetMath.Atan2(-double.Epsilon, -double.MaxValue));
    }

    [Fact]
    public void Fixed4096InputsPerEntryStayWithinOneUlp()
    {
        // Integer-only SplitMix64 fixes input bits independently of System.Random and its runtime version.
        ulong state = 0x5441095a17c0ffeeUL;
        for (var i = 0; i < InputCount; i++)
        {
            var first = NextBits(ref state);
            var second = NextBits(ref state);
            var x = Finite(first);
            var y = Finite(second);
            switch (i & 3)
            {
                case 1:
                    x = Unit(first) * 4.0 - 2.0;
                    y = Unit(second) * 4.0 - 2.0;
                    break;
                case 2:
                    x = Math.ScaleB(1.0, (int)(first % 2041) - 1020);
                    y = x * (Unit(second) * 3.0 + 0.125);
                    if ((first & Sign) != 0) x = -x;
                    if ((second & Sign) != 0) y = -y;
                    break;
                case 3:
                    x = (first & Sign) == 0 ? 1.0 : -1.0;
                    break;
            }

            CheckAtan2(y, x);
            WithinOneUlp(Math.Atan(y), DetMath.Atan(y), $"atan i={i} x=0x{Bits(y):x16}");
            EqualBits(Bits(DetMath.Atan(y)) ^ Sign, DetMath.Atan(-y));

            var acosX = (i & 3) switch
            {
                0 => Unit(first) * 2.0 - 1.0,
                1 => FromBits(first & 0x800fffffffffffffUL),
                2 => FromBits(0x3ff0000000000000UL - (first % 1048576)) *
                    ((first & Sign) == 0 ? 1.0 : -1.0),
                _ => Math.ScaleB(Unit(first), -(int)(second % 1075)) *
                    ((first & Sign) == 0 ? 1.0 : -1.0),
            };
            WithinOneUlp(Math.Acos(acosX), DetMath.Acos(acosX), $"acos i={i} x=0x{Bits(acosX):x16}");
        }
    }

    private static void CheckAtan2(double y, double x) =>
        WithinOneUlp(Math.Atan2(y, x), DetMath.Atan2(y, x),
            $"atan2 y=0x{Bits(y):x16} x=0x{Bits(x):x16}");

    private static void WithinOneUlp(double expected, double actual, string input)
    {
        Assert.True(double.IsFinite(actual), $"{input} actual=0x{Bits(actual):x16}");
        var left = OrderedBits(expected);
        var right = OrderedBits(actual);
        var distance = left >= right ? left - right : right - left;
        Assert.True(distance <= 1,
            $"{input} expected=0x{Bits(expected):x16} actual=0x{Bits(actual):x16} ulp={distance}");
    }

    private static ulong OrderedBits(double x)
    {
        var bits = Bits(x);
        return (bits & Sign) == 0 ? bits | Sign : ~bits;
    }

    private static void EqualBits(ulong expected, double actual) => Assert.Equal(expected, Bits(actual));

    private static ulong Bits(double x) => (ulong)BitConverter.DoubleToInt64Bits(x);

    private static double FromBits(ulong bits) => BitConverter.Int64BitsToDouble((long)bits);

    private static double Finite(ulong bits)
    {
        if ((bits & 0x7ff0000000000000UL) == 0x7ff0000000000000UL) bits ^= 0x0010000000000000UL;
        return FromBits(bits);
    }

    private static double Unit(ulong bits) => (bits >> 11) / 9007199254740992.0;

    private static ulong NextBits(ref ulong state)
    {
        state = unchecked(state + 0x9e3779b97f4a7c15UL);
        var value = state;
        value = unchecked((value ^ (value >> 30)) * 0xbf58476d1ce4e5b9UL);
        value = unchecked((value ^ (value >> 27)) * 0x94d049bb133111ebUL);
        return value ^ (value >> 31);
    }
}
