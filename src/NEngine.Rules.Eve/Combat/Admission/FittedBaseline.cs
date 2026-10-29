using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

internal static class FittedBaseline
{
    internal static IReadOnlyDictionary<int, double> Evaluate(StaticData data, FitInput admitted)
    {
        // Equipment/offline decisions remain; activation, overload and deployment belong to current state.
        var modules = new FitModule[admitted.Modules.Count];
        for (var i = 0; i < modules.Length; i++)
        {
            var module = admitted.Modules[i];
            modules[i] = module with
                { State = module.State == ModuleState.Offline ? ModuleState.Offline : ModuleState.Online };
        }
        var drones = new FitDrone[admitted.Drones.Count];
        for (var i = 0; i < drones.Length; i++) drones[i] = admitted.Drones[i] with { Active = 0 };
        return FitCompiler.Compile(data, admitted with { Modules = modules, Drones = drones },
            CombatAdmission.ReplayHullRoots).Evaluate().Items["ship"];
    }
}
