using System.Collections.Immutable;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;

namespace NEngine.Admission.Combat;

/// <summary>Admitted combat run: the shared definition plus the compiled kernel input.</summary>
public sealed record CombatSession(CombatDefinition Definition, AdmittedSimulation Simulation);

/// <summary>
/// The single trust boundary for combat input. Every check lives here and reads through one
/// <see cref="AdmissionReader"/>; modules assume admitted data and never re-check it.
/// Entity numbering (ships by ordinal id, then modules by (ship, module id) ordinal) defines all frozen
/// iteration orders, so it must never change without a differential re-baseline.
/// </summary>
public static partial class CombatAdmission
{
    public const string TurretSampleDomain = "turret-hit-quality-v1";

    public static CombatAdmissionResult Compile(CombatScenario input)
    {
        var read = new AdmissionReader();
        var ships = Ordered(input.Ships, s => s.Id);
        var shipIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < ships.Length && !read.Failed; i++)
            read.Require(!string.IsNullOrEmpty(ships[i].Id) && shipIndex.TryAdd(ships[i].Id, i),
                CombatAdmissionError.Identity, $"ships[{ships[i].Id}]");
        var shipDefinitions = ImmutableArray.CreateBuilder<ShipDefinition>(ships.Length);
        var modules = ImmutableArray.CreateBuilder<FittedModule>();
        for (var i = 0; i < ships.Length && !read.Failed; i++)
        {
            shipDefinitions.Add(Ship(read, ships[i], i, shipIndex));
            var fitted = Ordered(ships[i].Modules, m => m.Id);
            for (var m = 0; m < fitted.Length && !read.Failed; m++)
            {
                read.Scope($"ships[{ships[i].Id}].modules[{fitted[m].Id}]");
                read.Require(!string.IsNullOrEmpty(fitted[m].Id) && (m == 0 || fitted[m].Id != fitted[m - 1].Id),
                    CombatAdmissionError.Identity, "id");
                modules.Add(Module(read, fitted[m], ships[i].Id, i, shipIndex, input.Seed));
            }
        }
        if (read.Failed) return Reject(read.Error, read.Location);
        var combat = new CombatDefinition(input.Seed, shipDefinitions.MoveToImmutable(), modules.ToImmutable());
        var factories = new IModuleFactory[]
        {
            new CapacitorFactory(combat), new DefenseFactory(combat), new SpaceFactory(combat),
            new TargetingFactory(combat), new TurretFactory(combat), new RepairFactory(combat),
        };
        // Each module has at most two pending queue events (activation plus reload or completion), plus one
        // damage batch per boundary; every boundary handles at most a few events per module.
        var events = 2 * combat.ModuleCount + 8;
        var kernel = SimulationAdmission.Compile(new(combat.EntityCount, combat.EntityCount, EvePhases.Count, events,
            BoundaryBudget: 64 * (combat.EntityCount + 4), factories, [], EvePhases.Policies(),
            MaxBufferedEvents: 1 << 20));
        return kernel.Accepted
            ? new(new CombatSession(combat, kernel.Value!), CombatAdmissionError.None, "")
            : Reject(CombatAdmissionError.Capacity, kernel.Location);
    }

    private static T[] Ordered<T>(IReadOnlyList<T> items, Func<T, string> id)
    {
        var ordered = new T[items.Count];
        for (var i = 0; i < ordered.Length; i++) ordered[i] = items[i];
        Array.Sort(ordered, (a, b) => string.CompareOrdinal(id(a), id(b)));
        return ordered;
    }

    private static CombatAdmissionResult Reject(CombatAdmissionError error, string location) =>
        new(null, error, location);
}
