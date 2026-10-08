using System;
using System.Collections.Generic;
using System.Buffers;
using System.Text.Json;
using NEngine.Kernel.Determinism;

namespace NEngine.Kernel.Admission;

public readonly record struct SampleField(
    string Name, string? Text = null, ulong? Unsigned = null, long? Signed = null);

/// <summary>Canonical JSON identity compatible with Wire.Hash's ordinal property order and default escaping.</summary>
public static class SampleKeyCompiler
{
    public static CompiledSampleKey Compile(IReadOnlyList<SampleField> fields, string ordinalName)
    {
        if (string.IsNullOrEmpty(ordinalName)) throw new ArgumentException("Ordinal field name is required.");
        var ordered = new SampleField[fields.Count + 1];
        for (var i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            var kinds = (field.Text is null ? 0 : 1) + (field.Unsigned.HasValue ? 1 : 0)
                + (field.Signed.HasValue ? 1 : 0);
            if (kinds != 1 || string.IsNullOrEmpty(field.Name)) throw new ArgumentException("Invalid sample field.");
            ordered[i] = field;
        }
        ordered[^1] = new(ordinalName, Signed: 0);
        Array.Sort(ordered, (a, b) => string.CompareOrdinal(a.Name, b.Name));
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartObject();
        int prefixLength = 0, suffixStart = 0;
        for (var i = 0; i < ordered.Length; i++)
        {
            var field = ordered[i];
            if (i > 0 && ordered[i - 1].Name == field.Name) throw new ArgumentException("Duplicate sample field.");
            writer.WritePropertyName(field.Name);
            if (field.Name == ordinalName)
            {
                writer.Flush();
                prefixLength = buffer.WrittenCount;
                writer.WriteNumberValue(0);
                writer.Flush();
                suffixStart = buffer.WrittenCount;
            }
            else if (field.Text is not null) writer.WriteStringValue(field.Text);
            else if (field.Unsigned is ulong number) writer.WriteNumberValue(number);
            else writer.WriteNumberValue(field.Signed!.Value);
        }
        writer.WriteEndObject();
        writer.Flush();
        if (buffer.WrittenCount > 2048) throw new ArgumentException("Sample identity exceeds 2048 encoded bytes.");
        return new CompiledSampleKey(buffer.WrittenSpan[..prefixLength].ToArray(),
            buffer.WrittenSpan[suffixStart..].ToArray());
    }
}
