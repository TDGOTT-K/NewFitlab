using static NEngine.Integration.Tests.OraclePatch.OraclePatchFixture;
using Xunit;

namespace NEngine.Integration.Tests.OraclePatch;

[Collection("OraclePatch")]
public sealed class PatchedHyperbolicTests(OraclePatchFixture fixture)
{
    private const ulong Sign = 0x8000000000000000UL;
    private const ulong QuietBit = 0x0008000000000000UL;
    private const int InputCount = 4096;
    private const int FiniteExponentCount = 2047;

    [Fact]
    public void AsinhZerosTinyValuesAndInfinitiesMatchExactBits()
    {
        ulong[] magnitudes =
        [
            0, 1, 2, 0x000fffffffffffffUL, 0x0010000000000000UL, 0x0010000000000001UL,
            0x3c90000000000000UL, 0x3e2fffffffffffffUL,
        ];
        foreach (var bits in magnitudes)
        {
            EqualBits(bits, fixture.Unary("Asinh")(FromBits(bits)));
            EqualBits(bits | Sign, fixture.Unary("Asinh")(FromBits(bits | Sign)));
        }
        EqualBits(0x7ff0000000000000UL, fixture.Unary("Asinh")(double.PositiveInfinity));
        EqualBits(0xfff0000000000000UL, fixture.Unary("Asinh")(double.NegativeInfinity));
    }

    [Fact]
    public void NaNPayloadsAndSignsAreQuietedWithoutBeingLost()
    {
        ulong[] payloads =
        [
            0x7ff8000000000123UL, 0xfff8000000000456UL,
            0x7ff0000000000001UL, 0xfff0000000000001UL,
            0x7ff0000100000000UL, 0xfff0000100000000UL,
            0x7fffffffffffffffUL, 0xffffffffffffffffUL,
        ];
        foreach (var bits in payloads)
        {
            var x = FromBits(bits);
            EqualBits(bits | QuietBit, fixture.Unary("Asinh")(x));
            EqualBits(bits | QuietBit, fixture.Unary("Log1p")(x));
        }
    }

    [Fact]
    public void AsinhPiecewiseBoundariesAndNeighborsStayWithinOneUlp()
    {
        ulong[] boundaries =
        [
            0x3e30000000000000UL, // Exact tiny-input cutoff, 2^-28.
            0x4000000000000000UL, 0x4000000100000000UL, // 2 and the high-word switch above 2.
            0x41b0000000000000UL, 0x41b0000100000000UL, // 2^28 and its high-word switch.
        ];
        foreach (var bits in boundaries)
        {
            for (var offset = -1; offset <= 1; offset++)
            {
                var x = FromBits((ulong)((long)bits + offset));
                CheckAsinh(x, $"asinh boundary x=0x{RawBits(x):x16}");
                CheckAsinh(-x, $"asinh boundary x=0x{RawBits(-x):x16}");
            }
        }
    }

    [Fact]
    public void AsinhSubnormalsOrdinaryValuesAndFiniteExtremesStayWithinOneUlp()
    {
        ulong[] inputs =
        [
            1, 0x0008000000000000UL, 0x000fffffffffffffUL, 0x0010000000000000UL,
            0x3e30000000000001UL, 0x3fd0000000000000UL, 0x3fe0000000000000UL,
            0x3ff0000000000000UL, 0x4008000000000000UL, 0x4010000000000000UL,
            0x4330000000000000UL, 0x7fdfffffffffffffUL, 0x7feffffffffffffeUL, 0x7fefffffffffffffUL,
        ];
        foreach (var bits in inputs)
        {
            var x = FromBits(bits);
            CheckAsinh(x, $"asinh extreme x=0x{bits:x16}");
            CheckAsinh(-x, $"asinh extreme x=0x{RawBits(-x):x16}");
        }
    }

    [Fact]
    public void Fixed4096AsinhInputsCoverEveryFiniteExponentWithinOneUlp()
    {
        // Two complete exponent sweeps, one of each sign, with fixed SplitMix64 mantissas.
        ulong state = 0x5441115a17c0ffeeUL;
        var positiveExponents = new bool[FiniteExponentCount];
        var negativeExponents = new bool[FiniteExponentCount];
        for (var i = 0; i < InputCount; i++)
        {
            var exponent = i % FiniteExponentCount;
            var bits = (NextBits(ref state) & 0x000fffffffffffffUL) | ((ulong)exponent << 52);
            if (i >= FiniteExponentCount)
            {
                bits |= Sign;
                negativeExponents[exponent] = true;
            }
            else
            {
                positiveExponents[exponent] = true;
            }
            CheckAsinh(FromBits(bits), $"asinh i={i} x=0x{bits:x16}");
        }
        for (var exponent = 0; exponent < FiniteExponentCount; exponent++)
            Assert.True(positiveExponents[exponent] && negativeExponents[exponent],
                $"missing finite exponent={exponent}");
    }

