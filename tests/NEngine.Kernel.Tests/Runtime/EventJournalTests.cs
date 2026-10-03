using System.Buffers.Binary;
using System.Security.Cryptography;
using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Kernel.Tests.Runtime;

public sealed class EventJournalTests
{
    [Fact]
    public void EventIdentityAndCausalityContinueAfterDrainAndRestore()
    {
        var journal = new EventJournal(2);
        var first = journal.Emit(1, new(0), new(0), 5, new(0, 0), new(1, 0), EntityId.None, -1, 3, 0);
        var snapshot = journal.Capture();
        var before = Hash(journal);
        Assert.Equal(0, Assert.Single(journal.Drain()).Sequence);
        Assert.Equal(before, Hash(journal));
        var second = journal.Emit(2, new(1), new(0), 6, new(0, 0), new(1, 0), EntityId.None, first, 4, 0);
        Assert.Equal(1, second);
        var fork = new EventJournal(2);
        fork.Restore(snapshot);
        Assert.Equal(second, fork.Emit(2, new(1), new(0), 6, new(0, 0), new(1, 0), EntityId.None, first, 4, 0));
        Assert.Equal(Hash(journal), Hash(fork));
        Assert.Equal(2, fork.Drain().Length);
    }

    [Fact]
    public void SelfOrFutureCauseFailsBeforeMutatingJournal()
    {
        var journal = new EventJournal(2);
        var before = Hash(journal);
        Assert.Equal(KernelFault.EventCausality, Assert.Throws<KernelFaultException>(() =>
            journal.Emit(0, new(0), new(0), 0, EntityId.None, EntityId.None, EntityId.None, 0, 0, 0)).Fault);
        Assert.Equal(before, Hash(journal));
    }

    [Fact]
    public void ExactEventBitsAndOrderParticipateInChain()
    {
        var a = new EventJournal(2);
        var b = new EventJournal(2);
        a.Emit(0, new(0), new(0), 0, EntityId.None, EntityId.None, EntityId.None, -1, 0, 0);
        b.Emit(0, new(0), new(0), 0, EntityId.None, EntityId.None, EntityId.None, -1, -0.0, 0);
        Assert.NotEqual(Hash(a), Hash(b));
    }

    [Fact]
    public void DigestUsesDocumentedLittleEndianFields()
    {
        var journal = new EventJournal(1);
        journal.Emit(2, new(3), new(4), 5, new(6, 7), new(8, 9), new(10, 11), -1, 1.25, 12);
        var encoded = new byte[32 + 14 * 8];
        var fields = new long[] { 0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, -1, BitConverter.DoubleToInt64Bits(1.25), 12 };
        for (var i = 0; i < fields.Length; i++)
            BinaryPrimitives.WriteInt64LittleEndian(encoded.AsSpan(32 + 8 * i, 8), fields[i]);
        Assert.Equal(SHA256.HashData(encoded), journal.Capture().Digest);
    }

    private static string Hash(EventJournal journal)
    {
        using var writer = new StateWriter();
        journal.WriteState(writer);
        return writer.Finish();
    }
}
