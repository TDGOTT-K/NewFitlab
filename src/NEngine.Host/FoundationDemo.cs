using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Sample;

namespace NEngine.Host;

public sealed record FoundationDemoResult(string Hash, string RestoredHash, long TimeUs, double Value, bool Equal);

public static class FoundationDemo
{
    public static FoundationDemoResult Run()
    {
        var input = new SimulationInput(2, 2, 2, 16, 100,
            [new AccumulatorFactory(new ModuleId(0), new ModuleId(1)),
             new AccumulatorFactory(new ModuleId(1), new ModuleId(1))],
            [new EventSeed(10, new PhaseId(0), 0, new ModuleId(0), 0, new EntityId(0, 0), 0, 2),
             new EventSeed(20, new PhaseId(1), 0, new ModuleId(0), 0, new EntityId(0, 0), 0, 3)]);
        var session = EngineSession.Create(input).Session!;
        session.AdvanceTo(10);
        var checkpoint = session.Checkpoint();
        session.AdvanceTo(20);
        var fork = session.Fork(checkpoint);
        fork.AdvanceTo(20);
        var hash = session.StateHash();
        var restored = fork.StateHash();
        return new(hash, restored, session.TimeUs,
            session.ReadTable<AccumulatorRow>(new ModuleId(1), 0).Read(new EntityId(0, 0)).Value, hash == restored);
    }
}
