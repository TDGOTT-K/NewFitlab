using Xunit;
using static NEngine.Integration.Tests.OraclePatch.OraclePatchFixture;

namespace NEngine.Integration.Tests.OraclePatch;

[Collection("OraclePatch")]
public sealed class PatchedInverseTests(OraclePatchFixture fixture)
{
    private const ulong Sign = 0x8000000000000000UL;
    private static double FromBits(ulong bits) => BitConverter.UInt64BitsToDouble(bits);

    [Fact]
    public void BuiltInverseSpecialValuesMatchOriginalCrtAndExplicitEndpointBits()
    {
        var atan = fixture.Unary("Atan");
        var acos = fixture.Unary("Acos");
        var atan2 = fixture.Binary("Atan2");
        double[] axes = [0, FromBits(Sign), 1, -1, double.PositiveInfinity, double.NegativeInfinity];
        foreach (var y in axes)
            foreach (var x in axes) Bits(Math.Atan2(y, x), atan2(y, x));
        ulong[] tiny = [0, Sign, 1, Sign | 1, 0x0010000000000000UL, 0x8010000000000000UL];
        foreach (var bits in tiny) Assert.Equal(bits, BitConverter.DoubleToUInt64Bits(atan(FromBits(bits))));
        Assert.Equal(0x3FF921FB54442D18UL, BitConverter.DoubleToUInt64Bits(atan(double.PositiveInfinity)));
        Assert.Equal(0xBFF921FB54442D18UL, BitConverter.DoubleToUInt64Bits(atan(double.NegativeInfinity)));
        Assert.Equal(0UL, BitConverter.DoubleToUInt64Bits(acos(1)));
        Assert.Equal(0x400921FB54442D18UL, BitConverter.DoubleToUInt64Bits(acos(-1)));
        Assert.Equal(0x3FF921FB54442D18UL, BitConverter.DoubleToUInt64Bits(acos(FromBits(Sign))));
        double[] invalid =
        [
            FromBits(0x3FF0000000000001UL), FromBits(0xBFF0000000000001UL),
            2, -2, double.MaxValue, -double.MaxValue, double.PositiveInfinity, double.NegativeInfinity,
        ];
        foreach (var x in invalid) Bits(Math.Acos(x), acos(x));
        ulong[] payloads =
        [
            0x7FF8000000000123UL, 0xFFF8000000000456UL, 0x7FF0000000000123UL,
            0xFFF0000000000456UL, 0x7FF0000100000000UL, 0xFFF0000100000000UL,
        ];
        foreach (var bits in payloads)
        {
            var x = FromBits(bits);
            var expected = bits | 0x0008000000000000UL;
            Assert.Equal(expected, BitConverter.DoubleToUInt64Bits(atan(x)));
            Assert.Equal(expected, BitConverter.DoubleToUInt64Bits(acos(x)));
            Bits(Math.Atan(x), atan(x));
            Bits(Math.Acos(x), acos(x));
            foreach (var other in axes)
            {
                Bits(Math.Atan2(x, other), atan2(x, other));
                Bits(Math.Atan2(other, x), atan2(other, x));
            }
        }
    }

