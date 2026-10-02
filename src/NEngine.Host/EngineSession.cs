using NEngine.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Kernel.Attributes;

namespace NEngine.Host;

/// <summary>The single orchestration owner. External checkpoint import and product command policy are separate
/// tasks.</summary>
public sealed class EngineSession
{
    private readonly Simulation simulation;
    private EngineSession(Simulation simulation) => this.simulation = simulation;

    public static (EngineSession? Session, AdmissionResult Admission) Create(SimulationInput input)
    {
        var result = SimulationAdmission.Compile(input);
        return (result.Accepted ? new EngineSession(new Simulation(result.Value!)) : null, result);
    }

    public long TimeUs => simulation.TimeUs;
    public void AdvanceTo(long timeUs)
    {
        if (timeUs < TimeUs) throw new ArgumentOutOfRangeException(nameof(timeUs));
        simulation.AdvanceTo(timeUs);
    }

    public WorldSnapshot Checkpoint() => simulation.Capture();
    public string StateHash() => simulation.StateHash();
    public ITableView<T> ReadTable<T>(ModuleId module, int table) where T : unmanaged =>
        simulation.ReadTable<T>(module, table);
    public IAttributeView ReadAttributes(ModuleId module, int table) => simulation.ReadAttributes(module, table);

    public EngineSession Fork(WorldSnapshot snapshot)
    {
        var fork = new Simulation(simulation.Definition);
        fork.Restore(snapshot);
        return new EngineSession(fork);
    }
}
