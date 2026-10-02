using NEngine.Kernel.Runtime;

namespace NEngine.Host;

internal enum SessionStepKind : byte { Submit, Advance }
internal sealed record SessionStep(SessionStepKind Kind, long TimeUs, AdmittedEventBatch? Batch);

/// <summary>Internal same-definition transcript; no external schema or cross-version compatibility.</summary>
public sealed class SessionRecording
{
    internal SessionRecording(AdmittedSimulation definition, SessionStep[] steps, int maxSteps, int maxEvents)
    {
        Definition = definition;
        Steps = steps;
        MaxSteps = maxSteps;
        MaxEvents = maxEvents;
    }

    public int StepCount => Steps.Length;
    internal AdmittedSimulation Definition { get; }
    internal SessionStep[] Steps { get; }
    internal int MaxSteps { get; }
    internal int MaxEvents { get; }
}

public sealed class SessionCheckpoint
{
    internal SessionCheckpoint(WorldSnapshot world, SessionRecording recording, DomainEvent[] pendingEvents)
    {
        World = world;
        Recording = recording;
        PendingEvents = pendingEvents;
    }
    public long TimeUs => World.TimeUs;
    public long Revision => Recording.StepCount;
    internal WorldSnapshot World { get; }
    internal SessionRecording Recording { get; }
    internal DomainEvent[] PendingEvents { get; }
}

public enum SessionInputError : byte { None, RevisionConflict, AdmissionRejected, Capacity }
public sealed record SessionInputResult(SessionInputError Error, long Revision, string Location)
{
    public bool Accepted => Error == SessionInputError.None;
}
