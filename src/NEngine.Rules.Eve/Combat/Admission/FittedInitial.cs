using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Rules.Eve.Combat.Admission;

internal static class FittedInitial
{
    internal static FittedPreparation<FittedShip> Prepare(StaticData data, FittedShip ship,
        IReadOnlyList<FittedShip> ships)
    {
        var state = ship.State;
        for (var i = 0; i < state.Locks.Count; i++)
        {
            var target = state.Locks[i];
            var found = false;
            foreach (var candidate in ships) found |= candidate.Id == target;
            if (!found || target == ship.Id) return Invalid(ship.Id + "/locks");
            for (var j = 0; j < i; j++)
                if (state.Locks[j] == target) return Invalid(ship.Id + "/locks");
        }
        if (state.Id != ship.Id) return Invalid(ship.Id);
        if (state.Modules.Count != ship.Fit.Modules.Count) return Invalid(ship.Id + "/modules");
        if (state.Drones.Count != ship.Fit.Drones.Count) return Invalid(ship.Id + "/drones");
        var modules = new FitModule[ship.Fit.Modules.Count];
        for (var i = 0; i < state.Modules.Count; i++)
        {
            var module = state.Modules[i];
            for (var j = 0; j < i; j++)
                if (state.Modules[j].Path == module.Path) return Invalid(ship.Id + "/modules");
            var index = -1;
            for (var m = 0; m < ship.Fit.Modules.Count; m++)
                if (FitInput.Path(ship.Fit.Modules[m]) == module.Path) { index = m; break; }
            if (index < 0) return Invalid(ship.Id + "/" + module.Path);
            var request = ship.Fit.Modules[index];
            if (data.TryGetType(request.TypeId, out var type))
            {
                if (!FitModuleStates.Accepts(data, type, module.State))
                    return Invalid(ship.Id + "/" + module.Path, "Invalid module state");
                if (module.TargetId is not null)
                {
                    ModuleKind? kind = null;
                    var targetable = false;
                    var foundDefault = false;
                    foreach (var effect in data.TypeEffects(type))
                    {
                        if (effect.IsDefault && !foundDefault)
                        { kind = CombatMechanisms.Kind(effect.EffectId); foundDefault = true; }
                        targetable |= data.Effect(effect.EffectId).Category == EffectCategory.Target;
                    }
                    if ((!targetable && kind is null)
                        || kind is ModuleKind.LocalRepair or ModuleKind.Injection
                            or ModuleKind.MicroJumpDrive or ModuleKind.Smartbomb)
                        return Invalid(ship.Id + "/" + module.Path + "/target");
                }
            }
            if (!Locked(state, module.TargetId)) return Invalid(ship.Id + "/" + module.Path + "/target");
            modules[index] = request with { State = module.State };
        }
        var drones = new FitDrone[ship.Fit.Drones.Count];
        for (var i = 0; i < state.Drones.Count; i++)
        {
            var drone = state.Drones[i];
            for (var j = 0; j < i; j++)
                if (state.Drones[j].Path == drone.Path) return Invalid(ship.Id + "/drones");
            var index = -1;
            for (var d = 0; d < ship.Fit.Drones.Count; d++)
                if ("drone:" + ship.Fit.Drones[d].Index == drone.Path) { index = d; break; }
            if (index < 0 || drone.State < 0 || drone.State > ship.Fit.Drones[index].Count)
                return Invalid(ship.Id + "/" + drone.Path);
            if (!Locked(state, drone.TargetId)) return Invalid(ship.Id + "/" + drone.Path + "/target");
            drones[index] = ship.Fit.Drones[index] with { Active = drone.State };
        }
        for (var i = 0; i < state.Supplies.Count; i++)
        {
            var stock = state.Supplies[i];
            var fitted = false;
            foreach (var module in ship.Fit.Modules)
                fitted |= FitInput.Path(module) == stock.Path && module.ChargeTypeId is not null;
            if (!fitted || stock.Supply is null || stock.Supply.Loaded < 0 || stock.Supply.Reserve < 0)
                return Invalid(ship.Id + "/supplies/" + stock.Path);
            for (var j = 0; j < i; j++)
                if (state.Supplies[j].Path == stock.Path) return Invalid(ship.Id + "/supplies/" + stock.Path);
        }
        return new(ship with { Fit = ship.Fit with { Modules = modules, Drones = drones } }, null);
    }

    internal static FittedSupply? Supply(FittedInitialState state, string path)
    {
        foreach (var stock in state.Supplies)
            if (stock.Path == path) return stock.Supply;
        return null;
    }

    private static bool Locked(FittedInitialState state, string? target)
    {
        if (target is null) return true;
        foreach (var locked in state.Locks) if (locked == target) return true;
        return false;
    }

    private static FittedPreparation<FittedShip> Invalid(string path, string? message = null) =>
        new(null, new(FittedAdmissionError.InvalidInput, path, message));
}
