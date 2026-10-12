using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Host.CombatReplay;

internal sealed record ScenarioSetup(CombatSession Combat, ScenarioInput Input,
    IReadOnlyDictionary<string, CompiledFit> Fits, IReadOnlyList<MechanismDiagnostic> Degraded);

internal static class ScenarioAdmission
{
    internal static ScenarioSetup Compile(StaticData data, CombatRuleSet rules, ScenarioInput input)
    {
        if (input.RuleSetId is not null && input.RuleSetId != rules.Id)
            throw new ScenarioFault("VERSION_MISMATCH", "ruleSetId");
        if (input.Ships.Count is < 1 or > 100 || input.DurationSeconds is < 1 or > 3600)
            throw new ScenarioFault("INVALID_INPUT", "ships/durationSeconds");
        if (input.Scripts is { Count: > 0 }) throw new ScenarioFault("UNSUPPORTED_MECHANISM", "scripts");
        var teams = input.Teams.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        if (teams.Count != input.Teams.Count || teams.Contains(""))
            throw new ScenarioFault("INVALID_INPUT", "teams");
        foreach (var command in input.Commands ?? [])
            if (command.Tick < 1 || command.Tick > input.DurationSeconds || !teams.Contains(command.Owner))
                throw new ScenarioFault("INVALID_INPUT", "commands");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var fits = new Dictionary<string, CompiledFit>(StringComparer.Ordinal);
        var degraded = new List<MechanismDiagnostic>();
        var evaluator = new FitEvaluator(new(data));
        foreach (var ship in input.Ships)
        {
            if (!ids.Add(ship.Id) || string.IsNullOrEmpty(ship.Id) || !teams.Contains(ship.Team)
                || !Finite(ship.Position) || !Finite(ship.Velocity)
                || !Fraction(ship.Shield) || !Fraction(ship.Armor) || !Fraction(ship.Hull) || ship.Hull == 0
                || !Fraction(ship.Capacitor)) throw new ScenarioFault("INVALID_INPUT", ship.Id);
            var raw = evaluator.Admit(ship.Fit);
            var fit = FitCompiler.Compile(data, raw, HullRoots);
            var failures = ReplayMechanisms.Check(fit, ship.Id, rules);
            if (failures.Count != 0 && input.AllowOfflineUnsupported)
            {
                var paths = failures.Select(f => f.Path).ToHashSet(StringComparer.Ordinal);
                raw = raw with { Modules = raw.Modules.Select(m => paths.Contains(ship.Id + "/" + FitInput.Path(m))
                    ? m with { State = ModuleState.Offline } : m).ToArray() };
                fit = FitCompiler.Compile(data, raw, HullRoots);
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
            fits.Add(ship.Id, fit);
        }
        var bodies = new List<CombatShipInput>();
        foreach (var ship in input.Ships)
        {
            var fit = fits[ship.Id];
            var result = fit.Evaluate();
            double H(int a) => result.Items["ship"][a];
            CombatLayerInput Layer(int hp, double fraction, int em, int ex, int ki, int th) =>
                new(H(hp), H(hp) * fraction, new(H(em), H(ex), H(ki), H(th)));
            var modules = ScenarioModules.Build(input, ship, fit);
            var droneTarget = input.Ships.FirstOrDefault(s => s.Team != ship.Team)?.Id;
            var activeDrones = ship.Fit.Drones.Sum(d => d.Active);
            var locks = modules.Where(m => m.Active && m.Target is not null).Select(m => m.Target!)
                .Concat(activeDrones > 0 && droneTarget is not null ? [droneTarget] : [])
                .Concat((input.Commands ?? []).Where(c => c.Command.Ship == ship.Id
                    && c.Command.Action == "activate" && modules.Any(m => m.Id == c.Command.Module)
                    && input.Ships.Any(s => s.Id == c.Command.Target && s.Id != ship.Id))
                    .Select(c => c.Command.Target!))
                .Distinct(StringComparer.Ordinal).ToArray();
            if (locks.Length > 4) throw new ScenarioFault("UNSUPPORTED_MECHANISM", ship.Id + "/locks");
            bodies.Add(new(ship.Id, ship.Team, ship.Position, ship.Velocity, H(552), H(76), 1,
                H(482), H(55) / 1000, H(482) * ship.Capacitor, H(479) / 1000,
                Layer(263, ship.Shield, 271, 272, 273, 274), Layer(265, ship.Armor, 267, 268, 269, 270),
                Layer(9, ship.Hull, 113, 111, 109, 110), locks, modules,
                Motion: ship.Velocity == Vec3.Zero ? null : new(fit, Vec3.Zero), SessionFit: fit,
                DroneFit: activeDrones == 0 ? null : fit));
        }
        if (bodies.Any(s => s.Modules.Any(m => m.Kind == ModuleKind.Ecm)))
            for (var s = 0; s < bodies.Count; s++) bodies[s] = bodies[s] with { EcmFit = bodies[s].SessionFit };
        var receiverFailures = ScenarioModules.ValidateReceivers(bodies, fits);
        if (receiverFailures.Count > 0)
        {
            if (!input.AllowOfflineUnsupported)
                throw new ScenarioFault("UNSUPPORTED_MECHANISM", receiverFailures[0].Path, receiverFailures);
            var paths = receiverFailures.Select(f => f.Path).ToHashSet(StringComparer.Ordinal);
            var ships = input.Ships.Select(s => s with { Fit = s.Fit with
            {
                Modules = s.Fit.Modules.Select(m => paths.Contains(s.Id + "/" +
                    m.Rack.ToString().ToLowerInvariant() + ":" + m.Index)
                    ? m with { State = ModuleState.Offline } : m).ToArray(),
            } }).ToArray();
            var admittedInput = Compile(data, rules, input with { Ships = ships });
            return admittedInput with { Input = input,
                Degraded = admittedInput.Degraded.Concat(receiverFailures).ToList().AsReadOnly() };
        }
        ScenarioDrones.Add(input, bodies, fits);
        var admitted = CombatAdmission.Compile(new(input.Seed, bodies), replayProjection: true);
        return new(admitted.Value ?? throw new ScenarioFault("UNSUPPORTED_MECHANISM", admitted.Location,
            admitted.Error), input, fits, degraded.AsReadOnly());
    }

    internal static readonly int[] HullRoots = [37, 70, 4, 162, 76, 564, 552, 104, 482, 55, 479, 263, 265, 9,
        271, 272, 273, 274, 267, 268, 269, 270, 113, 111, 109, 110, 2045, 872, 2253, 2112, 2113, 2114, 2115,
        2116, 854, 208, 209, 210, 211];
    private static bool Fraction(double v) => double.IsFinite(v) && v is >= 0 and <= 1;
    private static bool Finite(Vec3 v) => double.IsFinite(v.X) && double.IsFinite(v.Y) && double.IsFinite(v.Z);
}
