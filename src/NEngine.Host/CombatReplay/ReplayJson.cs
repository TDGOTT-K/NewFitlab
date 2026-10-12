using System.Security.Cryptography;
using System.Numerics;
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
        var element = JsonSerializer.SerializeToElement(value, OutputJson);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream)) Write(writer, element);
        return stream.ToArray();
    }

    public static string Hash<T>(T value) => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Bytes(value)));
    public static long Size<T>(T value) => Bytes(value).LongLength + 1; // JSONL newline

    private static void Write(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    Write(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray()) Write(writer, item);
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
}
