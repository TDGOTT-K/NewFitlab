using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Host.CombatReplay;

internal sealed record ScenarioSetup(CombatSession Combat, ScenarioInput Input,
    IReadOnlyDictionary<string, CompiledFit> Fits,
    IReadOnlyDictionary<string, IReadOnlyDictionary<int, double>> Baselines,
    IReadOnlyList<MechanismDiagnostic> Degraded,
    ReplayInitialState InitialState, string? SetupSourceHash, IReadOnlyList<CombatShipInput> Bodies);

internal static class ScenarioAdmission
{
    internal static ScenarioSetup Compile(StaticData data, CombatRuleSet rules, ScenarioInput input,
        ReplayInitialState initial, string? setupSourceHash)
    {
        if (input.RuleSetId is not null && input.RuleSetId != rules.Id)
            throw new ScenarioFault("VERSION_MISMATCH", "ruleSetId");
        _ = ScenarioScripts.Bundles(input);
        ScenarioGrids.Validate(input.Grids);
        var teams = input.Teams.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        if (teams.Count != input.Teams.Count || teams.Contains(""))
            throw new ScenarioFault("INVALID_INPUT", "teams");
        if (!HasUniqueShipNames(input.Ships))
            throw new ScenarioFault("INVALID_INPUT", "ships/name", "Live names must be unique per owner");
        var station = AdmitStation(input.Stations, input.Ships);
        foreach (var command in input.Commands ?? [])
            if (command.Tick < 1 || command.Tick > input.DurationSeconds || !teams.Contains(command.Owner))
                throw new ScenarioFault("INVALID_INPUT", "commands");
        foreach (var ship in input.Ships)
            if (!teams.Contains(ship.Team)) throw new ScenarioFault("INVALID_INPUT", ship.Id);
        var ships = ScenarioFitProjection.Read(data, input, initial);
        var result = CombatAdmission.CompileFitted(data, new(input.Seed, input.DurationSeconds, ships,
            input.AllowOfflineUnsupported, rules.DisabledEffects,
            station is null ? null : new(station.ServiceDurationUs, station.ChargeTypeId, station.InitialQuantity),
            input.Scripts is { Count: > 0 })
        {
            Displacements = input.Commands?.Where(c => c.Command.Action == ScenarioAuthoredCommands.Displace)
                .Select(c => c.Command.Displacement!.Value).ToArray(),
            PulseCommandsPerTick = (input.Commands ?? []).Where(c => c.Command.Action == ScenarioAuthoredCommands.Pulse)
                .GroupBy(c => c.Tick).Select(g => Math.Min(g.Count(), CombatAdmission.ReplayCommandSeedLimit))
                .DefaultIfEmpty().Max(),
            DelayedPulses = input.Commands?.Where(c => c.Command.Action == ScenarioAuthoredCommands.DelayedPulse)
                .Select(c => c.Command.RadialPulseAfter!.Value).ToArray(),
        });
        var admitted = result.Value ?? throw ScenarioFitProjection.Fault(result.Failure!);
        return new(admitted.Combat, ScenarioFitProjection.Requested(input, admitted.RequestedFits),
            admitted.Fits, admitted.Baselines, admitted.Degraded.Select(ScenarioFitProjection.Diagnostic).ToArray(),
            new(initial.Ships.Select(s =>
                ScenarioFitProjection.State(admitted.InitialStates.Single(a => a.Id == s.Id))).ToArray()),
            setupSourceHash, admitted.Bodies);
    }

    private static ScenarioStation? AdmitStation(IReadOnlyList<ScenarioStation>? stations,
        IReadOnlyList<ScenarioShip> ships)
    {
        // An absent collection configures no station; an explicit row must be an object.
        if (stations is null or [])
            return null;

        // The sandbox admits exactly one station when the collection is nonempty.
        if (stations is not [{ } station])
            throw new ScenarioFault("INVALID_INPUT", "stations");

        if (string.IsNullOrEmpty(station.Id))
            throw new ScenarioFault("INVALID_INPUT", "stations");

        // Protocol owner endpoints share one external identity namespace.
        if (ships.Any(ship => ship.Id == station.Id))
            throw new ScenarioFault("INVALID_INPUT", "stations");

        return station;
    }

    internal static bool HasUniqueShipNames(IEnumerable<ScenarioShip> ships) =>
        !ships.GroupBy(s => (s.Team, s.Name)).Any(g => g.Count() > 1);
}
