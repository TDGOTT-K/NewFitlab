using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Missiles;
using NEngine.Rules.Eve.Combat.Drones;

namespace NEngine.Rules.Eve.Combat.Admission;

/// <summary>Admitted combat run: the shared definition plus the compiled kernel input.</summary>
public sealed record CombatSession(CombatDefinition Definition, AdmittedSimulation Simulation);

/// <summary>
/// The single trust boundary for combat input. Every check lives here; modules assume admitted data.
/// Entity numbering (ships by ordinal id, then modules by (ship, module id) ordinal) defines all frozen
/// iteration orders, so it must never change without a differential re-baseline.
/// </summary>
public static partial class CombatAdmission
{
    public const string TurretSampleDomain = "turret-hit-quality-v1";

    public static CombatAdmissionResult Compile(CombatScenario input)
    {
        var ships = new CombatShipInput[input.Ships.Count];
        for (var i = 0; i < ships.Length; i++) ships[i] = input.Ships[i];
        Array.Sort(ships, (a, b) => string.CompareOrdinal(a.Id, b.Id));
        var shipIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < ships.Length; i++)
            if (string.IsNullOrEmpty(ships[i].Id) || !shipIndex.TryAdd(ships[i].Id, i))
                return Reject(CombatAdmissionError.Identity, $"ships[{ships[i].Id}]");
        var shipDefinitions = new ShipDefinition[ships.Length];
        var modules = new List<FittedModule>();
        for (var i = 0; i < ships.Length; i++)
        {
            var error = Ship(ships[i], i, shipIndex, input.Seed, modules, out var definition, out var location);
            if (error != CombatAdmissionError.None) return Reject(error, location);
            shipDefinitions[i] = definition!;
        }
        var projectiles = 0L;
        foreach (var module in modules)
            if (module.Missile is { } missile)
                projectiles += 1 + ((long)Math.Ceiling(missile.FlightSeconds) * 1_000_000 - 1) / module.CycleUs + 1;
        if (projectiles > 100_000) return Reject(CombatAdmissionError.Capacity, "missiles");
        var droneError = Drones(ships, shipIndex, modules, out var drones, out var droneLocation);
        if (droneError != CombatAdmissionError.None) return Reject(droneError, droneLocation);
        var combat = new CombatDefinition(input.Seed, shipDefinitions, modules.ToArray(), (int)projectiles, drones);
        var factories = new List<IModuleFactory>
        {
            new CapacitorFactory(combat), new DefenseFactory(combat), new SpaceFactory(combat),
            new TargetingFactory(combat), new TurretFactory(combat), new RepairFactory(combat),
        };
        if (projectiles != 0 || combat.HasDrones) factories.Add(new MissileFactory(combat));
        if (combat.HasDrones) factories.Add(new DroneFactory(combat));
        // Each module has at most two pending queue events (activation plus reload or completion), plus one
        // damage batch per boundary; every boundary handles at most a few events per module.
        var capacity = combat.EntityCount + (int)projectiles;
        var events = 2 * combat.Modules.Length + (int)projectiles + 8;
        var kernel = SimulationAdmission.Compile(new(capacity, combat.EntityCount, EvePhases.Count, events,
            BoundaryBudget: 64 * (capacity + 4), factories, [], EvePhases.Policies(),
            MaxBufferedEvents: 1 << 20));
        return kernel.Accepted
            ? new(new CombatSession(combat, kernel.Value!), CombatAdmissionError.None, "")
            : Reject(CombatAdmissionError.Capacity, kernel.Location);
    }

    private static CombatAdmissionResult Reject(CombatAdmissionError error, string location) =>
        new(null, error, location);
}
