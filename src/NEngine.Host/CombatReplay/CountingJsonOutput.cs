using System.Buffers;

namespace NEngine.Host.CombatReplay;

/// <summary>Counts committed UTF-8 bytes while reusing scratch space, without retaining the record.</summary>
internal sealed class CountingJsonOutput : IBufferWriter<byte>
{
    private byte[] scratch = new byte[4096];
    internal long Count { get; private set; }

    public void Advance(int count) => Count += count;

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        // Utf8JsonWriter may require a whole escaped token contiguously. Bound storage by its largest
        // request, not the cumulative record length; replacement does not copy discarded output.
        if (sizeHint > scratch.Length) scratch = GC.AllocateUninitializedArray<byte>(sizeHint);
        return scratch;
    }

    public Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;
}
