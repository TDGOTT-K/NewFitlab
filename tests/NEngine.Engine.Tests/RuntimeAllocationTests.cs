using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class RuntimeAllocationTests
{
    [Fact]
    public void Large_work_budget_does_not_require_large_construction_allocations()
    {
        var admitted = SimulationAdmission.Compile(new(1, 1, 1, 1, 6_400_000, [], [], MaxBufferedEvents: 1));
        Assert.True(admitted.Accepted);
        _ = new Simulation(admitted.Value!);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var simulation = new Simulation(admitted.Value!);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < 65_536, $"Empty simulation construction allocated {allocated} bytes.");
        simulation.AdvanceTo(20_000_000);
        Assert.Equal(0, simulation.ProcessedEvents);
    }
}
