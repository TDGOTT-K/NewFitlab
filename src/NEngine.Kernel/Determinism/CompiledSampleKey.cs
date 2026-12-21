using System;
using System.Buffers.Binary;
using System.Buffers.Text;
using System.Collections.Immutable;
using System.Security.Cryptography;
using NEngine.Kernel.Diagnostics;

namespace NEngine.Kernel.Determinism;

/// <summary>Admission encodes fixed identity fields once; hot sampling only inserts one integer ordinal.</summary>
public sealed class CompiledSampleKey
{
    private readonly ImmutableArray<byte> prefix;
    private readonly ImmutableArray<byte> suffix;

    internal CompiledSampleKey(ImmutableArray<byte> prefix, ImmutableArray<byte> suffix)
    {
        this.prefix = prefix;
        this.suffix = suffix;
    }

    public double Sample(long ordinal)
    {
        Span<byte> bytes = stackalloc byte[prefix.Length + suffix.Length + 20];
        prefix.AsSpan().CopyTo(bytes);
        var formatted = Utf8Formatter.TryFormat(ordinal, bytes[prefix.Length..], out var written);
        Invariant.Check(formatted, "int64 ordinal buffer is sufficient");
        suffix.AsSpan().CopyTo(bytes[(prefix.Length + written)..]);
        Span<byte> digest = stackalloc byte[32];
        SHA256.HashData(bytes[..(prefix.Length + written + suffix.Length)], digest);
        return (BinaryPrimitives.ReadUInt64BigEndian(digest) >> 11) / 9007199254740992.0;
    }
}