    [Fact]
    public void Log1pZerosTinyValuesAndDomainEdgesMatchExactBits()
    {
        ulong[] exact = [0, 1, 0x000fffffffffffffUL, 0x0010000000000000UL, 0x3c8fffffffffffffUL];
        foreach (var bits in exact)
        {
            EqualBits(bits, fixture.Unary("Log1p")(FromBits(bits)));
            EqualBits(bits | Sign, fixture.Unary("Log1p")(FromBits(bits | Sign)));
        }
        var tiny = FromBits(0x3c90000000000000UL);
        Assert.Equal(1.0, 1.0 + tiny);
        EqualBits(RawBits(tiny), fixture.Unary("Log1p")(tiny));
        EqualBits(RawBits(-tiny), fixture.Unary("Log1p")(-tiny));
        EqualBits(0x7ff0000000000000UL, fixture.Unary("Log1p")(double.PositiveInfinity));
        EqualBits(0xfff0000000000000UL, fixture.Unary("Log1p")(-1.0));
        double[] invalid = [FromBits(0xbff0000000000001UL), -2.0, -double.MaxValue, double.NegativeInfinity];
        foreach (var x in invalid)
        {
            var actual = fixture.Unary("Log1p")(x);
            Assert.True(double.IsNaN(actual), $"log1p domain x=0x{RawBits(x):x16}");
            EqualBits(RawBits(double.NaN), actual);
        }
    }

    [Fact]
    public void Log1pReductionAndCompensationMatchIndependentRoundedReferences()
    {
        // Rounded Decimal ln(1+x), with x decoded exactly and 160 decimal digits; no binary 1+x.
        (ulong Input, ulong Rounded)[] references =
        [
            (0x3c8fffffffffffffUL, 0x3c8fffffffffffffUL),
            (0x3c90000000000000UL, 0x3c90000000000000UL),
            (0x3c90000000000001UL, 0x3c90000000000001UL),
            (0xbc8fffffffffffffUL, 0xbc8fffffffffffffUL),
            (0xbc90000000000000UL, 0xbc90000000000000UL),
            (0xbc90000000000001UL, 0xbc90000000000001UL),
            (0x3e1fffffffffffffUL, 0x3e1fffffff7fffffUL),
            (0x3e20000000000000UL, 0x3e1fffffff800000UL),
            (0x3e20000000000001UL, 0x3e1fffffff800002UL),
            (0xbe1fffffffffffffUL, 0xbe20000000400000UL),
            (0xbe20000000000000UL, 0xbe20000000400000UL),
            (0xbe20000000000001UL, 0xbe20000000400001UL),
            (0x3fda8279ffffffffUL, 0x3fd62e43471c5d9dUL),
            (0x3fda827a00000000UL, 0x3fd62e43471c5d9eUL),
            (0x3fda827a00000001UL, 0x3fd62e43471c5d9fUL),
            (0xbfd2bec2ffffffffUL, 0xbfd62e42b6d8163fUL),
            (0xbfd2bec300000000UL, 0xbfd62e42b6d81641UL),
            (0xbfd2bec300000001UL, 0xbfd62e42b6d81642UL),
            (0x3fe0000000000000UL, 0x3fd9f323ecbf984cUL),
            (0x3ff0000000000001UL, 0x3fe62e42fefa39f0UL),
            (0x3ff0000200000000UL, 0x3fe62e44fefa29efUL),
            (0x3fffffffffffffffUL, 0x3ff193ea7aad030aUL),
            (0x433fffffffffffffUL, 0x40425e4f7b2737faUL),
            (0x4340000000000000UL, 0x40425e4f7b2737faUL),
            (0x4340000000000001UL, 0x40425e4f7b2737faUL),
            (0xbfefffffffffffffUL, 0xc0425e4f7b2737faUL),
            (0x7fefffffffffffffUL, 0x40862e42fefa39efUL),
        ];
        foreach (var (input, rounded) in references)
            WithinOneUlp(FromBits(rounded), fixture.Unary("Log1p")(FromBits(input)), $"log1p x=0x{input:x16}");
    }

    private void CheckAsinh(double x, string input)
    {
        var actual = fixture.Unary("Asinh")(x);
        WithinOneUlp(Math.Asinh(x), actual, input);
        EqualBits(RawBits(actual) ^ Sign, fixture.Unary("Asinh")(-x));
    }

    private static void WithinOneUlp(double expected, double actual, string input)
    {
        Assert.True(double.IsFinite(actual), $"{input} actual=0x{RawBits(actual):x16}");
        var left = OrderedBits(expected);
        var right = OrderedBits(actual);
        var distance = left >= right ? left - right : right - left;
        Assert.True(distance <= 1,
            $"{input} expected=0x{RawBits(expected):x16} actual=0x{RawBits(actual):x16} ulp={distance}");
    }

    private static ulong OrderedBits(double x)
    {
        var bits = RawBits(x);
        return (bits & Sign) == 0 ? bits | Sign : ~bits;
    }

    private static void EqualBits(ulong expected, double actual) => Assert.Equal(expected, RawBits(actual));

    private static ulong RawBits(double x) => (ulong)BitConverter.DoubleToInt64Bits(x);

    private static double FromBits(ulong bits) => BitConverter.Int64BitsToDouble((long)bits);

    private static ulong NextBits(ref ulong state)
    {
        state = unchecked(state + 0x9e3779b97f4a7c15UL);
        var value = state;
        value = unchecked((value ^ (value >> 30)) * 0xbf58476d1ce4e5b9UL);
        value = unchecked((value ^ (value >> 27)) * 0x94d049bb133111ebUL);
        return value ^ (value >> 31);
    }
}
