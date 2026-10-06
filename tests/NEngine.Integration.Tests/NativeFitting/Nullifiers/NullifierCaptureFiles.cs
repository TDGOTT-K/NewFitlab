using System.Text;

namespace NEngine.Integration.Tests.NativeFitting.Nullifiers;

internal sealed class NullifierCaptureFiles
{
    private static readonly Budget SharedRun = new();
    private static readonly Budget SharedMarkers = new();
    private readonly string directory;
    private readonly long limit;
    private readonly Budget budget;

    internal NullifierCaptureFiles(string directory)
    {
        this.directory = directory;
        var shared = Environment.GetEnvironmentVariable("NENGINE_T197_RUN_FAILURE_LIMIT_BYTES");
        var configured = shared ?? Environment.GetEnvironmentVariable("NENGINE_T197_FAILURE_LIMIT_BYTES");
        budget = configured is null ? new Budget() : SharedRun;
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
            Incomplete(directory, "Pre-write failure capture quota reached; files may be incomplete.");
            throw new IOException("T197 pre-write failure capture quota reached.");
        }
    }

    internal static void Diagnostic(string directory, string name, string value)
    {
        Directory.CreateDirectory(directory);
        var shared = Environment.GetEnvironmentVariable("NENGINE_T197_RUN_FAILURE_LIMIT_BYTES");
        var configured = shared ?? Environment.GetEnvironmentVariable("NENGINE_T197_FAILURE_LIMIT_BYTES");
        var allowance = configured is null ? long.MaxValue : long.Parse(configured,
            System.Globalization.CultureInfo.InvariantCulture) - (shared is null ? 64 : 256) * 1024L;
        var bytes = Encoding.UTF8.GetBytes(value);
        var count = SharedRun.ReserveAvailable(bytes.Length, allowance);
        using (var file = File.Create(Path.Combine(directory, name))) file.Write(bytes.AsSpan(0, count));
        if (count != bytes.Length)
        {
            Incomplete(directory, "Diagnostic text truncated by shared run quota; original exception is rethrown.");
            Console.Error.WriteLine("T197 diagnostic text quota reached; capture is partial.");
        }
    }

    private static void Incomplete(string directory, string reason)
    {
        var bytes = Encoding.UTF8.GetBytes(reason);
        if (!SharedMarkers.Reserve(bytes.Length, 1024)) return;
        File.WriteAllBytes(Path.Combine(directory, "capture-incomplete.txt"), bytes);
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
        internal int ReserveAvailable(int count, long limit)
        {
            lock (gate)
            {
                var available = (int)Math.Min(count, Math.Max(0, limit - written));
                written += available; return available;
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
