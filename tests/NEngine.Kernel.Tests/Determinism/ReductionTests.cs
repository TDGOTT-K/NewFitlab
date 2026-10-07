using System.Buffers.Binary;
using System.Reflection;
using System.Security.Cryptography;
using NEngine.Kernel.Determinism;
using Xunit;

namespace NEngine.Kernel.Tests.Determinism;

public sealed class ReductionTests
{
    private delegate int ReduceCall(double x, out double high, out double low);

    // Reflection keeps this test independent of the production assembly's public API/friend declarations.
    private static readonly ReduceCall Reduce = typeof(DetMath).Assembly
        .GetType("NEngine.Kernel.Determinism.Reduction.ArgumentReduction", throwOnError: true)!
        .GetMethod("Reduce", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<ReduceCall>();

    private const ulong Sign = 0x8000000000000000UL;
    private const string SweepDigest = "78024272430EB260C087311763A3C1CEC2D41C07FA0A8C4970E834125E4DE8CA";

    // Original Netlib C, GCC 8.3 x64 SSE2, -O0 -ffp-contract=off -fno-strict-aliasing -fno-builtin.
    // Reproduce with main-old:docs/history/requests/T104/check_reference.py; all fields are raw bits, never tolerances.
    private static readonly (ulong X, int N, ulong High, ulong Low)[] Fixtures =
    [
        (0x0000000000000000UL, 0, 0x0000000000000000UL, 0x0000000000000000UL),
        (0x0000000000000001UL, 0, 0x0000000000000001UL, 0x0000000000000000UL),
        (0x000FFFFFFFFFFFFFUL, 0, 0x000FFFFFFFFFFFFFUL, 0x0000000000000000UL),
        (0x0010000000000000UL, 0, 0x0010000000000000UL, 0x0000000000000000UL),
        (0x3FD0000000000000UL, 0, 0x3FD0000000000000UL, 0x0000000000000000UL),
        (0x3FE921FB54442D17UL, 0, 0x3FE921FB54442D17UL, 0x0000000000000000UL),
        (0x3FE921FB54442D18UL, 0, 0x3FE921FB54442D18UL, 0x0000000000000000UL),
        (0x3FE921FB54442D19UL, 0, 0x3FE921FB54442D19UL, 0x0000000000000000UL),
        (0x3FE921FBFFFFFFFFUL, 0, 0x3FE921FBFFFFFFFFUL, 0x0000000000000000UL),
        (0x3FE921FC00000000UL, 1, 0xBFE921FAA8885A31UL, 0x3C8CB3B399E00000UL),
        (0x3FE921FC00000001UL, 1, 0xBFE921FAA8885A30UL, 0x3C8CB3B399E00000UL),
        (0x3FF0000000000000UL, 1, 0xBFE243F6A8885A31UL, 0x3C8CB3B399E00000UL),
        (0x3FF921FB54442D17UL, 1, 0xBCB469898CC51702UL, 0x3951F1A000000000UL),
        (0x3FF921FB54442D18UL, 1, 0xBC91A62633145C07UL, 0x391F1A0000000000UL),
        (0x3FF921FB54442D19UL, 1, 0x3CA72CECE675D1FDUL, 0xB94C1CC000000000UL),
        (0x4000000000000000UL, 1, 0x3FDB7812AEEF4B9FUL, 0xBC5A626331000000UL),
        (0x4002D97BFFFFFFFFUL, 1, 0x3FE921F95777A5CBUL, 0x3C8CB3B399E00000UL),
        (0x4002D97C00000000UL, 1, 0x3FE921F95777A5CFUL, 0x3C8CB3B399E00000UL),
        (0x4002D97C00000001UL, 1, 0x3FE921F95777A5D3UL, 0x3C8CB3B399E00000UL),
        (0x4002D97C7F3321D1UL, 1, 0x3FE921FB54442D13UL, 0x3C8CB3B399E00000UL),
        (0x4002D97C7F3321D2UL, 2, 0xBFE921FB54442D19UL, 0xBC6A626331000000UL),
        (0x4002D97C7F3321D3UL, 2, 0xBFE921FB54442D15UL, 0xBC6A626331000000UL),
        (0x400921FB54442D17UL, 2, 0xBCC469898CC51702UL, 0x3961F1976B7ED8FCUL),
        (0x400921FB54442D18UL, 2, 0xBCA1A62633145C07UL, 0x392F1976B7ED8FC0UL),
        (0x400921FB54442D19UL, 2, 0x3CB72CECE675D1FDUL, 0xB95C1CD129024E08UL),
        (0x4012D97C7F3321D1UL, 3, 0xBCD34F272993D141UL, 0xB9728ACE6F60DD44UL),
        (0x4012D97C7F3321D2UL, 3, 0xBCAA79394C9E8A0AUL, 0xB94456737B06EA20UL),
        (0x4012D97C7F3321D3UL, 3, 0x3CC961B1ACD85D7DUL, 0x396AEA63213E4578UL),
        (0x4024000000000000UL, 6, 0x3FE268380CCDE2DDUL, 0xBC83C9CA65000000UL),
        (0x4025FDBBE9BBA774UL, 7, 0xBCE3DC585B2C7422UL, 0x398FB3647E0EFDDCUL),
        (0x4025FDBBE9BBA775UL, 7, 0xBCBEE2C2D963A10CUL, 0xB92326E07C408900UL),
        (0x4025FDBBE9BBA776UL, 7, 0x3CD8474F49A717BDUL, 0xB92326E07C408900UL),
        (0x404858EB79A20BAEUL, 31, 0xBD08463D405EEE4AUL, 0x39A5620AB022E234UL),
        (0x404858EB79A20BAFUL, 31, 0xBCF08C7A80BDDC93UL, 0xB9953BEA9FBA3B98UL),
        (0x404858EB79A20BB0UL, 31, 0x3CEEE70AFE8446D9UL, 0x3985882AC08B88D0UL),
        (0x404921FB54442D17UL, 32, 0xBD0469898CC51702UL, 0x39A1F1976B7ED8FCUL),
        (0x404921FB54442D18UL, 32, 0xBCE1A62633145C07UL, 0x396F1976B7ED8FC0UL),
        (0x404921FB54442D19UL, 32, 0x3CF72CECE675D1FDUL, 0xB99C1CD129024E08UL),
        (0x4049EB0B2EE64E80UL, 33, 0xBD008CD5D92B3FBAUL, 0x399D02484DB59F88UL),
        (0x4049EB0B2EE64E81UL, 33, 0xBCB19ABB2567F739UL, 0x39502484DB59F880UL),
        (0x4049EB0B2EE64E82UL, 33, 0x3CFEE6544DA9808CUL, 0x399D02484DB59F88UL),
        (0x40E921FB54442D17UL, 32768, 0xBDA469898CC51702UL, 0x3A41F1976B7ED8FCUL),
        (0x40E921FB54442D18UL, 32768, 0xBD81A62633145C07UL, 0x3A0F1976B7ED8FC0UL),
        (0x40E921FB54442D19UL, 32768, 0x3D972CECE675D1FDUL, 0xBA3C1CD129024E08UL),
        (0x412921FB54442D17UL, 524288, 0xBDE469898CC51702UL, 0x3A81F1976B7ED8FCUL),
        (0x412921FB54442D18UL, 524288, 0xBDC1A62633145C07UL, 0x3A4F1976B7ED8FC0UL),
        (0x412921FB54442D19UL, 524288, 0x3DD72CECE675D1FDUL, 0xBA7C1CD129024E08UL),
        (0x413921FBFFFFFFFFUL, 1048576, 0x3FE5777A5CD72CEDUL, 0xBC698A2E03707300UL),
        (0x413921FC00000000UL, 0, 0x3FE5777A5CF72CEDUL, 0xBC698A2E037076FCUL),
        (0x413921FC00000001UL, 0, 0x3FE5777A5D172CEDUL, 0xBC698A2E03707704UL),
        (0x42D0000000000000UL, 1, 0x3FA09F4683D25023UL, 0x3C2FEE10ECF67CC7UL),
        (0x42E0000000000000UL, 2, 0x3FB09F4683D25023UL, 0x3C3FEE10ECF67CC7UL),
        (0x42F0000000000000UL, 4, 0x3FC09F4683D25023UL, 0x3C4FEE10ECF67CC7UL),
        (0x4415AF1D78B58C40UL, 4, 0xBFE6717A148BB9E6UL, 0x3C8907A3B6CA4D0DUL),
        (0x54B249AD2594C37DUL, 4, 0xBFD8FDB85583EA1BUL, 0xBC6084AE13699E73UL),
        (0x7E37E43C8800759CUL, 7, 0xBFE39E51E3B9D3D4UL, 0x3C6BE718F9F1E074UL),
        (0x7FEFFFFFFFFFFFFDUL, 0, 0xBFE8712C13A723ADUL, 0x3C8F3D2C796ED79BUL),
        (0x7FEFFFFFFFFFFFFEUL, 1, 0xBFD899D217C70483UL, 0x3C4439B6050D6EE2UL),
        (0x7FEFFFFFFFFFFFFFUL, 2, 0xBF7453020FF06B39UL, 0xBC1AFAD10278554CUL),
    ];

    [Fact]
    public void FiniteBoundariesMatchOriginalFdlibmBits()
    {
        foreach (var (x, n, high, low) in Fixtures)
        {
            Check(x, n, high, low);
            // The unreduced branch preserves the input sign and always returns positive-zero low.
            var negativeLow = x <= 0x3FE921FBFFFFFFFFUL ? low : low ^ Sign;
            Check(x | Sign, -n, high ^ Sign, negativeLow);
        }
    }

    [Fact]
    public void EveryLargeBinaryExponentMatchesOriginalFdlibmBits()
    {
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        ReadOnlySpan<ulong> mantissas = [0, 0x123456789ABC0, 0x123456789ABCD, 0xFFFFFFFFFFFFF];
        var count = 0;
        for (var exponent = 20; exponent <= 1023; exponent++)
        {
            foreach (var mantissa in mantissas)
            {
                var bits = ((ulong)(exponent + 1023) << 52) | mantissa;
                Append(digest, bits);
                Append(digest, bits | Sign);
                count += 2;
            }
        }
        Assert.Equal(8032, count);
        Assert.Equal(SweepDigest, Convert.ToHexString(digest.GetHashAndReset()));
    }

    [Fact]
    public void NonFiniteInputsPreserveFdlibmNanBits()
    {
        ReadOnlySpan<ulong> infinities = [0x7FF0000000000000, 0xFFF0000000000000];
        foreach (var x in infinities) Check(x, 0, 0xFFF8000000000000, 0xFFF8000000000000);
        ReadOnlySpan<ulong> nans =
            [0x7FF8000000000001, 0xFFF8000000001234, 0x7FF0000000000001, 0xFFF0000000001234];
        foreach (var x in nans) Check(x, 0, x | 0x0008000000000000, x | 0x0008000000000000);
    }

    [Fact]
    public void LargeReductionDoesNotAllocatePerCall()
    {
        var input = FromBits(0x7FEFFFFFFFFFFFFF);
        for (var i = 0; i < 100; i++) Reduce(input, out _, out _);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var multiple = 0;
        for (var i = 0; i < 100; i++) multiple += Reduce(input, out _, out _);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(200, multiple);
        Assert.Equal(0, allocated);
    }

    private static double FromBits(ulong bits) => BitConverter.UInt64BitsToDouble(bits);

    private static void Check(ulong bits, int expectedN, ulong expectedHigh, ulong expectedLow)
    {
        var n = Reduce(FromBits(bits), out var high, out var low);
        Assert.True(n == expectedN, $"x={bits:X16}: multiple {n}, expected {expectedN}");
        Assert.True(BitConverter.DoubleToUInt64Bits(high) == expectedHigh,
            $"x={bits:X16}: high={BitConverter.DoubleToUInt64Bits(high):X16}, expected={expectedHigh:X16}");
        Assert.True(BitConverter.DoubleToUInt64Bits(low) == expectedLow,
            $"x={bits:X16}: low={BitConverter.DoubleToUInt64Bits(low):X16}, expected={expectedLow:X16}");
    }

    private static void Append(IncrementalHash digest, ulong bits)
    {
        var n = Reduce(FromBits(bits), out var high, out var low);
        Assert.True(double.IsFinite(high) && double.IsFinite(low), $"x={bits:X16}");
        Assert.True(DetMath.Abs(high + low) <= FromBits(0x3FE921FBFFFFFFFF), $"x={bits:X16}");
        Span<byte> row = stackalloc byte[28];
        BinaryPrimitives.WriteUInt64LittleEndian(row, bits);
        BinaryPrimitives.WriteInt32LittleEndian(row[8..], n);
        BinaryPrimitives.WriteUInt64LittleEndian(row[12..], BitConverter.DoubleToUInt64Bits(high));
        BinaryPrimitives.WriteUInt64LittleEndian(row[20..], BitConverter.DoubleToUInt64Bits(low));
        digest.AppendData(row);
    }
}
