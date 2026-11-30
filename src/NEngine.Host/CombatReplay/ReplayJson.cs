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

    private static void Write(Utf8JsonWriter writer, JsonElement element, bool sortObjects = true,
        string? propertyName = null, bool authoredDelayPayload = false, bool exactDelay = false)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var delayPayload = AuthoredDelayPayload(element, propertyName);
                writer.WriteStartObject();
                if (sortObjects)
                {
                    foreach (var property in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                    {
                        writer.WritePropertyName(property.Name);
                        WriteProperty(writer, property, true, delayPayload, authoredDelayPayload);
                    }
                }
                else
                {
                    foreach (var property in element.EnumerateObject())
                    {
                        writer.WritePropertyName(property.Name);
                        WriteProperty(writer, property, false, delayPayload, authoredDelayPayload);
                    }
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray()) Write(writer, item, sortObjects);
                writer.WriteEndArray();
                break;
            case JsonValueKind.Number:
                // Replay readers require integer tokens for seeds, authored command times and delays.
                // Even an exact double can emit a different integer spelling or an exponent.
                if (IsReplayInteger(element, propertyName, exactDelay))
                {
                    element.WriteTo(writer);
                    break;
                }
                var number = element.GetDouble();
                // Other numbers retain the existing canonical equivalence with their double spelling.
                if (element.TryGetInt64(out var signed) && new BigInteger(number) != signed)
                    writer.WriteNumberValue(signed);
                else if (element.TryGetUInt64(out var unsigned) && new BigInteger(number) != unsigned)
                    writer.WriteNumberValue(unsigned);
                else writer.WriteNumberValue(number);
                break;
            default: element.WriteTo(writer); break;
        }
    }

    private static void WriteProperty(Utf8JsonWriter writer, JsonProperty property, bool sortObjects,
        string? delayPayload, bool authoredDelayPayload)
    {
        Write(writer, property.Value, sortObjects, property.Name, property.Name == delayPayload,
            authoredDelayPayload && property.NameEquals("delayUs"));
    }

    private static string? AuthoredDelayPayload(JsonElement command, string? propertyName)
    {
        if (propertyName != "command" || !command.TryGetProperty("action", out var action)
            || action.ValueKind != JsonValueKind.String)
            return null;
        return action.GetString() switch
        {
            ScenarioAuthoredCommands.Displace => "displacement",
            ScenarioAuthoredCommands.DelayedPulse => "radialPulseAfter",
            _ => null,
        };
    }

    private static bool IsReplayInteger(JsonElement element, string? propertyName, bool exactDelay) =>
        propertyName switch
    {
        "seed" => element.TryGetUInt64(out _),
        "timeUs" => element.TryGetInt64(out _),
        "delayUs" when exactDelay => element.TryGetInt64(out _),
        _ => false,
    };
}
