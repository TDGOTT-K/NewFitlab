using NEngine.Data;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Host;

public sealed record CombatNavigationCommand(long TimeUs, string Ship, string Mode, string Target, double Range);

/// <summary>Collector-backed navigation-only slice. No self-replay or synthetic trajectory reference.</summary>
public static class NavigationCombatCase
{
    internal static bool Valid(CombatCase c) => c.Input.Ships.Length == 2
        && c.Input.Ships.All(s => s.MotionEft is not null && s.Modules.Length == 0 && s.Drone is null)
        && c.ObserveAtUs.All(t => t % 1_000_000 == 0)
        && c.Input.NavigationCommands is { Length: > 0 } commands
        && commands.All(n => n.TimeUs >= 1_000_000 && n.TimeUs <= c.ObserveAtUs[^1]
            && n.TimeUs % 1_000_000 == 0 && n.Mode is "orbit" or "keepAtRange"
            && n.Ship != n.Target && c.Input.Ships.Any(s => s.Id == n.Ship)
            && c.Input.Ships.Any(s => s.Id == n.Target) && double.IsFinite(n.Range) && n.Range > 0);

    public static IReadOnlyDictionary<string, double> Run(CombatCase scenario, StaticData data)
    {
        if (!Valid(scenario)) throw new InvalidDataException("Invalid navigation combat case.");
        var admitted = CombatAdmission.Compile(scenario.Input.Scenario(data), replayProjection: true);
        var session = admitted.Value ?? throw new InvalidDataException(admitted.Location);
        var definition = session.Definition;
        var simulation = new Simulation(session.Simulation);
        int Index(string id) => Enumerable.Range(0, definition.Ships.Length)
            .Single(i => definition.Ships[i].Id == id);
        var seeds = scenario.Input.NavigationCommands!.Select(n => new EventSeed(n.TimeUs,
            EvePhases.Id(EvePhase.PreDecisionReload), 0, EveModules.Id(EveModule.Space),
            n.Mode == "orbit" ? 4 : 5, definition.Ship(Index(n.Ship)), Index(n.Target), n.Range)).ToArray();
        var commands = FutureInputAdmission.Compile(session.Simulation, 0, seeds);
        if (commands.Value is null || !simulation.Enqueue(commands.Value))
            throw new InvalidDataException(commands.Location);
        var space = simulation.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var result = new SortedDictionary<string, double>(StringComparer.Ordinal);
        foreach (var time in scenario.ObserveAtUs)
        {
            simulation.AdvanceTo(time);
            _ = simulation.DrainEvents();
            for (var s = 0; s < definition.Ships.Length; s++)
            {
                var row = space.Read(definition.Ship(s));
                var prefix = time + "/ships/" + definition.Ships[s].Id + "/motion/";
                result[prefix + "x"] = row.Position.X; result[prefix + "y"] = row.Position.Y;
                result[prefix + "z"] = row.Position.Z; result[prefix + "vx"] = row.Velocity.X;
                result[prefix + "vy"] = row.Velocity.Y; result[prefix + "vz"] = row.Velocity.Z;
                result[prefix + "speed"] = row.Velocity.Length();
                result[prefix + "range"] = space.Distance(definition.Ship(s), definition.Ship(1 - s));
            }
        }
        return result;
    }
}
