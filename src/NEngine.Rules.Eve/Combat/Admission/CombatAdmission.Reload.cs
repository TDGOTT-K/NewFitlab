using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError ReloadFits(CombatScenario input, CombatShipInput[] ships)
    {
        if (input.ReloadCommands is null)
        {
            foreach (var ship in ships)
            {
                if (ship.ReloadFit is not null) return CombatAdmissionError.Value;
                foreach (var module in ship.Modules)
                    if (module.ReloadChargeTypeId != 0) return CombatAdmissionError.Value;
            }
            return CombatAdmissionError.None;
        }
        if (ships.Length != 2 || input.Commands is not null || input.DampStopAtUs is not null
            || input.ReloadCommands.Count is < 1 or > 128) return CombatAdmissionError.Capacity;
        var weapons = 0;
        for (var s = 0; s < ships.Length; s++)
        {
            var ship = ships[s];
            var fit = ship.ReloadFit;
            if (fit?.Program is null || ship.Motion is not null || ship.Velocity != Vec3.Zero
                || ship.Drone is not null || ship.DroneFit is not null || ship.NeutralizerFit is not null
                || ship.NosFit is not null || ship.InjectionFit is not null || ship.EcmFit is not null
                || ship.DampFit is not null || ship.DisruptionFit is not null || ship.WarpFit is not null
                || ship.WebFit is not null || ship.PainterFit is not null || ship.RepairFit is not null
                || ship.RemoteCapacitorFit is not null || ship.Modules.Count > 1)
                return CombatAdmissionError.Value;
            var result = fit.Evaluate();
            foreach (var issue in result.Issues)
                if (issue.Severity == IssueSeverity.Error || issue.Code is "UNSUPPORTED" or "ATTRIBUTE_FAULT")
                    return CombatAdmissionError.Value;
            var items = 0;
            foreach (var item in fit.Items)
            {
                if (item.Kind == ItemKind.Drone) return CombatAdmissionError.Value;
                if (item.Kind == ItemKind.Module) items++;
            }
            if (items != ship.Modules.Count) return CombatAdmissionError.Value;
            var modules = Array.Empty<CombatModuleInput>();
            if (items == 1)
            {
                weapons++;
                var module = ship.Modules[0];
                FitItem? item = null;
                foreach (var candidate in fit.Items)
                    if (candidate.Path == module.FitPath) item = candidate;
                // Only conventional consuming hybrid/projectile turrets; crystals/launchers need another capture.
                if (module.Kind != ModuleKind.Turret || module.AutomaticReload || module.StopAtUs is not null
                    || module.TurretSlots is not null
                    || item is not { Kind: ItemKind.Module, Other: >= 0, State: ModuleState.Online }
                    || item.GroupId is not (55 or 74) || item.OutputKind != WeaponOutputKind.Turret)
                    return CombatAdmissionError.Value;
                var charge = fit.Items[item.Other];
                if (charge.Kind != ItemKind.Charge || charge.Other != item.Index) return CombatAdmissionError.Value;
                var a = result.Items[item.Path!];
                var c = result.Items[charge.Path!];
                var cycle = a[51] * 1000;
                var reload = a[1795] * 1000;
                if (!Positive(c[161]) || c[161] < 1e-27 || !Positive(a[38]) || a[38] > 1e9
                    || a[38] / c[161] > 100000 || a[56] != 1
                    || !Positive(cycle) || cycle > 3_600_000_000 || cycle != Math.Truncate(cycle)
                    || !Positive(reload) || reload > 3_600_000_000 || reload != Math.Truncate(reload)
                    || module.ReloadReserve > 100000) return CombatAdmissionError.Ammunition;
                var profile = new DamageVector(c.GetValueOrDefault(114), c.GetValueOrDefault(116),
                    c.GetValueOrDefault(117), c.GetValueOrDefault(118));
                modules = [module with
                {
                    Damage = profile.Total * a[64], Profile = profile, CycleUs = (long)cycle,
                    CapacitorCost = a.GetValueOrDefault(6), Range = a[54], Tracking = a[160], Falloff = a[158],
                    SignatureResolution = a[620], AmmoPerActivation = 1,
                    ReloadCapacity = (int)decimal.Floor((decimal)a[38] / (decimal)c[161]),
                    ReloadDurationUs = (long)reload, ReloadChargeTypeId = charge.TypeId,
                }];
            }
            var hull = result.Items["ship"];
            CombatLayerInput Layer(CombatLayerInput initial, int capacity, int em, int explosive,
                int kinetic, int thermal) => new(hull[capacity], initial.Hitpoints,
                    new(hull[em], hull[explosive], hull[kinetic], hull[thermal]));
            ships[s] = ship with
            {
                Modules = modules, CapacitorCapacity = hull[482], CapacitorRechargeSeconds = hull[55] / 1000,
                SignatureRadius = hull[552], LockRange = hull[76],
                ShieldRechargeSeconds = hull[479] / 1000,
                Shield = Layer(ship.Shield, 263, 271, 272, 273, 274),
                Armor = Layer(ship.Armor, 265, 267, 268, 269, 270),
                Hull = Layer(ship.Hull, 9, 113, 111, 109, 110),
            };
        }
        return weapons == 1 ? CombatAdmissionError.None : CombatAdmissionError.Value;
    }

    private static CombatAdmissionError ReloadCommands(IReadOnlyList<CombatReloadCommand> commands,
        ShipDefinition[] ships, Dictionary<string, int> identities, List<FittedModule> modules, out EventSeed[] seeds)
    {
        seeds = new EventSeed[commands.Count];
        for (var i = 0; i < commands.Count; i++)
        {
            var command = commands[i];
            if (!Enum.IsDefined(command.Kind) || command.TimeUs < 0 || command.TimeUs > 3_600_000_000
                || command.TimeUs % 1_000_000 != 0 || (i > 0 && command.TimeUs < commands[i - 1].TimeUs)
                || !identities.TryGetValue(command.Ship, out var source)) return CombatAdmissionError.Value;
            var index = -1;
            for (var m = 0; m < modules.Count; m++)
                if (modules[m].Ship == source && modules[m].Id == command.Module) index = m;
            if (index < 0) return CombatAdmissionError.Identity;
            var target = -1;
            if (command.Kind == ReloadCommandKind.Activate)
            {
                if (command.Target is null || !identities.TryGetValue(command.Target, out target)
                    || target == source) return CombatAdmissionError.Target;
            }
            else if (command.Target is not null) return CombatAdmissionError.Target;
            seeds[i] = new(command.TimeUs, EvePhases.Id(EvePhase.PreDecisionReload), long.MaxValue - commands.Count + i,
                EveModules.Id(EveModule.Turrets), command.Kind == ReloadCommandKind.Reload ? 4 : 3,
                new(ships.Length + index, 0), target, 0);
        }
        return CombatAdmissionError.None;
    }
}
