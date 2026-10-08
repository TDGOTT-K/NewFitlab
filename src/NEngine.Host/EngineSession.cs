using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Kernel.Attributes;

namespace NEngine.Host;

/// <summary>Single-writer orchestration and bounded recording. Products bind policies above this.</summary>
public sealed class EngineSession
{
    private readonly Simulation simulation;
    private readonly List<SessionStep> steps = [];
    private readonly List<DomainEvent> outbox = [];
    private readonly int maxSteps;
    private readonly int maxEvents;
    private bool failed;

    private EngineSession(Simulation simulation, int maxSteps, int maxEvents)
    {
        this.simulation = simulation;
        this.maxSteps = maxSteps;
        this.maxEvents = maxEvents;
        CollectEvents();
    }

    public static (EngineSession? Session, AdmissionResult Admission) Create(SimulationInput input,
        int maxRecordedSteps = 10000, int maxRetainedEvents = 100000)
    {
        if (maxRecordedSteps <= 0) throw new ArgumentOutOfRangeException(nameof(maxRecordedSteps));
        if (maxRetainedEvents <= 0) throw new ArgumentOutOfRangeException(nameof(maxRetainedEvents));
        var result = SimulationAdmission.Compile(input);
        return (result.Accepted ? new EngineSession(new Simulation(result.Value!), maxRecordedSteps, maxRetainedEvents)
            : null, result);
    }

    public long TimeUs => simulation.TimeUs;
    public long Revision => steps.Count;

    public SessionInputResult Submit(long expectedRevision, IReadOnlyList<EventSeed> inputs)
    {
        RequireHealthy();
        if (expectedRevision != Revision) return new(SessionInputError.RevisionConflict, Revision, "revision");
        if (steps.Count == maxSteps) return new(SessionInputError.Capacity, Revision, "recording");
        var admitted = FutureInputAdmission.Compile(simulation.Definition, TimeUs, inputs);
        if (admitted.Value is null) return new(SessionInputError.AdmissionRejected, Revision, admitted.Location);
        if (!simulation.Enqueue(admitted.Value)) return new(SessionInputError.Capacity, Revision, "eventQueue");
        steps.Add(new(SessionStepKind.Submit, TimeUs, admitted.Value));
        return new(SessionInputError.None, Revision, "");
    }

    public void AdvanceTo(long timeUs)
    {
        RequireHealthy();
        if (timeUs < TimeUs) throw new ArgumentOutOfRangeException(nameof(timeUs));
        if (steps.Count == maxSteps) throw new InvalidOperationException("Session recording budget exhausted.");
        // Keep a failed run unusable if any internal fault propagates; never swallow or turn it into a game result.
        failed = true;
        simulation.AdvanceTo(timeUs);
        CollectEvents();
        steps.Add(new(SessionStepKind.Advance, timeUs, null));
        failed = false;
    }

    public SessionRecording Recording()
    {
        RequireHealthy();
        return new(simulation.Definition, steps.ToArray(), maxSteps, maxEvents);
    }

    public SessionCheckpoint Checkpoint()
    {
        RequireHealthy();
        return new(simulation.Capture(), Recording(), outbox.ToArray());
    }

    public string StateHash() { RequireHealthy(); return simulation.StateHash(); }
    public ITableView<T> ReadTable<T>(ModuleId module, int table) where T : unmanaged
    {
        RequireHealthy();
        return simulation.ReadTable<T>(module, table);
    }
    public IAttributeView ReadAttributes(ModuleId module, int table)
    {
        RequireHealthy();
        return simulation.ReadAttributes(module, table);
    }

    public IReadOnlyList<DomainEvent> DrainEvents()
    {
        RequireHealthy();
        var result = Array.AsReadOnly(outbox.ToArray());
        outbox.Clear();
        return result;
    }

    public EngineSession Fork(SessionCheckpoint checkpoint)
    {
        if (!ReferenceEquals(checkpoint.Recording.Definition, simulation.Definition))
            throw new ArgumentException("Checkpoint belongs to a different compiled simulation.");
        var fork = new Simulation(simulation.Definition);
        fork.Restore(checkpoint.World);
        var result = new EngineSession(fork, checkpoint.Recording.MaxSteps, checkpoint.Recording.MaxEvents);
        result.steps.AddRange(checkpoint.Recording.Steps);
        result.outbox.AddRange(checkpoint.PendingEvents);
        return result;
    }

    public static EngineSession Replay(SessionRecording recording,
        Action<IReadOnlyList<DomainEvent>>? onEvents = null)
    {
        var result = new EngineSession(new Simulation(recording.Definition), recording.MaxSteps, recording.MaxEvents);
        if (onEvents is not null) onEvents(result.DrainEvents());
        foreach (var step in recording.Steps)
        {
            if (step.Kind == SessionStepKind.Advance) result.AdvanceTo(step.TimeUs);
            else
            {
                if (!result.simulation.Enqueue(step.Batch!))
                    throw new InvalidOperationException("Replay queue mismatch.");
                result.steps.Add(step);
            }
            if (onEvents is not null) onEvents(result.DrainEvents());
        }
        return result;
    }

    private void CollectEvents()
    {
        var events = simulation.DrainEvents();
        if (events.Length > maxEvents - outbox.Count)
            throw new InvalidOperationException("Session event delivery budget exhausted.");
        outbox.AddRange(events);
    }

    private void RequireHealthy()
    {
        if (failed) throw new KernelFaultException(KernelFault.TimeOrder);
    }
}
