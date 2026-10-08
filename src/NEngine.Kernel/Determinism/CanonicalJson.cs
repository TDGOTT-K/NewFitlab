using System;
using System.Buffers;
using System.Buffers.Text;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Kernel.Determinism;

/// <summary>The compact default-escaped JSON subset used by sample identities, encoded only at admission.</summary>
internal sealed class CanonicalJson
{
    private readonly ArrayBufferWriter<byte> buffer = new();

    internal int WrittenCount => buffer.WrittenCount;
    internal ReadOnlySpan<byte> WrittenSpan => buffer.WrittenSpan;

    internal void WriteStartObject() => WriteByte((byte)'{');
    internal void WriteEndObject() => WriteByte((byte)'}');

    internal void WritePropertyName(string name, bool first)
    {
        if (!first) WriteByte((byte)',');
        WriteStringValue(name);
        WriteByte((byte)':');
    }

    internal void WriteNumberValue(ulong value)
    {
        var formatted = Utf8Formatter.TryFormat(value, buffer.GetSpan(20), out var written);
        Invariant.Check(formatted, "uint64 decimal buffer is sufficient");
        buffer.Advance(written);
    }

    internal void WriteNumberValue(long value)
    {
        var formatted = Utf8Formatter.TryFormat(value, buffer.GetSpan(20), out var written);
        Invariant.Check(formatted, "int64 decimal buffer is sufficient");
        buffer.Advance(written);
    }

    internal void WriteStringValue(string value)
    {
        WriteByte((byte)'"');
        for (var i = 0; i < value.Length; i++)
        {
            var character = value[i];
            // Default JavaScriptEncoder escapes all non-Basic-Latin code units, including paired surrogates.
            // Admission rejects malformed UTF-16 instead of silently replacing identity text with U+FFFD.
            if (char.IsHighSurrogate(character))
            {
                if (i + 1 == value.Length || !char.IsLowSurrogate(value[i + 1]))
                    throw new ArgumentException("Sample identity contains malformed UTF-16.");
                WriteHexEscape(character);
                WriteHexEscape(value[++i]);
            }
            else if (char.IsLowSurrogate(character))
                throw new ArgumentException("Sample identity contains malformed UTF-16.");
            else if (character is >= ' ' and <= '~'
                && character is not ('"' or '&' or '\'' or '+' or '<' or '>' or '`'))
            {
                if (character == '\\') WriteShortEscape((byte)character);
                else WriteByte((byte)character);
            }
            else
            {
                var shortEscape = character switch
                {
                    '\b' => 'b', '\t' => 't', '\n' => 'n', '\f' => 'f', '\r' => 'r', _ => '\0'
                };
                if (shortEscape != '\0') WriteShortEscape((byte)shortEscape);
                else WriteHexEscape(character);
            }
        }
        WriteByte((byte)'"');
    }

    private void WriteShortEscape(byte character)
    {
        var bytes = buffer.GetSpan(2);
        bytes[0] = (byte)'\\';
        bytes[1] = character;
        buffer.Advance(2);
    }

    private void WriteHexEscape(char character)
    {
        const string hex = "0123456789ABCDEF";
        var bytes = buffer.GetSpan(6);
        bytes[0] = (byte)'\\';
        bytes[1] = (byte)'u';
        bytes[2] = (byte)hex[(character >> 12) & 15];
        bytes[3] = (byte)hex[(character >> 8) & 15];
        bytes[4] = (byte)hex[(character >> 4) & 15];
        bytes[5] = (byte)hex[character & 15];
        buffer.Advance(6);
    }

    private void WriteByte(byte value)
    {
        buffer.GetSpan(1)[0] = value;
        buffer.Advance(1);
    }
}
