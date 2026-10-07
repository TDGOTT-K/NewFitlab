using System.Buffers.Binary;
using System.Security.Cryptography;
using NEngine.Kernel.Determinism;
using Xunit;

namespace NEngine.Kernel.Tests.Determinism;

public sealed class TrigTests
{
    private const ulong Sign = 0x8000000000000000UL;
    private const string ReferenceDigest = "18A7D96632A896FEC0768F60045F195A7E1E6E77DA1D80BA9C1EEF602021FAEE";

    [Fact]
    public void ZeroAndSubnormalBitsArePreserved()
    {
        ulong[] positive = [0, 1, 0x000FFFFFFFFFFFFFUL, 0x0010000000000000UL];
        foreach (var bits in positive)
        {
            AssertBits(bits, 0x3FF0000000000000UL, bits);
            AssertBits(bits ^ Sign, 0x3FF0000000000000UL, bits ^ Sign);
        }
    }

    [Fact]
    public void NonfiniteBitsMatchOriginalFdlibm()
    {
        (ulong Input, ulong Expected)[] cases =
        [
            (0x7FF0000000000000UL, 0xFFF8000000000000UL),
            (0xFFF0000000000000UL, 0xFFF8000000000000UL),
            (0x7FF8000000000001UL, 0x7FF8000000000001UL),
            (0xFFF8000000001234UL, 0xFFF8000000001234UL),
            (0x7FF0000000000001UL, 0x7FF8000000000001UL),
            (0xFFF0000000001234UL, 0xFFF8000000001234UL),
        ];
        foreach (var (input, expected) in cases) AssertBits(expected, expected, input);
    }

    [Fact]
    public void BranchAndQuadrantBoundariesMatchOriginalBits()
    {
        foreach (var (input, sin, cos) in ReferenceRows)
        {
            AssertBits(sin, cos, input);
            AssertBits(sin ^ Sign, cos, input ^ Sign);
        }
    }

