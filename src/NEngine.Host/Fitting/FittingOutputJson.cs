using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NEngine.Host.Fitting;

/// <summary>Value-preserving static-result output, isolated from admission and replay serializers.</summary>
internal static class FittingOutputJson
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    // Materialize only the result: the outer RPC writer preserves its number tokens, as does MCP.
    // Request IDs, errors and scenario results keep their existing serialization boundaries.
    internal static JsonElement Element(object result)
    {
        // Already-materialized opt-in output (for example turret application) is token-exact.
        // Do not reinterpret its numbers or try to recover values from previously serialized input.
        if (result is JsonElement element) return element;
        return JsonSerializer.SerializeToElement(result, Options);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(FitEvalContract.Json);
        options.Converters.Insert(0, new PreservedDouble());
        options.MakeReadOnly();
        return options;
    }

    private sealed class PreservedDouble : JsonConverter<double>
    {
        // These options are output-only; retain strict numeric reading if used by the serializer.
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => reader.GetDouble();

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
        {
            if (!double.IsFinite(value))
            {
                // Keep the normal writer's rejection, not named floats, null or a normalized value.
                writer.WriteNumberValue(value);
                return;
            }

            // .NET 10's shortest spelling of 2^-25 parses one ULP below its actual value.
            // Test the spelling, not a tolerance: signed zero and every finite bit remain significant.
            var shortest = value.ToString("R", CultureInfo.InvariantCulture);
            var decoded = double.Parse(shortest, CultureInfo.InvariantCulture);
            if (BitConverter.DoubleToInt64Bits(decoded) == BitConverter.DoubleToInt64Bits(value))
            {
                // Preserve ordinary wire spelling; this is not a blanket G17 format migration.
                writer.WriteNumberValue(value);
                return;
            }

            // Only defective shortest spellings change. G17 retains the original double as a number.
            writer.WriteRawValue(value.ToString("G17", CultureInfo.InvariantCulture));
        }
    }
}
