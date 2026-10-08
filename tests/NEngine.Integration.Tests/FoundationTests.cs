using NEngine.Kernel.Admission;
using NEngine.Host;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Sample;
using Xunit;

namespace NEngine.Integration.Tests;

public sealed class FoundationTests
{
    [Fact]
    public void AdmissionToHostCheckpointForkReproducesState()
    {
        var result = FoundationDemo.Run();
        Assert.True(result.Equal);
        Assert.Equal(5, result.Value);
        Assert.Equal(20, result.TimeUs);
        Assert.Equal(result.Hash, result.RestoredHash);
    }

    [Fact]
    public void MultipleEntityMessagesKeepRowsIndependent()
    {
        var input = Input([
            Seed(0, 2, 1), Seed(1, 0, 1e16), Seed(2, 1, -1e16)
        ]);
        var session = EngineSession.Create(input).Session!;
        session.AdvanceTo(10);
        var values = session.ReadTable<AccumulatorRow>(new ModuleId(0), 0);
        // Sample targets equal sources; each source owns a separate row.
        Assert.Equal(1e16, values.Read(new EntityId(0, 0)).Value);
        Assert.Equal(-1e16, values.Read(new EntityId(1, 0)).Value);
        Assert.Equal(1, values.Read(new EntityId(2, 0)).Value);
    }

    [Fact]
    public void CompiledInputsOwnTheirSeedArray()
    {
        var seeds = new[] { Seed(0, 0, 2) };
        var session = EngineSession.Create(Input(seeds)).Session!;
        seeds[0] = Seed(0, 0, 99);
        session.AdvanceTo(10);
        Assert.Equal(2, session.ReadTable<AccumulatorRow>(new ModuleId(0), 0).Read(new EntityId(0, 0)).Value);
    }

    [Theory]
    [InlineData(-1, 0, AdmissionError.EventTime)]
    [InlineData(0, 3, AdmissionError.EventTarget)]
    public void BadExternalSeedsAreRejectedBeforeRuntime(long time, int entity, AdmissionError expected)
    {
        var input = Input([Seed(0, entity, 1) with { TimeUs = time }]);
        var result = EngineSession.Create(input);
        Assert.Null(result.Session);
        Assert.Equal(expected, result.Admission.Error);
        Assert.Equal("seeds[0]", result.Admission.Location);
    }

    [Fact]
    public void NonFiniteSeedIsRejected()
    {
        var result = SimulationAdmission.Compile(Input([Seed(0, 0, double.NaN)]));
        Assert.Equal(AdmissionError.EventValue, result.Error);
        Assert.Null(result.Value);
    }

    [Fact]
    public void ModuleIdsMustBeUniqueAndDense()
    {
        var input = Input([]) with
        {
            Modules = [new AccumulatorFactory(new ModuleId(0), new ModuleId(0)),
                       new AccumulatorFactory(new ModuleId(0), new ModuleId(0))]
        };
        Assert.Equal(AdmissionError.ModuleIdentity, SimulationAdmission.Compile(input).Error);
    }

    [Fact]
    public void ForkHasIndependentTablesAndQueue()
    {
        var session = EngineSession.Create(Input([Seed(0, 0, 3)])).Session!;
        var fork = session.Fork(session.Checkpoint());
        fork.AdvanceTo(10);
        Assert.Equal(0, session.TimeUs);
        Assert.Equal(0, session.ReadTable<AccumulatorRow>(new ModuleId(0), 0).Read(new EntityId(0, 0)).Value);
        session.AdvanceTo(10);
        Assert.Equal(session.StateHash(), fork.StateHash());
    }

    private static EventSeed Seed(long order, int entity, double value) =>
        new(10, new PhaseId(0), order, new ModuleId(0), 0, new EntityId(entity, 0), 0, value);

    private static SimulationInput Input(IReadOnlyList<EventSeed> seeds) =>
        new(3, 3, 1, 16, 100, [new AccumulatorFactory(new ModuleId(0), new ModuleId(0))], seeds);
}
