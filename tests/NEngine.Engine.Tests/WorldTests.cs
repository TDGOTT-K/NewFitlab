using NEngine.Kernel.Runtime;
using NEngine.World;
using Xunit;
using WorldModel = NEngine.World.World;

namespace NEngine.Engine.Tests;

/// <summary>World skeleton rules: control, ordering, jobs, mail, snapshots. Uses a stand-in kernel.</summary>
public sealed class WorldTests
{
    private static readonly PartyId Alice = new(1), Bob = new(2), Referee = new(9);
    private const int Move = 1, Restock = 7, Jump = 9;

    [Fact]
    public void ControlAndInventoryWithIdenticalRowBytesHaveDifferentHashes()
    {
        var (controlled, controlPartition, ship) = OneShip();
        var (stocked, inventoryPartition, sameShip) = OneShip();
        Assert.Equal(ship, sameShip);
        controlPartition.SetControl(ship, new(new(7), Alice, ControlSource.Manual));
        inventoryPartition.Unmap(sameShip);
        inventoryPartition.Map(sameShip, new(0, 0));
        inventoryPartition.Inventory.Add(sameShip, 7, 4_294_967_297);
        Assert.NotEqual(controlled.StateHash(), stocked.StateHash());
    }

    [Fact]
    public void HashesIgnoreSetupOrderButPreserveQueuedOrderAndRestore()
    {
        var (first, a, ship) = OneShip();
        var (second, b, _) = OneShip();
        foreach (var id in new[] { 2, 3 })
        {
            a.Map(new(id), new(id, 0));
            a.SetControl(new(id), new(Alice, Bob, ControlSource.Ai));
            a.Inventory.Add(ship, id, id);
            first.Affiliation.Set(Alice, new(id), Stance.Hostile);
        }
        foreach (var id in new[] { 3, 2 })
        {
            b.Map(new(id), new(id, 0));
            b.SetControl(new(id), new(Alice, Bob, ControlSource.Ai));
            b.Inventory.Add(ship, id, id);
            second.Affiliation.Set(new(id), Alice, Stance.Hostile);
        }
        var beforeCommands = second.Capture();
        a.Submit(new(Alice, ship, Move, Value: 1));
        a.Submit(new(Alice, ship, Move, Value: 2));
        b.Submit(new(Alice, ship, Move, Value: 2));
        b.Submit(new(Alice, ship, Move, Value: 1));
        Assert.NotEqual(first.StateHash(), second.StateHash());
        second.Restore(beforeCommands);
        b.Submit(new(Alice, ship, Move, Value: 1));
        b.Submit(new(Alice, ship, Move, Value: 2));
        Assert.Equal(first.StateHash(), second.StateHash());
        var queuedHash = first.StateHash();
        var queued = first.Capture();
        first.AdvanceTo(1_000_000);
        var after = first.StateHash();
        first.Restore(queued);
        Assert.Equal(queuedHash, first.StateHash());
        first.AdvanceTo(1_000_000);
        second.AdvanceTo(1_000_000);
        Assert.Equal(after, first.StateHash());
        Assert.Equal(after, second.StateHash());
    }

    [Fact]
    public void TakeoverChangesControllerAndDropsTheOldControllersQueuedCommand()
    {
        var (world, p, ship) = OneShip();
        Assert.Equal(CommandResult.NotController, p.Submit(new(Bob, ship, Move, Value: 5)));
        Assert.Equal(CommandResult.Queued, p.Submit(new(Alice, ship, Move, Value: 1)));
        p.SetControl(ship, p.ControlOf(ship) with { Controller = Bob, Source = ControlSource.Manual });
        Assert.Equal(CommandResult.Queued, p.Submit(new(Bob, ship, Move, Value: 10)));
        world.AdvanceTo(1_000_000);
        Assert.Equal(10, ((FakeSimulation)p.Simulation).Total); // Alice's command lost control before it applied
        Assert.Equal(Alice, p.ControlOf(ship).Owner);
    }

    [Fact]
    public void ServiceJobsCompleteAtTheirEndTime()
    {
        var (world, p, ship) = OneShip();
        p.Schedule(Restock, Alice, ship, 60_000_000, a: 34, b: 1000);
        world.AdvanceTo(30_000_000);
        Assert.Equal(0, p.Inventory.Quantity(ship, 34));
        world.AdvanceTo(61_000_000);
        Assert.Equal(1000, p.Inventory.Quantity(ship, 34));
    }

