using System.Reflection;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class ModuleProjectionCountTests
{
    [Theory, InlineData(false, 2, 1), InlineData(true, 1800, 700)]
    public async Task Passive_slots_are_distinct_from_admitted_runtime_modules(bool fleetFit, int slots, int runtime)
    {
        var eft = fleetFit ? CombatBenchmarkScenario.Eft.Replace("Magnetic Field Stabilizer II",
            "Capacitor Power Relay II", StringComparison.Ordinal)
            : "[Rifter, mixed]\nDamage Control II\n\nStasis Webifier II\n";
        var fit = CombatReplaySessionTests.Fit(eft);
        var input = CombatReplaySessionTests.Webs() with { Setup = null,
            Ships = Enumerable.Range(0, fleetFit ? 100 : 1)
                .Select(i => new ScenarioShip("ship-" + i, "red", "Ship " + i, fit)).ToArray() };
        var session = CombatReplaySession.Open(Shared.Data, input);
        var counts = typeof(CombatReplaySession).GetProperty("ModuleProjectionCounts",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session);
        Assert.Equal((slots, runtime, runtime, 0), counts);
        await session.CloseAsync();
    }
}
