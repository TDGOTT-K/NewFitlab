using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Kernel.Tests.Runtime;

public sealed class ScratchRecoveryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Restore_discards_scratch_left_by_event_or_command_failure(bool failInApply)
    {
        var observed = new List<int>();
        var factory = new Factory(failInApply, observed);
        var seed = new EventSeed(1, new(0), 0, new(0), 0, new(0, 0), 0, 0);
        var definition = new AdmittedSimulation(1, 1, 1, 4, 32, [factory], [seed]);
        var simulation = new Simulation(definition);
        var saved = simulation.Capture();
        var hash = simulation.StateHash();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            Assert.Throws<InvalidOperationException>(() => simulation.AdvanceTo(1));
            Assert.Throws<KernelFaultException>(() => simulation.Capture());
            simulation.Restore(saved);
            Assert.Equal(hash, simulation.StateHash());
        }
        Assert.Equal(new[] { 1, 1 }, observed);
    }

    private sealed class Factory(bool failInApply, List<int> observed) : IModuleFactory
    {
        public ModuleId Id => new(0);
        public ISimulationModule Create() => new Module(failInApply, observed);
    }

    private sealed class Module(bool failInApply, List<int> observed) : ISimulationModule
    {
        private BoundaryBuffer<int> scratch = null!;
        public void Initialize(ModuleContext context) => scratch = context.CreateBoundaryBuffer<int>(1);
        public void Bind(ModuleContext context) { }
        public void Settle(ModuleContext context) { }

        public void Handle(in ScheduledEvent item, ModuleContext context)
        {
            scratch.Add(1);
            if (failInApply) context.Send(context.Id, new(new(0, 0), new(0, 0), EntityId.None, 0, 0, 0));
            else Fail();
        }

        public void Apply(in DeferredCommand command, ModuleContext context) => Fail();

        private void Fail()
        {
            observed.Add(scratch.Count);
            throw new InvalidOperationException("Injected boundary failure");
        }
    }
}
