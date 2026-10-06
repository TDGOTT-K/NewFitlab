using System.Text;

namespace NEngine.Integration.Tests.NativeFitting.Nullifiers;

internal sealed class NullifierCaptureFiles
{
    private readonly string directory;
    private readonly long limit;
    private long written;

    internal NullifierCaptureFiles(string directory)
    {
        this.directory = directory;
        var configured = Environment.GetEnvironmentVariable("NENGINE_T197_FAILURE_LIMIT_BYTES");
        limit = configured is null ? long.MaxValue : long.Parse(configured,
            System.Globalization.CultureInfo.InvariantCulture) - 64 * 1024;
        if (limit <= 0) throw new InvalidOperationException("Invalid T197 failure capture quota.");
        written = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Sum(path => new FileInfo(path).Length);
    }

    internal Stream Open(string name)
    {
        var path = Path.Combine(directory, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new LimitedStream(File.Create(path), this);
    }

    internal void Bytes(string name, byte[] bytes)
    {
        using var output = Open(name);
        output.Write(bytes);
    }

    internal void Text(string name, string value) => Bytes(name, Encoding.UTF8.GetBytes(value));

    private void Reserve(int count)
    {
        if (count > limit - written)
        {
            File.WriteAllText(Path.Combine(directory, "capture-incomplete.txt"),
                "Pre-write failure capture quota reached; retained files may be incomplete.");
            throw new IOException("T197 pre-write failure capture quota reached.");
        }
        written += count;
    }

    private sealed class LimitedStream(Stream output, NullifierCaptureFiles files) : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => output.Length;
        public override long Position { get => output.Position; set => throw new NotSupportedException(); }
        public override void Flush() => output.Flush();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count)
        {
            files.Reserve(count); output.Write(buffer, offset, count);
        }
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            files.Reserve(buffer.Length); output.Write(buffer);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) output.Dispose();
            base.Dispose(disposing);
        }
    }
}
