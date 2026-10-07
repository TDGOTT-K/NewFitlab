using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Kernel.Tests.Runtime;

public sealed class RuntimeTests
{
    private static readonly EntityId Entity = new(0, 0);

    [Fact]
    public void QueueUsesTimePhaseOrderThenSequence()
    {
        var queue = new EventQueue(8);
        queue.Push(Seed(2, 0, 0));
        queue.Push(Seed(1, 1, 0));
        queue.Push(Seed(1, 0, 4));
        queue.Push(Seed(1, 0, 3));
        queue.Push(Seed(1, 0, 3));
        Assert.Equal(new long[] { 3, 4, 2, 1, 0 }, Enumerable.Range(0, 5).Select(_ => queue.Pop().Sequence));
    }

    [Fact]
    public void QueueRestoreKeepsNextSequenceAndCannotAliasSnapshot()
    {
        var queue = new EventQueue(8);
        queue.Push(Seed(2, 0, 0));
        var snapshot = queue.Capture();
        queue.Push(Seed(1, 0, 0));
        queue.Pop();
        queue.Restore(snapshot);
        queue.Push(Seed(2, 0, 0));
        Assert.Equal(0, queue.Pop().Sequence);
        Assert.Equal(1, queue.Pop().Sequence);
        Assert.Single(snapshot.Items);
    }

    [Fact]
    public void EntityReuseInvalidatesOldReferencesAndRestoresAllocationOrder()
    {
        var entities = new EntityRegistry(4, 1);
        var first = entities.Create();
        var snapshot = entities.Capture();
        entities.Destroy(first);
        var reused = entities.Create();
        Assert.Equal(first.Index, reused.Index);
        Assert.Equal(first.Generation + 1, reused.Generation);
        Assert.False(entities.IsAlive(first));
        entities.Restore(snapshot);
        Assert.True(entities.IsAlive(first));
        Assert.Equal(new EntityId(2, 0), entities.Create());
    }

    [Fact]
    public void CapacityFailureIsDeterministic()
    {
        var queue = new EventQueue(1);
        queue.Push(Seed(0, 0, 0));
        Assert.Equal(KernelFault.Capacity,
            Assert.Throws<KernelFaultException>(() => queue.Push(Seed(0, 0, 0))).Fault);
    }

    [Fact]
    public void ReadCapabilityCannotBeCastToWriter()
    {
        var writer = new TableWriter<Row>(1, new Codec(), new EntityRegistry(1, 1));
        writer.Write(Entity, new Row(4));
        Assert.Equal(4, writer.View.Read(Entity).Value);
        Assert.False((object)writer.View is TableWriter<Row>);
    }