    [Fact]
    public void PendingMailSnapshotsPreserveBoundaryDeliveryAndReplayOrder()
    {
        var world = new WorldModel();
        var a = world.Add(new(1), new FakeSimulation(), new FakeRules());
        var b = world.Add(new(2), new FakeSimulation(), new FakeRules());
        var first = world.NewGlobalId();
        var second = world.NewGlobalId();
        var third = world.NewGlobalId();
        var empty = world.Capture();
        var emptyHash = world.StateHash();
        b.Send(new(1), second, 5_000_000, Jump, a: Bob.Value); // sent "first" by the later partition
        a.Send(new(1), first, 5_000_000, Jump, a: Alice.Value);
        a.Send(new(1), third, 5_000_000, Jump, a: Alice.Value);
        var queued = world.Capture();
        var queuedHash = world.StateHash();
        Assert.NotEqual(emptyHash, queuedHash);
        world.AdvanceTo(1_000_000);
        Assert.False(a.TryLocal(first, out _));
        world.AdvanceTo(6_000_000);
        Assert.True(a.TryLocal(first, out var l1));
        Assert.True(a.TryLocal(second, out var l2));
        Assert.True(a.TryLocal(third, out var l3));
        Assert.True(l1.Index < l3.Index && l3.Index < l2.Index); // retain send order within each partition
        Assert.Equal(Bob, a.ControlOf(second).Controller);
        var deliveredHash = world.StateHash();
        for (var replay = 0; replay < 2; replay++)
        {
            a.Send(new(2), new(99), 6_000_000, Jump);
            world.Restore(queued);
            Assert.Equal(queuedHash, world.StateHash());
            a.Send(new(2), new(99), 5_000_000, Jump);
            Assert.NotEqual(queuedHash, world.StateHash());
            world.Restore(queued);
            world.AdvanceTo(1_000_000);
            world.AdvanceTo(6_000_000);
            Assert.Equal(deliveredHash, world.StateHash());
        }
        a.Send(new(2), new(99), 6_000_000, Jump);
        world.Restore(empty);
        Assert.Equal(emptyHash, world.StateHash());
    }

    [Fact]
    public void RestoringASnapshotReproducesTheSameFuture()
    {
        var (world, p, ship) = OneShip();
        var before = world.StateHash();
        var snapshot = world.Capture();
        world.AddDirector(Bob);
        var authorized = world.StateHash();
        var granted = world.Capture();
        void Play()
        {
            Assert.Equal(CommandResult.Queued, p.Submit(new(Bob, ship, Move, Value: 3)));
            p.Schedule(Restock, Alice, ship, 2_000_000, a: 1, b: 5);
            world.AdvanceTo(world.TimeUs + 3_000_000);
        }
        Play();
        var after = world.StateHash();
        Assert.NotEqual(before, after);
        world.Restore(snapshot);
        Assert.Equal(before, world.StateHash());
        Assert.Equal(CommandResult.NotController, p.Submit(new(Bob, ship, Move, Value: 3)));
        for (var replay = 0; replay < 2; replay++)
        {
            world.AddDirector(new(10));
            world.Restore(granted);
            Assert.Equal(authorized, world.StateHash());
            Assert.Equal(CommandResult.NotController, p.Submit(new(new(10), ship, Move)));
            Play();
            Assert.Equal(after, world.StateHash());
        }
    }

    [Fact]
    public void DirectorHashesDependOnPermissionsRatherThanGrantOrder()
    {
        var (first, _, _) = OneShip();
        var (second, _, _) = OneShip();
        first.AddDirector(Bob);
        Assert.NotEqual(first.StateHash(), second.StateHash());
        first.AddDirector(Alice);
        second.AddDirector(Alice);
        second.AddDirector(Bob);
        second.AddDirector(Bob);
        Assert.Equal(first.StateHash(), second.StateHash());
    }

