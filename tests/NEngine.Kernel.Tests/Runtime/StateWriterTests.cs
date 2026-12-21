using System.Security.Cryptography;
using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Kernel.Tests.Runtime;

public sealed class StateWriterTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(511)]
    [InlineData(512)]
    [InlineData(513)]
    [InlineData(4097)]
    public void Buffered_fields_preserve_canonical_bytes_and_finish_resets(int count)
    {
        using var writer = new StateWriter();
        using var stream = new MemoryStream();
        using var expected = new BinaryWriter(stream);
        writer.Int32(-7); expected.Write(-7);
        for (var i = 0; i < count; i++) { writer.Int64(long.MinValue + i); expected.Write(long.MinValue + i); }
        const string text = "\0Ω\ud800😀";
        writer.Text(text); expected.Write(text.Length);
        foreach (var c in text) expected.Write((int)c);
        var bits = unchecked((long)0xfff8000000001234);
        writer.Double(BitConverter.Int64BitsToDouble(bits)); expected.Write(bits);
        writer.Entity(new(-3, 17)); expected.Write(-3); expected.Write(17);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(stream.ToArray())), writer.Finish());
        Assert.Equal(Convert.ToHexString(SHA256.HashData([])), writer.Finish());
        writer.Int32(42);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(new byte[] { 42, 0, 0, 0 })), writer.Finish());
    }
}
