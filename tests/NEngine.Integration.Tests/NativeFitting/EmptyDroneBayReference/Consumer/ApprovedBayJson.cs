using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference.Consumer;

internal static class ApprovedBayJson
{
    internal static JsonSerializerOptions Options => new()
    { WriteIndented = true, Converters = { new BitsConverter() } };
    internal static JsonObject Node(object value) => JsonSerializer.SerializeToNode(value, Options)!.AsObject();
    internal static JsonObject Read(string path)
    {
        using var file = File.OpenRead(path);
        if (!path.EndsWith(".gz", StringComparison.Ordinal)) return JsonNode.Parse(file)!.AsObject();
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        return JsonNode.Parse(gzip)!.AsObject();
    }

    internal static void Equal(JsonNode? expected, JsonNode? actual, string path)
    {
        Assert.Equal(expected is null, actual is null);
        if (expected is null) return;
        if (expected is JsonObject obj)
        {
            var other = Assert.IsType<JsonObject>(actual);
            Assert.Equal(obj.Select(p => p.Key), other.Select(p => p.Key));
            foreach (var (key, value) in obj) Equal(value, other[key], path + "/" + key);
        }
        else if (expected is JsonArray array)
        {
            var other = Assert.IsType<JsonArray>(actual);
            Assert.Equal(array.Count, other.Count);
            for (var i = 0; i < array.Count; i++) Equal(array[i], other[i], path + "/" + i);
        }
        else Assert.True(expected.ToJsonString() == actual!.ToJsonString(), path);
    }

    internal static void Bytes(string path, object actual)
    {
        using var file = File.OpenRead(path);
        using var gzip = path.EndsWith(".gz", StringComparison.Ordinal)
            ? new GZipStream(file, CompressionMode.Decompress) : null;
        var original = (Stream?)gzip ?? file;
        using var comparison = new ComparingStream(original, path);
        JsonSerializer.Serialize(comparison, actual, Options);
        Assert.Equal(-1, original.ReadByte());
    }

    private sealed class BitsConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            => writer.WriteStringValue(BitConverter.DoubleToInt64Bits(value).ToString("x16",
                CultureInfo.InvariantCulture));
    }

    private sealed class ComparingStream(Stream original, string path) : Stream
    {
        private readonly byte[] buffer = new byte[16384];
        private long position;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position
        { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Write(byte[] bytes, int offset, int count) => Write(bytes.AsSpan(offset, count));
        public override void Write(ReadOnlySpan<byte> bytes)
        {
            while (!bytes.IsEmpty)
            {
                var size = Math.Min(buffer.Length, bytes.Length);
                var expected = buffer.AsSpan(0, size);
                Assert.Equal(size, original.ReadAtLeast(expected, size, throwOnEndOfStream: false));
                Assert.True(expected.SequenceEqual(bytes[..size]), path + ": bytes differ at " + position);
                position += size; bytes = bytes[size..];
            }
        }
        public override void Flush() { }
        public override int Read(byte[] bytes, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
