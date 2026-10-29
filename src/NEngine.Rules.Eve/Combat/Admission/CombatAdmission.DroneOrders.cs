using NEngine.Dogma.Fit;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Drones;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError DroneOrders(CombatScenario input, DroneDefinition[] drones,
        int[] entities, ShipDefinition[] ships, Dictionary<string, int> shipIndex, List<FittedModule> modules,
        IReadOnlyDictionary<CompiledFit, FitResult> results, ref EventSeed[] seeds)
    {
        var runtime = false;
        foreach (var drone in drones) runtime |= drone.Parameters.RuntimeOrders;
        if (!runtime) return input.DroneCommands is null && input.DroneGroups is null
            ? CombatAdmissionError.None : CombatAdmissionError.Value;
        for (var owner = 0; owner < ships.Length; owner++)
        {
            Dogma.Fit.CompiledFit? fit = null;
            foreach (var ship in input.Ships)
                if (ship.Id == ships[owner].Id) { fit = ship.DroneFit; break; }
            if (fit is null) continue;
            foreach (var item in fit.Items)
            {
                if (item.Kind != Dogma.Fit.ItemKind.Drone || item.GroupId != 100) continue;
                var count = 0;
                foreach (var drone in drones)
                    if (drone.Owner == owner && drone.Parameters.FitPath == item.Path) count++;
                if (count != item.DroneCount) return CombatAdmissionError.Capacity;
            }
            var volume = 0d;
            foreach (var drone in drones)
                if (drone.Owner == owner) volume += drone.Parameters.Volume;
            if (volume > results[fit].Items["ship"].GetValueOrDefault(283)) return CombatAdmissionError.Capacity;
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
        if (input.DroneGroups is null || input.DroneCommands.Count > DroneCommandLimit)
            return CombatAdmissionError.Value;
        var groups = input.DroneGroups;
        var roster = new HashSet<int>();
        var paths = new HashSet<(string, string)>();
        foreach (var group in groups)
        {
            if (group.Members.Length == 0 || !paths.Add((group.Ship, group.Path)))
                return CombatAdmissionError.Identity;
            foreach (var member in group.Members)
            {
                var index = DroneMember(drones, group.Ship, member);
                if (index < 0 || !roster.Add(index) || drones[index].Parameters.FitPath != group.Path
                    || ships[drones[index].Owner].Id != group.Ship) return CombatAdmissionError.Identity;
            }
        }
        if (roster.Count != drones.Length) return CombatAdmissionError.Identity;
        var orders = new List<EventSeed>(seeds);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var slots = new HashSet<(long, string, string)>();
        foreach (var command in input.DroneCommands)
        {
            CombatDroneGroup? group = null;
            foreach (var candidate in groups)
                if (candidate.Ship == command.Ship && candidate.Path == command.Group) { group = candidate; break; }
            var kind = command.Kind switch { "launch" => DroneOrder.Launch, "engage" => DroneOrder.Engage,
                "returnToBay" => DroneOrder.ReturnToBay, "returnAndOrbit" => DroneOrder.ReturnAndOrbit,
                _ => (DroneOrder)0 };
            if (group is null || group.Members.Length == 0 || !ids.Add(command.Id)
                || !slots.Add((command.TimeUs, command.Ship, command.Group))
                || command.TimeUs <= 0 || command.TimeUs > 3600_000_000L || command.TimeUs % 1_000_000 != 0
                || (int)kind == 0 || (kind == DroneOrder.Engage) != (command.Target is not null))
                return CombatAdmissionError.Value;
            var target = command.Target is not null && shipIndex.TryGetValue(command.Target, out var t) ? t : -1;
            foreach (var member in group.Members)
            {
                var index = DroneMember(drones, group.Ship, member);
                orders.Add(new(command.TimeUs, EvePhases.Id(EvePhase.OrdinaryActivation),
                    orders.Count, EveModules.Id(EveModule.Drones), (int)kind,
                    new(entities[index], 0), target, 0));
            }
        }
        seeds = new EventSeed[orders.Count];
        orders.CopyTo(seeds);
        return CombatAdmissionError.None;
    }

    private static int DroneMember(DroneDefinition[] drones, string ship, string member)
    {
        var id = ship + ".drone." + member;
        for (var i = 0; i < drones.Length; i++)
            if (drones[i].Id == id) return i;
        return -1;
    }
}
