using System.Text;

namespace NEngine.Integration.Tests.NativeFitting.Nullifiers;

internal sealed class NullifierCaptureFiles
{
    private static readonly Budget SharedRun = new();
    private readonly string directory;
    private readonly long limit;
    private readonly Budget budget;

    internal NullifierCaptureFiles(string directory)
    {
        this.directory = directory;
        var shared = Environment.GetEnvironmentVariable("NENGINE_T197_RUN_FAILURE_LIMIT_BYTES");
        var configured = shared ?? Environment.GetEnvironmentVariable("NENGINE_T197_FAILURE_LIMIT_BYTES");
        budget = shared is null ? new Budget() : SharedRun;
        limit = configured is null ? long.MaxValue : long.Parse(configured,
            System.Globalization.CultureInfo.InvariantCulture) - (shared is null ? 64 : 256) * 1024;
        if (limit <= 0) throw new InvalidOperationException("Invalid T197 failure capture quota.");
        var existing = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Sum(path => new FileInfo(path).Length);
        if (!budget.Reserve(existing, limit)) throw new IOException("T197 existing capture exceeds quota.");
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
        if (!budget.Reserve(count, limit))
        {
            File.WriteAllText(Path.Combine(directory, "capture-incomplete.txt"),
                "Pre-write failure capture quota reached; retained files may be incomplete.");
            throw new IOException("T197 pre-write failure capture quota reached.");
        }
    }

    private sealed class Budget
    {
        private readonly object gate = new();
        private long written;
        internal bool Reserve(long count, long limit)
        {
            lock (gate)
            {
                if (count > limit - written) return false;
                written += count; return true;
            }
        }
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
