using System.Buffers.Binary;
using System.Security.Cryptography;
using Xunit;
using static NEngine.Integration.Tests.OraclePatch.OraclePatchFixture;

namespace NEngine.Integration.Tests.OraclePatch;

[Collection("OraclePatch")]
public sealed class PatchedMathTests(OraclePatchFixture fixture)
{
    [Fact]
    public void ActualOriginalAndPatchedPenaltyBitsAndRankFaultMatch()
    {
        var original = Penalty(fixture.Raw);
        var patched = Penalty(fixture.Patched);
        for (var rank = 0; rank < 200; rank++) Bits(original(rank), patched(rank));
        foreach (var rank in new[] { 10_000, int.MaxValue }) Bits(original(rank), patched(rank));
        foreach (var rank in new[] { -1, int.MinValue })
        {
            var rawError = Assert.ThrowsAny<Exception>(() => original(rank));
            var patchedError = Assert.ThrowsAny<Exception>(() => patched(rank));
            Assert.Equal("NEngine.Core.EngineException", rawError.GetType().FullName);
            Assert.Equal(rawError.GetType().FullName, patchedError.GetType().FullName);
            Assert.Equal("STACKING_RANK", rawError.GetType().GetProperty("Code")!.GetValue(rawError));
            Assert.Equal("STACKING_RANK", patchedError.GetType().GetProperty("Code")!.GetValue(patchedError));
            Assert.Equal(rawError.Message, patchedError.Message);
        }
    }

    [Fact]
    public void BuiltSinCosMatchFixed4096FdlibmDigestAndOriginalCrtWithinOneUlp()
    {
        var sin = fixture.Unary("Sin");
        var cos = fixture.Unary("Cos");
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> row = stackalloc byte[24];
        ulong[] mantissas = [0, 0x123456789ABC0UL, 0x123456789ABCDUL, 0xFFFFFFFFFFFFFUL];
        var count = 0;
        for (var index = 0; index < 512; index++)
        {
            foreach (var mantissa in mantissas)
            {
                foreach (var sign in new[] { 0UL, 0x8000000000000000UL })
                {
                    var bits = ((ulong)(index * 2046 / 511) << 52) | mantissa | sign;
                    var x = BitConverter.UInt64BitsToDouble(bits);
                    var actualSin = sin(x);
                    var actualCos = cos(x);
                    Ulp(Math.Sin(x), actualSin, $"sin x={bits:X16}");
                    Ulp(Math.Cos(x), actualCos, $"cos x={bits:X16}");
                    BinaryPrimitives.WriteUInt64LittleEndian(row, bits);
                    BinaryPrimitives.WriteUInt64LittleEndian(row[8..], BitConverter.DoubleToUInt64Bits(actualSin));
                    BinaryPrimitives.WriteUInt64LittleEndian(row[16..], BitConverter.DoubleToUInt64Bits(actualCos));
                    hash.AppendData(row);
                    count++;
                }
            }
        }
        Assert.Equal(4096, count);
        Assert.Equal("18A7D96632A896FEC0768F60045F195A7E1E6E77DA1D80BA9C1EEF602021FAEE",
            Convert.ToHexString(hash.GetHashAndReset()));
    }

    [Fact]
    public void BuiltSinCosSpecialValuesPreserveOriginalCrtBits()
    {
        var sin = fixture.Unary("Sin");
        var cos = fixture.Unary("Cos");
        ulong[] positive = [0, 1, 0x000FFFFFFFFFFFFFUL, 0x0010000000000000UL];
        foreach (var bits in positive)
        {
            foreach (var sign in new[] { 0UL, 0x8000000000000000UL })
            {
                var x = BitConverter.UInt64BitsToDouble(bits | sign);
                Bits(Math.Sin(x), sin(x));
                Bits(Math.Cos(x), cos(x));
            }
        }
        ulong[] nonfinite =
        [
            0x7FF0000000000000UL, 0xFFF0000000000000UL, 0x7FF8000000000001UL,
            0xFFF8000000001234UL, 0x7FF0000000000001UL, 0xFFF0000000001234UL,
        ];
        foreach (var bits in nonfinite)
        {
            var x = BitConverter.UInt64BitsToDouble(bits);
            Bits(Math.Sin(x), sin(x));
            Bits(Math.Cos(x), cos(x));
        }
    }

