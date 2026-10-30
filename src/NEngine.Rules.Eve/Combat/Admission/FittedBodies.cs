using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat.Admission;

internal static class FittedBodies
{
    internal static FittedPreparation<CombatShipInput> Build(FittedScenario input, FittedShip ship,
        CompiledFit fit, FitResult result)
    {
        var state = ship.State;
        double H(int a) => result.Items["ship"][a];
        CombatLayerInput Layer(int hp, double fraction, int em, int ex, int ki, int th) =>
            new(H(hp), H(hp) * fraction, new(H(em), H(ex), H(ki), H(th)));
        var prepared = FittedModules.Build(input, ship, fit, result);
        if (!prepared.Accepted) return new(null, prepared.Failure);
        StationFitInput? stationFit = null;
        if (input.Station is { } station)
        {
            var admitted = Station(fit, result, ship.Id, station);
            if (!admitted.Accepted) return new(null, admitted.Failure);
            stationFit = admitted.Value;
        }
        return new(new(ship.Id, ship.Team, state.Position, state.Velocity, H(552), H(76), 1,
            H(482), H(55) / 1000, H(482) * state.Fractions.Capacitor, H(479) / 1000,
            Layer(263, state.Fractions.Shield, 271, 272, 273, 274),
            Layer(265, state.Fractions.Armor, 267, 268, 269, 270),
            Layer(9, state.Fractions.Hull, 113, 111, 109, 110), state.Locks, prepared.Value!,
            Motion: state.Velocity == Vec3.Zero ? null : new(fit, Vec3.Zero),
            StationFit: stationFit, SessionFit: fit, DroneFit: ship.Fit.Drones.Count == 0 ? null : fit), null);
    }

    internal static FittedPreparation<List<FittedStock>> Supplies(FittedInitialState state, CompiledFit fit,
        FitResult result)
    {
        var supplies = new List<FittedStock>();
        var values = result.Items;
        foreach (var item in fit.Items)
        {
            if (item.Kind != ItemKind.Module || item.Other < 0) continue;
            var path = item.Path!;
            var charge = fit.Items[item.Other];
            double Attribute(FitItem source, int attr) => values[source.Path!].GetValueOrDefault(attr,
                fit.Data.TryGetTypeAttribute(fit.Data.Type(source.TypeId), attr, out var value)
                    ? value : fit.Data.Attribute(attr).DefaultValue);
            var capacity = MagazineCapacity.FromVolumes(Attribute(item, 38), Attribute(charge, 161));
            var supply = FittedInitial.Supply(state, path) ?? new(capacity, 0);
            if (supply.Loaded > capacity)
                return new(null, new(FittedAdmissionError.InvalidInput, state.Id + "/supplies/" + path,
                    "Capacity exceeded"));
            supplies.Add(new(path, supply));
        }
        return new(supplies, null);
    }

    private static FittedPreparation<StationFitInput> Station(CompiledFit fit, FitResult result, string ship,
        FittedStation config)
    {
        var chargeType = config.ChargeTypeId;
        if (chargeType == 0)
        {
            foreach (var item in fit.Items)
                if (item.Kind == ItemKind.Charge) { chargeType = item.TypeId; break; }
            if (chargeType == 0) return new(null, new(FittedAdmissionError.InvalidInput,
                ship + "/station/chargeTypeId", "Station service requires a fitted charge"));
        }
        FitItem? charge = null;
        foreach (var item in fit.Items)
            if (item.Kind == ItemKind.Charge && item.TypeId == chargeType) { charge = item; break; }
        if (charge is null) return new(null, new(FittedAdmissionError.InvalidInput,
            ship + "/station/chargeTypeId", "Station service requires the configured charge to be fitted"));
        var hull = result.Items["ship"];
        var volume = result.Items[charge.Path!][161];
        if (!Positive(hull[38]) || hull[38] > 1e9 || !hull.ContainsKey(2354) || !Positive(hull[564])
            || !Positive(volume) || volume < 1e-9 || hull[38] / volume > 100_000_000)
            return new(null, new(FittedAdmissionError.InvalidInput,
                ship + "/station/chargeTypeId", "Station charge has no valid volume"));
        var capacity = (long)decimal.Floor((decimal)hull[38] / (decimal)volume);
        if (config.InitialQuantity > capacity)
            return new(null, new(FittedAdmissionError.InvalidInput,
                ship + "/station/initialQuantity", "Station ammunition exceeds cargo capacity"));
        return new(new(fit, chargeType, config.InitialQuantity), null);
    }

    private static bool Positive(double v) => double.IsFinite(v) && v > 0;
}
