using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Kernel.Tests.Runtime;

public sealed class TableViewTests
{
    [Fact]
    public void Published_view_keeps_exact_table_identity_across_registration_restore_and_fork()
    {
        var definition = new AdmittedSimulation(1, 1, 1, 4, 32, [new Factory()],
            [new(1, new(0), 0, new(0), 0, new(0, 0), 0, 0)]);
        var simulation = new Simulation(definition);
        var api = simulation.Api<Pair>(new(0));
        var saved = simulation.Capture();
        Assert.False((object)api.Value is TableWriter<Row>);
        Assert.Equal(2, api.Value.Read(new(0, 0)).Value);
        Assert.Equal(1, api.Other.Read(new(0, 0)).Value);
        simulation.AdvanceTo(1);
        Assert.Equal(3, api.Value.Read(new(0, 0)).Value);
        Assert.Equal(1, api.Other.Read(new(0, 0)).Value);
        simulation.Restore(saved);
        Assert.Same(api, simulation.Api<Pair>(new(0)));
        Assert.Equal(2, api.Value.Read(new(0, 0)).Value);
        var fork = new Simulation(definition);
        fork.Restore(saved);
        Assert.NotSame(api.Value, fork.Api<Pair>(new(0)).Value);
        fork.AdvanceTo(1);
        Assert.Equal(2, api.Value.Read(new(0, 0)).Value);
        Assert.Equal(3, fork.Api<Pair>(new(0)).Value.Read(new(0, 0)).Value);
    }

    private readonly record struct Row(int Value);
    private sealed record Pair(ITableView<Row> Value, ITableView<Row> Other);
    private sealed class Codec : IRowCodec<Row>
    {
        public void Write(StateWriter writer, in Row row) => writer.Int32(row.Value);
    }

    private sealed class Factory : IModuleFactory
    {
        public ModuleId Id => new(0);
        public ISimulationModule Create() => new Module();
    }

    private sealed class Module : ISimulationModule
    {
        private TableWriter<Row> rows = null!;
        public void Initialize(ModuleContext context)
        {
            var other = context.CreateTable(new Codec());
            rows = context.CreateTable(new Codec());
            other.Write(new(0, 0), new(1));
            rows.Write(new(0, 0), new(2));
            context.Publish(new Pair(rows.View, other.View));
        }
        public void Bind(ModuleContext context) { }
        public void Apply(in DeferredCommand command, ModuleContext context) { }
        public void Settle(ModuleContext context) { }
        public void Handle(in ScheduledEvent item, ModuleContext context) => rows.Write(new(0, 0), new(3));
    }
}
