using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;

internal static class BayJson
{
    internal static JsonSerializerOptions Options => new()
    { WriteIndented = true, Converters = { new DoubleBits() } };

    internal static JsonObject Node(object value) => JsonSerializer.SerializeToNode(value, Options)!.AsObject();

    internal static void Write(string directory, string name, object value)
    {
        using var stream = new FileStream(Path.Combine(directory, name), FileMode.CreateNew);
        JsonSerializer.Serialize(stream, value, Options);
    }

    internal static void Gzip(string directory, string name, object value)
    {
        using var file = new FileStream(Path.Combine(directory, name + ".gz"), FileMode.CreateNew);
        using var gzip = new GZipStream(file, CompressionLevel.Fastest);
        JsonSerializer.Serialize(gzip, value, Options);
    }

    // Preserve object key order as well as array order, nulls, integer tokens and binary64 strings.
    internal static void Equal(JsonNode? expected, JsonNode? actual, string path)
    {
        Assert.Equal(expected is null, actual is null);
        if (expected is null) return;
        if (expected is JsonObject map)
        {
            var other = Assert.IsType<JsonObject>(actual);
            Assert.Equal(map.Select(p => p.Key), other.Select(p => p.Key));
            foreach (var (key, value) in map) Equal(value, other[key], path + "/" + key);
        }
        else if (expected is JsonArray array)
        {
            var other = Assert.IsType<JsonArray>(actual);
            Assert.Equal(array.Count, other.Count);
            for (var i = 0; i < array.Count; i++) Equal(array[i], other[i], path + "/" + i);
        }
        else Assert.True(expected.ToJsonString() == actual!.ToJsonString(), path);
    }

    private sealed class DoubleBits : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            => writer.WriteStringValue(BitConverter.DoubleToInt64Bits(value).ToString("x16",
                CultureInfo.InvariantCulture));
    }
}
