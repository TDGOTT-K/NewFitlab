using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NEngine.Integration.Tests.Boundary;

internal sealed record BoundaryInput(string Id, long[] BoundariesUs, JsonElement World,
    Dictionary<string, JsonElement[]> Controllers);

internal sealed record BoundaryGolden(string Fixture, string SourceCommit, string InputSha256,
    string OracleDllSha256, BoundarySnapshot[] Boundaries);

internal static class BoundaryExactJson
{
    internal static readonly JsonSerializerOptions Options = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(BoundaryFiles.Json) { WriteIndented = false };
        options.Converters.Add(new ExactDoubleConverter());
        return options;
    }

    // Nested observation/event payloads retain every double's raw bits, including signed zero.
    private sealed class ExactDoubleConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number) return reader.GetDouble();
            var bits = ulong.Parse(reader.GetString()!.AsSpan(2), NumberStyles.HexNumber,
                CultureInfo.InvariantCulture);
            return BitConverter.Int64BitsToDouble(unchecked((long)bits));
        }

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options) =>
            writer.WriteStringValue("0x" + unchecked((ulong)BitConverter.DoubleToInt64Bits(value))
                .ToString("X16", CultureInfo.InvariantCulture));
    }

    internal static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
}
