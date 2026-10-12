using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.CombatReplay;

internal static class ScenarioBaseline
{
    internal static IReadOnlyDictionary<int, double> Evaluate(StaticData data, FitInput admitted)
    {
        // Keep admitted equipment and offline decisions, including unsupported-effect downgrades.
        // Activation, overload and drone deployment belong to current state, never manifest base.
        var equipped = admitted with
        {
            Modules = admitted.Modules.Select(m => m with
            {
                State = m.State == ModuleState.Offline ? ModuleState.Offline : ModuleState.Online,
            }).ToArray(),
            Drones = admitted.Drones.Select(d => d with { Active = 0 }).ToArray(),
        };
        return FitCompiler.Compile(data, equipped, ScenarioAdmission.HullRoots).Evaluate().Items["ship"];
    }
}
