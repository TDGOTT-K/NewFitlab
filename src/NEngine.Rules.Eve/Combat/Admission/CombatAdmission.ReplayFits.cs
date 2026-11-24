using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    internal static readonly int[] ReplayHullRoots = [37, 70, 4, 162, 76, 564, 552, 104, 482, 55, 479, 263, 265, 9,
        271, 272, 273, 274, 267, 268, 269, 270, 113, 111, 109, 110, 2045, 872, 2253, 2112, 2113, 2114, 2115,
        2116, 854, 208, 209, 210, 211, 192, 1281, 600, 153,
        14, 13, 12, 1137, 1224, 1179, 1196, 1198, 1259, 1261, 1262];

    /// <summary>Raw fitted replay admission. Host contributes protocol conversion, not combat parameters.</summary>
    public static FittedPreparation<FittedScenarioSetup> CompileFitted(StaticData data, FittedScenario input)
    {
        if (input.Ships.Count is < 1 or > 100 || input.DurationSeconds is < 1 or > 3600)
            return Failure("ships/durationSeconds");
        if (input.PulseCommandsPerTick is < 0 or > ReplayCommandSeedLimit)
            return Failure("commands/radialPulse");
        var pulses = input.DelayedPulses ?? [];
        if (pulses.Count > ScenarioDelayedPulseLimit) return Failure("commands/radialPulseAfter");
        DelayedRadialPulseRequest[] delayedPulses = pulses.Count == 0
            ? [] : new DelayedRadialPulseRequest[pulses.Count];
        for (var i = 0; i < delayedPulses.Length; i++)
        {
            var pulse = pulses[i];
            if (!pulse.IsValid()) return Failure("commands/radialPulseAfter");
            delayedPulses[i] = pulse;
        }
        var requests = input.Displacements ?? [];
        if (requests.Count > ScenarioDisplacementLimit) return Failure("commands/displacement");
        DisplacementRequest[] displacements = requests.Count == 0 ? [] : new DisplacementRequest[requests.Count];
        for (var i = 0; i < displacements.Length; i++)
        {
            var request = requests[i];
            if (!request.IsValid()) return Failure("commands/displacement");
            displacements[i] = request;
        }
        if (input.Station is { } config && (config.ServiceDurationUs is < 1 or > 3_600_000_000
            || config.ChargeTypeId < 0 || config.InitialQuantity < 0)) return Failure("stations");
        var initial = PrepareFittedInitial(data, input.Ships);
        if (!initial.Accepted) return new(null, initial.Failure);
        var ships = initial.Value!;
        var requested = new FitInput[ships.Count];
        var fits = new Dictionary<string, CompiledFit>(StringComparer.Ordinal);
        var results = new Dictionary<CompiledFit, FitResult>();
        var baselines = new Dictionary<string, IReadOnlyDictionary<int, double>>(StringComparer.Ordinal);
        var degraded = new List<CombatMechanismDiagnostic>();
        var roots = input.Station is null ? ReplayHullRoots : [.. ReplayHullRoots, 2354];
        for (var s = 0; s < ships.Count; s++)
        {
            var ship = ships[s];
            var state = ship.State;
            if (string.IsNullOrEmpty(ship.Id) || fits.ContainsKey(ship.Id)) return Failure(ship.Id);
            if (!Finite(state.Position)) return Failure(ship.Id + "/position");
            if (!Finite(state.Velocity)) return Failure(ship.Id + "/velocity");
            var fractions = state.Fractions;
            if (!Fraction(fractions.Shield) || !Fraction(fractions.Armor) || !Fraction(fractions.Hull)
                || fractions.Hull == 0 || !Fraction(fractions.Capacitor)) return Failure(ship.Id + "/fractions");
            var raw = ship.Fit;
            requested[s] = raw;
            var fit = FitCompiler.Compile(data, raw, roots, runtimeStates: true);
            var result = fit.Evaluate();
            var failures = CombatMechanisms.Check(fit, result, ship.Id, input.DisabledEffects);
            if (failures.Count != 0 && input.AllowOfflineUnsupported)
            {
                raw = Offline(raw, ship.Id, failures);
                fit = FitCompiler.Compile(data, raw, roots, runtimeStates: true);
                result = fit.Evaluate();
                var remaining = CombatMechanisms.Check(fit, result, ship.Id, input.DisabledEffects);
                if (remaining.Count != 0)
                {
                    for (var f = 0; f < remaining.Count; f++)
                        remaining[f] = remaining[f] with { Reason = "effective while offline: " + remaining[f].Reason };
                    return new(null, new(FittedAdmissionError.UnsupportedMechanism, remaining[0].Path,
                        Diagnostics: remaining));
                }
                degraded.AddRange(failures);
            }
            else if (failures.Count != 0)
                return new(null, new(FittedAdmissionError.UnsupportedMechanism, failures[0].Path,
                    Diagnostics: failures));
            if (!Usable(fit, result)) return new(null,
                new(FittedAdmissionError.InvalidFit, ship.Id, Issues: result.Issues));
            if (state.Locks.Count > result.Stats["lock.max_targets"])
                return Failure(ship.Id + "/locks", "Ship lock limit exceeded");
            fits.Add(ship.Id, fit);
            results.Add(fit, result);
            baselines.Add(ship.Id, FittedBaseline.Evaluate(data, raw));
        }
        var bodies = new List<CombatShipInput>();
        var ecm = false;
        foreach (var ship in ships)
        {
            var body = FittedBodies.Build(input, ship, fits[ship.Id], results[fits[ship.Id]]);
            if (!body.Accepted) return new(null, body.Failure);
            bodies.Add(body.Value!);
            foreach (var module in body.Value!.Modules) ecm |= module.Kind == ModuleKind.Ecm;
        }
        if (ecm)
            for (var s = 0; s < bodies.Count; s++) bodies[s] = bodies[s] with { EcmFit = bodies[s].SessionFit };
        var receivers = CombatReceivers.Validate(bodies, fits, results);
        if (!receivers.Accepted) return new(null, receivers.Failure);
        var receiverFailures = receivers.Value!;
        if (receiverFailures.Count > 0)
        {
            if (!input.AllowOfflineUnsupported)
                return new(null, new(FittedAdmissionError.UnsupportedMechanism, receiverFailures[0].Path,
                    Diagnostics: receiverFailures));
            var allFailures = new List<CombatMechanismDiagnostic>(degraded);
            allFailures.AddRange(receiverFailures);
            var offline = new FittedShip[input.Ships.Count];
            for (var s = 0; s < offline.Length; s++)
            {
                var ship = input.Ships[s];
                var modules = new FittedInitialModule[ship.State.Modules.Count];
                for (var m = 0; m < modules.Length; m++)
                {
                    var module = ship.State.Modules[m];
                    modules[m] = Contains(allFailures, ship.Id + "/" + module.Path)
                        ? module with { State = ModuleState.Offline } : module;
                }
                offline[s] = ship with { State = ship.State with { Modules = modules } };
            }
            var admitted = CompileFitted(data, input with { Ships = offline });
            if (!admitted.Accepted) return admitted;
            degraded.AddRange(admitted.Value!.Degraded);
            degraded.AddRange(receiverFailures);
            return new(admitted.Value with { RequestedFits = requested, Degraded = degraded.AsReadOnly() }, null);
        }
        if (FittedDrones.Add(ships, bodies, fits, results) is { } droneError) return new(null, droneError);
        var combat = Compile(new(input.Seed, bodies,
            Station: input.Station is null ? null : new StationInput(input.Station.ServiceDurationUs)),
            replayProjection: true, scriptControls: input.ScriptControls, evaluated: results,
            displacements: displacements, pulseCommandsPerTick: input.PulseCommandsPerTick,
            delayedPulses: delayedPulses);
        var normalized = new FittedInitialState[input.Ships.Count];
        for (var s = 0; s < normalized.Length; s++)
        {
            var ship = input.Ships[s];
            var fit = fits[ship.Id];
            var modules = new FittedInitialModule[ship.State.Modules.Count];
            for (var m = 0; m < modules.Length; m++)
            {
                var module = ship.State.Modules[m];
                foreach (var item in fit.Items)
                    if (item.Path == module.Path) { module = module with { State = item.State }; break; }
                modules[m] = module;
            }
            var supplies = FittedBodies.Supplies(ship.State, fit, results[fit]);
            if (!supplies.Accepted) return new(null, supplies.Failure);
            normalized[s] = ship.State with { Modules = modules, Supplies = supplies.Value! };
        }
        return combat.Accepted
            ? new(new(combat.Value!, fits, baselines, degraded.AsReadOnly(), normalized, bodies, requested), null)
            : new(null, new(FittedAdmissionError.InvalidInput, combat.Location, CombatError: combat.Error));
    }

    public static FittedPreparation<IReadOnlyList<FittedShip>> PrepareFittedInitial(StaticData data,
        IReadOnlyList<FittedShip> input)
    {
        var ships = new FittedShip[input.Count];
        for (var s = 0; s < ships.Length; s++)
        {
            var prepared = FittedInitial.Prepare(data, input[s], input);
            if (!prepared.Accepted) return new(null, prepared.Failure);
            ships[s] = prepared.Value!;
        }
        return new(ships, null);
    }

    private static FitInput Offline(FitInput raw, string ship, IReadOnlyList<CombatMechanismDiagnostic> failures)
    {
        var modules = new FitModule[raw.Modules.Count];
        for (var m = 0; m < modules.Length; m++)
        {
            var module = raw.Modules[m];
            modules[m] = Contains(failures, ship + "/" + FitInput.Path(module))
                ? module with { State = ModuleState.Offline } : module;
        }
        return raw with { Modules = modules };
    }

    private static bool Contains(IReadOnlyList<CombatMechanismDiagnostic> failures, string path)
    {
        foreach (var failure in failures) if (failure.Path == path) return true;
        return false;
    }

    private static bool Usable(CompiledFit fit, FitResult result)
    {
        if (fit.Program is null) return false;
        foreach (var issue in result.Issues)
            if (issue.Severity == IssueSeverity.Error || issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT") return false;
        return true;
    }

    private static bool Fraction(double value) => double.IsFinite(value) && value is >= 0 and <= 1;
    private static FittedPreparation<FittedScenarioSetup> Failure(string path, string? message = null) =>
        new(null, new(FittedAdmissionError.InvalidInput, path, message));
}
