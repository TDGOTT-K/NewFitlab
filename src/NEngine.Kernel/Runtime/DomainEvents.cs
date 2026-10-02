using System;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace NEngine.Kernel.Runtime;

/// <summary>
/// One output fact. Source/Target are the acting and affected entities; Subject is the thing the fact is
/// about (a fitted module, a projectile). Reason is a module-declared code, never a string.
/// </summary>
public readonly record struct DomainEvent(long Sequence, long TimeUs, PhaseId Phase, ModuleId Module,
    int Code, EntityId Source, EntityId Target, EntityId Subject, long CauseSequence, double Value, int Reason);

/// <summary>Bounded output buffer with a rolling canonical digest. Draining output cannot change world state.</summary>
internal sealed class EventJournal(int capacity)
{
    private const int Fields = 14;
    private readonly DomainEvent[] events = new DomainEvent[capacity];
    private readonly byte[] digest = new byte[32];
    private int count;
    public long NextSequence { get; private set; }

    public long Emit(long time, PhaseId phase, ModuleId module, int code, EntityId source,
        EntityId target, EntityId subject, long cause, double value, int reason)
    {
        if (count == events.Length || NextSequence == long.MaxValue)
            throw new KernelFaultException(KernelFault.Capacity);
        if (cause < -1 || cause >= NextSequence) throw new KernelFaultException(KernelFault.EventCausality);
        var item = new DomainEvent(NextSequence++, time, phase, module, code, source, target, subject, cause, value,
            reason);
        events[count++] = item;
        Span<byte> canonical = stackalloc byte[32 + Fields * 8];
        digest.CopyTo(canonical);
        ReadOnlySpan<long> fields = stackalloc long[]
        {
            item.Sequence, item.TimeUs, item.Phase.Value, item.Module.Value, item.Code,
            item.Source.Index, item.Source.Generation, item.Target.Index, item.Target.Generation,
            item.Subject.Index, item.Subject.Generation,
            item.CauseSequence, BitConverter.DoubleToInt64Bits(item.Value), item.Reason
        };
        for (var i = 0; i < fields.Length; i++)
            BinaryPrimitives.WriteInt64LittleEndian(canonical.Slice(32 + i * 8, 8), fields[i]);
        SHA256.HashData(canonical, digest);
        return item.Sequence;
    }

    public DomainEvent[] Drain()
    {
        var result = new DomainEvent[count];
        Array.Copy(events, result, count);
        count = 0;
        return result;
    }

    public JournalSnapshot Capture()
    {
        var copy = new DomainEvent[count];
        Array.Copy(events, copy, count);
        return new(copy, NextSequence, (byte[])digest.Clone());
    }

    public void Restore(JournalSnapshot snapshot)
    {
        count = snapshot.Buffered.Length;
        Array.Copy(snapshot.Buffered, events, count);
        Array.Copy(snapshot.Digest, digest, digest.Length);
        NextSequence = snapshot.NextSequence;
    }

    public void WriteState(StateWriter writer)
    {
        writer.Int64(NextSequence);
        for (var i = 0; i < digest.Length; i++) writer.Int32(digest[i]);
    }
}

internal sealed record JournalSnapshot(DomainEvent[] Buffered, long NextSequence, byte[] Digest);
