using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NEngine.Host.Fitting;

/// <summary>Exact numeric transport for this opt-in projection; older contracts keep their formatting.</summary>
internal static class TurretApplicationJson
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    internal static JsonElement Serialize(TurretApplicationResponse response)
        => JsonSerializer.SerializeToElement(response, Options);

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(FitEvalContract.Json);
        options.Converters.Insert(0, new ExactDouble());
        options.MakeReadOnly();
        return options;
    }

    private sealed class ExactDouble : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => reader.GetDouble();

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            // .NET 10's shortest formatting of 2^-25 loses one bit when read back; G17 round-trips.
            => writer.WriteRawValue(value.ToString("G17", CultureInfo.InvariantCulture));
    }
}
