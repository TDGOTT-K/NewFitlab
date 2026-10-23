using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Kernel.Tests.Attributes;

public sealed class AttributeTableLifecycleTests
{
    [Fact]
    public void DirtyDestroyedEntityCannotPolluteReusedIndexAndSnapshotRestoresOldProgram()
    {
        var entities = new EntityRegistry(1, 1);
        var table = new AttributeTableWriter(1, entities);
        var original = new EntityId(0, 0);
        table.Attach(original, Program(10));
        table.SetBase(original, 0, 20);
        var snapshot = table.State.Capture();
        using var before = new StateWriter();
        table.State.WriteState(before);
        var expectedHash = before.Finish();
        var entitySnapshot = entities.Capture();
        entities.Destroy(original);
        table.State.Clear(0);
        var next = entities.Create();
        table.Attach(next, Program(99));
        table.SetBase(next, 0, 100);
        table.State.Settle();
        Assert.Equal(100, table.Get(next, 0));
        table.State.Restore(snapshot);
        entities.Restore(entitySnapshot);
        using var after = new StateWriter();
        table.State.WriteState(after);
        Assert.Equal(expectedHash, after.Finish());
        table.State.Settle();
        Assert.Equal(20, table.Get(original, 0));
    }

    [Fact]
    public void IndependentEntityProgramsAndPendingWorkArePreserved()
    {
        var entities = new EntityRegistry(3, 3);
        var table = new AttributeTableWriter(3, entities);
        table.Attach(new(0, 0), Program(1));
        table.Attach(new(2, 0), Program(3));
        table.SetBase(new(2, 0), 0, 30);
        var snapshot = table.State.Capture();
        var other = new AttributeTableWriter(3, entities);
        other.State.Restore(snapshot);
        other.State.Settle();
        Assert.Equal(1, other.Get(new(0, 0), 0));
        Assert.Equal(30, other.Get(new(2, 0), 0));
        table.State.Settle();
        using var a = new StateWriter();
        using var b = new StateWriter();
        table.State.WriteState(a);
        other.State.WriteState(b);
        Assert.Equal(a.Finish(), b.Finish());
    }

    private static AttributeProgram Program(double value)
    {
        var builder = new AttributeProgramBuilder();
        builder.AddSlot(value, true, true);
        return builder.Build().Program!;
    }
}