    [Fact]
    public void Fixed4096InputsMatchOriginalFdlibmBits()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> row = stackalloc byte[24];
        var count = 0;
        foreach (var bits in FixedInputs())
        {
            var x = BitConverter.UInt64BitsToDouble(bits);
            BinaryPrimitives.WriteUInt64LittleEndian(row, bits);
            BinaryPrimitives.WriteUInt64LittleEndian(row[8..], BitConverter.DoubleToUInt64Bits(DetMath.Sin(x)));
            BinaryPrimitives.WriteUInt64LittleEndian(row[16..], BitConverter.DoubleToUInt64Bits(DetMath.Cos(x)));
            hash.AppendData(row);
            count++;
        }
        Assert.Equal(4096, count);
        Assert.Equal(ReferenceDigest, Convert.ToHexString(hash.GetHashAndReset()));
    }

    [Fact]
    public void Fixed4096InputsStayWithinOneUlpOfPlatform()
    {
        foreach (var bits in FixedInputs())
        {
            var x = BitConverter.UInt64BitsToDouble(bits);
            AssertUlp(Math.Sin(x), DetMath.Sin(x), bits, "sin");
            AssertUlp(Math.Cos(x), DetMath.Cos(x), bits, "cos");
        }
    }

    [Fact]
    public void LargeArgumentsAllocateNoPerCallMemory()
    {
        var x = BitConverter.UInt64BitsToDouble(0x7FEFFFFFFFFFFFFFUL);
        for (var i = 0; i < 256; i++)
        {
            _ = DetMath.Sin(x);
            _ = DetMath.Cos(x);
        }
        var before = GC.GetAllocatedBytesForCurrentThread();
        double sin = 0.0, cos = 0.0;
        for (var i = 0; i < 100; i++)
        {
            sin = DetMath.Sin(x);
            cos = DetMath.Cos(x);
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
        Assert.Equal(0x3F7452FC98B34E97UL, BitConverter.DoubleToUInt64Bits(sin));
        Assert.Equal(0xBFEFFFE62ECFAB75UL, BitConverter.DoubleToUInt64Bits(cos));
    }

    private static IEnumerable<ulong> FixedInputs()
    {
        ulong[] mantissas = [0, 0x123456789ABC0UL, 0x123456789ABCDUL, 0xFFFFFFFFFFFFFUL];
        for (var index = 0; index < 512; index++)
        {
            var exponent = index * 2046 / 511;
            foreach (var mantissa in mantissas)
            {
                var positive = ((ulong)exponent << 52) | mantissa;
                yield return positive;
                yield return positive | Sign;
            }
        }
    }

    private static void AssertBits(ulong sin, ulong cos, ulong input)
    {
        var x = BitConverter.UInt64BitsToDouble(input);
        Assert.Equal(sin, BitConverter.DoubleToUInt64Bits(DetMath.Sin(x)));
        Assert.Equal(cos, BitConverter.DoubleToUInt64Bits(DetMath.Cos(x)));
    }

    private static void AssertUlp(double expected, double actual, ulong input, string function)
    {
        var a = OrderedBits(expected);
        var b = OrderedBits(actual);
        var distance = a >= b ? a - b : b - a;
        Assert.True(distance <= 1, $"{function} x={input:X16}: distance={distance} ULP");
    }

    private static ulong OrderedBits(double value)
    {
        var bits = BitConverter.DoubleToUInt64Bits(value);
        return (bits & Sign) != 0 ? ~bits : bits | Sign;
    }

    // Original, unmodified Netlib C, x64 SSE2, -O0 -ffp-contract=off -fno-builtin.
    // Reproduce with python main-old:docs/history/requests/T108/check_reference.py.
    private static readonly (ulong Input, ulong Sin, ulong Cos)[] ReferenceRows =
    [
        (0x0000000000000000UL, 0x0000000000000000UL, 0x3FF0000000000000UL),
        (0x0000000000000001UL, 0x0000000000000001UL, 0x3FF0000000000000UL),
        (0x000FFFFFFFFFFFFFUL, 0x000FFFFFFFFFFFFFUL, 0x3FF0000000000000UL),
        (0x0010000000000000UL, 0x0010000000000000UL, 0x3FF0000000000000UL),
        (0x3E3FFFFFFFFFFFFFUL, 0x3E3FFFFFFFFFFFFFUL, 0x3FF0000000000000UL),
        (0x3E40000000000000UL, 0x3E40000000000000UL, 0x3FF0000000000000UL),
        (0x3E40000000000001UL, 0x3E40000000000001UL, 0x3FF0000000000000UL),
        (0x3FD0000000000000UL, 0x3FCFAAEED4F31577UL, 0x3FEF01549F7DEEA1UL),
        (0x3FD33332FFFFFFFFUL, 0x3FD2E9CD64D0F0D9UL, 0x3FEE921DDBBFC253UL),
        (0x3FD3333300000000UL, 0x3FD2E9CD64D0F0DAUL, 0x3FEE921DDBBFC253UL),
        (0x3FD3333300000001UL, 0x3FD2E9CD64D0F0DBUL, 0x3FEE921DDBBFC253UL),
        (0x3FE90000FFFFFFFFUL, 0x3FE6888B03D81032UL, 0x3FE6B898465AA616UL),
        (0x3FE9000100000000UL, 0x3FE6888B03D81032UL, 0x3FE6B898465AA615UL),
        (0x3FE9000100000001UL, 0x3FE6888B03D81033UL, 0x3FE6B898465AA615UL),
        (0x3FE921FB54442D17UL, 0x3FE6A09E667F3BCCUL, 0x3FE6A09E667F3BCEUL),
        (0x3FE921FB54442D18UL, 0x3FE6A09E667F3BCCUL, 0x3FE6A09E667F3BCDUL),
        (0x3FE921FB54442D19UL, 0x3FE6A09E667F3BCDUL, 0x3FE6A09E667F3BCCUL),
        (0x3FE921FBFFFFFFFFUL, 0x3FE6A09EDFEE58BAUL, 0x3FE6A09DED101C54UL),
        (0x3FE921FC00000000UL, 0x3FE6A09EDFEE58BAUL, 0x3FE6A09DED101C54UL),
        (0x3FE921FC00000001UL, 0x3FE6A09EDFEE58BBUL, 0x3FE6A09DED101C53UL),
        (0x3FF0000000000000UL, 0x3FEAED548F090CEEUL, 0x3FE14A280FB5068CUL),
        (0x3FF921FB54442D17UL, 0x3FF0000000000000UL, 0x3CB469898CC51702UL),
        (0x3FF921FB54442D18UL, 0x3FF0000000000000UL, 0x3C91A62633145C07UL),
        (0x3FF921FB54442D19UL, 0x3FF0000000000000UL, 0xBCA72CECE675D1FDUL),
        (0x4000000000000000UL, 0x3FED18F6EAD1B446UL, 0xBFDAA22657537205UL),
        (0x4002D97BFFFFFFFFUL, 0x3FE6A09FCE45A2D9UL, 0xBFE6A09CFEB8BE68UL),
        (0x4002D97C00000000UL, 0x3FE6A09FCE45A2D6UL, 0xBFE6A09CFEB8BE6AUL),
        (0x4002D97C00000001UL, 0x3FE6A09FCE45A2D3UL, 0xBFE6A09CFEB8BE6DUL),
        (0x4002D97C7F3321D1UL, 0x3FE6A09E667F3BD0UL, 0xBFE6A09E667F3BC9UL),
        (0x4002D97C7F3321D2UL, 0x3FE6A09E667F3BCDUL, 0xBFE6A09E667F3BCCUL),
        (0x4002D97C7F3321D3UL, 0x3FE6A09E667F3BCAUL, 0xBFE6A09E667F3BCFUL),
        (0x400921FB54442D17UL, 0x3CC469898CC51702UL, 0xBFF0000000000000UL),
        (0x400921FB54442D18UL, 0x3CA1A62633145C07UL, 0xBFF0000000000000UL),
        (0x400921FB54442D19UL, 0xBCB72CECE675D1FDUL, 0xBFF0000000000000UL),
        (0x4012D97C7F3321D1UL, 0xBFF0000000000000UL, 0xBCD34F272993D141UL),
        (0x4012D97C7F3321D2UL, 0xBFF0000000000000UL, 0xBCAA79394C9E8A0AUL),
        (0x4012D97C7F3321D3UL, 0xBFF0000000000000UL, 0x3CC961B1ACD85D7DUL),
        (0x4024000000000000UL, 0xBFE1689EF5F34F52UL, 0xBFEAD9AC890C6B1FUL),
        (0x4025FDBBE9BBA774UL, 0xBFF0000000000000UL, 0xBCE3DC585B2C7422UL),
        (0x4025FDBBE9BBA775UL, 0xBFF0000000000000UL, 0xBCBEE2C2D963A10CUL),
        (0x4025FDBBE9BBA776UL, 0xBFF0000000000000UL, 0x3CD8474F49A717BDUL),
        (0x404858EB79A20BAEUL, 0xBFF0000000000000UL, 0xBD08463D405EEE4AUL),
        (0x404858EB79A20BAFUL, 0xBFF0000000000000UL, 0xBCF08C7A80BDDC93UL),
        (0x404858EB79A20BB0UL, 0xBFF0000000000000UL, 0x3CEEE70AFE8446D9UL),
        (0x404921FB54442D17UL, 0xBD0469898CC51702UL, 0x3FF0000000000000UL),
        (0x404921FB54442D18UL, 0xBCE1A62633145C07UL, 0x3FF0000000000000UL),
        (0x404921FB54442D19UL, 0x3CF72CECE675D1FDUL, 0x3FF0000000000000UL),
        (0x4049EB0B2EE64E80UL, 0x3FF0000000000000UL, 0x3D008CD5D92B3FBAUL),
        (0x4049EB0B2EE64E81UL, 0x3FF0000000000000UL, 0x3CB19ABB2567F739UL),
        (0x4049EB0B2EE64E82UL, 0x3FF0000000000000UL, 0xBCFEE6544DA9808CUL),
        (0x40E921FB54442D17UL, 0xBDA469898CC51702UL, 0x3FF0000000000000UL),
        (0x40E921FB54442D18UL, 0xBD81A62633145C07UL, 0x3FF0000000000000UL),
        (0x40E921FB54442D19UL, 0x3D972CECE675D1FDUL, 0x3FF0000000000000UL),
        (0x412921FB54442D17UL, 0xBDE469898CC51702UL, 0x3FF0000000000000UL),
        (0x412921FB54442D18UL, 0xBDC1A62633145C07UL, 0x3FF0000000000000UL),
        (0x412921FB54442D19UL, 0x3DD72CECE675D1FDUL, 0x3FF0000000000000UL),
        (0x413921FBFFFFFFFFUL, 0x3FE3E479A5FF2619UL, 0x3FE910D18D3AA54EUL),
        (0x413921FC00000000UL, 0x3FE3E479A61836EBUL, 0x3FE910D18D26C0D4UL),
        (0x413921FC00000001UL, 0x3FE3E479A63147BCUL, 0x3FE910D18D12DC5BUL),
        (0x42D0000000000000UL, 0x3FEFFBAEE934D6B7UL, 0xBFA09E872A291106UL),
        (0x42E0000000000000UL, 0xBFB09C493C272925UL, 0xBFEFEEBCCEF9B75BUL),
        (0x42F0000000000000UL, 0x3FC0935354934B3EUL, 0x3FEFBB05DBC935F1UL),
        (0x4415AF1D78B58C40UL, 0xBFE4A5E605FD6450UL, 0x3FE872720FC60D3DUL),
        (0x54B249AD2594C37DUL, 0xBFD85C5E5B929359UL, 0x3FED9757496841F5UL),
        (0x7E37E43C8800759CUL, 0xBFEA2C16B010E385UL, 0xBFE2699022ADC4C1UL),
        (0x7FEFFFFFFFFFFFFDUL, 0xBFE622418CEC8ED6UL, 0x3FE71C487C76F1FCUL),
        (0x7FEFFFFFFFFFFFFEUL, 0x3FEDAA3677C6EE8AUL, 0x3FD7FFDFB4C53090UL),
        (0x7FEFFFFFFFFFFFFFUL, 0x3F7452FC98B34E97UL, 0xBFEFFFE62ECFAB75UL),
    ];
}
