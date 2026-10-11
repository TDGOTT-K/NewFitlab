using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError StationFits(CombatScenario input, CombatShipInput[] ships)
    {
        if (input.Station is null)
        {
            foreach (var ship in ships)
                if (ship.StationFit is not null) return CombatAdmissionError.Value;
            return CombatAdmissionError.None;
        }
        if (ships.Length is < 1 or > 2 || input.Commands is not null || input.ReloadCommands is not null
            || input.DampStopAtUs is not null || input.Station.ServiceDurationUs is < 1 or > 3_600_000_000)
            return CombatAdmissionError.Value;
        for (var s = 0; s < ships.Length; s++)
        {
            var ship = ships[s];
            var station = ship.StationFit;
            var fit = station?.Fit;
            if (fit?.Program is null || ship.Modules.Count > 1 || ship.Motion is not null
                || ship.Velocity != Vec3.Zero || ship.Drone is not null || ship.DroneFit is not null
                || ship.NeutralizerFit is not null || ship.NosFit is not null || ship.InjectionFit is not null
                || ship.EcmFit is not null || ship.DampFit is not null || ship.DisruptionFit is not null
                || ship.WarpFit is not null || ship.WebFit is not null || ship.PainterFit is not null
                || ship.RepairFit is not null || ship.RemoteCapacitorFit is not null || ship.ReloadFit is not null)
                return CombatAdmissionError.Value;
            var result = fit.Evaluate();
            foreach (var issue in result.Issues)
                if (issue.Severity == IssueSeverity.Error || issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                    return CombatAdmissionError.Value;
            var hull = result.Items["ship"];
            if (!Positive(hull[38]) || hull[38] > 1e9 || !hull.ContainsKey(2354) || !Positive(hull[564]))
                return CombatAdmissionError.Value;
            // The only resupplied type is a genuine installed conventional ammunition charge.
            FitItem? charge = null;
            foreach (var item in fit.Items)
                if (item.Kind == ItemKind.Charge && item.TypeId == station!.ChargeTypeId) charge = item;
            if (charge is null) return CombatAdmissionError.Ammunition;
            var volume = result.Items[charge.Path!][161];
            if (!Positive(volume) || volume < 1e-9 || hull[38] / volume > 100_000_000)
                return CombatAdmissionError.Ammunition;
            var capacity = (long)decimal.Floor((decimal)hull[38] / (decimal)volume);
            if (station!.Quantity < 0 || station.Quantity > capacity) return CombatAdmissionError.Ammunition;
            var modules = new CombatModuleInput[ship.Modules.Count];
            for (var m = 0; m < modules.Length; m++)
            {
                var module = ship.Modules[m];
                FitItem? source = null;
                foreach (var item in fit.Items)
                    if (item.Path == module.FitPath) source = item;
                if (module.Kind == ModuleKind.LocalRepair && !module.Active && module.Target is null
                    && source is { Kind: ItemKind.Module, State: ModuleState.Online, GroupId: 40 })
                {
                    var attributes = result.Items[source.Path!];
                    modules[m] = module with
                    {
                        CycleUs = (long)(attributes[73] * 1000), CapacitorCost = attributes[6], Range = 0,
                        RepairAmount = attributes[68], RepairLayer = RepairLayer.Shield, RepairAtEnd = false,
                        Ammo = 0, AmmoPerActivation = 0, AutomaticReload = false,
                    };
                    continue;
                }
                if (module.Kind != ModuleKind.Turret || module.Active || module.AutomaticReload
                    || source is not { Kind: ItemKind.Module, State: ModuleState.Online }
                    || source.Other != charge.Index || source.GroupId is not (55 or 74))
                    return CombatAdmissionError.Value;
                var a = result.Items[source.Path!];
                var c = result.Items[charge.Path!];
                var profile = new DamageVector(c.GetValueOrDefault(114), c.GetValueOrDefault(116),
                    c.GetValueOrDefault(117), c.GetValueOrDefault(118));
                modules[m] = module with
                {
                    Damage = profile.Total * a[64], Profile = profile, CycleUs = (long)(a[51] * 1000),
                    CapacitorCost = a.GetValueOrDefault(6), Range = a[54], Tracking = a[160], Falloff = a[158],
                    SignatureResolution = a[620], AmmoPerActivation = 1, Ammo = 1,
                    ReloadCapacity = (int)decimal.Floor((decimal)a[38] / (decimal)volume),
                    ReloadDurationUs = (long)(a[1795] * 1000), ReloadReserve = 0, ReloadChargeTypeId = 0,
                };
            }
            CombatLayerInput Layer(int capacityId, int em, int explosive, int kinetic, int thermal) =>
                new(hull[capacityId], hull[capacityId], new(hull[em], hull[explosive], hull[kinetic], hull[thermal]));
            ships[s] = ship with
            {
                Modules = modules, Motion = new(fit, Vec3.Zero), Capacitor = hull[482],
                CapacitorCapacity = hull[482], CapacitorRechargeSeconds = hull[55] / 1000,
                SignatureRadius = hull[552], LockRange = hull[76], ShieldRechargeSeconds = hull[479] / 1000,
                Shield = Layer(263, 271, 272, 273, 274), Armor = Layer(265, 267, 268, 269, 270),
                Hull = Layer(9, 113, 111, 109, 110),
            };
        }
        return CombatAdmissionError.None;
    }

    private static StationDefinition? Station(CombatShipInput ship, StationInput? parameters)
    {
        if (ship.StationFit is not { } station) return null;
        var result = station.Fit.Evaluate();
        var volume = 0d;
        foreach (var item in station.Fit.Items)
            if (item.Kind == ItemKind.Charge && item.TypeId == station.ChargeTypeId)
                volume = result.Items[item.Path!][161];
        var hull = result.Items["ship"];
        return new(station.ChargeTypeId, station.Quantity,
            (long)decimal.Floor((decimal)hull[38] / (decimal)volume), hull[38], volume,
            hull[2354] != 0, parameters!.ServiceDurationUs);
    }
}
