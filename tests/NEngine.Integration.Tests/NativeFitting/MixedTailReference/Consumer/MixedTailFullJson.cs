using System.IO.Compression;
using System.Text.Json;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MixedTailReference;

internal static class MixedTailFullJson
{
    // Compare every decompressed original byte using the capture's unchanged serializer/options.
    // This additionally preserves object-field order and raw numeric spelling, including negative zero.
    internal static void Equal(string path, object actual)
    {
        using var file = File.OpenRead(path);
        using var original = new GZipStream(file, CompressionMode.Decompress);
        Equal(original, actual, path);
    }

    internal static void Equal(Stream original, object actual, string path)
    {
        using var comparison = new ComparisonStream(original, path);
        JsonSerializer.Serialize(comparison, actual, CalibrationCapture.Options);
        Assert.Equal(-1, original.ReadByte());
    }

    private sealed class ComparisonStream(Stream original, string path) : Stream
    {
        private readonly byte[] buffer = new byte[16384];
        private long compared;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
        public override void Write(byte[] bytes, int offset, int count) => Write(bytes.AsSpan(offset, count));
        public override void Write(ReadOnlySpan<byte> bytes)
        {
            while (!bytes.IsEmpty)
            {
                var size = Math.Min(buffer.Length, bytes.Length);
                var expected = buffer.AsSpan(0, size);
                Assert.Equal(size, original.ReadAtLeast(expected, size, throwOnEndOfStream: false));
                Assert.True(expected.SequenceEqual(bytes[..size]), path + ": JSON bytes differ at " + compared);
                compared += size;
                bytes = bytes[size..];
            }
        }
        public override void Flush() { }
        public override int Read(byte[] bytes, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