    [Fact]
    public void ObserversAlwaysSeeWhatTheyControl()
    {
        var world = new WorldModel();
        var p = world.Add(new(1), new FakeSimulation(), new FakeRules(), new SeeNothing());
        var ship = world.NewGlobalId();
        p.Map(ship, new(0, 0));
        p.SetControl(ship, new(Alice, Alice, ControlSource.Script));
        Assert.Equal([ship], (IReadOnlyList<GlobalId>)p.Observe(Alice));
        Assert.Empty((IReadOnlyList<GlobalId>)p.Observe(Bob));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FactionObservationsUseCurrentOwnersAndKeepMappedIdentitiesOrdered(bool omniscient)
    {
        var world = new WorldModel();
        var p = world.Add(new(1), new FakeSimulation(), new FakeRules(),
            omniscient ? AllVisible.Instance : FactionVisible.Instance);
        PartyId hostile = new(3), neutral = new(4);
        world.Affiliation.Set(Bob, Alice, Stance.Friendly);
        world.Affiliation.Set(Alice, hostile, Stance.Hostile);
        Control[] controls = [new(Alice, hostile, ControlSource.Manual), new(Bob, hostile, ControlSource.Ai),
            new(hostile, Bob, ControlSource.Script), new(neutral, Bob, ControlSource.Script),
            new(hostile, Alice, ControlSource.Manual), new(hostile, hostile, ControlSource.Ai)];
        for (var i = controls.Length - 1; i >= 0; i--)
        {
            p.Map(new(i + 1), new(i, 0));
            p.SetControl(new(i + 1), controls[i]);
        }
        p.Map(new(7), new(6, 0)); // no control: neutral default owner
        p.SetControl(new(8), new(Bob, Alice, ControlSource.Manual)); // unmapped friendly owner + own control
        IReadOnlyList<GlobalId> Read() => (IReadOnlyList<GlobalId>)p.Observe(Alice);
        GlobalId[] all = [new(1), new(2), new(3), new(4), new(5), new(6), new(7)];
        Assert.Equal(omniscient ? all : [new(1), new(2), new(5)], Read());
        world.Affiliation.Set(Alice, Bob, Stance.Hostile);
        Assert.Equal(omniscient ? all : [new(1), new(5)], Read());
        world.Affiliation.Set(neutral, Alice, Stance.Friendly);
        Assert.Equal(omniscient ? all : [new(1), new(4), new(5)], Read());
        p.Unmap(new(1));
        Assert.Equal(omniscient ? all[1..] : [new(4), new(5)], Read());
    }

    private static (WorldModel, Partition, GlobalId) OneShip()
    {
        var world = new WorldModel();
        world.AddDirector(Referee);
        var p = world.Add(new(1), new FakeSimulation(), new FakeRules());
        var ship = world.NewGlobalId();
        p.Map(ship, new(0, 0));
        p.SetControl(ship, new(Alice, Alice, ControlSource.Script));
        return (world, p, ship);
    }

    private sealed class SeeNothing : IVisibility
    {
        public IEnumerable<GlobalId> Visible(IPartitionContext context, PartyId observer) => [];
    }

    private sealed class FakeRules : IPartitionRules
    {
        public IReadOnlyList<EventSeed>? Translate(IPartitionContext context, Command command)
        {
            context.TryLocal(command.Subject, out var local);
            return [new(context.TimeUs + 1, new PhaseId(0), 0, new ModuleId(0), command.Code, local, 0, command.Value)];
        }

        public object Observe(IPartitionContext context, PartyId observer, IReadOnlyList<GlobalId> visible) => visible;

        public void Complete(IPartitionContext context, ServiceJob job) =>
            context.Inventory.Add(job.Subject, (int)job.A, job.B);

        public void Receive(IPartitionContext context, Mail mail)
        {
            var sim = (FakeSimulation)context.Simulation;
            context.Map(mail.Subject, new(sim.NextEntity++, 0));
            context.SetControl(mail.Subject, new(new((int)mail.A), new((int)mail.A), ControlSource.Script));
        }
    }

    /// <summary>Applies each event by adding its value to a total at the event's time.</summary>
    private sealed class FakeSimulation : IPartitionSimulation
    {
        private List<EventSeed> queue = [];
        public long TimeUs { get; private set; }
        public double Total { get; private set; }
        public int NextEntity { get; set; } = 1;

        public void AdvanceTo(long timeUs)
        {
            foreach (var e in queue.Where(e => e.TimeUs <= timeUs).OrderBy(e => e.TimeUs)) Total += e.Value;
            queue.RemoveAll(e => e.TimeUs <= timeUs);
            TimeUs = timeUs;
        }

        public bool Enqueue(IReadOnlyList<EventSeed> seeds)
        {
            Assert.All(seeds, s => Assert.True(s.TimeUs > TimeUs));
            queue.AddRange(seeds);
            return true;
        }

        public object Capture() => (TimeUs, Total, NextEntity, queue.ToList());

        public void Restore(object snapshot)
        {
            (TimeUs, Total, NextEntity, var q) = ((long, double, int, List<EventSeed>))snapshot;
            queue = [.. q];
        }

        public string StateHash() => $"{TimeUs}|{Total}|{NextEntity}|{string.Join(",", queue)}";
    }
}