    [Fact]
    public void CanonicalHashDistinguishesNegativeZeroAndHasKnownByteOrder()
    {
        using var positive = new StateWriter();
        using var negative = new StateWriter();
        positive.Double(0);
        negative.Double(-0.0);
        Assert.NotEqual(positive.Finish(), negative.Finish());
        using var writer = new StateWriter();
        writer.Int32(0x04030201);
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[] { 1, 2, 3, 4 })),
            writer.Finish());
    }

    [Fact]
    public void SameBoundaryFeedbackStopsAtDeclaredBudget()
    {
        var factory = new Factory((item, context) => context.Schedule(item.Data));
        var simulation = New(factory, [Seed(0, 0, 0)], budget: 8);
        Assert.Equal(KernelFault.BoundaryBudget,
            Assert.Throws<KernelFaultException>(() => simulation.AdvanceTo(1)).Fault);
        Assert.Throws<KernelFaultException>(() => simulation.Capture());
    }

    [Fact]
    public void PastPhaseSchedulingFailsWithoutReordering()
    {
        var simulation = New(new Factory((_, context) => context.Schedule(Seed(1, 0, 0))), [Seed(1, 1, 0)]);
        Assert.Equal(KernelFault.TimeOrder,
            Assert.Throws<KernelFaultException>(() => simulation.AdvanceTo(1)).Fault);
    }

    [Fact]
    public void EarlierOrderKeyCannotBeInsertedAfterDispatch()
    {
        var simulation = New(new Factory((_, context) => context.Schedule(Seed(1, 0, 0))), [Seed(1, 0, 1)]);
        Assert.Equal(KernelFault.TimeOrder,
            Assert.Throws<KernelFaultException>(() => simulation.AdvanceTo(1)).Fault);
    }

    [Fact]
    public void CrossEntityCommandsAreAppliedInSourceOrder()
    {
        var applied = new List<int>();
        var factory = new Factory((item, context) =>
            context.Send(new ModuleId(0), new(new EntityId(item.Data.Code, 0), Entity, EntityId.None, 0, 0, 0)),
            apply: command => applied.Add(command.Data.Source.Index));
        New(factory, [Seed(1, 0, 0) with { Code = 2 }, Seed(1, 0, 1) with { Code = 0 },
            Seed(1, 0, 2) with { Code = 1 }]).AdvanceTo(1);
        Assert.Equal(new[] { 0, 1, 2 }, applied);
    }

    [Fact]
    public void SamePhaseNewEventsAreSettledBeforeLaterPhase()
    {
        var calls = new List<string>();
        var factory = new Factory((item, context) =>
        {
            calls.Add("event:" + item.Data.Code);
            if (item.Data.Code == 0) context.Schedule(Seed(1, 0, 1) with { Code = 1 });
        }, context => calls.Add("settle:" + context.Phase.Value));
        New(factory, [Seed(1, 0, 0), Seed(1, 1, 0) with { Code = 2 }]).AdvanceTo(1);
        Assert.Equal(new[] { "event:0", "event:1", "settle:0", "event:2", "settle:1" }, calls);
    }

    [Fact]
    public void SnapshotCannotBeRestoredIntoDifferentCompiledDefinition()
    {
        var a = New(new Factory((_, _) => { }), []);
        var b = New(new Factory((_, _) => { }), []);
        Assert.Equal(KernelFault.SnapshotMismatch,
            Assert.Throws<KernelFaultException>(() => b.Restore(a.Capture())).Fault);
    }

    [Fact]
    public void PendingEventsParticipateInHash()
    {
        var a = New(new Factory((_, _) => { }), [Seed(1, 0, 0)]);
        var b = New(new Factory((_, _) => { }), [Seed(2, 0, 0)]);
        Assert.NotEqual(a.StateHash(), b.StateHash());
    }

    [Fact]
    public void DestroyedEntityTimersDoNotAffectItsReplacement()
    {
        var called = new List<int>();
        var factory = new Factory((item, context) =>
        {
            called.Add(item.Data.Code);
            if (item.Data.Code != 0) return;
            context.DestroyEntity(Entity);
            var next = context.CreateEntity();
            context.Schedule(Seed(2, 0, 1) with { Entity = next, Code = 2 });
        });
        New(factory, [Seed(1, 0, 0), Seed(2, 0, 0) with { Code = 1 }]).AdvanceTo(2);
        Assert.Equal(new[] { 0, 2 }, called);
    }

    private static EventSeed Seed(long time, int phase, long order) =>
        new(time, new PhaseId(phase), order, new ModuleId(0), 0, Entity, 0, 0);

    private static Simulation New(IModuleFactory factory, EventSeed[] seeds, int budget = 100) =>
        new(new AdmittedSimulation(4, 1, 2, 16, budget, [factory], seeds));

    private readonly record struct Row(double Value);
    private sealed class Codec : IRowCodec<Row>
    {
        public void Write(StateWriter writer, in Row row) => writer.Double(row.Value);
    }

    private sealed class Factory(Action<ScheduledEvent, ModuleContext> handle,
        Action<ModuleContext>? settle = null, Action<DeferredCommand>? apply = null) : IModuleFactory
    {
        public ModuleId Id => new(0);
        public ISimulationModule Create() => new Module(handle, settle, apply);
    }

    private sealed class Module(Action<ScheduledEvent, ModuleContext> handle,
        Action<ModuleContext>? settle, Action<DeferredCommand>? apply) : ISimulationModule
    {
        public void Initialize(ModuleContext context) { }
        public void Bind(ModuleContext context) { }
        public void Handle(in ScheduledEvent item, ModuleContext context) => handle(item, context);
        public void Apply(in DeferredCommand command, ModuleContext context) => apply?.Invoke(command);
        public void Settle(ModuleContext context) => settle?.Invoke(context);
    }
}
