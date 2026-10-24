using System.Collections;
using System.Collections.Concurrent;
using System.Buffers;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Host.Fitting;

namespace NEngine.Host.CombatReplay;

/// <summary>Writes immutable script observations without the canonical replay element tree.</summary>
internal static class ScriptObservationJson
{
    private static readonly JsonSerializerOptions Options = new(FitEvalContract.Json)
    {
        RespectRequiredConstructorParameters = false,
    };
    private static readonly ConcurrentDictionary<Type, Property[]> Properties = new();

    internal static string Text(ScriptSnapshot snapshot)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream)) Write(writer, snapshot);
        return Encoding.UTF8.GetString(stream.GetBuffer().AsSpan(0, (int)stream.Length));
    }

    // One instance belongs to one session's simulation writer. Only decoded strings escape the buffer.
    internal sealed class Buffer
    {
        private ArrayBufferWriter<byte> output = new();

        internal int Capacity => output.Capacity;
        internal void Release() => output = new();

        internal string Text(ScriptSnapshot snapshot)
        {
            output.ResetWrittenCount();
            using (var writer = new Utf8JsonWriter(output)) Write(writer, snapshot);
            return Encoding.UTF8.GetString(output.WrittenSpan);
        }
    }

    private static void Write(Utf8JsonWriter writer, object? value)
    {
        if (value is null) { writer.WriteNullValue(); return; }
        if (value is string text) { writer.WriteStringValue(text); return; }
        if (value is JsonElement element) { element.WriteTo(writer); return; }
        if (value is ScriptShip ship) { WriteShip(writer, ship); return; }
        if (value is ScriptRelative relative) { WriteRelative(writer, relative); return; }
        var type = value.GetType();
        if (type.IsEnum) { JsonSerializer.Serialize(writer, value, type, Options); return; }
        if (WriteNumber(writer, value, type)) return;
        if (value is bool flag) { writer.WriteBooleanValue(flag); return; }
        if (value is IDictionary dictionary) { WriteDictionary(writer, dictionary); return; }
        if (value is IEnumerable sequence) { WriteSequence(writer, sequence); return; }
        WriteObject(writer, value, type);
    }

    private static bool WriteNumber(Utf8JsonWriter writer, object value, Type type)
    {
        if (type == typeof(double)) { writer.WriteNumberValue((double)value); return true; }
        if (type == typeof(float)) { writer.WriteNumberValue((float)value); return true; }
        if (type == typeof(decimal)) { writer.WriteNumberValue((double)(decimal)value); return true; }
        if (type == typeof(int)) { WriteSigned(writer, (int)value); return true; }
        if (type == typeof(long)) { WriteSigned(writer, (long)value); return true; }
        if (type == typeof(short)) { WriteSigned(writer, (short)value); return true; }
        if (type == typeof(sbyte)) { WriteSigned(writer, (sbyte)value); return true; }
        if (type == typeof(uint)) { WriteUnsigned(writer, (uint)value); return true; }
        if (type == typeof(ulong)) { WriteUnsigned(writer, (ulong)value); return true; }
        if (type == typeof(ushort)) { WriteUnsigned(writer, (ushort)value); return true; }
        if (type == typeof(byte)) { WriteUnsigned(writer, (byte)value); return true; }
        return false;
    }

    private static void WriteShip(Utf8JsonWriter writer, ScriptShip ship)
    {
        writer.WriteStartObject();
        foreach (var field in ScriptShip.CanonicalFields)
        {
            writer.WritePropertyName(field);
            Write(writer, ship[field]);
        }
        writer.WriteEndObject();
    }

    private static void WriteRelative(Utf8JsonWriter writer, ScriptRelative value)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("angular");
        if (value.Angular is double angular) writer.WriteNumberValue(angular);
        else writer.WriteNullValue();
        writer.WritePropertyName("availability");
        Write(writer, value.Availability);
        writer.WriteNumber("distance", value.Distance);
        writer.WritePropertyName("transversal");
        if (value.Transversal is double transversal) writer.WriteNumberValue(transversal);
        else writer.WriteNullValue();
        writer.WriteEndObject();
    }

    private static void WriteSigned(Utf8JsonWriter writer, long value)
    {
        var number = (double)value;
        if (new BigInteger(number) != value) writer.WriteNumberValue(value);
        else writer.WriteNumberValue(number);
    }

    private static void WriteUnsigned(Utf8JsonWriter writer, ulong value)
    {
        var number = (double)value;
        if (new BigInteger(number) != value) writer.WriteNumberValue(value);
        else writer.WriteNumberValue(number);
    }

    private static void WriteDictionary(Utf8JsonWriter writer, IDictionary dictionary)
    {
        if (dictionary is IReadOnlyDictionary<string, object?> objects)
        {
            WriteObjectDictionary(writer, objects);
            return;
        }
        if (dictionary is IReadOnlyDictionary<string, string> strings)
        {
            WriteStringDictionary(writer, strings);
            return;
        }
        if (dictionary is IReadOnlyDictionary<string, double?> nullableDoubles)
        {
            WriteNullableDoubleDictionary(writer, nullableDoubles);
            return;
        }
        var entries = new List<DictionaryEntry>(dictionary.Count);
        foreach (DictionaryEntry entry in dictionary) entries.Add(entry);
        entries.Sort(static (left, right) => string.CompareOrdinal((string)left.Key, (string)right.Key));
        writer.WriteStartObject();
        foreach (var entry in entries)
        {
            writer.WritePropertyName((string)entry.Key);
            Write(writer, entry.Value);
        }
        writer.WriteEndObject();
    }

    private static void WriteObjectDictionary(Utf8JsonWriter writer,
        IReadOnlyDictionary<string, object?> dictionary)
    {
        var entries = Sorted(dictionary);
        writer.WriteStartObject();
        foreach (var entry in entries)
        {
            writer.WritePropertyName(entry.Key);
            Write(writer, entry.Value);
        }
        writer.WriteEndObject();
    }

    private static void WriteStringDictionary(Utf8JsonWriter writer,
        IReadOnlyDictionary<string, string> dictionary)
    {
        var entries = Sorted(dictionary);
        writer.WriteStartObject();
        foreach (var entry in entries)
        {
            writer.WritePropertyName(entry.Key);
            writer.WriteStringValue(entry.Value);
        }
        writer.WriteEndObject();
    }

    private static void WriteNullableDoubleDictionary(Utf8JsonWriter writer,
        IReadOnlyDictionary<string, double?> dictionary)
    {
        var entries = Sorted(dictionary);
        writer.WriteStartObject();
        foreach (var entry in entries)
        {
            writer.WritePropertyName(entry.Key);
            if (entry.Value is double value) writer.WriteNumberValue(value);
            else writer.WriteNullValue();
        }
        writer.WriteEndObject();
    }

    private static List<KeyValuePair<string, T>> Sorted<T>(IReadOnlyDictionary<string, T> dictionary)
    {
        var entries = new List<KeyValuePair<string, T>>(dictionary.Count);
        foreach (var entry in dictionary) entries.Add(entry);
        entries.Sort(static (left, right) => string.CompareOrdinal(left.Key, right.Key));
        return entries;
    }

    private static void WriteSequence(Utf8JsonWriter writer, IEnumerable sequence)
    {
        writer.WriteStartArray();
        foreach (var item in sequence) Write(writer, item);
        writer.WriteEndArray();
    }

    private static void WriteObject(Utf8JsonWriter writer, object value, Type type)
    {
        var properties = Properties.GetOrAdd(type, static t => t.GetProperties(
            BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.GetIndexParameters().Length == 0)
            .Select(p => new Property(p, p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name
                ?? Options.PropertyNamingPolicy?.ConvertName(p.Name) ?? p.Name,
                p.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition == JsonIgnoreCondition.WhenWritingNull))
            .OrderBy(p => p.Name, StringComparer.Ordinal).ToArray());
        writer.WriteStartObject();
        foreach (var property in properties)
        {
            var propertyValue = property.Info.GetValue(value);
            if (property.IgnoreNull && propertyValue is null) continue;
            writer.WritePropertyName(property.Name);
            Write(writer, propertyValue);
        }
        writer.WriteEndObject();
    }

    private sealed record Property(PropertyInfo Info, string Name, bool IgnoreNull);
}
