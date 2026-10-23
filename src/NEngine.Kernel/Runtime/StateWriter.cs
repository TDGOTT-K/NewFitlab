using System;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace NEngine.Kernel.Runtime;

/// <summary>Canonical little-endian fields, exact double bits; no native struct padding or hash
/// randomization.</summary>
public sealed class StateWriter : IDisposable
{
    private readonly IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    // Hashing is a cold boundary operation, but fitted programs contain millions of small fields.
    // Preserve their exact byte stream while amortizing native hash-provider transitions.
    private readonly byte[] buffer = new byte[4096];
    private int buffered;

    public void Int32(int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(Reserve(4), value);
    }

    public void Int64(long value)
    {
        BinaryPrimitives.WriteInt64LittleEndian(Reserve(8), value);
    }

    public void Double(double value) => Int64(BitConverter.DoubleToInt64Bits(value));
    public void Text(string value)
    {
        Int32(value.Length);
        for (var i = 0; i < value.Length; i++) Int32(value[i]);
    }
    public void Entity(EntityId value) { Int32(value.Index); Int32(value.Generation); }
    internal void Bytes(ReadOnlySpan<byte> bytes)
    {
        while (!bytes.IsEmpty)
        {
            var available = buffer.Length - buffered;
            if (available == 0) { Flush(); available = buffer.Length; }
            var count = Math.Min(available, bytes.Length);
            bytes[..count].CopyTo(buffer.AsSpan(buffered));
            buffered += count;
            bytes = bytes[count..];
        }
    }
    public string Finish()
    {
        Flush();
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private Span<byte> Reserve(int count)
    {
        if (buffered + count > buffer.Length) Flush();
        var bytes = buffer.AsSpan(buffered, count);
        buffered += count;
        return bytes;
    }

    private void Flush()
    {
        if (buffered == 0) return;
        hash.AppendData(buffer.AsSpan(0, buffered));
        buffered = 0;
    }

    public void Dispose() => hash.Dispose();
}

public interface IRowCodec<T> where T : unmanaged
{
    void Write(StateWriter writer, in T row);
}