    [Fact]
    public void BuiltInverseUsesExactlyTheT109Fixed4096SamplesPerEntry()
    {
        var atan = fixture.Unary("Atan");
        var acos = fixture.Unary("Acos");
        var atan2 = fixture.Binary("Atan2");
        ulong state = 0x5441095A17C0FFEEUL;
        var count = 0;
        for (var i = 0; i < 4096; i++)
        {
            var first = NextBits(ref state);
            var second = NextBits(ref state);
            var x = Finite(first);
            var y = Finite(second);
            switch (i & 3)
            {
                case 1:
                    x = Unit(first) * 4 - 2;
                    y = Unit(second) * 4 - 2;
                    break;
                case 2:
                    x = Math.ScaleB(1, (int)(first % 2041) - 1020);
                    y = x * (Unit(second) * 3 + 0.125);
                    if ((first & Sign) != 0) x = -x;
                    if ((second & Sign) != 0) y = -y;
                    break;
                case 3:
                    x = (first & Sign) == 0 ? 1 : -1;
                    break;
            }
            Ulp(Math.Atan2(y, x), atan2(y, x), $"atan2 i={i} y={y:R} x={x:R}");
            Ulp(Math.Atan(y), atan(y), $"atan i={i} x={y:R}");
            Assert.Equal(BitConverter.DoubleToUInt64Bits(atan(y)) ^ Sign,
                BitConverter.DoubleToUInt64Bits(atan(-y)));
            var acosX = (i & 3) switch
            {
                0 => Unit(first) * 2 - 1,
                1 => FromBits(first & 0x800FFFFFFFFFFFFFUL),
                2 => FromBits(0x3FF0000000000000UL - first % 1048576) * ((first & Sign) == 0 ? 1 : -1),
                _ => Math.ScaleB(Unit(first), -(int)(second % 1075)) * ((first & Sign) == 0 ? 1 : -1),
            };
            Ulp(Math.Acos(acosX), acos(acosX), $"acos i={i} x={acosX:R}");
            count++;
        }
        Assert.Equal(4096, count);
    }

    [Fact]
    public void BuiltInverseBoundariesAndExtremeRatiosKeepOneUlpLimit()
    {
        var atan = fixture.Unary("Atan");
        var acos = fixture.Unary("Acos");
        var atan2 = fixture.Binary("Atan2");
        ulong[] atanBoundaries =
        [
            0x3E20000000000000UL, 0x3FDC000000000000UL, 0x3FE6000000000000UL,
            0x3FF3000000000000UL, 0x4003800000000000UL, 0x4410000000000000UL,
        ];
        foreach (var bits in atanBoundaries)
            for (var offset = -1; offset <= 1; offset++)
                foreach (var sign in new[] { 0UL, Sign })
                {
                    var x = FromBits((ulong)((long)bits + offset) | sign);
                    Ulp(Math.Atan(x), atan(x), $"atan boundary {x:R}");
                }
        ulong[] acosBoundaries = [0x3C60000000000000UL, 0x3FE0000000000000UL, 0x3FF0000000000000UL];
        foreach (var bits in acosBoundaries)
            for (var offset = -1; offset <= 1; offset++)
                foreach (var sign in new[] { 0UL, Sign })
                {
                    var x = FromBits((ulong)((long)bits + offset) | sign);
                    if (Math.Abs(x) <= 1) Ulp(Math.Acos(x), acos(x), $"acos boundary {x:R}");
                }
        double[] magnitudes =
        [
            double.Epsilon, FromBits(0x000FFFFFFFFFFFFFUL), FromBits(0x0010000000000000UL),
            Math.ScaleB(1, -62), Math.ScaleB(1, -61), Math.ScaleB(1, -60), 1,
            Math.ScaleB(1, 60), Math.ScaleB(1, 61), Math.ScaleB(1, 62), double.MaxValue,
        ];
        foreach (var x in magnitudes)
            foreach (var y in magnitudes)
                for (var quadrant = 0; quadrant < 4; quadrant++)
                {
                    var signedY = (quadrant & 1) == 0 ? y : -y;
                    var signedX = (quadrant & 2) == 0 ? x : -x;
                    Ulp(Math.Atan2(signedY, signedX), atan2(signedY, signedX),
                        $"atan2 extreme y={signedY:R} x={signedX:R}");
                }
    }

    private static double Finite(ulong bits)
    {
        if ((bits & 0x7FF0000000000000UL) == 0x7FF0000000000000UL) bits ^= 0x0010000000000000UL;
        return FromBits(bits);
    }

    private static double Unit(ulong bits) => (bits >> 11) * (1.0 / 9007199254740992.0);

    private static ulong NextBits(ref ulong state)
    {
        state = unchecked(state + 0x9E3779B97F4A7C15UL);
        var value = state;
        value = unchecked((value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL);
        value = unchecked((value ^ (value >> 27)) * 0x94D049BB133111EBUL);
        return value ^ (value >> 31);
    }
}
