namespace NEngine.Kernel.Runtime;

/// <summary>Structurally valid future inputs. Rules decide action eligibility when their handler executes.</summary>
public sealed class AdmittedEventBatch
{
    internal AdmittedEventBatch(AdmittedSimulation definition, long submittedAtUs, EventSeed[] events)
    {
        Definition = definition;
        SubmittedAtUs = submittedAtUs;
        Events = events;
    }

    public long SubmittedAtUs { get; }
    public int Count => Events.Length;
    internal AdmittedSimulation Definition { get; }
    internal EventSeed[] Events { get; }
}