    [Fact]
    public void BuiltExpLogPowUseTheAcceptedFixedSamplesAndOneUlpLimit()
    {
        var exp = fixture.Unary("Exp");
        var log = fixture.Unary("Log");
        var pow = fixture.Binary("Pow");
        static IEnumerable<double> Inputs(int seed, int count, double low, double high)
        {
            var random = new Random(seed);
            for (var i = 0; i < count; i++) yield return low + (high - low) * random.NextDouble();
        }
        foreach (var x in Inputs(1, 200_000, -745, 709)) Ulp(Math.Exp(x), exp(x), $"exp {x:R}");
        foreach (var x in Inputs(2, 50_000, -1, 1)) Ulp(Math.Exp(x), exp(x), $"exp {x:R}");
        foreach (var x in Inputs(3, 200_000, 1e-300, 1e300)) Ulp(Math.Log(x), log(x), $"log {x:R}");
        foreach (var x in Inputs(4, 50_000, 0.5, 2)) Ulp(Math.Log(x), log(x), $"log {x:R}");
        var random = new Random(5);
        for (var i = 0; i < 200_000; i++)
        {
            var x = random.NextDouble() * 100;
            var y = (random.NextDouble() - 0.5) * 40;
            Ulp(Math.Pow(x, y), pow(x, y), $"pow {x:R},{y:R}");
        }
    }

    [Fact]
    public void BuiltExpLogPowSpecialValuesCompareBitsIncludingSignedZero()
    {
        var exp = fixture.Unary("Exp");
        var log = fixture.Unary("Log");
        var pow = fixture.Binary("Pow");
        var negativeZero = BitConverter.UInt64BitsToDouble(0x8000000000000000UL);
        double[] expInputs =
        [
            double.NaN, double.PositiveInfinity, double.NegativeInfinity, 0.0, negativeZero,
            1e-310, 709.782712893384, -745.1332191019412,
        ];
        foreach (var x in expInputs) Bits(Math.Exp(x), exp(x));
        double[] logInputs =
            [0.0, negativeZero, -1.0, 1.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity];
        foreach (var x in logInputs) Bits(Math.Log(x), log(x));
        (double X, double Y)[] powers =
        [
            (0, 0), (-8, 1.0 / 3), (-2, 3), (-2, 2), (0, -1), (negativeZero, -1), (negativeZero, -3),
            (negativeZero, 3), (1, double.NaN), (double.NaN, 0), (-1, double.PositiveInfinity), (4, 0.5),
            (2, 1024), (double.NegativeInfinity, 3), (-1, double.NegativeInfinity),
            (double.NegativeInfinity, -3), (0.5, double.NegativeInfinity), (1e-310, 2),
        ];
        foreach (var (x, y) in powers) Bits(Math.Pow(x, y), pow(x, y));
    }

    [Fact]
    public void FiniteUnderflowTieKeepsBothTrackBitsAndExactlyOneUlp()
    {
        // Coordinator decision 159: this added finite sample is separate from the frozen special-value set.
        var x = BitConverter.UInt64BitsToDouble(0x4000000000000000UL);
        var y = BitConverter.UInt64BitsToDouble(0xC090CC0000000000UL);
        Assert.Equal(0x4000000000000000UL, BitConverter.DoubleToUInt64Bits(x));
        Assert.Equal(0xC090CC0000000000UL, BitConverter.DoubleToUInt64Bits(y));
        var original = Math.Pow(x, y);
        var patched = fixture.Binary("Pow")(x, y);
        Assert.True(double.IsFinite(original));
        Assert.True(double.IsFinite(patched));
        Assert.Equal(1UL, BitConverter.DoubleToUInt64Bits(original));
        Assert.Equal(0UL, BitConverter.DoubleToUInt64Bits(patched));
        Assert.Equal(1UL, BitConverter.DoubleToUInt64Bits(original) - BitConverter.DoubleToUInt64Bits(patched));
        Ulp(original, patched, "finite pow(2,-1075)");
    }
}
