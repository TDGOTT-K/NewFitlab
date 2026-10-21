using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Station;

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
        if (input.Ships.Count is < 1 or > 100 || input.DurationSeconds is < 1 or > 3600)
            throw new ScenarioFault("INVALID_INPUT", "ships/durationSeconds");
        _ = ScenarioScripts.Bundles(input);
        ScenarioGrids.Validate(input.Grids);
        var teams = input.Teams.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        if (teams.Count != input.Teams.Count || teams.Contains(""))
            throw new ScenarioFault("INVALID_INPUT", "teams");
        if (!HasUniqueShipNames(input.Ships))
            throw new ScenarioFault("INVALID_INPUT", "ships/name", "Live names must be unique per owner");
        var stations = input.Stations ?? [];
        // Owner endpoints and object lookup share one identity namespace for ships and stations.
        if (stations.Count > 1 || stations.Any(s => string.IsNullOrEmpty(s.Id)
            || s.ServiceDurationUs is < 1 or > 3_600_000_000 || s.ChargeTypeId < 0 || s.InitialQuantity < 0
            || stations.Count(x => x.Id == s.Id) != 1
            || input.Ships.Any(ship => ship.Id == s.Id)))
            throw new ScenarioFault("INVALID_INPUT", "stations");
        var roots = stations.Count == 0 ? HullRoots : [.. HullRoots, 2354];
        foreach (var command in input.Commands ?? [])
            if (command.Tick < 1 || command.Tick > input.DurationSeconds || !teams.Contains(command.Owner))
                throw new ScenarioFault("INVALID_INPUT", "commands");
        var ships = ScenarioInitialAdmission.Prepare(data, input, initial);
        var requestedInput = input with { Setup = null, Ships = ships.Select(s => s.Ship).ToArray() };
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var fits = new Dictionary<string, CompiledFit>(StringComparer.Ordinal);
        var baselines = new Dictionary<string, IReadOnlyDictionary<int, double>>(StringComparer.Ordinal);
        var degraded = new List<MechanismDiagnostic>();
        var evaluator = new FitEvaluator(new(data));
        foreach (var ship in ships)
        {
            if (!ids.Add(ship.Id) || string.IsNullOrEmpty(ship.Id) || !teams.Contains(ship.Team))
                throw new ScenarioFault("INVALID_INPUT", ship.Id);
            if (!Finite(ship.Position)) throw new ScenarioFault("INVALID_INPUT", ship.Id + "/position");
            if (!Finite(ship.Velocity)) throw new ScenarioFault("INVALID_INPUT", ship.Id + "/velocity");
            if (!Fraction(ship.Shield) || !Fraction(ship.Armor) || !Fraction(ship.Hull) || ship.Hull == 0
                || !Fraction(ship.Capacitor)) throw new ScenarioFault("INVALID_INPUT", ship.Id + "/fractions");
            var raw = evaluator.Admit(ship.Fit);
            var fit = FitCompiler.Compile(data, raw, roots, runtimeStates: true);
            var failures = ReplayMechanisms.Check(fit, ship.Id, rules);
            if (failures.Count != 0 && input.AllowOfflineUnsupported)
            {
                var paths = failures.Select(f => f.Path).ToHashSet(StringComparer.Ordinal);
                raw = raw with { Modules = raw.Modules.Select(m => paths.Contains(ship.Id + "/" + FitInput.Path(m))
                    ? m with { State = ModuleState.Offline } : m).ToArray() };
                fit = FitCompiler.Compile(data, raw, roots, runtimeStates: true);
                var remaining = ReplayMechanisms.Check(fit, ship.Id, rules);
                if (remaining.Count != 0)
                    throw new ScenarioFault("UNSUPPORTED_MECHANISM", remaining[0].Path,
                        remaining.Select(f => f with { Reason = "effective while offline: " + f.Reason }).ToArray());
                degraded.AddRange(failures);
            }
            else if (failures.Count != 0)
                throw new ScenarioFault("UNSUPPORTED_MECHANISM", failures[0].Path, failures);
            var result = fit.Evaluate();
            if (fit.Program is null || result.Issues.Any(i => i.Severity == IssueSeverity.Error
                || i.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT"))
                throw new ScenarioFault("INVALID_FIT", ship.Id, result.Issues);
            if (ship.State.Locks.Count > result.Stats["lock.max_targets"])
                throw new ScenarioFault("INVALID_INPUT", ship.Id + "/locks", "Ship lock limit exceeded");
            fits.Add(ship.Id, fit);
            baselines.Add(ship.Id, ScenarioBaseline.Evaluate(data, raw));
        }
        var bodies = new List<CombatShipInput>();
        var station = stations.SingleOrDefault();
        foreach (var ship in ships)
        {
            var fit = fits[ship.Id];
            var result = fit.Evaluate();
            double H(int a) => result.Items["ship"][a];
            CombatLayerInput Layer(int hp, double fraction, int em, int ex, int ki, int th) =>
                new(H(hp), H(hp) * fraction, new(H(em), H(ex), H(ki), H(th)));
            var modules = ScenarioModules.Build(input, ship, fit);
            var locks = ship.State.Locks;
            var stationFit = station is null ? null : StationFit(fit, ship.Id, station);
            bodies.Add(new(ship.Id, ship.Team, ship.Position, ship.Velocity, H(552), H(76), 1,
                H(482), H(55) / 1000, H(482) * ship.Capacitor, H(479) / 1000,
                Layer(263, ship.Shield, 271, 272, 273, 274), Layer(265, ship.Armor, 267, 268, 269, 270),
                Layer(9, ship.Hull, 113, 111, 109, 110), locks, modules,
                Motion: ship.Velocity == Vec3.Zero ? null : new(fit, Vec3.Zero),
                StationFit: stationFit, SessionFit: fit,
                DroneFit: ship.Fit.Drones.Count == 0 ? null : fit));
        }
        if (bodies.Any(s => s.Modules.Any(m => m.Kind == ModuleKind.Ecm)))
            for (var s = 0; s < bodies.Count; s++) bodies[s] = bodies[s] with { EcmFit = bodies[s].SessionFit };
        var receiverFailures = ScenarioModules.ValidateReceivers(bodies, fits);
        if (receiverFailures.Count > 0)
        {
            if (!input.AllowOfflineUnsupported)
                throw new ScenarioFault("UNSUPPORTED_MECHANISM", receiverFailures[0].Path, receiverFailures);
            var paths = degraded.Concat(receiverFailures).Select(f => f.Path).ToHashSet(StringComparer.Ordinal);
            var offline = new ReplayInitialState(initial.Ships.Select(s => s with
            { Modules = s.Modules.Select(m => paths.Contains(s.Id + "/" + m.Path)
                ? m with { State = ModuleState.Offline } : m).ToArray() }).ToArray());
            var admittedInput = Compile(data, rules, input, offline, setupSourceHash);
            return admittedInput with { Input = requestedInput,
                Degraded = degraded.Concat(admittedInput.Degraded).Concat(receiverFailures).ToList().AsReadOnly() };
        }
        ScenarioDrones.Add(input, ships, bodies, fits);
        var admitted = CombatAdmission.Compile(new(input.Seed, bodies,
            Station: station is null ? null : new StationInput(station.ServiceDurationUs)), replayProjection: true,
            scriptControls: input.Scripts is { Count: > 0 });
        var normalized = new ReplayInitialState(initial.Ships.Select(s => s with
        {
            Modules = s.Modules.Select(m => m with
                { State = fits[s.Id].Items.First(i => i.Path == m.Path).State }).ToArray(),
            Supplies = ScenarioSupplies.Normalize(s, fits[s.Id]),
        }).ToArray());
        return new(admitted.Value ?? throw new ScenarioFault("INVALID_INPUT", admitted.Location,
            admitted.Error), requestedInput, fits, baselines, degraded.AsReadOnly(), normalized,
            setupSourceHash, bodies);

        int ChargeType(CompiledFit compiled, string shipId)
        {
            var charge = compiled.Items.FirstOrDefault(i => i.Kind == ItemKind.Charge);
            if (charge is null)
                throw new ScenarioFault("INVALID_INPUT", shipId + "/station/chargeTypeId",
                    "Station service requires a fitted charge");
            return charge.TypeId;
        }

        StationFitInput StationFit(CompiledFit compiled, string shipId, ScenarioStation config)
        {
            var chargeType = config.ChargeTypeId == 0 ? ChargeType(compiled, shipId) : config.ChargeTypeId;
            var charge = compiled.Items.FirstOrDefault(i => i.Kind == ItemKind.Charge && i.TypeId == chargeType);
            if (charge is null)
                throw new ScenarioFault("INVALID_INPUT", shipId + "/station/chargeTypeId",
                    "Station service requires the configured charge to be fitted");
            var result = compiled.Evaluate();
            var hull = result.Items["ship"];
            var volume = result.Items[charge.Path!][161];
            if (!Positive(hull[38]) || hull[38] > 1e9 || !hull.ContainsKey(2354) || !Positive(hull[564])
                || !Positive(volume) || volume < 1e-9 || hull[38] / volume > 100_000_000)
                throw new ScenarioFault("INVALID_INPUT", shipId + "/station/chargeTypeId",
                    "Station charge has no valid volume");
            var capacity = (long)decimal.Floor((decimal)hull[38] / (decimal)volume);
            if (config.InitialQuantity > capacity)
                throw new ScenarioFault("INVALID_INPUT", shipId + "/station/initialQuantity",
                    "Station ammunition exceeds cargo capacity");
            return new(compiled, chargeType, config.InitialQuantity);
        }
    }

    internal static readonly int[] HullRoots = [37, 70, 4, 162, 76, 564, 552, 104, 482, 55, 479, 263, 265, 9,
        271, 272, 273, 274, 267, 268, 269, 270, 113, 111, 109, 110, 2045, 872, 2253, 2112, 2113, 2114, 2115,
        2116, 854, 208, 209, 210, 211, 192, 1281, 600, 153,
        14, 13, 12, 1137, 1224, 1179, 1196, 1198, 1259, 1261, 1262];
    internal static bool HasUniqueShipNames(IEnumerable<ScenarioShip> ships) =>
        !ships.GroupBy(s => (s.Team, s.Name)).Any(g => g.Count() > 1);
    private static bool Fraction(double v) => double.IsFinite(v) && v is >= 0 and <= 1;
    private static bool Finite(Vec3 v) => double.IsFinite(v.X) && double.IsFinite(v.Y) && double.IsFinite(v.Z);
    private static bool Positive(double v) => double.IsFinite(v) && v > 0;
}
