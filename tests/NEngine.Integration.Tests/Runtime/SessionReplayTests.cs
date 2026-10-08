using NEngine.Kernel.Admission;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Sample;
using Xunit;

namespace NEngine.Integration.Tests.Runtime;

public sealed class SessionReplayTests
{
    [Fact]
    public void SubmittedInputsCancellationForkAndReplayPreserveStateAndEventSequence()
    {
        var session = Create();
        Assert.True(session.Submit(0, [Input(1, TimelineInput.Arm, 9, 5)]).Accepted);
        session.AdvanceTo(1);
        var first = Assert.Single(session.DrainEvents());
        Assert.Equal(0, first.Sequence);
        var checkpoint = session.Checkpoint();
        Assert.True(session.Submit(session.Revision, [Input(2, TimelineInput.Cancel)]).Accepted);
        session.AdvanceTo(6);
        Assert.Equal(0, Value(session));
        Assert.Equal(TimelineOutput.Cancelled, (TimelineOutput)Assert.Single(session.DrainEvents()).Code);
        var replay = EngineSession.Replay(session.Recording());
        Assert.Equal(session.StateHash(), replay.StateHash());
        Assert.Equal(new long[] { 0, 1 }, replay.DrainEvents().Select(e => e.Sequence));
        var fork = session.Fork(checkpoint);
        fork.AdvanceTo(6);
        Assert.Equal(9, Value(fork));
        var fired = Assert.Single(fork.DrainEvents());
        Assert.Equal(1, fired.Sequence);
        Assert.Equal(0, fired.CauseSequence);
        var forkReplay = EngineSession.Replay(fork.Recording());
        Assert.Equal(fork.StateHash(), forkReplay.StateHash());
        Assert.Equal(9, Value(forkReplay));
    }

    [Fact]
    public void StaleRevisionInvalidTimeAndFullBatchDoNotMutateOrPartiallyAppend()
    {
        var session = Create(maxEvents: 1);
        var initial = session.StateHash();
        Assert.Equal(SessionInputError.RevisionConflict, session.Submit(3, [Input(1, TimelineInput.Add, 2)]).Error);
        Assert.Equal(SessionInputError.AdmissionRejected, session.Submit(0, [Input(0, TimelineInput.Add)]).Error);
        Assert.Equal(initial, session.StateHash());
        Assert.True(session.Submit(0, [Input(1, TimelineInput.Add, 2)]).Accepted);
        var queued = session.StateHash();
        Assert.Equal(SessionInputError.Capacity, session.Submit(1, [Input(2, TimelineInput.Add, 3)]).Error);
        Assert.Equal(queued, session.StateHash());
        Assert.Equal(1, session.Recording().StepCount);
        session.AdvanceTo(2);
        Assert.Equal(2, Value(session));
    }

    [Fact]
    public void InvalidLaterInputRejectsTheEntireBatch()
    {
        var session = Create();
        var hash = session.StateHash();
        var result = session.Submit(0, [Input(1, TimelineInput.Add, 2), Input(2, TimelineInput.Add, double.NaN)]);
        Assert.Equal(SessionInputError.AdmissionRejected, result.Error);
        Assert.Equal("events[1]", result.Location);
        Assert.Equal(0, session.Revision);
        Assert.Equal(hash, session.StateHash());
        session.AdvanceTo(3);
        Assert.Equal(0, Value(session));
        Assert.Empty(session.DrainEvents());
    }

    [Fact]
    public void EventCapacityFailureInvalidatesRunButEarlierCheckpointCanFork()
    {
        var definition = Definition(8) with { MaxBufferedEvents = 1 };
        var session = EngineSession.Create(definition).Session!;
        var checkpoint = session.Checkpoint();
        session.Submit(0, [Input(1, TimelineInput.Add, 1), Input(2, TimelineInput.Add, 1)]);
        Assert.Equal(KernelFault.Capacity, Assert.Throws<KernelFaultException>(() => session.AdvanceTo(2)).Fault);
        Assert.Throws<KernelFaultException>(() => session.Recording());
        Assert.Throws<KernelFaultException>(() => session.DrainEvents());
        var fork = session.Fork(checkpoint);
        Assert.Equal(0, Value(fork));
        Assert.Equal(0, fork.Revision);
    }

    [Fact]
    public void EventReadsDoNotChangeHashRevisionOrRecordedInputs()
    {
        var session = Create();
        var requests = new[] { Input(1, TimelineInput.Add, 2) };
        Assert.True(session.Submit(0, requests).Accepted);
        requests[0] = Input(1, TimelineInput.Add, 999);
        session.AdvanceTo(1);
        var hash = session.StateHash();
        var revision = session.Revision;
        Assert.Equal(2, Assert.Single(session.DrainEvents()).Value);
        Assert.Empty(session.DrainEvents());
        Assert.Equal(hash, session.StateHash());
        Assert.Equal(revision, session.Revision);
        Assert.Equal(hash, EngineSession.Replay(session.Recording()).StateHash());
    }

    [Fact]
    public void ReplayCanDeliverOutputsIncrementallyUnderBoundedRetention()
    {
        var input = Definition(8);
        var session = EngineSession.Create(input, maxRetainedEvents: 1).Session!;
        for (var time = 1; time <= 3; time++)
        {
            Assert.True(session.Submit(session.Revision, [Input(time, TimelineInput.Add, 1)]).Accepted);
            session.AdvanceTo(time);
            Assert.Single(session.DrainEvents());
        }
        var events = new List<DomainEvent>();
        var replay = EngineSession.Replay(session.Recording(), batch => events.AddRange(batch));
        Assert.Equal(new long[] { 0, 1, 2 }, events.Select(e => e.Sequence));
        Assert.Equal(session.StateHash(), replay.StateHash());
    }

    [Fact]
    public void CheckpointRetainsUndeliveredOutputAndRejectsForeignDefinition()
    {
        var session = Create();
        session.Submit(0, [Input(1, TimelineInput.Add, 1)]);
        session.AdvanceTo(1);
        var checkpoint = session.Checkpoint();
        Assert.Equal(session.DrainEvents(), session.Fork(checkpoint).DrainEvents());
        Assert.Throws<ArgumentException>(() => Create().Fork(checkpoint));
    }

    [Fact]
    public void RecordingBudgetIsFiniteAndRejectedInputDoesNotUseIt()
    {
        var session = EngineSession.Create(Definition(8), maxRecordedSteps: 1).Session!;
        Assert.False(session.Submit(0, [Input(0, TimelineInput.Add)]).Accepted);
        Assert.True(session.Submit(0, [Input(1, TimelineInput.Add)]).Accepted);
        Assert.Equal(SessionInputError.Capacity, session.Submit(1, [Input(2, TimelineInput.Add)]).Error);
        Assert.Throws<InvalidOperationException>(() => session.AdvanceTo(1));
    }

    private static EngineSession Create(int maxEvents = 8) => EngineSession.Create(Definition(maxEvents)).Session!;
    private static SimulationInput Definition(int maxEvents) => new(1, 1, 1, maxEvents, 100,
        [new TimelineFactory(new(0), 1)], []);
    private static EventSeed Input(long time, TimelineInput code, double value = 0, long due = 0) =>
        new(time, new(0), 0, new(0), (int)code, new(0, 0), due, value);
    private static double Value(EngineSession session) =>
        session.ReadTable<TimelineRow>(new(0), 0).Read(new(0, 0)).Value;
}
