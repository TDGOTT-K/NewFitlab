using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Host.CombatReplay;

internal static class ScenarioFitProjection
{
    internal static FittedShip[] Read(StaticData data, ScenarioInput input, ReplayInitialState initial)
    {
        if (initial.Ships.Count != input.Ships.Count || initial.Ships.Select(s => s.Id).Distinct().Count()
            != initial.Ships.Count) throw new ScenarioFault("INVALID_INPUT", "initialState/ships");
        var evaluator = new FitEvaluator(new(data));
        return input.Ships.Select(ship =>
        {
            var state = initial.Ships.FirstOrDefault(s => s.Id == ship.Id)
                ?? throw new ScenarioFault("INVALID_INPUT", ship.Id);
            return new FittedShip(ship.Id, ship.Team, evaluator.Admit(ship.Fit), new(state.Id,
                state.Position, state.Velocity,
                new(state.Fractions.Shield, state.Fractions.Armor, state.Fractions.Hull, state.Fractions.Capacitor),
                state.Supplies.Select(p => new FittedStock(p.Key,
                    p.Value is null ? null! : new(p.Value.Loaded, p.Value.Reserve))).ToArray(),
                state.Locks, state.Modules.Select(m => new FittedInitialModule(m.Path, m.State, m.TargetId)).ToArray(),
                state.Drones.Select(d => new FittedInitialDrone(d.Path, d.State, d.TargetId)).ToArray()));
        }).ToArray();
    }

    internal static ScenarioInput Requested(ScenarioInput input, IReadOnlyList<FitInput> fits) =>
        input with { Setup = null, Ships = input.Ships.Select((ship, i) => ship with
        {
            Fit = ship.Fit with
            {
                Modules = ship.Fit.Modules.Select((m, j) => m with { State = fits[i].Modules[j].State }).ToArray(),
                Drones = ship.Fit.Drones.Select((d, j) => d with { Active = fits[i].Drones[j].Active }).ToArray(),
            },
        }).ToArray() };

    internal static InitialShipState State(FittedInitialState state) => new(state.Id, state.Position,
        state.Velocity, new(state.Fractions.Shield, state.Fractions.Armor, state.Fractions.Hull,
            state.Fractions.Capacitor),
        state.Supplies.ToDictionary(p => p.Path, p => new ScenarioSupply(p.Supply.Loaded, p.Supply.Reserve),
            StringComparer.Ordinal),
        state.Locks, state.Modules.Select(m => new InitialModule(m.Path, m.State, m.TargetId)).ToArray(),
        state.Drones.Select(d => new InitialDrone(d.Path, d.State, d.TargetId)).ToArray());

    internal static MechanismDiagnostic Diagnostic(CombatMechanismDiagnostic d) =>
        new(d.Path, d.TypeId, d.EffectId, d.Reason);

    internal static ScenarioFault Fault(FittedAdmissionFailure failure)
    {
        object? details = failure.Message;
        if (failure.Diagnostics is not null) details = failure.Diagnostics.Select(Diagnostic).ToArray();
        else if (failure.Issues is not null) details = failure.Issues;
        else if (failure.CombatError is not null) details = failure.CombatError.Value;
        return new(failure.Error switch
        {
            FittedAdmissionError.InvalidInput => "INVALID_INPUT",
            FittedAdmissionError.InvalidFit => "INVALID_FIT",
            FittedAdmissionError.UnsupportedMechanism => "UNSUPPORTED_MECHANISM",
            _ => throw new InvalidOperationException("Unknown fitted admission failure"),
        }, failure.Path, details);
    }
}
