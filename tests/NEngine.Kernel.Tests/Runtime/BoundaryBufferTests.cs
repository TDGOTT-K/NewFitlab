using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Kernel.Tests.Runtime;

public sealed class BoundaryBufferTests
{
    [Fact]
    public void Repeated_full_and_slice_sorts_with_different_comparers_allocate_nothing()
    {
        var buffer = new BoundaryBuffer<int>(128);
        for (var i = 0; i < 128; i++) buffer.Add(127 - i);
        var ascending = Comparer<int>.Create((a, b) => a.CompareTo(b));
        var descending = Comparer<int>.Create((a, b) => b.CompareTo(a));
        buffer.Sort(ascending);
        buffer.Sort(16, 96, descending);
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var repeat = 0; repeat < 100; repeat++)
        {
            buffer.Sort(ascending);
            buffer.Sort(16, 96, descending);
        }
        Assert.Equal(allocated, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(0, buffer[0]);
        Assert.Equal(15, buffer[15]);
        Assert.Equal(111, buffer[16]);
        Assert.Equal(16, buffer[111]);
        Assert.Equal(112, buffer[112]);
        Assert.Equal(127, buffer[127]);
    }

    [Fact]
    public void Buffer_capacity_and_active_prefix_are_explicit()
    {
        var buffer = new BoundaryBuffer<int>(3);
        buffer.Add(3);
        buffer.Add(1);
        buffer.Add(2);
        buffer.Sort(Comparer<int>.Default);
        Assert.Equal(new[] { 1, 2, 3 }, buffer.Items.ToArray());
        Assert.Equal(KernelFault.Capacity, Assert.Throws<KernelFaultException>(() => buffer.Add(4)).Fault);
        Assert.Equal(3, buffer.Count);
        buffer.Clear();
        buffer.Add(7);
        Assert.Equal(new[] { 7 }, buffer.Items.ToArray());
        Assert.Equal(3, buffer.Capacity);
        Assert.Throws<IndexOutOfRangeException>(() => _ = buffer[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Sort(0, 2, Comparer<int>.Default));
    }

    [Fact]
    public void Unconsumed_scratch_cannot_be_returned_as_a_completed_boundary()
    {
        var definition = Definition(new Factory((_, b) => b.Add(42)));
        var simulation = new Simulation(definition);
        var saved = simulation.Capture();
        var hash = simulation.StateHash();
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(KernelFault.UnsettledScratch,
                Assert.Throws<KernelFaultException>(() => simulation.AdvanceTo(1)).Fault);
            Assert.Throws<KernelFaultException>(() => simulation.Capture());
            simulation.Restore(saved);
            Assert.Equal(hash, simulation.StateHash());
        }
    }

    [Fact]
    public void Late_registration_is_rejected_and_normal_consumption_is_replayable()
    {
        var visits = new List<int>();
        var simulation = new Simulation(Definition(new Factory((context, buffer) =>
        {
            Assert.Equal(KernelFault.Registration,
                Assert.Throws<KernelFaultException>(() => context.CreateBoundaryBuffer<int>(1)).Fault);
            buffer.Add(4);
            visits.Add(buffer[0]);
            buffer.Clear();
        })));
        var saved = simulation.Capture();
        simulation.AdvanceTo(1);
        var hash = simulation.StateHash();
        simulation.Restore(saved);
        simulation.AdvanceTo(1);
        Assert.Equal(hash, simulation.StateHash());
        Assert.Equal(new[] { 4, 4 }, visits);
    }

    private static AdmittedSimulation Definition(IModuleFactory factory) =>
        new(1, 1, 1, 4, 32, [factory], [new(1, new(0), 0, new(0), 0, EntityId.None, 0, 0)]);

    private sealed class Factory(Action<ModuleContext, BoundaryBuffer<int>> action) : IModuleFactory
    {
        public ModuleId Id => new(0);
        public ISimulationModule Create() => new Module(action);
    }

    private sealed class Module(Action<ModuleContext, BoundaryBuffer<int>> action) : ISimulationModule
    {
        private BoundaryBuffer<int> buffer = null!;
        public void Initialize(ModuleContext context) => buffer = context.CreateBoundaryBuffer<int>(1);
        public void Bind(ModuleContext context) { }
        public void Settle(ModuleContext context) { }
        public void Apply(in DeferredCommand command, ModuleContext context) { }
        public void Handle(in ScheduledEvent item, ModuleContext context) => action(context, buffer);
    }
}
