namespace NEngine.Kernel.Runtime;

/// <summary>Opaque internal checkpoint. Copies mutable tables; immutable admitted definition is shared.</summary>
public sealed class WorldSnapshot
{
    internal WorldSnapshot(AdmittedSimulation definition, long timeUs, bool started, long nextCommand,
        QueueSnapshot queue, EntitySnapshot entities, object[][] tables, JournalSnapshot journal)
    {
        Definition = definition;
        TimeUs = timeUs;
        Started = started;
        NextCommand = nextCommand;
        Queue = queue;
        Entities = entities;
        Tables = tables;
        Journal = journal;
    }

    public long TimeUs { get; }
    internal AdmittedSimulation Definition { get; }
    internal bool Started { get; }
    internal long NextCommand { get; }
    internal QueueSnapshot Queue { get; }
    internal EntitySnapshot Entities { get; }
    internal object[][] Tables { get; }
    internal JournalSnapshot Journal { get; }
}
