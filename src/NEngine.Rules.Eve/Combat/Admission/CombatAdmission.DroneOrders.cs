using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Drones;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError DroneOrders(CombatScenario input, DroneDefinition[] drones,
        int[] entities, ShipDefinition[] ships, Dictionary<string, int> shipIndex, List<FittedModule> modules,
        ref EventSeed[] seeds)
    {
        var runtime = drones.Any(d => d.Parameters.RuntimeOrders);
        if (!runtime) return input.DroneCommands is null && input.DroneGroups is null
            ? CombatAdmissionError.None : CombatAdmissionError.Value;
        for (var owner = 0; owner < ships.Length; owner++)
        {
            var fit = input.Ships.Single(s => s.Id == ships[owner].Id).DroneFit;
            if (fit is null) continue;
            foreach (var item in fit.Items)
                if (item.Kind == Dogma.Fit.ItemKind.Drone && item.GroupId == 100
                    && drones.Count(d => d.Owner == owner && d.Parameters.FitPath == item.Path) != item.DroneCount)
                    return CombatAdmissionError.Capacity;
            var volume = drones.Where(d => d.Owner == owner).Sum(d => d.Parameters.Volume);
            if (volume > fit.Evaluate().Items["ship"].GetValueOrDefault(283)) return CombatAdmissionError.Capacity;
        }
        foreach (var drone in drones)
        {
            if (!drone.Parameters.RuntimeOrders) return CombatAdmissionError.Value;
            var module = modules[drone.Weapon];
            var samples = new Kernel.Determinism.CompiledSampleKey[ships.Length];
            for (var t = 0; t < ships.Length; t++)
                samples[t] = SampleKeyCompiler.Compile([
                    new("domain", Text: TurretSampleDomain), new("seed", Unsigned: input.Seed),
                    new("source", Text: drone.Id), new("ability", Text: module.Id),
                    new("target", Text: ships[t].Id),
                ], "ordinal");
            modules[drone.Weapon] = module with { TargetSamples = samples };
        }
        if (input.DroneCommands is null) return CombatAdmissionError.None;
        if (input.DroneGroups is null || input.DroneCommands.Count > 128) return CombatAdmissionError.Value;
        var groups = input.DroneGroups;
        var roster = groups.SelectMany(g => g.Members.Select(m => g.Ship + ".drone." + m)).ToArray();
        if (roster.Length != drones.Length || roster.Distinct(StringComparer.Ordinal).Count() != roster.Length
            || drones.Any(d => !roster.Contains(d.Id, StringComparer.Ordinal))
            || groups.Select(g => (g.Ship, g.Path)).Distinct().Count() != groups.Count)
            return CombatAdmissionError.Identity;
        var orders = new List<EventSeed>(seeds);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var slots = new HashSet<(long, string, string)>();
        foreach (var command in input.DroneCommands)
        {
            var group = groups.SingleOrDefault(g => g.Ship == command.Ship && g.Path == command.Group);
            if (group is null || group.Members.Length == 0 || !ids.Add(command.Id)
                || !slots.Add((command.TimeUs, command.Ship, command.Group))
                || command.TimeUs <= 0 || command.TimeUs > 3600_000_000L || command.TimeUs % 1_000_000 != 0
                || (command.Kind == "engage") != (command.Target is not null)) return CombatAdmissionError.Value;
            var kind = command.Kind switch { "launch" => DroneOrder.Launch, "engage" => DroneOrder.Engage,
                "returnToBay" => DroneOrder.ReturnToBay, _ => (DroneOrder)0 };
            if ((int)kind == 0) return CombatAdmissionError.Value;
            var target = command.Target is not null && shipIndex.TryGetValue(command.Target, out var t) ? t : -1;
            foreach (var member in group.Members)
            {
                var index = Array.FindIndex(drones, d => d.Id == group.Ship + ".drone." + member);
                if (drones[index].Parameters.FitPath != group.Path
                    || ships[drones[index].Owner].Id != group.Ship) return CombatAdmissionError.Identity;
                orders.Add(new(command.TimeUs, EvePhases.Id(EvePhase.OrdinaryActivation),
                    orders.Count, EveModules.Id(EveModule.Drones), (int)kind,
                    new(entities[index], 0), target, 0));
            }
        }
        seeds = orders.ToArray();
        return CombatAdmissionError.None;
    }
}
