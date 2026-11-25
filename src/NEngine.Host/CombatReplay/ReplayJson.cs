using System.Security.Cryptography;
using System.Numerics;
using System.Text;
using System.Text.Json;
using NEngine.Host.Fitting;

namespace NEngine.Host.CombatReplay;

/// <summary>The cold, uncompressed canonical-byte accounting shared by admission and recording.</summary>
public static class ReplayJson
{
    // Output extension fields are not constructor input. Keep strict fit admission options unchanged.
    private static readonly JsonSerializerOptions OutputJson = new(FitEvalContract.Json)
    {
        RespectRequiredConstructorParameters = false,
    };

    public static byte[] Bytes<T>(T value)
    {
        using var stream = new MemoryStream();
        Write(stream, value);
        return stream.ToArray();
    }

    internal static string Text<T>(T value)
    {
        using var stream = new MemoryStream();
        Write(stream, value);
        // Decode only valid bytes before disposal; no copied array or private buffer escapes.
        return Encoding.UTF8.GetString(stream.GetBuffer().AsSpan(0, (int)stream.Length));
    }

    public static string Hash<T>(T value) => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Bytes(value)));
    public static long Size<T>(T value)
    {
        var output = new CountingJsonOutput();
        using (var writer = new Utf8JsonWriter(output))
        {
            Write(writer, JsonSerializer.SerializeToElement(value, OutputJson), false);
            writer.Flush();
        }
        return output.Count + 1; // JSONL newline
    }

    private static void Write<T>(Stream stream, T value)
    {
        var element = JsonSerializer.SerializeToElement(value, OutputJson);
        using var writer = new Utf8JsonWriter(stream);
        Write(writer, element);
    }

    private static void Write(Utf8JsonWriter writer, JsonElement element, bool sortObjects = true)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                if (sortObjects)
                {
                    foreach (var property in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                        WriteProperty(writer, element, property, true);
                }
                else
                {
                    foreach (var property in element.EnumerateObject())
                        WriteProperty(writer, element, property, false);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray()) Write(writer, item, sortObjects);
                writer.WriteEndArray();
                break;
            case JsonValueKind.Number:
                var number = element.GetDouble();
                // Exact integer metadata (notably ulong seeds) must not lose bits in double conversion.
                // Representable integers still use the same shortest form as their double spelling.
                if (element.TryGetInt64(out var signed) && new BigInteger(number) != signed)
                    writer.WriteNumberValue(signed);
                else if (element.TryGetUInt64(out var unsigned) && new BigInteger(number) != unsigned)
                    writer.WriteNumberValue(unsigned);
                else writer.WriteNumberValue(number);
                break;
            default: element.WriteTo(writer); break;
        }
    }

    private static void WriteProperty(Utf8JsonWriter writer, JsonElement parent, JsonProperty property,
        bool sortObjects)
    {
        writer.WritePropertyName(property.Name);
        var value = property.Value;
        // Command timestamps deserialize as Int64. A double spelling can use an exponent even for an exact integer.
        if (property.NameEquals("timeUs") && value.ValueKind == JsonValueKind.Number
            && parent.TryGetProperty("ship", out _) && parent.TryGetProperty("action", out _)
            && value.TryGetInt64(out var timeUs))
            writer.WriteNumberValue(timeUs);
        else
            Write(writer, value, sortObjects);
    }
}
