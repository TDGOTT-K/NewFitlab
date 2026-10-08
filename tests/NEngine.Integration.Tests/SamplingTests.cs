using NEngine.Kernel.Admission;
using NEngine.Core;
using Xunit;

namespace NEngine.Integration.Tests;

public sealed class SamplingTests
{
    [Theory]
    [InlineData("ship", 0L)]
    [InlineData("中文😀\"\\", long.MaxValue)]
    [InlineData("<x>&", long.MinValue)]
    public void CompiledIdentityMatchesFrozenOracleEscapingNumbersAndFieldOrder(string source, long ordinal)
    {
        var key = SampleKeyCompiler.Compile([
            new("target", Text: "target"), new("seed", Unsigned: ulong.MaxValue),
            new("ability", Text: "gun"), new("source", Text: source),
            new("domain", Text: TurretMath.RuleVersion)
        ], "ordinal");
        var expected = TurretMath.Sample(ulong.MaxValue, source, "gun", ordinal, "target");
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(key.Sample(ordinal)));
        Assert.InRange(key.Sample(ordinal), 0, double.BitDecrement(1));
    }

    [Fact]
    public void DuplicateOrdinalIsRejectedAtAdmission()
    {
        Assert.Throws<ArgumentException>(() => SampleKeyCompiler.Compile([new("ordinal", Signed: 3)], "ordinal"));
    }
}
