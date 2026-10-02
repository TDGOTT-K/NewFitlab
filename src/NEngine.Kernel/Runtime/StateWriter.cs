using System;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace NEngine.Kernel.Runtime;

/// <summary>Canonical little-endian fields, exact double bits; no native struct padding or hash
/// randomization.</summary>
public sealed class StateWriter : IDisposable
{
    private readonly IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    public void Int32(int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        hash.AppendData(bytes);
    }

    public void Int64(long value)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
        hash.AppendData(bytes);
    }

    public void Double(double value) => Int64(BitConverter.DoubleToInt64Bits(value));
    public void Text(string value)
    {
        Int32(value.Length);
        for (var i = 0; i < value.Length; i++) Int32(value[i]);
    }
    public void Entity(EntityId value) { Int32(value.Index); Int32(value.Generation); }
    public string Finish() => Convert.ToHexString(hash.GetHashAndReset());
    public void Dispose() => hash.Dispose();
}

public interface IRowCodec<T> where T : unmanaged
{
    void Write(StateWriter writer, in T row);
}
