using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Commands(CombatScenario input, ShipDefinition[] ships,
        Dictionary<string, int> shipIndex, List<FittedModule> modules, out EventSeed[] seeds)
    {
        seeds = [];
        if (input.ReloadCommands is not null)
            return ReloadCommands(input.ReloadCommands, ships, shipIndex, modules, out seeds);
        // Fitted disruption stopAtUs is one explicit DeactivateAbility intent, admitted as an input seed.
        for (var m = 0; m < modules.Count; m++)
            if (modules[m].Kind is ModuleKind.TrackingDisruption or ModuleKind.WarpDisruption
                or ModuleKind.StasisWeb or ModuleKind.TargetPainter
                && modules[m].StopAtUs is { } stop)
            {
                seeds = [new(stop, EvePhases.Id(EvePhase.PreDecisionReload), long.MaxValue,
                    EveModules.Id(modules[m].Kind == ModuleKind.TargetPainter ? EveModule.Painter
                        : modules[m].Kind == ModuleKind.StasisWeb ? EveModule.Web
                        : modules[m].Kind == ModuleKind.WarpDisruption ? EveModule.Warp : EveModule.Disruption),
                    3, new(ships.Length + m, 0), 0, 0)];
                return CombatAdmissionError.None;
            }
        if (input.Commands is null) return CombatAdmissionError.None;
        // This bounded lifecycle accepts stationary hulls and the captured conventional turret pipeline only.
        var runtimeDrones = input.DroneCommands is not null;
        if (input.Commands.Count > 128 || ships.Length != 3)
            return CombatAdmissionError.Capacity;
        foreach (var ship in input.Ships)
            if (ship.Motion is not null || !runtimeDrones && (ship.Drone is not null || ship.DroneFit is not null))
                return CombatAdmissionError.UnsupportedMotion;
        for (var i = 0; i < modules.Count; i++)
        {
            var module = modules[i];
            if (module.Drone >= 0) continue; // DroneOrders binds its own member-specific streams.
            if (module.Kind != ModuleKind.Turret || module.AutomaticReload)
                return CombatAdmissionError.Value;
            var samples = new Kernel.Determinism.CompiledSampleKey[ships.Length];
            for (var target = 0; target < ships.Length; target++)
                samples[target] = SampleKeyCompiler.Compile([
                    new("domain", Text: TurretSampleDomain), new("seed", Unsigned: input.Seed),
                    new("source", Text: ships[module.Ship].Id), new("ability", Text: module.Id),
                    new("target", Text: ships[target].Id),
                ], "ordinal");
            modules[i] = module with { TargetSamples = samples };
        }
        seeds = new EventSeed[input.Commands.Count];
        for (var i = 0; i < seeds.Length; i++)
        {
            var command = input.Commands[i];
            if (command.TimeUs < 0 || command.TimeUs > 3600_000_000L || command.TimeUs % 1_000_000 != 0
                || (i > 0 && command.TimeUs < input.Commands[i - 1].TimeUs)
                || !shipIndex.TryGetValue(command.Ship, out var source)
                || !shipIndex.TryGetValue(command.Target, out var target) || source == target)
                return CombatAdmissionError.Target;
            var module = -1;
            for (var m = 0; m < modules.Count; m++)
                if (modules[m].Ship == source && modules[m].Id == command.Module) { module = m; break; }
            if (module < 0) return CombatAdmissionError.Identity;
            var locked = false;
            foreach (var initialTarget in ships[source].LockedTargets)
                if (initialTarget == target) locked = true;
            if (!locked) return CombatAdmissionError.Target;
            seeds[i] = new(command.TimeUs, EvePhases.Id(EvePhase.PreDecisionReload), long.MaxValue - seeds.Length + i,
                EveModules.Id(EveModule.Turrets), 3, new(input.Ships.Count + module, 0), target, 0);
        }
        return CombatAdmissionError.None;
    }
}
