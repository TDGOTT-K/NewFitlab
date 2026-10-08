using System.Buffers;
using System.Text.Json;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Determinism;
using Xunit;

namespace NEngine.Architecture.Tests;

public sealed class CanonicalJsonTests
{
    [Fact]
    public void EveryBmpScalarAndSupplementaryCorpusMatchesActualDefaultWriter()
    {
        for (var code = 0; code <= char.MaxValue; code++)
            if (!char.IsSurrogate((char)code)) Compare("a" + (char)code + "z");
        foreach (var code in new[] { 0x10000, 0x1F600, 0x1F4A9, 0x10FFFF }) Compare(char.ConvertFromUtf32(code));
        Compare("\"\\\b\f\n\r\t<>&'+`/中文😀");
        Compare("");
    }
    private static void Compare(string text, ulong unsigned = ulong.MaxValue, long signed = long.MinValue)
    {
        var actual = new CanonicalJson();
        actual.WriteStartObject();
        actual.WritePropertyName(text, true); actual.WriteStringValue(text);
        actual.WritePropertyName("unsigned", false); actual.WriteNumberValue(unsigned);
        actual.WritePropertyName("signed", false); actual.WriteNumberValue(signed);
        actual.WriteEndObject();
        var buffer = new ArrayBufferWriter<byte>();
        using var expected = new Utf8JsonWriter(buffer);
        expected.WriteStartObject();
        expected.WriteString(text, text);
        expected.WriteNumber("unsigned", unsigned);
        expected.WriteNumber("signed", signed);
        expected.WriteEndObject();
        expected.Flush();
        Assert.Equal(buffer.WrittenSpan.ToArray(), actual.WrittenSpan.ToArray());
    }

    [Fact]
    public void IntegerLimitsAndEveryDecimalWidthMatchWriter()
    {
        foreach (var value in new[] { long.MinValue, long.MinValue + 1, -1, 0, 1, long.MaxValue - 1, long.MaxValue })
            Compare("limits", (ulong)long.MaxValue, value);
        foreach (var value in new[] { 0UL, (ulong)long.MaxValue + 1, ulong.MaxValue - 1, ulong.MaxValue })
            Compare("limits", value);
        for (ulong power = 1; power <= 10_000_000_000_000_000_000; power *= 10)
        {
            foreach (var value in new[] { power - 1, power, power + 1 })
            {
                Compare("digits", value);
                if (value <= long.MaxValue)
                { Compare("digits", value, (long)value); Compare("digits", value, -(long)value); }
            }
            if (power == 10_000_000_000_000_000_000) break;
        }
    }

    [Theory]
    [InlineData(0xD800, -1)]
    [InlineData(0xDC00, -1)]
    [InlineData(0xD800, 0x78)]
    [InlineData(0xDC00, 0xD800)]
    public void MalformedUtf16IsRejectedAtAdmission(int first, int second)
    {
        var text = ((char)first).ToString() + (second < 0 ? "" : ((char)second).ToString());
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStringValue(text); writer.Flush();
        Assert.Contains("\\uFFFD", System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan));
        Assert.Throws<ArgumentException>(() => SampleKeyCompiler.Compile([new("name", Text: text)], "ordinal"));
        Assert.Throws<ArgumentException>(() => SampleKeyCompiler.Compile([new(text, Signed: 1)], "ordinal"));
        Assert.Throws<ArgumentException>(() => SampleKeyCompiler.Compile([], text));
    }
}
